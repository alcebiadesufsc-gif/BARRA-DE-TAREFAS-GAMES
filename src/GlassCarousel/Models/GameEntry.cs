using System;
using System.Text.Json.Serialization;
using System.Windows.Media;
using GlassCarousel.Services;

namespace GlassCarousel.Models;

/// <summary>Um item da biblioteca (jogo ou aplicativo).</summary>
public sealed class GameEntry : ObservableObject
{
    private string _name = "";
    private string _path = "";
    private string? _arguments;
    private string? _iconFile;
    private ImageSource? _icon;

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Nome exibido abaixo do ícone.</summary>
    public string Name { get => _name; set => Set(ref _name, value); }

    /// <summary>Caminho completo do executável.</summary>
    public string Path { get => _path; set => Set(ref _path, value); }

    /// <summary>Argumentos de linha de comando opcionais.</summary>
    public string? Arguments { get => _arguments; set => Set(ref _arguments, value); }

    /// <summary>Nome do arquivo PNG (dentro de %AppData%\GlassCarousel\icons) com o ícone.</summary>
    public string? IconFile
    {
        get => _iconFile;
        set
        {
            if (!Set(ref _iconFile, value)) return;
            _icon = null;
            OnPropertyChanged(nameof(Icon));
        }
    }

    /// <summary>Imagem do ícone (carregada sob demanda, não persistida).</summary>
    [JsonIgnore]
    public ImageSource? Icon => _icon ??= IconService.LoadIcon(IconFile);
}
