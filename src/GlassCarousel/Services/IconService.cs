using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GlassCarousel.Native;

namespace GlassCarousel.Services;

/// <summary>
/// Extração do ícone de executáveis (até 256x256) e importação de imagens PNG/JPG/ICO.
/// Todos os ícones são guardados como PNG em %AppData%\GlassCarousel\icons.
/// </summary>
public static class IconService
{
    private const int MaxImageSide = 512;

    public static string IconsDir
    {
        get
        {
            var dir = Path.Combine(ConfigService.DataDir, "icons");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>Carrega um ícone salvo (sem travar o arquivo em disco).</summary>
    public static ImageSource? LoadIcon(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return null;
        try
        {
            var full = Path.Combine(IconsDir, fileName);
            if (!File.Exists(full)) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.UriSource = new Uri(full);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao carregar ícone: " + ex.Message);
            return null;
        }
    }

    /// <summary>True se o executável possui ao menos um ícone embutido nos recursos.</summary>
    public static bool ExecutableHasEmbeddedIcon(string exePath)
    {
        try { return NativeMethods.ExtractIconEx(exePath, -1, null, null, 0) > 0; }
        catch { return false; }
    }

    /// <summary>Extrai o ícone original do .exe e o salva como PNG. Retorna o nome do arquivo ou null.</summary>
    public static string? ExtractFromExecutable(string exePath, Guid id)
    {
        try
        {
            var bmp = ExtractBitmap(exePath);
            return bmp == null ? null : SavePng(bmp, id);
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao extrair ícone: " + ex.Message);
            return null;
        }
    }

    private static BitmapSource? ExtractBitmap(string exePath)
    {
        // 1) PrivateExtractIcons escolhe/escala a melhor variante do ícone (inclusive 256x256 PNG).
        var handles = new IntPtr[1];
        var ids = new uint[1];
        var count = NativeMethods.PrivateExtractIcons(exePath, 0, 256, 256, handles, ids, 1, 0);
        if (count != 0 && count != uint.MaxValue && handles[0] != IntPtr.Zero)
        {
            try
            {
                var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                    handles[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally
            {
                NativeMethods.DestroyIcon(handles[0]);
            }
        }

        // 2) Alternativa: ícone associado (32x32).
        using var icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
        if (icon == null) return null;
        var fallback = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
            icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        fallback.Freeze();
        return fallback;
    }

    /// <summary>Importa uma imagem PNG/JPG/ICO escolhida pelo usuário (usa o maior quadro de um .ico).</summary>
    public static string? ImportImage(string imagePath, Guid id)
    {
        try
        {
            var decoder = BitmapDecoder.Create(new Uri(imagePath), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames.OrderByDescending(f => f.PixelWidth * f.PixelHeight).First();
            BitmapSource result = frame;

            var longest = Math.Max(frame.PixelWidth, frame.PixelHeight);
            if (longest > MaxImageSide)
            {
                var scale = (double)MaxImageSide / longest;
                var scaled = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
                scaled.Freeze();
                result = scaled;
            }
            return SavePng(result, id);
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao importar imagem: " + ex.Message);
            return null;
        }
    }

    private static string SavePng(BitmapSource bitmap, Guid id)
    {
        // Nome novo a cada alteração: evita cache de imagem e permite descartar o arquivo antigo.
        var fileName = $"{id:N}-{DateTime.UtcNow.Ticks}.png";
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var fs = File.Create(Path.Combine(IconsDir, fileName));
        encoder.Save(fs);
        return fileName;
    }

    public static void Delete(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return;
        try { File.Delete(Path.Combine(IconsDir, fileName)); }
        catch { /* ignora */ }
    }

    /// <summary>Sugere um nome amigável a partir dos metadados do executável.</summary>
    public static string SuggestName(string exePath)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(exePath);
            foreach (var candidate in new[] { info.ProductName, info.FileDescription })
                if (!string.IsNullOrWhiteSpace(candidate)) return candidate.Trim();
        }
        catch { /* ignora */ }
        return Path.GetFileNameWithoutExtension(exePath);
    }
}
