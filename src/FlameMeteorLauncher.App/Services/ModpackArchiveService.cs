using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace FlameMeteorLauncher.App.Services;

public sealed record ImportedModFile(string DisplayName, string Version, string FileName);

public static class ModpackArchiveService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Imports only the exact required JAR names listed by modpack.json.
    /// All files are SHA-256 verified in a staging folder before any existing
    /// user mod source is replaced. Archive entry paths are never used as destination paths.
    /// </summary>
    public static async Task<IReadOnlyList<ImportedModFile>> ImportAsync(
        string archivePath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(archivePath))
            throw new FileNotFoundException("Архив с модами не найден.", archivePath);

        var configPath = Path.Combine(AppContext.BaseDirectory, "config", "modpack.json");
        if (!File.Exists(configPath))
            throw new FileNotFoundException("Не найден config/modpack.json.", configPath);

        await using var configStream = File.OpenRead(configPath);
        var pack = await JsonSerializer.DeserializeAsync<ModpackDefinition>(
            configStream, JsonOptions, cancellationToken);

        var requiredMods = pack?.Mods?.Where(mod => mod.Required).ToArray()
            ?? throw new InvalidDataException("Список обязательных модов не найден в modpack.json.");

        if (requiredMods.Length == 0)
            throw new InvalidDataException("В modpack.json нет обязательных модов.");

        using var archive = ZipFile.OpenRead(archivePath);
        var selectedEntries = new List<(ModDefinition Mod, ZipArchiveEntry Entry)>();

        foreach (var mod in requiredMods)
        {
            ValidateModDefinition(mod);

            var matches = archive.Entries
                .Where(entry =>
                    !string.IsNullOrEmpty(entry.Name) &&
                    string.Equals(entry.Name, mod.FileName, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (matches.Length != 1)
            {
                throw new InvalidDataException(
                    matches.Length == 0
                        ? $"В архиве отсутствует {mod.FileName}."
                        : $"В архиве найдено несколько файлов с именем {mod.FileName}.");
            }

            if (matches[0].Length <= 0 || matches[0].Length > 50 * 1024 * 1024)
                throw new InvalidDataException(
                    $"Недопустимый размер файла {mod.FileName} в архиве.");

            selectedEntries.Add((mod, matches[0]));
        }

        Directory.CreateDirectory(SettingsService.SettingsDirectory);
        var stagingDirectory = Path.Combine(
            SettingsService.SettingsDirectory,
            "mod-import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDirectory);

        try
        {
            // Validate every incoming JAR before replacing the installed source set.
            foreach (var (mod, entry) in selectedEntries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var temporaryPath = Path.Combine(stagingDirectory, mod.FileName);
                await using (var input = entry.Open())
                await using (var output = new FileStream(
                    temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    bufferSize: 1024 * 64, useAsync: true))
                {
                    await input.CopyToAsync(output, cancellationToken);
                }

                var actualHash = await ComputeSha256Async(temporaryPath, cancellationToken);
                if (!actualHash.Equals(mod.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        $"SHA-256 файла {mod.FileName} не совпадает с закреплённой версией. " +
                        "Архив может содержать другую версию или повреждённый файл.");
                }
            }

            Directory.CreateDirectory(SettingsService.ModSourcesDirectory);
            var imported = new List<ImportedModFile>();

            foreach (var (mod, _) in selectedEntries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var stagedFile = Path.Combine(stagingDirectory, mod.FileName);
                var destinationFile = Path.Combine(
                    SettingsService.ModSourcesDirectory, mod.FileName);

                File.Move(stagedFile, destinationFile, overwrite: true);
                imported.Add(new ImportedModFile(
                    mod.DisplayName, mod.Version, mod.FileName));
            }

            return imported;
        }
        finally
        {
            if (Directory.Exists(stagingDirectory))
                Directory.Delete(stagingDirectory, recursive: true);
        }
    }

    private static void ValidateModDefinition(ModDefinition mod)
    {
        if (string.IsNullOrWhiteSpace(mod.FileName) ||
            Path.GetFileName(mod.FileName) != mod.FileName)
            throw new InvalidDataException("Некорректное имя JAR в modpack.json.");

        if (string.IsNullOrWhiteSpace(mod.Sha256) ||
            mod.Sha256.Length != 64 ||
            !mod.Sha256.All(Uri.IsHexDigit))
            throw new InvalidDataException(
                $"Некорректная SHA-256 контрольная сумма для {mod.DisplayName}.");
    }

    private static async Task<string> ComputeSha256Async(
        string path,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read,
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
