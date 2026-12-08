using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GlassCarousel.Models;
using GlassCarousel.Services;
using Forms = System.Windows.Forms;

namespace GlassCarousel.Views;

/// <summary>Janela de configurações. As alterações são aplicadas e salvas na hora.</summary>
public partial class SettingsWindow : Window
{
    private readonly AppState _state = AppState.Current;
    private Point _dragStart;
    private GameEntry? _pressed;

    public SettingsWindow()
    {
        InitializeComponent();
        DataContext = _state.Settings;
        LibraryList.ItemsSource = _state.Games;

        PositionCombo.ItemsSource = new List<KeyValuePair<BarPosition, string>>
        {
            new(BarPosition.TopCenter, "Topo, centralizada"),
            new(BarPosition.TopLeft, "Topo, à esquerda"),
            new(BarPosition.TopRight, "Topo, à direita")
        };

        var monitors = new List<KeyValuePair<int, string>>
        {
            new(-1, "Monitor principal"),
            new(-2, "Monitor onde está o mouse")
        };
        var screens = Forms.Screen.AllScreens;
        for (var i = 0; i < screens.Length; i++)
            monitors.Add(new(i, $"Monitor {i + 1} — {screens[i].Bounds.Width}×{screens[i].Bounds.Height}" +
                                (screens[i].Primary ? " (principal)" : "")));
        MonitorCombo.ItemsSource = monitors;

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Versão {version?.ToString(3) ?? "1.0.0"}";
        DataPathText.Text = ConfigService.DataDir;
    }

    // ---------------------------------------------------------------- biblioteca

    private GameEntry? Selected => LibraryList.SelectedItem as GameEntry;

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var added = GameLibrary.AddInteractive(this);
        if (added != null) LibraryList.SelectedItem = added;
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } game) GameLibrary.Edit(game, this);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } game) GameLibrary.Remove(game, this);
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e) => MoveSelected(-1);
    private void MoveDown_Click(object sender, RoutedEventArgs e) => MoveSelected(1);

    private void MoveSelected(int delta)
    {
        if (Selected is not { } game) return;
        var from = _state.Games.IndexOf(game);
        var to = from + delta;
        if (from < 0 || to < 0 || to >= _state.Games.Count) return;
        _state.Games.Move(from, to);
        LibraryList.SelectedItem = game;
    }

    private void LibraryList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemAt(e.OriginalSource as DependencyObject) is { } game) GameLibrary.Edit(game, this);
    }

    private GameEntry? ItemAt(DependencyObject? element)
    {
        if (element == null) return null;
        return (ItemsControl.ContainerFromElement(LibraryList, element) as ListBoxItem)?.DataContext as GameEntry;
    }

    private void LibraryList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _pressed = ItemAt(e.OriginalSource as DependencyObject);
    }

    private void LibraryList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressed == null) return;
        var delta = _dragStart - e.GetPosition(null);
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var game = _pressed;
        _pressed = null;
        DragDrop.DoDragDrop(LibraryList, new DataObject(typeof(GameEntry), game), DragDropEffects.Move);
    }

    private void LibraryList_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(GameEntry)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void LibraryList_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(typeof(GameEntry)) is not GameEntry dragged) return;

        var target = ItemAt(e.OriginalSource as DependencyObject);
        var games = _state.Games;
        var from = games.IndexOf(dragged);
        var to = target == null ? games.Count - 1 : games.IndexOf(target);
        if (from >= 0 && to >= 0 && from != to)
        {
            games.Move(from, to);
            LibraryList.SelectedItem = dragged;
        }
    }

    // ---------------------------------------------------------------- sobre

    private void OpenData_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.IO.Directory.CreateDirectory(ConfigService.DataDir);
            Process.Start("explorer.exe", $"\"{ConfigService.DataDir}\"");
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao abrir pasta de dados: " + ex.Message);
        }
    }
}
