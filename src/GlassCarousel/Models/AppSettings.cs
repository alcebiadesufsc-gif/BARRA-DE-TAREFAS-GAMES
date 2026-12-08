using System;
using System.Collections.Generic;

namespace GlassCarousel.Models;

public enum BarPosition
{
    TopCenter,
    TopLeft,
    TopRight
}

/// <summary>Configurações do usuário. Todas as propriedades têm limites seguros.</summary>
public sealed class AppSettings : ObservableObject
{
    private int _backgroundOpacity = 35;
    private int _iconSize = 72;
    private int _iconsPerPage = 6;
    private BarPosition _position = BarPosition.TopCenter;
    private int _topOffset = 12;
    private bool _animationsEnabled = true;
    private bool _startWithWindows;
    private bool _showOnlyOnDesktop = true;
    private int _monitorIndex = -1;

    /// <summary>Opacidade da película escura sobre o vidro (0 = só desfoque, 100 = quase opaco).</summary>
    public int BackgroundOpacity { get => _backgroundOpacity; set => Set(ref _backgroundOpacity, Math.Clamp(value, 0, 100)); }

    /// <summary>Tamanho do ícone em pixels independentes de dispositivo.</summary>
    public int IconSize { get => _iconSize; set => Set(ref _iconSize, Math.Clamp(value, 48, 128)); }

    public int IconsPerPage { get => _iconsPerPage; set => Set(ref _iconsPerPage, Math.Clamp(value, 3, 12)); }

    public BarPosition Position { get => _position; set => Set(ref _position, value); }

    /// <summary>Distância do topo da área útil do monitor, em pixels lógicos.</summary>
    public int TopOffset { get => _topOffset; set => Set(ref _topOffset, Math.Clamp(value, 0, 400)); }

    public bool AnimationsEnabled { get => _animationsEnabled; set => Set(ref _animationsEnabled, value); }

    /// <summary>Espelha a chave Run do registro (a fonte da verdade é o registro).</summary>
    public bool StartWithWindows { get => _startWithWindows; set => Set(ref _startWithWindows, value); }

    /// <summary>Se verdadeiro, a barra só aparece quando a área de trabalho está em primeiro plano.</summary>
    public bool ShowOnlyOnDesktop { get => _showOnlyOnDesktop; set => Set(ref _showOnlyOnDesktop, value); }

    /// <summary>-1 = monitor principal, -2 = monitor onde está o mouse, 0..n = índice do monitor.</summary>
    public int MonitorIndex { get => _monitorIndex; set => Set(ref _monitorIndex, Math.Max(-2, value)); }
}

/// <summary>Estrutura do config.json.</summary>
public sealed class ConfigFile
{
    public int Version { get; set; } = 1;
    public AppSettings Settings { get; set; } = new();
    public List<GameEntry> Games { get; set; } = new();
}
