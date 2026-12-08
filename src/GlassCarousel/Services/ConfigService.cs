using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using GlassCarousel.Models;

namespace GlassCarousel.Services;

/// <summary>Leitura e gravação do config.json (gravação atômica; arquivo corrompido vira backup).</summary>
public static class ConfigService
{
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassCarousel");

    public static string ConfigPath => Path.Combine(DataDir, "config.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static ConfigFile Load()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return new ConfigFile();
            var json = File.ReadAllText(ConfigPath);
            var cfg = JsonSerializer.Deserialize<ConfigFile>(json, Options) ?? new ConfigFile();
            cfg.Games.RemoveAll(g => string.IsNullOrWhiteSpace(g.Path));
            foreach (var g in cfg.Games)
                if (g.Id == Guid.Empty) g.Id = Guid.NewGuid();
            return cfg;
        }
        catch (Exception ex)
        {
            Log.Write("Falha ao ler config: " + ex);
            try
            {
                File.Copy(ConfigPath, Path.Combine(DataDir, $"config.corrompido-{DateTime.Now:yyyyMMdd-HHmmss}.json"), true);
            }
            catch { /* ignora */ }
            return new ConfigFile();
        }
    }

    public static void Save(ConfigFile cfg)
    {
        Directory.CreateDirectory(DataDir);
        var tmp = ConfigPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(cfg, Options));
        File.Move(tmp, ConfigPath, overwrite: true);
    }
}
