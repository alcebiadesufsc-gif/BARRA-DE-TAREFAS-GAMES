using System;
using System.Collections.ObjectModel;
using GlassCarousel.Models;
using GlassCarousel.Services;

namespace GlassCarousel.Views;

/// <summary>Valores derivados (dimensões, páginas) que o XAML da barra usa via binding.</summary>
public sealed class CarouselViewModel : ObservableObject
{
    private readonly AppState _state;

    public CarouselViewModel(AppState state)
    {
        _state = state;
        // string.Empty = "todas as propriedades mudaram"
        state.Settings.PropertyChanged += (_, _) => OnPropertyChanged(string.Empty);
        state.Games.CollectionChanged += (_, _) => OnPropertyChanged(string.Empty);
    }

    public ObservableCollection<GameEntry> Games => _state.Games;

    public double IconSize => _state.Settings.IconSize;
    public double CellWidth => IconSize + 28;
    public double CellHeight => IconSize + 46;

    public int PerPage => _state.Settings.IconsPerPage;
    public int PageCount => Math.Max(1, (int)Math.Ceiling(Games.Count / (double)PerPage));
    public double PageWidth => CellWidth * PerPage;

    public bool IsEmpty => Games.Count == 0;

    /// <summary>Com poucos itens a barra encolhe, em vez de mostrar espaço vazio.</summary>
    public double ViewportWidth => IsEmpty ? 240 : CellWidth * Math.Max(1, Math.Min(Games.Count, PerPage));
}
