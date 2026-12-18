using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace FlameMeteorLauncher.App.Services;

public sealed record LauncherRelease(string TagName, string Name, string PageUrl, string? AssetUrl);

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
        var url = root.GetProperty("html_url").GetString()
                  ?? "https://github.com/iyou76108-prog/flame-meteor-launcher/releases";
        string? assetUrl = null;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.TryGetProperty("name", out var assetName) &&
                    assetName.GetString() == "FlameMeteorLauncher-win-x64.zip" &&
                    asset.TryGetProperty("browser_download_url", out var downloadUrl))
                {
                    assetUrl = downloadUrl.GetString();
                    break;
                }
            }
        }

        return new LauncherRelease(tag, name, url, assetUrl);
    }

    public async Task StartUpdateAsync(LauncherRelease release, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(release.AssetUrl) ||
            !Uri.TryCreate(release.AssetUrl, UriKind.Absolute, out var assetUri) ||
            assetUri.Scheme != Uri.UriSchemeHttps ||
            assetUri.Host != "github.com")
            throw new InvalidOperationException("В GitHub Release не найден безопасный Windows ZIP-пакет лаунчера.");

        var currentExe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExe) || !File.Exists(currentExe))
            throw new InvalidOperationException("Не удалось определить путь к запущенному FlameMeteorLauncher.exe.");

        var appDirectory = Path.GetDirectoryName(currentExe)!;
        var safeTag = string.Concat(release.TagName.Select(c =>
            char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        var updateDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FlameMeteorLauncher", "updates", safeTag);
        Directory.CreateDirectory(updateDirectory);

        var archivePath = Path.Combine(updateDirectory, "launcher.zip");
        var extractDirectory = Path.Combine(updateDirectory, "files");
        if (Directory.Exists(extractDirectory))
            Directory.Delete(extractDirectory, recursive: true);
        Directory.CreateDirectory(extractDirectory);

        using (var response = await Http.GetAsync(
                   assetUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var output = new FileStream(
                archivePath, FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
            await input.CopyToAsync(output, cancellationToken);
        }

        ZipFile.ExtractToDirectory(archivePath, extractDirectory, overwriteFiles: true);
        var newExe = Path.Combine(extractDirectory, "FlameMeteorLauncher.exe");
        if (!File.Exists(newExe))
            throw new InvalidDataException("В обновлении отсутствует FlameMeteorLauncher.exe.");

        var scriptPath = Path.Combine(updateDirectory, "apply-update.ps1");
        var logPath = Path.Combine(updateDirectory, "update.log");
        var script = """
            param(
              [int]$OldPid,
              [string]$SourceDirectory,
              [string]$DestinationDirectory,
              [string]$ExecutablePath,
              [string]$LogPath
            )
            $ErrorActionPreference = 'Stop'
            try {
              while (Get-Process -Id $OldPid -ErrorAction SilentlyContinue) {
                Start-Sleep -Milliseconds 400
              }
              Copy-Item -Path (Join-Path $SourceDirectory '*') -Destination $DestinationDirectory -Recurse -Force
              Start-Process -FilePath $ExecutablePath -WorkingDirectory $DestinationDirectory
              "Update installed: $(Get-Date -Format o)" | Set-Content -Path $LogPath
            }
            catch {
              $_ | Out-String | Set-Content -Path $LogPath
            }
            """;

        await File.WriteAllTextAsync(scriptPath, script, cancellationToken);

        using var currentProcess = Process.GetCurrentProcess();
        var updater = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        updater.ArgumentList.Add("-NoProfile");
        updater.ArgumentList.Add("-ExecutionPolicy");
        updater.ArgumentList.Add("Bypass");
        updater.ArgumentList.Add("-File");
        updater.ArgumentList.Add(scriptPath);
        updater.ArgumentList.Add("-OldPid");
        updater.ArgumentList.Add(currentProcess.Id.ToString());
        updater.ArgumentList.Add("-SourceDirectory");
        updater.ArgumentList.Add(extractDirectory);
        updater.ArgumentList.Add("-DestinationDirectory");
        updater.ArgumentList.Add(appDirectory);
        updater.ArgumentList.Add("-ExecutablePath");
        updater.ArgumentList.Add(currentExe);
        updater.ArgumentList.Add("-LogPath");
        updater.ArgumentList.Add(logPath);

        if (Process.Start(updater) is null)
            throw new InvalidOperationException("Не удалось запустить помощник обновления.");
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
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FlameMeteorLauncher/0.1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
