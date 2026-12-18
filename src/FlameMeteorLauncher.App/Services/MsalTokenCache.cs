using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Identity.Client;

namespace FlameMeteorLauncher.App.Services;

/// <summary>
/// Persists MSAL's serialized token cache encrypted with Windows DPAPI for
/// the current Windows user. No raw access/refresh tokens are written to disk.
/// </summary>
public sealed class MsalTokenCache
{
    private static readonly byte[] Entropy =
        Encoding.UTF8.GetBytes("FlameMeteorLauncher.MSAL.Cache.v1");
    private readonly object _sync = new();

    private static string CachePath => Path.Combine(
        SettingsService.SettingsDirectory, "msal-token-cache.bin");

    public void Register(ITokenCache tokenCache)
    {
        tokenCache.SetBeforeAccess(args =>
        {
            lock (_sync)
            {
                if (!File.Exists(CachePath))
                    return;

                try
                {
                    var encrypted = File.ReadAllBytes(CachePath);
                    var clear = ProtectedData.Unprotect(
                        encrypted, Entropy, DataProtectionScope.CurrentUser);
                    args.TokenCache.DeserializeMsalV3(clear);
                    CryptographicOperations.ZeroMemory(clear);
                }
                catch (CryptographicException)
                {
                    // A cache copied from another Windows account or damaged
                    // by disk corruption is discarded; device-code sign-in can recreate it.
                    TryDeleteCache();
                }
                catch (IOException)
                {
                    // Do not block sign-in because a stale cache file cannot be read.
                    TryDeleteCache();
                }
            }
        });

        tokenCache.SetAfterAccess(args =>
        {
            if (!args.HasStateChanged)
                return;

            lock (_sync)
            {
                Directory.CreateDirectory(SettingsService.SettingsDirectory);
                var serialized = args.TokenCache.SerializeMsalV3();
                var encrypted = ProtectedData.Protect(
                    serialized, Entropy, DataProtectionScope.CurrentUser);
                var temporaryPath = CachePath + ".tmp";

                try
                {
                    File.WriteAllBytes(temporaryPath, encrypted);
                    File.Move(temporaryPath, CachePath, overwrite: true);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(serialized);
                    CryptographicOperations.ZeroMemory(encrypted);
                    if (File.Exists(temporaryPath))
                        File.Delete(temporaryPath);
                }
            }
        });
    }

    public void Clear()
    {
        lock (_sync)
            TryDeleteCache();
    }

    private static void TryDeleteCache()
    {
        try
        {
            if (File.Exists(CachePath))
                File.Delete(CachePath);
        }
        catch (IOException)
        {
            // Best-effort cleanup; the encrypted cache cannot be used by another Windows account.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup.
        }
    }
}
