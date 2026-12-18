using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FlameMeteorLauncher.App.Models;
using Microsoft.Identity.Client;

namespace FlameMeteorLauncher.App.Services;

/// <summary>
/// Microsoft -> Xbox Live -> XSTS -> Minecraft Services sign-in.
/// Only the current process keeps the resulting Minecraft access token.
/// No Microsoft password or client secret is collected by this launcher.
/// </summary>
public sealed class AuthenticationService : IDisposable
{
    private readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(45)
    };

    public async Task<MinecraftSession> SignInAsync(
        string clientId,
        Func<string, Task> showDeviceCode,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(clientId, out _))
            throw new InvalidOperationException(
                "Сначала укажи Microsoft Client ID в Настройки. Нужен Client ID публичного desktop-приложения.");

        var application = PublicClientApplicationBuilder
            .Create(clientId.Trim())
            .WithAuthority("https://login.microsoftonline.com/consumers")
            .Build();

        // MSAL tokens are cached as an encrypted blob protected by Windows DPAPI
        // for the current Windows user. No credentials are stored in plain text.
        var cache = new MsalTokenCache();
        cache.Register(application.UserTokenCache);

        var scopes = new[] { "XboxLive.signin", "offline_access" };
        AuthenticationResult microsoftResult;
        var accounts = await application.GetAccountsAsync();
        var cachedAccount = accounts.FirstOrDefault();

        if (cachedAccount is not null)
        {
            try
            {
                microsoftResult = await application
                    .AcquireTokenSilent(scopes, cachedAccount)
                    .ExecuteAsync(cancellationToken);
            }
            catch (MsalUiRequiredException)
            {
                microsoftResult = await AcquireWithDeviceCodeAsync(
                    application, scopes, showDeviceCode, cancellationToken);
            }
        }
        else
        {
            microsoftResult = await AcquireWithDeviceCodeAsync(
                application, scopes, showDeviceCode, cancellationToken);
        }

        using var xboxResponse = await PostJsonAsync(
            "https://user.auth.xboxlive.com/user/authenticate",
            new
            {
                Properties = new
                {
                    AuthMethod = "RPS",
                    SiteName = "user.auth.xboxlive.com",
                    RpsTicket = "d=" + microsoftResult.AccessToken
                },
                RelyingParty = "http://auth.xboxlive.com",
                TokenType = "JWT"
            },
            cancellationToken);

        var xboxToken = RequiredString(xboxResponse.RootElement, "Token");
        var xboxClaims = xboxResponse.RootElement.GetProperty("DisplayClaims")
            .GetProperty("xui")[0];
        var userHash = RequiredString(xboxClaims, "uhs");
        var xboxUserId = OptionalString(xboxClaims, "xid") ?? "";

        using var xstsResponse = await PostJsonAsync(
            "https://xsts.auth.xboxlive.com/xsts/authorize",
            new
            {
                Properties = new
                {
                    SandboxId = "RETAIL",
                    UserTokens = new[] { xboxToken }
                },
                RelyingParty = "rp://api.minecraftservices.com/",
                TokenType = "JWT"
            },
            cancellationToken);

        var xstsToken = RequiredString(xstsResponse.RootElement, "Token");
        var xstsClaims = xstsResponse.RootElement.GetProperty("DisplayClaims")
            .GetProperty("xui")[0];
        userHash = OptionalString(xstsClaims, "uhs") ?? userHash;
        xboxUserId = OptionalString(xstsClaims, "xid") ?? xboxUserId;

        using var minecraftResponse = await PostJsonAsync(
            "https://api.minecraftservices.com/authentication/login_with_xbox",
            new
            {
                identityToken = $"XBL3.0 x={userHash};{xstsToken}"
            },
            cancellationToken);

        var minecraftAccessToken = RequiredString(minecraftResponse.RootElement, "access_token");
        var expiresIn = minecraftResponse.RootElement.TryGetProperty("expires_in", out var expires)
            && expires.TryGetInt32(out var seconds) ? seconds : 3600;

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://api.minecraftservices.com/entitlements/mcstore");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", minecraftAccessToken);
        using var entitlementResponse = await _http.SendAsync(request, cancellationToken);
        var entitlementBody = await entitlementResponse.Content.ReadAsStringAsync(cancellationToken);
        if (!entitlementResponse.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Не удалось проверить владение Minecraft ({(int)entitlementResponse.StatusCode}): {Short(entitlementBody)}");
        }

        using var entitlements = JsonDocument.Parse(entitlementBody);
        var itemNames = entitlements.RootElement.TryGetProperty("items", out var items) &&
                        items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray()
                .Select(item => OptionalString(item, "name"))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);

        if (!itemNames.Contains("game_minecraft") ||
            !itemNames.Contains("product_minecraft"))
        {
            throw new InvalidOperationException(
                "В Microsoft-аккаунте не найдено право на Minecraft Java Edition. " +
                "Проверь, что игра приобретена и открыта в официальном лаунчере хотя бы один раз.");
        }

        using var profileRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "https://api.minecraftservices.com/minecraft/profile");
        profileRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", minecraftAccessToken);
        using var profileResponse = await _http.SendAsync(profileRequest, cancellationToken);
        var profileBody = await profileResponse.Content.ReadAsStringAsync(cancellationToken);
        if (!profileResponse.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Minecraft-профиль недоступен ({(int)profileResponse.StatusCode}): {Short(profileBody)}");
        }

        using var profile = JsonDocument.Parse(profileBody);
        var name = RequiredString(profile.RootElement, "name");
        var uuid = RequiredString(profile.RootElement, "id");

        return new MinecraftSession(
            name,
            NormalizeUuid(uuid),
            minecraftAccessToken,
            xboxUserId,
            DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresIn)));
    }

    private async Task<AuthenticationResult> AcquireWithDeviceCodeAsync(
        IPublicClientApplication application,
        IEnumerable<string> scopes,
        Func<string, Task> showDeviceCode,
        CancellationToken cancellationToken)
    {
        return await application
            .AcquireTokenWithDeviceCode(
                scopes,
                async deviceCode => await showDeviceCode(deviceCode.Message))
            .ExecuteAsync(cancellationToken);
    }

    /// <summary>
    /// Clears the local encrypted MSAL cache for this Windows user.
    /// This signs out locally; it does not revoke the Microsoft account itself.
    /// </summary>
    public void ClearCachedSignIn()
    {
        new MsalTokenCache().Clear();
    }

    private async Task<JsonDocument> PostJsonAsync(
        string url,
        object payload,
        CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync(url, payload, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var message = TryXboxError(body);
            throw new InvalidOperationException(
                $"Ошибка службы авторизации ({(int)response.StatusCode}): {message}");
        }

        return JsonDocument.Parse(body);
    }

    private static string TryXboxError(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.TryGetProperty("XErr", out var xerr))
                return "Xbox XErr " + xerr.GetRawText() + ". Проверь регион, аккаунт и доступ к Xbox Live.";
        }
        catch
        {
            // Use the sanitized response body below.
        }

        return Short(body);
    }

    private static string RequiredString(JsonElement element, string property)
    {
        if (element.TryGetProperty(property, out var value) &&
            value.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(value.GetString()))
            return value.GetString()!;

        throw new InvalidOperationException($"Ответ сервиса авторизации не содержит поле '{property}'.");
    }

    private static string? OptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string NormalizeUuid(string value)
    {
        var normalized = value.Replace("-", "", StringComparison.Ordinal);
        return normalized.Length == 32
            ? $"{normalized[..8]}-{normalized[8..12]}-{normalized[12..16]}-{normalized[16..20]}-{normalized[20..]}"
            : value;
    }

    private static string Short(string value)
    {
        var compact = value.Replace("\r", " ").Replace("\n", " ").Trim();
        return compact.Length > 500 ? compact[..500] + "…" : compact;
    }

    public void Dispose() => _http.Dispose();
}
