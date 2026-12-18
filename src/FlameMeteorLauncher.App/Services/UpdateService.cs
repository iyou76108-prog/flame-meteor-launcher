using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace FlameMeteorLauncher.App.Services;

public sealed record LauncherRelease(string TagName, string Name, string PageUrl);

public sealed class UpdateService
{
    private static readonly HttpClient Http = CreateClient();

    public async Task<LauncherRelease?> GetLatestReleaseAsync(CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync(
            "https://api.github.com/repos/iyou76108-prog/flame-meteor-launcher/releases/latest",
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = json.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        var name = root.TryGetProperty("name", out var title) ? title.GetString() ?? tag : tag;
        var url = root.GetProperty("html_url").GetString() ?? "https://github.com/iyou76108-prog/flame-meteor-launcher/releases";
        return new LauncherRelease(tag, name, url);
    }

    public static void OpenReleasePage(string url)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = url,
            UseShellExecute = true
        });
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FlameMeteorLauncher/0.1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
