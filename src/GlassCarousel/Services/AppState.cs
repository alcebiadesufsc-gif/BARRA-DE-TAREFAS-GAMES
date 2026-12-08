using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Threading;
using GlassCarousel.Models;

namespace GlassCarousel.Services;

/// <summary>
/// Estado único do aplicativo (configurações + biblioteca). Qualquer alteração agenda
/// um salvamento automático (500 ms), então o usuário nunca precisa editar o JSON.
/// </summary>
public sealed class AppState
{
    public static AppState Current { get; } = new();

    public AppSettings Settings { get; private set; } = new();
    public ObservableCollection<GameEntry> Games { get; } = new();

    private readonly DispatcherTimer _saveTimer;
    private bool _loading;

    private AppState()
    {
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };
        Games.CollectionChanged += OnGamesChanged;
    }

    /// <summary>Carrega o config.json. Deve ser chamado uma vez, na thread de UI, antes de criar as janelas.</summary>
    public void Load()
    {
        _loading = true;
        try
        {
            var cfg = ConfigService.Load();
            Settings = cfg.Settings;
            // O registro do Windows é a fonte da verdade para "iniciar com o Windows".
            Settings.StartWithWindows = StartupService.IsEnabled();
            Settings.PropertyChanged += OnSettingsChanged;
            foreach (var g in cfg.Games) Games.Add(g);
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.StartWithWindows))
            StartupService.Set(Settings.StartWithWindows);
        ScheduleSave();
    }

    private void OnGamesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
            foreach (GameEntry g in e.OldItems) g.PropertyChanged -= OnGameChanged;
        if (e.NewItems != null)
            foreach (GameEntry g in e.NewItems) g.PropertyChanged += OnGameChanged;
        ScheduleSave();
    }

    private void OnGameChanged(object? sender, PropertyChangedEventArgs e) => ScheduleSave();

    private void ScheduleSave()
    {
        if (_loading) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        try
        {
            _saveTimer.Stop();
            ConfigService.Save(new ConfigFile { Settings = Settings, Games = Games.ToList() });
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao salvar config: " + ex);
        }
    }
}
