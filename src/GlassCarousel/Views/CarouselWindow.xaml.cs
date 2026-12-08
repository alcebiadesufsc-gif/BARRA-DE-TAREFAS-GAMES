using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using GlassCarousel.Models;
using GlassCarousel.Native;
using GlassCarousel.Services;
using Forms = System.Windows.Forms;

namespace GlassCarousel.Views;

/// <summary>
/// A barra flutuante. É uma janela sem moldura, que nunca ganha foco (WS_EX_NOACTIVATE),
/// não aparece na barra de tarefas nem no Alt+Tab, e usa o acrílico do DWM (Windows 11 22H2+).
/// </summary>
public partial class CarouselWindow : Window
{
    private readonly AppState _state = AppState.Current;
    private readonly CarouselViewModel _vm;
    private readonly DispatcherTimer _timer;

    private int _page;
    private bool _wantVisible;
    private bool _backdropOk;
    private bool _repositioning;
    private bool _paused;
    private int _fadeToken;
    private int _slideToken;
    private string? _lastScreen;
    private DateTime _lastWheel = DateTime.MinValue;
    private DateTime _lastDragFlip = DateTime.MinValue;

    // estado do arrastar-e-soltar
    private Point _dragStart;
    private GameEntry? _pressed;
    private bool _dragged;

    private bool Anim => _state.Settings.AnimationsEnabled;

    public CarouselWindow()
    {
        InitializeComponent();
        _vm = new CarouselViewModel(_state);
        DataContext = _vm;

        // Cria o HWND agora (sem exibir) para aplicar estilos antes da primeira exibição.
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        InitializeNative(hwnd);

        _state.Settings.PropertyChanged += (_, e) => Settings_Changed(e.PropertyName);
        _state.Games.CollectionChanged += (_, _) =>
            Dispatcher.BeginInvoke(new Action(() => RefreshPaging(false)), DispatcherPriority.Loaded);

        // Qualquer mudança de tamanho (itens, DPI, configurações) reposiciona a barra.
        SizeChanged += (_, _) => Reposition();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) =>
            Dispatcher.BeginInvoke(new Action(Reposition));

