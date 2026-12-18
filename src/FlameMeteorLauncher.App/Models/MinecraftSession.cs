namespace FlameMeteorLauncher.App.Models;

public sealed record MinecraftSession(
    string PlayerName,
    string Uuid,
    string AccessToken,
    string XboxUserId,
    DateTimeOffset ExpiresAt);
