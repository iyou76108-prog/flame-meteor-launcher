using System.IO;
using System.Net.Http;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using FlameMeteorLauncher.App.Models;

namespace FlameMeteorLauncher.App.Services;

public sealed record InstalledMinecraftProfile(string MinecraftVersion, string ProfileId, string VanillaVersionJsonPath, string FabricVersionJsonPath, string AssetIndexId, string NativesDirectory, string? LoggingConfigPath, string GameDirectory);

public sealed class MinecraftInstallerService
{
    public const string MinecraftVersion = "1.21.11";
    private const string ManifestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(20) };

    public async Task<InstalledMinecraftProfile> InstallAsync(string gameDirectory, string javaExecutable, IProgress<InstallProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(gameDirectory);
        var versions = Path.Combine(gameDirectory, "versions");
        var assets = Path.Combine(gameDirectory, "assets");
        var natives = Path.Combine(gameDirectory, "natives");
        Directory.CreateDirectory(versions); Directory.CreateDirectory(assets); Directory.CreateDirectory(natives);

        progress?.Report(new("Minecraft", 0, 5, "Получаем официальный список версий…"));
        using var manifest = await GetJsonAsync(ManifestUrl, cancellationToken);
        var entry = manifest.RootElement.GetProperty("versions").EnumerateArray().FirstOrDefault(v => v.GetProperty("id").GetString() == MinecraftVersion);
        if (entry.ValueKind == JsonValueKind.Undefined) throw new InvalidOperationException("Minecraft " + MinecraftVersion + " не найден в официальном version manifest.");
        var versionFolder = Path.Combine(versions, MinecraftVersion); Directory.CreateDirectory(versionFolder);
        var vanillaJsonPath = Path.Combine(versionFolder, MinecraftVersion + ".json");
        await DownloadAsync(
            entry.GetProperty("url").GetString()!,
            vanillaJsonPath,
            GetString(entry, "sha1"),
            cancellationToken);
        using var vanilla = JsonDocument.Parse(await File.ReadAllTextAsync(vanillaJsonPath, cancellationToken));
        var root = vanilla.RootElement;

        progress?.Report(new("Minecraft", 1, 5, "Скачиваем клиент Minecraft…"));
        var client = root.GetProperty("downloads").GetProperty("client");
        await DownloadAsync(client.GetProperty("url").GetString()!, Path.Combine(versionFolder, MinecraftVersion + ".jar"), GetString(client, "sha1"), cancellationToken);

        string? loggingConfigPath = null;
        if (root.TryGetProperty("logging", out var logging) &&
            logging.TryGetProperty("client", out var clientLogging) &&
            clientLogging.TryGetProperty("file", out var loggingFile))
        {
            var loggingFileId = loggingFile.GetProperty("id").GetString()
                ?? throw new InvalidDataException("В метаданных не задан id Log4j-конфига.");
            if (Path.GetFileName(loggingFileId) != loggingFileId)
                throw new InvalidDataException("Некорректный id Log4j-конфига в метаданных.");
            loggingConfigPath = Path.Combine(assets, "log_configs", loggingFileId);
            await DownloadAsync(
                loggingFile.GetProperty("url").GetString()
                    ?? throw new InvalidDataException("В метаданных не задан URL Log4j-конфига."),
                loggingConfigPath,
                GetString(loggingFile, "sha1"),
                cancellationToken);
        }

        progress?.Report(new("Libraries", 0, 1, "Скачиваем библиотеки и системные файлы…"));
        await DownloadLibrariesAsync(root.GetProperty("libraries"), gameDirectory, natives, progress, cancellationToken);

        var assetIndex = root.GetProperty("assetIndex");
        var assetId = assetIndex.GetProperty("id").GetString()!;
        var indexPath = Path.Combine(assets, "indexes", assetId + ".json");
        progress?.Report(new("Assets", 0, 1, "Скачиваем индекс игровых ресурсов…"));
        await DownloadAsync(assetIndex.GetProperty("url").GetString()!, indexPath, GetString(assetIndex, "sha1"), cancellationToken);
        await DownloadAssetsAsync(indexPath, assets, progress, cancellationToken);

        progress?.Report(new("Fabric", 0, 1, "Устанавливаем совместимый Fabric Loader…"));
        var loader = await GetLoaderVersionAsync(cancellationToken);
        var installer = await GetInstallerVersionAsync(cancellationToken);
        var cache = Path.Combine(gameDirectory, ".launcher-cache"); Directory.CreateDirectory(cache);
        var installerPath = Path.Combine(cache, "fabric-installer-" + installer + ".jar");
        var installerUrl = "https://maven.fabricmc.net/net/fabricmc/fabric-installer/" + installer + "/fabric-installer-" + installer + ".jar";
        await DownloadAsync(installerUrl, installerPath, null, cancellationToken);
        var log = await RunFabricAsync(javaExecutable, installerPath, gameDirectory, loader, cancellationToken);
        var fabricPath = await FindFabricProfileAsync(versions, cancellationToken);
        if (fabricPath is null) throw new InvalidOperationException("Fabric Installer не создал профиль.\n" + log);
        using var fabric = JsonDocument.Parse(await File.ReadAllTextAsync(fabricPath, cancellationToken));
        if (fabric.RootElement.TryGetProperty("libraries", out var fabricLibraries))
            await DownloadLibrariesAsync(fabricLibraries, gameDirectory, natives, progress, cancellationToken);

        var id = Path.GetFileNameWithoutExtension(fabricPath);
        progress?.Report(new("Готово", 1, 1, "Minecraft " + MinecraftVersion + " и Fabric " + loader + " готовы."));
        return new InstalledMinecraftProfile(MinecraftVersion, id, vanillaJsonPath, fabricPath, assetId, natives, loggingConfigPath, gameDirectory);
    }

    private static async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    { using var response = await Http.GetAsync(url, ct); response.EnsureSuccessStatusCode(); await using var stream = await response.Content.ReadAsStreamAsync(ct); return await JsonDocument.ParseAsync(stream, cancellationToken: ct); }

    private static async Task<string> GetLoaderVersionAsync(CancellationToken ct)
    {
        using var json = await GetJsonAsync("https://meta.fabricmc.net/v2/versions/loader/" + MinecraftVersion, ct);
        var list = new List<(Version Version, string Text)>();
        foreach (var item in json.RootElement.EnumerateArray())
        { var loader = item.GetProperty("loader"); var text = loader.GetProperty("version").GetString()!; var stable = !loader.TryGetProperty("stable", out var s) || s.ValueKind != JsonValueKind.False; if (stable && Version.TryParse(text, out var version) && version >= new Version(0, 18, 2)) list.Add((version, text)); }
        return list.OrderByDescending(x => x.Version).Select(x => x.Text).FirstOrDefault() ?? throw new InvalidOperationException("Не найден стабильный Fabric Loader >= 0.18.2 для " + MinecraftVersion);
    }

    private static async Task<string> GetInstallerVersionAsync(CancellationToken ct)
    { using var json = await GetJsonAsync("https://meta.fabricmc.net/v2/versions/installer", ct); foreach (var item in json.RootElement.EnumerateArray()) { if ((!item.TryGetProperty("stable", out var s) || s.ValueKind != JsonValueKind.False) && item.TryGetProperty("version", out var v)) return v.GetString()!; } throw new InvalidOperationException("Fabric Installer version unavailable."); }

    private static async Task<string> RunFabricAsync(string java, string installer, string dir, string loader, CancellationToken ct)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo { FileName = java, WorkingDirectory = dir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var arg in new[] { "-jar", installer, "client", "-dir", dir, "-mcversion", MinecraftVersion, "-loader", loader, "-noprofile" }) process.StartInfo.ArgumentList.Add(arg);
        if (!process.Start()) throw new InvalidOperationException("Не удалось запустить Fabric Installer.");
        var stdout = process.StandardOutput.ReadToEndAsync(ct); var stderr = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct); var output = await stdout + Environment.NewLine + await stderr;
        if (process.ExitCode != 0) throw new InvalidOperationException("Fabric Installer завершился с кодом " + process.ExitCode + ": " + output);
        return output.Length > 2000 ? output[^2000..] : output;
    }

    private static async Task<string?> FindFabricProfileAsync(string versions, CancellationToken ct)
    {
        foreach (var path in Directory.GetFiles(versions, "*.json", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc))
        { ct.ThrowIfCancellationRequested(); try { using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path, ct)); var root = json.RootElement; if (root.TryGetProperty("inheritsFrom", out var parent) && parent.GetString() == MinecraftVersion && root.TryGetProperty("id", out var id) && id.GetString()?.StartsWith("fabric-loader-", StringComparison.OrdinalIgnoreCase) == true) return path; } catch (JsonException) { } }
        return null;
    }

    private static async Task DownloadLibrariesAsync(JsonElement libraries, string gameDir, string nativesDir, IProgress<InstallProgress>? progress, CancellationToken ct)
    {
        var items = libraries.EnumerateArray().ToArray(); var done = 0; using var gate = new SemaphoreSlim(8);
        await Task.WhenAll(items.Select(async lib => { await gate.WaitAsync(ct); try { if (!Allowed(lib)) return; if (lib.TryGetProperty("downloads", out var downloads)) { if (downloads.TryGetProperty("artifact", out var artifact)) await DownloadArtifactAsync(artifact, gameDir, ct); await DownloadNativeAsync(lib, downloads, gameDir, nativesDir, ct); } else if (lib.TryGetProperty("name", out var name)) { var relative = MavenPath(name.GetString()!); var baseUrl = GetString(lib, "url") ?? "https://libraries.minecraft.net/"; await DownloadAsync(baseUrl.TrimEnd('/') + "/" + relative.Replace('\\', '/'), Path.Combine(gameDir, "libraries", relative), null, ct); } } finally { var count = Interlocked.Increment(ref done); progress?.Report(new("Libraries", count, items.Length, "Библиотеки: " + count + "/" + items.Length)); gate.Release(); } }));
    }

    private static async Task DownloadArtifactAsync(JsonElement artifact, string gameDir, CancellationToken ct)
    { var relative = artifact.GetProperty("path").GetString()!; var path = SafeCombine(Path.Combine(gameDir, "libraries"), relative); await DownloadAsync(artifact.GetProperty("url").GetString()!, path, GetString(artifact, "sha1"), ct); }

    private static async Task DownloadNativeAsync(JsonElement lib, JsonElement downloads, string gameDir, string nativesDir, CancellationToken ct)
    {
        if (!lib.TryGetProperty("natives", out var natives) || !natives.TryGetProperty("windows", out var template) || !downloads.TryGetProperty("classifiers", out var classifiers)) return;
        var classifierName = template.GetString()!.Replace("$" + "{arch}", "64", StringComparison.Ordinal);
        if (!classifiers.TryGetProperty(classifierName, out var classifier)) return;
        var relative = classifier.GetProperty("path").GetString()!; var archive = SafeCombine(Path.Combine(gameDir, "libraries"), relative);
        await DownloadAsync(classifier.GetProperty("url").GetString()!, archive, GetString(classifier, "sha1"), ct);
        using var zip = ZipFile.OpenRead(archive);
        foreach (var entry in zip.Entries) { ct.ThrowIfCancellationRequested(); if (string.IsNullOrEmpty(entry.Name)) continue; var normalized = entry.FullName.Replace('\\', '/'); if (normalized.StartsWith("META-INF/", StringComparison.OrdinalIgnoreCase)) continue; if (lib.TryGetProperty("extract", out var extract) && extract.TryGetProperty("exclude", out var exclude) && exclude.EnumerateArray().Any(e => normalized.StartsWith(e.GetString() ?? "", StringComparison.OrdinalIgnoreCase))) continue; var target = SafeCombine(nativesDir, normalized); Directory.CreateDirectory(Path.GetDirectoryName(target)!); entry.ExtractToFile(target, true); }
    }

    private static async Task DownloadAssetsAsync(string indexPath, string assetsDir, IProgress<InstallProgress>? progress, CancellationToken ct)
    {
        using var index = JsonDocument.Parse(await File.ReadAllTextAsync(indexPath, ct)); var hashes = index.RootElement.GetProperty("objects").EnumerateObject().Select(p => p.Value.GetProperty("hash").GetString()!).ToArray(); var done = 0; using var gate = new SemaphoreSlim(12);
        await Task.WhenAll(hashes.Select(async hash => { await gate.WaitAsync(ct); try { var prefix = hash[..2]; var path = Path.Combine(assetsDir, "objects", prefix, hash); await DownloadAsync("https://resources.download.minecraft.net/" + prefix + "/" + hash, path, hash, ct); } finally { var count = Interlocked.Increment(ref done); if (count % 25 == 0 || count == hashes.Length) progress?.Report(new("Assets", count, hashes.Length, "Игровые ресурсы: " + count + "/" + hashes.Length)); gate.Release(); } }));
    }

    private static bool Allowed(JsonElement library)
    {
        if (!library.TryGetProperty("rules", out var rules) || rules.ValueKind != JsonValueKind.Array) return true;
        var allowed = false;
        foreach (var rule in rules.EnumerateArray()) { if (!Matches(rule)) continue; allowed = GetString(rule, "action") == "allow"; }
        return allowed;
    }

    private static bool Matches(JsonElement rule)
    {
        if (rule.TryGetProperty("os", out var os)) { if (GetString(os, "name") is { } name && name != "windows") return false; if (GetString(os, "arch") is { } arch && arch is not "x86_64" and not "amd64") return false; if (GetString(os, "version") is { } regex && !System.Text.RegularExpressions.Regex.IsMatch(Environment.OSVersion.Version.ToString(), regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return false; }
        if (rule.TryGetProperty("features", out var features)) foreach (var feature in features.EnumerateObject()) if (feature.Value.ValueKind == JsonValueKind.True) return false;
        return true;
    }

    private static async Task DownloadAsync(string url, string destination, string? sha1, CancellationToken ct)
    {
        if (File.Exists(destination) && (string.IsNullOrWhiteSpace(sha1) || (await Sha1Async(destination, ct)).Equals(sha1, StringComparison.OrdinalIgnoreCase))) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!); var temp = destination + ".part-" + Guid.NewGuid().ToString("N");
        try { using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct); response.EnsureSuccessStatusCode(); await using (var input = await response.Content.ReadAsStreamAsync(ct)) await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true)) await input.CopyToAsync(output, ct); if (!string.IsNullOrWhiteSpace(sha1) && !(await Sha1Async(temp, ct)).Equals(sha1, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("SHA-1 не совпал: " + Path.GetFileName(destination)); File.Move(temp, destination, true); } finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static async Task<string> Sha1Async(string path, CancellationToken ct)
    { await using var stream = File.OpenRead(path); return Convert.ToHexString(await SHA1.HashDataAsync(stream, ct)).ToLowerInvariant(); }

    private static string MavenPath(string coordinate)
    { var values = coordinate.Split('@'); var parts = values[0].Split(':'); if (parts.Length < 3) throw new InvalidDataException("Некорректная Maven-координата: " + coordinate); var group = parts[0].Replace('.', Path.DirectorySeparatorChar); var artifact = parts[1]; var version = parts[2]; var classifier = parts.Length > 3 ? "-" + parts[3] : ""; var extension = values.Length > 1 ? values[1] : "jar"; return Path.Combine(group, artifact, version, artifact + "-" + version + classifier + "." + extension); }

    private static string SafeCombine(string root, string relative)
    { var basePath = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar; var full = Path.GetFullPath(Path.Combine(root, relative)); if (!full.StartsWith(basePath, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Небезопасный путь скачиваемого файла."); return full; }

    private static string? GetString(JsonElement element, string property) => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}