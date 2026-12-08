using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using GlassCarousel.Models;
using GlassCarousel.Views;
using Microsoft.Win32;

namespace GlassCarousel.Services;

/// <summary>Operações de alto nível da biblioteca: adicionar, editar, remover e abrir itens.</summary>
public static class GameLibrary
{
    public const string ImageFilter = "Imagens (*.png;*.jpg;*.jpeg;*.ico)|*.png;*.jpg;*.jpeg;*.ico";

    public static MessageBoxResult Msg(Window? owner, string text, MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage image = MessageBoxImage.Information)
        => owner != null
            ? MessageBox.Show(owner, text, "GlassCarousel", buttons, image)
            : MessageBox.Show(text, "GlassCarousel", buttons, image);

    /// <summary>Fluxo completo de "+": escolher .exe, extrair ícone (ou pedir imagem), confirmar nome.</summary>
    public static GameEntry? AddInteractive(Window? owner)
    {
        var picker = new OpenFileDialog
        {
            Title = "Selecione o executável do jogo ou aplicativo",
            Filter = "Executáveis (*.exe)|*.exe",
            CheckFileExists = true,
            Multiselect = false
        };
        var ok = owner != null ? picker.ShowDialog(owner) : picker.ShowDialog();
        if (ok != true) return null;

        var path = picker.FileName;
        var id = Guid.NewGuid();
        string? iconFile = null;

        if (IconService.ExecutableHasEmbeddedIcon(path))
            iconFile = IconService.ExtractFromExecutable(path, id);

        if (iconFile == null)
        {
            Msg(owner, "Não foi possível obter um ícone deste executável.\n\nEscolha uma imagem (PNG, JPG ou ICO) para usar como ícone.");
            var img = new OpenFileDialog { Title = "Escolha a imagem do ícone", Filter = ImageFilter, CheckFileExists = true };
            var imgOk = owner != null ? img.ShowDialog(owner) : img.ShowDialog();
            if (imgOk == true) iconFile = IconService.ImportImage(img.FileName, id);
        }

        var entry = new GameEntry
        {
            Id = id,
            Path = path,
            Name = IconService.SuggestName(path),
            IconFile = iconFile
        };

        var dialog = new EditGameWindow(entry, isNew: true);
        Place(dialog, owner);
        if (dialog.ShowDialog() == true)
        {
            AppState.Current.Games.Add(entry);
            return entry;
        }

        IconService.Delete(entry.IconFile); // cancelado: não deixa arquivo órfão
        return null;
    }

    public static void Edit(GameEntry game, Window? owner)
    {
        var dialog = new EditGameWindow(game, isNew: false);
        Place(dialog, owner);
        dialog.ShowDialog();
    }

    public static void Remove(GameEntry game, Window? owner)
    {
        var answer = Msg(owner,
            $"Remover \"{game.Name}\" da barra?\n\nO jogo em si não será apagado do computador.",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        AppState.Current.Games.Remove(game);
        IconService.Delete(game.IconFile);
    }

    public static void Launch(GameEntry game)
    {
        try
        {
            if (!File.Exists(game.Path))
            {
                Msg(null, $"O arquivo não foi encontrado:\n{game.Path}\n\nEdite o item ou remova-o da barra.",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var psi = new ProcessStartInfo(game.Path)
            {
                UseShellExecute = true, // permite o pedido de elevação (UAC) quando o jogo exigir
                WorkingDirectory = Path.GetDirectoryName(game.Path) ?? "",
                Arguments = game.Arguments ?? ""
            };
            Process.Start(psi);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // usuário cancelou o UAC: nada a fazer
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao abrir " + game.Path + ": " + ex);
            Msg(null, "Não foi possível abrir o item:\n" + ex.Message, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public static void ShowInFolder(GameEntry game)
    {
        try { Process.Start("explorer.exe", $"/select,\"{game.Path}\""); }
        catch (Exception ex) { Log.Write("Falha ao abrir pasta: " + ex.Message); }
    }

    private static void Place(Window dialog, Window? owner)
    {
        if (owner is { IsVisible: true })
            dialog.Owner = owner;
        else
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }
}
