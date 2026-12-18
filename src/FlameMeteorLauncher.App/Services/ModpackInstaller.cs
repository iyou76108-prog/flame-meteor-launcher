using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace FlameMeteorLauncher.App.Services;

public sealed record ModInstallResult(string DisplayName, string Version, string Status);

public static class ModpackInstaller
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static async Task<IReadOnlyList<ModInstallResult>> InstallOrRepairRequiredModsAsync(
        string gameDirectory,
        CancellationToken cancellationToken = default)
    {
        var baseDirectory = AppContext.BaseDirectory;
        var configPath = Path.Combine(baseDirectory, "config", "modpack.json");
        var bundledSourceDirectory = Path.Combine(baseDirectory, "assets", "mods");
        var userSourceDirectory = SettingsService.ModSourcesDirectory;

        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException(
                "Не найден config/modpack.json. Переустанови или пересобери Flame Meteor Launcher.",
                configPath);
        }

        await using var configStream = File.OpenRead(configPath);
        var pack = await JsonSerializer.DeserializeAsync<ModpackDefinition>(
            configStream, JsonOptions, cancellationToken);

        if (pack?.Mods is null || pack.Mods.Count == 0)
        {
            throw new InvalidDataException("Список модов в modpack.json пуст или повреждён.");
        }

        var requiredMods = pack.Mods.Where(mod => mod.Required).ToArray();
        if (requiredMods.Length == 0)
        {
            throw new InvalidDataException("В профиле не определены обязательные моды.");
        }

        var targetModsDirectory = Path.Combine(gameDirectory, "mods");
        Directory.CreateDirectory(targetModsDirectory);

        var results = new List<ModInstallResult>();

        foreach (var mod in requiredMods)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(mod.FileName) ||
                Path.GetFileName(mod.FileName) != mod.FileName)
            {
                throw new InvalidDataException($"Недопустимое имя файла мода: {mod.FileName}");
            }

            if (string.IsNullOrWhiteSpace(mod.Sha256) ||
                mod.Sha256.Length != 64 ||
                !mod.Sha256.All(Uri.IsHexDigit))
            {
                throw new InvalidDataException($"Некорректная SHA-256 контрольная сумма для {mod.DisplayName}.");
            }

            var userSourcePath = Path.Combine(userSourceDirectory, mod.FileName);
            var bundledSourcePath = Path.Combine(bundledSourceDirectory, mod.FileName);
            var sourcePath = File.Exists(userSourcePath) ? userSourcePath : bundledSourcePath;
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException(
                    $"Не найден файл {mod.FileName}.\n\n" +
                    "Открой вкладку «Моды» и импортируй архив FlameMeteor-local-mods.zip. " +
                    "Также можно поместить исходные JAR-файлы в папку assets/mods проекта.",
                    sourcePath);
            }

            var sourceHash = await ComputeSha256Async(sourcePath, cancellationToken);
            if (!sourceHash.Equals(mod.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Контрольная сумма {mod.DisplayName} не совпадает. " +
                    "Файл может быть повреждён или иметь другую версию.");
            }

            var destinationPath = Path.Combine(targetModsDirectory, mod.FileName);
            var alreadyInstalled = File.Exists(destinationPath) &&
                (await ComputeSha256Async(destinationPath, cancellationToken))
                    .Equals(mod.Sha256, StringComparison.OrdinalIgnoreCase);

            if (!alreadyInstalled)
            {
                var temporaryPath = destinationPath + ".installing";
                try
                {
                    File.Copy(sourcePath, temporaryPath, overwrite: true);
                    File.Move(temporaryPath, destinationPath, overwrite: true);
                }
                finally
                {
                    if (File.Exists(temporaryPath))
                        File.Delete(temporaryPath);
                }

                var installedHash = await ComputeSha256Async(destinationPath, cancellationToken);
                if (!installedHash.Equals(mod.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException($"Не удалось проверить установленный файл {mod.DisplayName}.");
                }
            }

            RemoveOlderDuplicates(targetModsDirectory, destinationPath, mod.Id);

            results.Add(new ModInstallResult(
                mod.DisplayName,
                mod.Version,
                alreadyInstalled ? "Уже установлен, проверка пройдена" : "Установлен и проверен"));
        }

        return results;
    }

    private static void RemoveOlderDuplicates(
        string modsDirectory,
        string expectedFilePath,
        string requiredModId)
    {
        foreach (var candidate in Directory.EnumerateFiles(modsDirectory, "*.jar"))
        {
            if (string.Equals(candidate, expectedFilePath, StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                using var archive = ZipFile.OpenRead(candidate);
                var metadata = archive.GetEntry("fabric.mod.json");
                if (metadata is null)
                    continue;

                using var stream = metadata.Open();
                using var json = JsonDocument.Parse(stream);
                if (!json.RootElement.TryGetProperty("id", out var idNode) ||
                    idNode.ValueKind != JsonValueKind.String ||
                    !string.Equals(idNode.GetString(), requiredModId, StringComparison.Ordinal))
                    continue;

                // Only remove another JAR carrying the same pinned mandatory mod ID.
                // Unrelated optional mods are left untouched.
                File.Delete(candidate);
            }
            catch (InvalidDataException)
            {
                // Leave unrelated or malformed user JARs untouched.
            }
            catch (JsonException)
            {
                // Leave JARs without readable Fabric metadata untouched.
            }
            catch (IOException)
            {
                // A locked JAR is left in place; the launcher reports/repairs on the next pass.
            }
        }
    }

    private static async Task<string> ComputeSha256Async(
        string filePath,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 1024 * 64, useAsync: true);

        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed class ModpackDefinition
    {
        public List<ModDefinition> Mods { get; set; } = [];
    }

    private sealed class ModDefinition
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Version { get; set; } = "";
        public string FileName { get; set; } = "";
        public bool Required { get; set; }
        public string Sha256 { get; set; } = "";
    }
}