        // Observa a janela em foco a cada 250 ms (barato: duas chamadas Win32).
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => Evaluate();
        _timer.Start();
        Evaluate();
    }

    // ---------------------------------------------------------------- janela nativa

    private void InitializeNative(IntPtr hwnd)
    {
        var source = HwndSource.FromHwnd(hwnd);
        if (source?.CompositionTarget != null)
            source.CompositionTarget.BackgroundColor = Colors.Transparent;
        source?.AddHook(WndProc);

        ApplyNoActivateStyle();
        ApplyBackdrop(hwnd);
        ApplyTint();
    }

    /// <summary>Não ativa ao clicar e não aparece no Alt+Tab.</summary>
    private void ApplyNoActivateStyle()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        ex |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        ex &= ~NativeMethods.WS_EX_APPWINDOW;
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, ex);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return (IntPtr)NativeMethods.MA_NOACTIVATE; // cliques nunca roubam o foco
        }
        return IntPtr.Zero;
    }

    /// <summary>Acrílico do sistema (Windows 11 build 22621+), cantos arredondados e modo escuro.</summary>
    private void ApplyBackdrop(IntPtr hwnd)
    {
        _backdropOk = false;
        if (Environment.OSVersion.Version.Build < 22621) return;

        try
        {
            int dark = 1;
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            int corner = 2; // DWMWCP_ROUND
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
            int noBorder = unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_NONE
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_BORDER_COLOR, ref noBorder, sizeof(int));
            int acrylic = 3; // DWMSBT_TRANSIENTWINDOW
            var hr1 = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_SYSTEMBACKDROP_TYPE, ref acrylic, sizeof(int));

            var margins = new NativeMethods.MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
            var hr2 = NativeMethods.DwmExtendFrameIntoClientArea(hwnd, ref margins);
            _backdropOk = hr1 == 0 && hr2 == 0;
        }
        catch (Exception ex)
        {
            Log.Write("Backdrop indisponível: " + ex.Message);
        }
    }

    /// <summary>Película escura sobre o vidro. Sem acrílico disponível, usa um fundo escuro opaco.</summary>
    private void ApplyTint()
    {
        if (_backdropOk)
        {
            var alpha = (byte)Math.Round(_state.Settings.BackgroundOpacity / 100.0 * 242);
            Root.Background = new SolidColorBrush(Color.FromArgb(alpha, 18, 18, 24));
        }
        else
        {
            Root.Background = new SolidColorBrush(Color.FromRgb(30, 30, 38));
        }
    }

    private void Settings_Changed(string? name)
    {
        switch (name)
        {
            case nameof(AppSettings.BackgroundOpacity):
                ApplyTint();
                break;
            case nameof(AppSettings.IconSize):
            case nameof(AppSettings.IconsPerPage):
                Dispatcher.BeginInvoke(new Action(() => RefreshPaging(false)), DispatcherPriority.Loaded);
                break;
            case nameof(AppSettings.Position):
            case nameof(AppSettings.TopOffset):
            case nameof(AppSettings.MonitorIndex):
                Reposition();
                break;
            case nameof(AppSettings.ShowOnlyOnDesktop):
                Evaluate();
                break;
        }
    }

    // ---------------------------------------------------------------- visibilidade

    public void SetPaused(bool paused)
    {
        _paused = paused;
        Evaluate();
    }

    private void Evaluate()
    {
        bool want;
        if (_paused)
            want = false;
        else if (!_state.Settings.ShowOnlyOnDesktop)
            want = true;
        else
            want = DesktopWatcher.IsDesktopForeground() ?? _wantVisible;

        SetBarVisible(want);

        // Modo "monitor do mouse": acompanha o cursor entre telas.
        if (_wantVisible && _state.Settings.MonitorIndex == -2)
        {
            var current = Forms.Screen.FromPoint(Forms.Cursor.Position).DeviceName;
            if (current != _lastScreen) Reposition();
        }
    }

    private void SetBarVisible(bool want)
    {
        if (want == _wantVisible && (!want || IsVisible)) return;
        _wantVisible = want;

        if (want)
        {
            if (!IsVisible)
            {
                Root.BeginAnimation(OpacityProperty, null);
                Root.Opacity = 0;
                Show(); // ShowActivated=false + NOACTIVATE: não rouba o foco
                ApplyNoActivateStyle();
                UpdateLayout();
                Reposition();
                RefreshPaging(false);
            }
            Fade(1, null);
        }
        else if (IsVisible)
        {
            Fade(0, () => { if (!_wantVisible) Hide(); });
        }
    }

    private void Fade(double to, Action? done)
    {
        var token = ++_fadeToken;
        if (!Anim)
        {
            Root.BeginAnimation(OpacityProperty, null);
            Root.Opacity = to;
            done?.Invoke();
            return;
        }

        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        animation.Completed += (_, _) =>
        {
            if (token != _fadeToken) return;
            Root.BeginAnimation(OpacityProperty, null);
            Root.Opacity = to;
            done?.Invoke();
        };
        Root.BeginAnimation(OpacityProperty, animation);
    }

    // ---------------------------------------------------------------- posicionamento

    private Forms.Screen PickScreen()
    {
        var index = _state.Settings.MonitorIndex;
        var all = Forms.Screen.AllScreens;
        if (index == -2) return Forms.Screen.FromPoint(Forms.Cursor.Position);
        if (index >= 0 && index < all.Length) return all[index];
        return Forms.Screen.PrimaryScreen ?? all[0];
    }

    /// <summary>Posiciona a barra em pixels físicos (correto em qualquer escala e monitor).</summary>
    private void Reposition()
    {
        if (_repositioning || !IsVisible) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        _repositioning = true;
        try
        {
            var screen = PickScreen();
            _lastScreen = screen.DeviceName;
            var area = screen.WorkingArea; // respeita uma barra de tarefas no topo

            // 2 passagens: mover para outro monitor pode mudar o DPI e, portanto, a largura em pixels.
            for (var pass = 0; pass < 2; pass++)
            {
                if (!NativeMethods.GetWindowRect(hwnd, out var rect)) return;
                var width = rect.Right - rect.Left;
                var scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;
                var margin = (int)Math.Round(20 * scale);
                var offset = (int)Math.Round(_state.Settings.TopOffset * scale);

                var x = _state.Settings.Position switch
                {
                    BarPosition.TopLeft => area.Left + margin,
                    BarPosition.TopRight => area.Right - width - margin,
                    _ => area.Left + (area.Width - width) / 2
                };
                var y = area.Top + offset;

                if (rect.Left == x && rect.Top == y) break;
                NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, x, y, 0, 0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
        }
        finally
        {
            _repositioning = false;
        }
    }

    // ---------------------------------------------------------------- paginação

    private void RefreshPaging(bool animate)
    {
        _page = Math.Clamp(_page, 0, _vm.PageCount - 1);
        ScrollToPage(animate);
        UpdatePagerUi();
    }

    private void GoToPage(int page)
    {
        page = Math.Clamp(page, 0, _vm.PageCount - 1);
        if (page == _page) return;
        _page = page;
        ScrollToPage(true);
        UpdatePagerUi();
    }

    private void ScrollToPage(bool animate)
    {
        var token = ++_slideToken;
        var target = -_page * _vm.PageWidth;
        var from = Slide.X;
        Slide.BeginAnimation(TranslateTransform.XProperty, null);

        if (!animate || !Anim)
        {
            Slide.X = target;
            return;
        }

        Slide.X = from;
        var animation = new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(380))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        animation.Completed += (_, _) =>
        {
            if (token != _slideToken) return;
            Slide.BeginAnimation(TranslateTransform.XProperty, null);
            Slide.X = target;
        };
        Slide.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    private void UpdatePagerUi()
    {
        var pages = _vm.PageCount;
        var multi = pages > 1;
        PrevButton.Visibility = NextButton.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;
        PrevButton.IsEnabled = _page > 0;
        NextButton.IsEnabled = _page < pages - 1;

        Dots.Children.Clear();
        Dots.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;
        if (!multi) return;

        for (var i = 0; i < pages; i++)
        {
            var index = i;
            var active = i == _page;
            var dot = new Rectangle
            {
                Width = active ? 16 : 6,
                Height = 6,
                RadiusX = 3,
                RadiusY = 3,
                Margin = new Thickness(3, 2, 3, 0),
                Fill = Brushes.White,
                Opacity = active ? 0.9 : 0.35,
                Cursor = Cursors.Hand
            };
            dot.MouseLeftButtonUp += (_, _) => GoToPage(index);
            Dots.Children.Add(dot);
        }
    }

    private void Prev_Click(object sender, RoutedEventArgs e) => GoToPage(_page - 1);
    private void Next_Click(object sender, RoutedEventArgs e) => GoToPage(_page + 1);

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((DateTime.UtcNow - _lastWheel).TotalMilliseconds < 300) { e.Handled = true; return; }
        _lastWheel = DateTime.UtcNow;
        GoToPage(e.Delta > 0 ? _page - 1 : _page + 1);
        e.Handled = true;
    }

    /// <summary>Arrastar um ícone sobre uma seta vira a página (permite reordenar entre páginas).</summary>
    private void Arrow_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(GameEntry)) ? DragDropEffects.Move : DragDropEffects.None;
        if (e.Effects == DragDropEffects.Move && (DateTime.UtcNow - _lastDragFlip).TotalMilliseconds > 700)
        {
            _lastDragFlip = DateTime.UtcNow;
            GoToPage(ReferenceEquals(sender, PrevButton) ? _page - 1 : _page + 1);
        }
        e.Handled = true;
    }

    // ---------------------------------------------------------------- botões da barra

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var added = GameLibrary.AddInteractive(null);
        if (added != null)
            Dispatcher.BeginInvoke(new Action(() =>
            {
                GoToPage(_vm.PageCount - 1);
                RefreshPaging(true);
            }), DispatcherPriority.Loaded);
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => ((App)Application.Current).ShowSettings();

    // ---------------------------------------------------------------- itens: clique, hover, arrastar

    private static GameEntry? GameOf(object sender) => (sender as FrameworkElement)?.DataContext as GameEntry;

    private void Cell_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _pressed = GameOf(sender);
        _dragged = false;
    }

    private void Cell_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressed == null) return;
        var delta = _dragStart - e.GetPosition(null);
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var game = _pressed;
        _pressed = null;
        _dragged = true;
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(typeof(GameEntry), game), DragDropEffects.Move);
    }

    private void Cell_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var game = _pressed;
        _pressed = null;
        if (game != null && !_dragged) GameLibrary.Launch(game); // um clique abre o jogo
    }

    private void Cell_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(GameEntry)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void Cell_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(typeof(GameEntry)) is not GameEntry dragged) return;
        var target = GameOf(sender);
        if (target == null || ReferenceEquals(dragged, target)) return;

        var games = _state.Games;
        var from = games.IndexOf(dragged);
        var to = games.IndexOf(target);
        if (from >= 0 && to >= 0) games.Move(from, to);
    }

    private void Cell_MouseEnter(object sender, MouseEventArgs e) => ScaleIcon(sender, 1.18);
    private void Cell_MouseLeave(object sender, MouseEventArgs e) => ScaleIcon(sender, 1.0);

    private static ScaleTransform EnsureScale(Image image)
    {
        // Criado no código: transformações declaradas em templates podem vir congeladas (não animáveis).
        if (image.RenderTransform is ScaleTransform { IsFrozen: false } existing) return existing;
        var created = new ScaleTransform(1, 1);
        image.RenderTransform = created;
        return created;
    }

    private void ScaleIcon(object sender, double to)
    {
        if (sender is not Border { Child: StackPanel { Children.Count: > 0 } panel } || panel.Children[0] is not Image image)
            return;

        var scale = EnsureScale(image);
        if (!Anim)
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            scale.ScaleX = scale.ScaleY = to;
            return;
        }

        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    // ---------------------------------------------------------------- menu de contexto

    private void Menu_Open(object sender, RoutedEventArgs e) { if (GameOf(sender) is { } g) GameLibrary.Launch(g); }
    private void Menu_Edit(object sender, RoutedEventArgs e) { if (GameOf(sender) is { } g) GameLibrary.Edit(g, null); }
    private void Menu_ShowInFolder(object sender, RoutedEventArgs e) { if (GameOf(sender) is { } g) GameLibrary.ShowInFolder(g); }
    private void Menu_Remove(object sender, RoutedEventArgs e) { if (GameOf(sender) is { } g) GameLibrary.Remove(g, null); }
}
