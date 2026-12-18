using System.Diagnostics;
using System.IO;
using System.Text.Json;
using FlameMeteorLauncher.App.Models;

namespace FlameMeteorLauncher.App.Services;

public sealed class MinecraftLaunchService
{
    public Process StartGame(
        InstalledMinecraftProfile profile,
        string javaExecutable,
        MinecraftSession session,
        int memoryMb)
    {
        if (!File.Exists(javaExecutable))
            throw new FileNotFoundException("Java runtime не найден.", javaExecutable);
        if (!session.IsOffline && session.ExpiresAt <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Сессия Microsoft истекла. Войди в аккаунт ещё раз.");

        using var vanilla = JsonDocument.Parse(File.ReadAllText(profile.VanillaVersionJsonPath));
        using var fabric = JsonDocument.Parse(File.ReadAllText(profile.FabricVersionJsonPath));

        var libraries = new List<string>();
        AddLibraries(vanilla.RootElement, profile.GameDirectory, libraries);
        AddLibraries(fabric.RootElement, profile.GameDirectory, libraries);

        var clientJar = Path.Combine(profile.GameDirectory, "versions",
            profile.MinecraftVersion, profile.MinecraftVersion + ".jar");
        if (!File.Exists(clientJar))
            throw new FileNotFoundException("Minecraft client JAR не найден. Повтори установку профиля.", clientJar);

        libraries.Add(clientJar);
        var classpath = string.Join(Path.PathSeparator, libraries.Distinct(StringComparer.OrdinalIgnoreCase));
        var mainClass = GetString(fabric.RootElement, "mainClass") ?? GetString(vanilla.RootElement, "mainClass");
        if (string.IsNullOrWhiteSpace(mainClass))
            throw new InvalidDataException("В метаданных Minecraft/Fabric отсутствует mainClass.");

        var assetsDirectory = Path.Combine(profile.GameDirectory, "assets");
        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["$" + "{auth_player_name}"] = session.PlayerName,
            ["$" + "{version_name}"] = profile.ProfileId,
            ["$" + "{game_directory}"] = profile.GameDirectory,
            ["$" + "{assets_root}"] = assetsDirectory,
            ["$" + "{assets_index_name}"] = profile.AssetIndexId,
            ["$" + "{auth_uuid}"] = session.Uuid.Replace("-", "", StringComparison.Ordinal),
            ["$" + "{auth_access_token}"] = session.AccessToken,
            ["$" + "{clientid}"] = "0",
            ["$" + "{auth_xuid}"] = session.IsOffline ? "" : session.XboxUserId,
            ["$" + "{user_type}"] = session.IsOffline ? "legacy" : "msa",
            ["$" + "{version_type}"] = "release",
            ["$" + "{user_properties}"] = "{}",
            ["$" + "{resolution_width}"] = "1280",
            ["$" + "{resolution_height}"] = "720",
            ["$" + "{natives_directory}"] = profile.NativesDirectory,
            ["$" + "{launcher_name}"] = "FlameMeteorLauncher",
            ["$" + "{launcher_version}"] = "0.1.0",
            ["$" + "{library_directory}"] = Path.Combine(profile.GameDirectory, "libraries"),
            ["$" + "{path}"] = profile.LoggingConfigPath ?? "",
            ["$" + "{classpath}"] = classpath,
            ["$" + "{classpath_separator}"] = Path.PathSeparator.ToString()
        };

        var startInfo = new ProcessStartInfo
        {
            FileName = javaExecutable,
            WorkingDirectory = profile.GameDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        AddArguments(vanilla.RootElement, "jvm", variables, startInfo.ArgumentList);
        AddArguments(fabric.RootElement, "jvm", variables, startInfo.ArgumentList);

        // Respect the RAM value selected in launcher settings rather than the
        // default -Xmx values shipped in a Minecraft version manifest.
        var metadataJvmArguments = startInfo.ArgumentList
            .Where(value => !value.StartsWith("-Xmx", StringComparison.Ordinal) &&
                            !value.StartsWith("-Xms", StringComparison.Ordinal))
            .ToArray();
        startInfo.ArgumentList.Clear();
        startInfo.ArgumentList.Add("-Xms512M");
        startInfo.ArgumentList.Add("-Xmx" + Math.Clamp(memoryMb, 2048, 32768) + "M");
        foreach (var argument in metadataJvmArguments)
            startInfo.ArgumentList.Add(argument);

        if (vanilla.RootElement.TryGetProperty("logging", out var logging) &&
            logging.TryGetProperty("client", out var clientLogging) &&
            clientLogging.TryGetProperty("argument", out var loggingArgument) &&
            loggingArgument.ValueKind == JsonValueKind.String)
        {
            startInfo.ArgumentList.Add(ReplaceVariables(
                loggingArgument.GetString()!, variables));
        }

        if (!startInfo.ArgumentList.Any(value => value is "-cp" or "-classpath"))
        {
            startInfo.ArgumentList.Add("-cp");
            startInfo.ArgumentList.Add(classpath);
        }

        if (!startInfo.ArgumentList.Any(value => value.StartsWith("-Djava.library.path=", StringComparison.Ordinal)))
            startInfo.ArgumentList.Add("-Djava.library.path=" + profile.NativesDirectory);

        startInfo.ArgumentList.Add(mainClass);
        var gameArgumentCount = AddArguments(vanilla.RootElement, "game", variables, startInfo.ArgumentList);
        gameArgumentCount += AddArguments(fabric.RootElement, "game", variables, startInfo.ArgumentList);
        if (gameArgumentCount == 0)
            AddFallbackGameArguments(startInfo.ArgumentList, profile, session);

        var logDirectory = Path.Combine(SettingsService.SettingsDirectory, "logs");
        Directory.CreateDirectory(logDirectory);
        var logPath = Path.Combine(logDirectory, "minecraft-latest.log");
        var logLock = new object();
        void WriteLog(string? line)
        {
            if (line is null) return;
            lock (logLock) File.AppendAllText(logPath, line + Environment.NewLine);
        }

        File.WriteAllText(logPath,
            "Starting Minecraft " + profile.MinecraftVersion +
            " with profile " + profile.ProfileId + Environment.NewLine);

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, args) => WriteLog(args.Data);
        process.ErrorDataReceived += (_, args) => WriteLog("[stderr] " + args.Data);
        if (!process.Start())
            throw new InvalidOperationException("Не удалось запустить Java-процесс Minecraft.");

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static void AddLibraries(JsonElement version, string gameDirectory, List<string> result)
    {
        if (!version.TryGetProperty("libraries", out var libraries)) return;

        foreach (var library in libraries.EnumerateArray())
        {
            if (!Allowed(library)) continue;
            string? relative = null;
            if (library.TryGetProperty("downloads", out var downloads) &&
                downloads.TryGetProperty("artifact", out var artifact) &&
                artifact.TryGetProperty("path", out var path))
            {
                relative = path.GetString();
            }
            else if (library.TryGetProperty("name", out var coordinate))
            {
                relative = MavenPath(coordinate.GetString() ?? "");
            }

            if (string.IsNullOrWhiteSpace(relative)) continue;
            var fullPath = Path.GetFullPath(Path.Combine(gameDirectory, "libraries", relative));
            if (File.Exists(fullPath)) result.Add(fullPath);
        }
    }

    private static string MavenPath(string coordinate)
    {
        var partsWithExtension = coordinate.Split('@');
        var parts = partsWithExtension[0].Split(':');
        if (parts.Length < 3)
            throw new InvalidDataException("Некорректная Maven-координата: " + coordinate);

        var group = parts[0].Replace('.', Path.DirectorySeparatorChar);
        var artifact = parts[1];
        var version = parts[2];
        var classifier = parts.Length > 3 ? "-" + parts[3] : "";
        var extension = partsWithExtension.Length > 1 ? partsWithExtension[1] : "jar";
        return Path.Combine(group, artifact, version,
            artifact + "-" + version + classifier + "." + extension);
    }

    private static int AddArguments(
        JsonElement version,
        string kind,
        IReadOnlyDictionary<string, string> variables,
        System.Collections.ObjectModel.Collection<string> target)
    {
        if (!version.TryGetProperty("arguments", out var arguments) ||
            !arguments.TryGetProperty(kind, out var array) ||
            array.ValueKind != JsonValueKind.Array)
            return 0;

        var count = 0;
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                target.Add(ReplaceVariables(item.GetString()!, variables));
                count++;
                continue;
            }

            if (item.ValueKind != JsonValueKind.Object || !Allowed(item) ||
                !item.TryGetProperty("value", out var value))
                continue;

            if (value.ValueKind == JsonValueKind.String)
            {
                target.Add(ReplaceVariables(value.GetString()!, variables));
                count++;
            }
            else if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (var part in value.EnumerateArray())
                {
                    if (part.ValueKind != JsonValueKind.String) continue;
                    target.Add(ReplaceVariables(part.GetString()!, variables));
                    count++;
                }
            }
        }

        return count;
    }

    private static string ReplaceVariables(
        string source,
        IReadOnlyDictionary<string, string> variables)
    {
        foreach (var pair in variables)
            source = source.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
        return source;
    }

    private static bool Allowed(JsonElement item)
    {
        if (!item.TryGetProperty("rules", out var rules) || rules.ValueKind != JsonValueKind.Array)
            return true;

        var allow = false;
        foreach (var rule in rules.EnumerateArray())
        {
            if (rule.TryGetProperty("os", out var os) &&
                os.TryGetProperty("name", out var name) &&
                name.GetString() != "windows")
                continue;

            if (rule.TryGetProperty("os", out os) &&
                os.TryGetProperty("arch", out var arch) &&
                arch.GetString() is { } archName &&
                archName is not "x86_64" and not "amd64")
                continue;

            if (rule.TryGetProperty("os", out os) &&
                os.TryGetProperty("version", out var version) &&
                version.GetString() is { } regex &&
                !System.Text.RegularExpressions.Regex.IsMatch(
                    Environment.OSVersion.Version.ToString(),
                    regex,
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                continue;

            if (rule.TryGetProperty("features", out var features) &&
                features.EnumerateObject().Any(feature => feature.Value.ValueKind == JsonValueKind.True))
                continue;

            allow = rule.TryGetProperty("action", out var action) && action.GetString() == "allow";
        }

        return allow;
    }

    private static void AddFallbackGameArguments(
        System.Collections.ObjectModel.Collection<string> args,
        InstalledMinecraftProfile profile,
        MinecraftSession session)
    {
        void Add(string key, string value) { args.Add(key); args.Add(value); }
        Add("--username", session.PlayerName);
        Add("--version", profile.ProfileId);
        Add("--gameDir", profile.GameDirectory);
        Add("--assetsDir", Path.Combine(profile.GameDirectory, "assets"));
        Add("--assetIndex", profile.AssetIndexId);
        Add("--uuid", session.Uuid.Replace("-", "", StringComparison.Ordinal));
        Add("--accessToken", session.AccessToken);
        Add("--userType", session.IsOffline ? "legacy" : "msa");
    }

    private static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
