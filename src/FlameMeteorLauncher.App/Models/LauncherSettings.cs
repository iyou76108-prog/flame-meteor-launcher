using System.IO;

namespace FlameMeteorLauncher.App.Models;

public sealed class LauncherSettings
{
    public string MicrosoftClientId { get; set; } = "";
    public string OfflinePlayerName { get; set; } = "Player";
    public string JavaPath { get; set; } = "";
    public string GameDirectory { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        ".minecraft",
        "flame-meteor");
    public int MemoryMb { get; set; } = 4096;
    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 820;
}
