using System.IO;
using System.Net.Http;
using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;
using FlameMeteorLauncher.App.Models;

namespace FlameMeteorLauncher.App.Services;

public sealed class JavaRuntimeService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromMinutes(10)
    };

    private const string Temurin21Url =
        "https://api.adoptium.net/v3/binary/latest/21/ga/windows/x64/jre/hotspot/normal/eclipse?project=jdk";

    public async Task<string> EnsureJava21Async(
        string gameDirectory,
        IProgress<InstallProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var detected = FindJavaExecutable();
        if (detected is not null && await GetMajorVersionAsync(detected, cancellationToken) >= 21)
            return detected;

        var runtimeDirectory = Path.Combine(gameDirectory, "runtime", "temurin-21");
        var embeddedJava = Directory.Exists(runtimeDirectory)
            ? Directory.GetFiles(runtimeDirectory, "java.exe", SearchOption.AllDirectories).FirstOrDefault()
            : null;

        if (embeddedJava is not null &&
            await GetMajorVersionAsync(embeddedJava, cancellationToken) >= 21)
            return embeddedJava;

        Directory.CreateDirectory(runtimeDirectory);
        var archivePath = Path.Combine(gameDirectory, "runtime", "temurin-21-jre.zip");
        progress?.Report(new InstallProgress("Java", 0, 1, "Скачиваем Eclipse Temurin Java 21…"));
        await DownloadAsync(Temurin21Url, archivePath, progress, cancellationToken);

        var extractDirectory = Path.Combine(runtimeDirectory, "extract");
        if (Directory.Exists(extractDirectory))
            Directory.Delete(extractDirectory, recursive: true);
        Directory.CreateDirectory(extractDirectory);

        try
        {
            ZipFile.ExtractToDirectory(archivePath, extractDirectory, overwriteFiles: true);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException(
                "Архив Java 21 от Adoptium не удалось распаковать. Попробуй скачать Java 21 вручную.",
                ex);
        }

        var javaPath = Directory.GetFiles(extractDirectory, "java.exe", SearchOption.AllDirectories)
            .FirstOrDefault(path => path.Replace('/', '\\').Contains("\\bin\\", StringComparison.OrdinalIgnoreCase));

        if (javaPath is null)
            throw new FileNotFoundException("В архиве Temurin не найден bin\\java.exe.");

        var destination = Path.Combine(runtimeDirectory, "current");
        if (Directory.Exists(destination))
            Directory.Delete(destination, recursive: true);
        Directory.Move(extractDirectory, destination);
        var finalJava = Directory.GetFiles(destination, "java.exe", SearchOption.AllDirectories)
            .FirstOrDefault(path => path.Replace('/', '\\').Contains("\\bin\\", StringComparison.OrdinalIgnoreCase));

        if (finalJava is null || await GetMajorVersionAsync(finalJava, cancellationToken) < 21)
            throw new InvalidOperationException("Не удалось установить рабочую Java 21.");

        progress?.Report(new InstallProgress("Java", 1, 1, "Java 21 готова."));
        return finalJava;
    }

    public async Task<string> ValidateJavaPathAsync(
        string javaExecutable,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(javaExecutable) || !File.Exists(javaExecutable))
            throw new FileNotFoundException("Указанный java.exe не найден.", javaExecutable);

        var majorVersion = await GetMajorVersionAsync(javaExecutable, cancellationToken);
        if (majorVersion < 21)
        {
            throw new InvalidOperationException(
                $"Для Minecraft 1.21.11 нужна Java 21 или новее. " +
                $"В выбранном файле обнаружена Java {majorVersion}.");
        }

        return Path.GetFullPath(javaExecutable);
    }

    private static string? FindJavaExecutable()
    {
        var candidates = new List<string>();
        var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(javaHome))
        {
            candidates.Add(Path.Combine(javaHome, "bin", "java.exe"));
            candidates.Add(Path.Combine(javaHome, "bin", "javaw.exe"));
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            candidates.Add(Path.Combine(directory.Trim('"'), "java.exe"));

        return candidates.FirstOrDefault(File.Exists);
    }

    private static async Task<int> GetMajorVersionAsync(string javaPath, CancellationToken cancellationToken)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = javaPath,
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }
            };
            process.StartInfo.ArgumentList.Add("-version");
            process.Start();

            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
            var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var output = stderr + " " + stdout;
            var match = Regex.Match(output, """version\s+"(?:1\.)?(\d+)""");
            return match.Success && int.TryParse(match.Groups[1].Value, out var major)
                ? major
                : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static async Task DownloadAsync(
        string url,
        string destination,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        using var response = await Http.GetAsync(
            url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? -1;
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = new FileStream(
            destination, FileMode.Create, FileAccess.Write, FileShare.None,
            1024 * 128, useAsync: true);

        var buffer = new byte[1024 * 128];
        long received = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            received += read;
            progress?.Report(new InstallProgress(
                "Java", total > 0 ? (int)Math.Min(received, int.MaxValue) : 0,
                total > 0 ? (int)Math.Min(total, int.MaxValue) : 0,
                $"Java 21: {received / 1024 / 1024} МБ загружено"));
        }
    }
}
