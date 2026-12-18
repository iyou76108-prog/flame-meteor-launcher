using System.Security.Cryptography;
using System.Text;

namespace FlameMeteorLauncher.App.Models;

public sealed record MinecraftSession(
    string PlayerName,
    string Uuid,
    string AccessToken,
    string XboxUserId,
    DateTimeOffset ExpiresAt,
    bool IsOffline = false)
{
    public static MinecraftSession CreateOffline(string playerName)
    {
        var normalizedName = playerName.Trim();
        if (normalizedName.Length is < 3 or > 16 ||
            normalizedName.Any(character =>
                !(character is >= 'A' and <= 'Z') &&
                !(character is >= 'a' and <= 'z') &&
                !(character is >= '0' and <= '9') &&
                character != '_'))
        {
            throw new ArgumentException(
                "Ник должен содержать от 3 до 16 символов: латинские буквы, цифры или подчёркивание.",
                nameof(playerName));
        }

        var uuidBytes = MD5.HashData(Encoding.UTF8.GetBytes("OfflinePlayer:" + normalizedName));
        uuidBytes[6] = (byte)((uuidBytes[6] & 0x0F) | 0x30);
        uuidBytes[8] = (byte)((uuidBytes[8] & 0x3F) | 0x80);
        var hex = Convert.ToHexString(uuidBytes).ToLowerInvariant();
        var offlineUuid = $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}";

        // Offline mode does not contact Microsoft or the Minecraft Services API.
        return new MinecraftSession(normalizedName, offlineUuid, "0", "",
            DateTimeOffset.MaxValue, IsOffline: true);
    }
}
