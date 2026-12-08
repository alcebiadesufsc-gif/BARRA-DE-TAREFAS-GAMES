using System;
using System.IO;

namespace GlassCarousel.Services;

/// <summary>Log simples em %AppData%\GlassCarousel\log.txt (nunca lança exceção).</summary>
public static class Log
{
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(ConfigService.DataDir);
                var path = Path.Combine(ConfigService.DataDir, "log.txt");
                if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024) File.Delete(path);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // log nunca pode derrubar o app
        }
    }
}
