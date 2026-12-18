using System.IO;
using System.Text.Json;
using FlameMeteorLauncher.App.Models;

namespace FlameMeteorLauncher.App.Services;

public static class SettingsService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string SettingsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FlameMeteorLauncher");

    public static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");
    public static string ModSourcesDirectory => Path.Combine(SettingsDirectory, "mod-sources");

    public static LauncherSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new LauncherSettings();

            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<LauncherSettings>(json, Options)
                   ?? new LauncherSettings();
        }
        catch
        {
            // Corrupt local settings must not prevent the launcher from opening.
            return new LauncherSettings();
        }
    }

    public static void Save(LauncherSettings settings)
    {
        Directory.CreateDirectory(SettingsDirectory);
        var temporaryPath = SettingsPath + ".tmp";
        var json = JsonSerializer.Serialize(settings, Options);
        File.WriteAllText(temporaryPath, json);
        File.Move(temporaryPath, SettingsPath, overwrite: true);
    }
}
