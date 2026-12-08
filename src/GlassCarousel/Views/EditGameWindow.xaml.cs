using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using GlassCarousel.Models;
using GlassCarousel.Services;
using Microsoft.Win32;

namespace GlassCarousel.Views;

/// <summary>
/// Diálogo de nome/ícone. Trabalha em cópia: só grava no item ao clicar em Salvar.
/// Ícones novos gerados aqui e não usados são apagados ao fechar.
/// </summary>
public partial class EditGameWindow : Window
{
    private readonly GameEntry _entry;
    private readonly List<string> _created = new();
    private string? _iconFile;

    public EditGameWindow(GameEntry entry, bool isNew)
    {
        InitializeComponent();
        _entry = entry;
        _iconFile = entry.IconFile;

        Title = isNew ? "Adicionar à barra" : "Editar item";
        NameBox.Text = entry.Name;
        PathBox.Text = entry.Path;
        ArgsBox.Text = entry.Arguments ?? "";
        PreviewImage.Source = IconService.LoadIcon(_iconFile);

        Loaded += (_, _) =>
        {
            // Garante que o diálogo apareça na frente mesmo vindo de uma janela que não ativa.
            Topmost = true;
            Activate();
            Topmost = false;
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private void SetIcon(string? file)
    {
        if (file == null) return;
        _created.Add(file);
        _iconFile = file;
        PreviewImage.Source = IconService.LoadIcon(file);
    }

    private void ChooseImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Escolha a imagem do ícone", Filter = GameLibrary.ImageFilter, CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;

        var file = IconService.ImportImage(dialog.FileName, _entry.Id);
        if (file == null)
            GameLibrary.Msg(this, "Não foi possível ler essa imagem.", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            SetIcon(file);
    }

    private void UseExeIcon_Click(object sender, RoutedEventArgs e)
    {
        var path = PathBox.Text;
        if (!File.Exists(path) || !IconService.ExecutableHasEmbeddedIcon(path))
        {
            GameLibrary.Msg(this, "Este executável não possui ícone próprio. Use \"Escolher imagem…\".",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var file = IconService.ExtractFromExecutable(path, _entry.Id);
        if (file == null)
            GameLibrary.Msg(this, "Não foi possível extrair o ícone.", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            SetIcon(file);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            GameLibrary.Msg(this, "Informe um nome.", MessageBoxButton.OK, MessageBoxImage.Warning);
            NameBox.Focus();
            return;
        }

        _entry.Name = name;
        _entry.Arguments = string.IsNullOrWhiteSpace(ArgsBox.Text) ? null : ArgsBox.Text.Trim();

        if (_iconFile != _entry.IconFile)
        {
            var old = _entry.IconFile;
            _entry.IconFile = _iconFile;
            IconService.Delete(old);
        }

        DialogResult = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        foreach (var file in _created)
            if (file != _entry.IconFile) IconService.Delete(file); // descartados / cancelados
    }
}
