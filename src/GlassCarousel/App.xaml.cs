using System;
using System.Drawing;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using GlassCarousel.Services;
using GlassCarousel.Views;
using Forms = System.Windows.Forms;

namespace GlassCarousel;

/// <summary>
/// Ponto de entrada: instância única, ícone na bandeja, barra flutuante e janela de configurações.
/// Rodar o app de novo (ex.: atalho do menu Iniciar) abre as configurações da instância existente.
/// </summary>
public partial class App : Application
{
    private Mutex? _mutex;
    private EventWaitHandle? _showSettingsEvent;
    private RegisteredWaitHandle? _waitHandle;
    private CarouselWindow? _carousel;
    private SettingsWindow? _settings;
    private Forms.NotifyIcon? _tray;
    private bool _isPrimary;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, @"Local\GlassCarousel.SingleInstance", out var firstInstance);
        _showSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GlassCarousel.ShowSettings");
        _isPrimary = firstInstance;
        if (!firstInstance)
        {
            _showSettingsEvent.Set(); // pede à instância em execução para abrir as configurações
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Write("Exceção não tratada: " + args.Exception);
            args.Handled = true; // mantém o launcher vivo
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Write("Exceção fatal: " + args.ExceptionObject);

        AppState.Current.Load();

        _carousel = new CarouselWindow();
        CreateTrayIcon();

        _waitHandle = ThreadPool.RegisterWaitForSingleObject(_showSettingsEvent,
            (_, _) => Dispatcher.BeginInvoke(new Action(ShowSettings)), null, Timeout.Infinite, false);

        // Início automático com o Windows: silencioso. Início manual: abre as configurações.
        var autostart = Array.Exists(e.Args, a => string.Equals(a, "--autostart", StringComparison.OrdinalIgnoreCase));
        if (!autostart) ShowSettings();
    }

    public void ShowSettings()
    {
        if (_settings is { IsLoaded: true })
        {
            if (_settings.WindowState == WindowState.Minimized) _settings.WindowState = WindowState.Normal;
            _settings.Activate();
            return;
        }

        _settings = new SettingsWindow();
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        _settings.Activate();
    }

    private void CreateTrayIcon()
    {
        Icon icon;
        try { icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application; }
        catch { icon = SystemIcons.Application; }

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Configurações", null, (_, _) => ShowSettings());
        menu.Items.Add("Adicionar jogo…", null, (_, _) => GameLibrary.AddInteractive(null));
        menu.Items.Add(new Forms.ToolStripSeparator());

        var pause = new Forms.ToolStripMenuItem("Ocultar barra") { CheckOnClick = true };
        pause.CheckedChanged += (_, _) => _carousel?.SetPaused(pause.Checked);
        menu.Items.Add(pause);

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => Shutdown());

        _tray = new Forms.NotifyIcon
        {
            Icon = icon,
            Text = "GlassCarousel",
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => ShowSettings();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Uma segunda instância só repassa o pedido e sai: nunca pode gravar (e apagar) a configuração.
        if (!_isPrimary)
        {
            base.OnExit(e);
            return;
        }

        try
        {
            _waitHandle?.Unregister(null);
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            AppState.Current.SaveNow();
            _mutex?.ReleaseMutex();
        }
        catch (Exception ex)
        {
            Log.Write("Erro ao encerrar: " + ex.Message);
        }
        base.OnExit(e);
    }
}
