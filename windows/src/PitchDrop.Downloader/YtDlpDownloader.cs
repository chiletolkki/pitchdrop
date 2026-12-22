using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CliWrap;
using CliWrap.Buffered;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;

namespace PitchDrop.Downloader;

/// <summary>
/// Implementación de <see cref="IMediaDownloader"/> que envuelve <c>yt-dlp.exe</c> y <c>ffmpeg.exe</c>
/// mediante <c>CliWrap</c> con soporte de cancelación y reporte de progreso en vivo.
/// </summary>
public sealed partial class YtDlpDownloader : IMediaDownloader
{
    private const string FileMarkerPrefix = "PITCHDROP_FILE:";
    private const int MaxErrorOutputLength = 8000;

    private readonly string _toolsDirectory;
    private readonly string _ytDlpPath;
    private readonly string _ffmpegPath;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="YtDlpDownloader"/>.
    /// </summary>
    /// <param name="toolsDirectory">
    /// Directorio que contiene <c>yt-dlp.exe</c> y <c>ffmpeg.exe</c>.
    /// Si es <see langword="null"/>, usa la subcarpeta <c>tools</c> junto al ejecutable.
    /// </param>
    public YtDlpDownloader(string? toolsDirectory = null)
    {
        _toolsDirectory = string.IsNullOrWhiteSpace(toolsDirectory)
            ? Path.Combine(AppContext.BaseDirectory, "tools")
            : toolsDirectory;

        _ytDlpPath = Path.Combine(_toolsDirectory, "yt-dlp.exe");
        _ffmpegPath = Path.Combine(_toolsDirectory, "ffmpeg.exe");
    }

    [GeneratedRegex(@"\[download\]\s+(?<percent>\d+(?:\.\d+)?)%", RegexOptions.CultureInvariant)]
    private static partial Regex ProgressRegex();

    internal static bool TryParseProgress(string line, out double percent)
    {
        percent = 0;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        Match match = ProgressRegex().Match(line);
        if (!match.Success)
        {
            return false;
        }

        return double.TryParse(
            match.Groups["percent"].Value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out percent);
    }

    /// <inheritdoc />
    public async Task<MediaMetadata> GetMetadataAsync(string url, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        EnsureYtDlpExists();

        List<string> args = BuildJsRuntimeArguments();
        args.AddRange([
            "--dump-json",
            "--no-playlist",
            "--no-warnings",
            "--encoding", "utf-8",
            url
        ]);

        BufferedCommandResult result = await Cli.Wrap(_ytDlpPath)
            .WithArguments(args)
            .WithValidation(CommandResultValidation.None)
            .ExecuteBufferedAsync(Encoding.UTF8, Encoding.UTF8, ct)
            .ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            string error = string.IsNullOrWhiteSpace(result.StandardError)
                ? $"yt-dlp finalizó con código {result.ExitCode}."
                : result.StandardError.Trim();
            throw new InvalidOperationException($"No se pudieron obtener los metadatos: {error}");
        }

        string? jsonLine = result.StandardOutput
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.StartsWith('{'));

        if (string.IsNullOrWhiteSpace(jsonLine))
        {
            throw new InvalidOperationException("yt-dlp no devolvió metadatos JSON válidos.");
        }

        using JsonDocument doc = JsonDocument.Parse(jsonLine);
        JsonElement root = doc.RootElement;

        string title = GetOptionalString(root, "title") ?? "Sin título";
        string channel = GetOptionalString(root, "channel")
            ?? GetOptionalString(root, "uploader")
            ?? "Desconocido";

        TimeSpan duration = TimeSpan.Zero;
        if (root.TryGetProperty("duration", out JsonElement durationElement)
            && durationElement.ValueKind == JsonValueKind.Number
            && durationElement.TryGetDouble(out double durationSeconds))
        {
            duration = TimeSpan.FromSeconds(Math.Max(0, durationSeconds));
        }

        string? thumbnailUrl = GetOptionalString(root, "thumbnail");
        string sourceUrl = GetOptionalString(root, "webpage_url") ?? url;

        return new MediaMetadata(title, channel, duration, thumbnailUrl, sourceUrl);
    }

    /// <inheritdoc />
    public async Task<MediaPlaylistMetadata> GetPlaylistEntriesAsync(string url, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        EnsureYtDlpExists();

        List<string> args = BuildJsRuntimeArguments();
        args.AddRange([
            "--flat-playlist",
            "--dump-single-json",
            "--yes-playlist",
            "--no-warnings",
            "--encoding", "utf-8",
            url
        ]);

        BufferedCommandResult result = await Cli.Wrap(_ytDlpPath)
            .WithArguments(args)
            .WithValidation(CommandResultValidation.None)
            .ExecuteBufferedAsync(Encoding.UTF8, Encoding.UTF8, ct)
            .ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            string error = string.IsNullOrWhiteSpace(result.StandardError)
                ? $"yt-dlp finalizó con código {result.ExitCode}."
                : result.StandardError.Trim();
            throw new InvalidOperationException($"No se pudo obtener la playlist: {error}");
        }

        string? jsonLine = result.StandardOutput
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.StartsWith('{'));

        if (string.IsNullOrWhiteSpace(jsonLine))
        {
            throw new InvalidOperationException("yt-dlp no devolvió metadatos JSON válidos para la playlist.");
        }

        using JsonDocument doc = JsonDocument.Parse(jsonLine);
        JsonElement root = doc.RootElement;

        string playlistTitle = GetOptionalString(root, "title") ?? "Playlist";
        var entries = new List<MediaMetadata>();

        if (root.TryGetProperty("entries", out JsonElement entriesEl) && entriesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement entry in entriesEl.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                string? title = GetOptionalString(entry, "title");
                if (string.Equals(title, "[Private video]", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(title, "[Deleted video]", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(title, "[Unavailable video]", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string? entryUrl = GetOptionalString(entry, "webpage_url") ?? GetOptionalString(entry, "url");
                if (string.IsNullOrWhiteSpace(entryUrl) || !entryUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    string? id = GetOptionalString(entry, "id") ?? entryUrl;
                    if (string.IsNullOrWhiteSpace(id))
                    {
                        continue;
                    }

                    entryUrl = $"https://www.youtube.com/watch?v={id}";
                }

                string channel = GetOptionalString(entry, "channel")
                    ?? GetOptionalString(entry, "uploader")
                    ?? "Desconocido";

                TimeSpan duration = TimeSpan.Zero;
                if (entry.TryGetProperty("duration", out JsonElement durationElement)
                    && durationElement.ValueKind == JsonValueKind.Number
                    && durationElement.TryGetDouble(out double durationSeconds))
                {
                    duration = TimeSpan.FromSeconds(Math.Max(0, durationSeconds));
                }

                string? thumbnailUrl = GetOptionalString(entry, "thumbnail") ?? GetThumbnailFromArray(entry);

                entries.Add(new MediaMetadata(
                    string.IsNullOrWhiteSpace(title) ? "Sin título" : title,
                    channel,
                    duration,
                    thumbnailUrl,
                    entryUrl));
            }
        }
        else
        {
            string title = GetOptionalString(root, "title") ?? "Sin título";
            string channel = GetOptionalString(root, "channel")
                ?? GetOptionalString(root, "uploader")
                ?? "Desconocido";

            TimeSpan duration = TimeSpan.Zero;
            if (root.TryGetProperty("duration", out JsonElement durationElement)
                && durationElement.ValueKind == JsonValueKind.Number
                && durationElement.TryGetDouble(out double durationSeconds))
            {
                duration = TimeSpan.FromSeconds(Math.Max(0, durationSeconds));
            }

            string? thumbnailUrl = GetOptionalString(root, "thumbnail") ?? GetThumbnailFromArray(root);
            string sourceUrl = GetOptionalString(root, "webpage_url") ?? url;
            entries.Add(new MediaMetadata(title, channel, duration, thumbnailUrl, sourceUrl));
        }

        return new MediaPlaylistMetadata(playlistTitle, entries);
    }

    private static string? GetThumbnailFromArray(JsonElement element)
    {
        if (!element.TryGetProperty("thumbnails", out JsonElement thumbnails)
            || thumbnails.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        string? result = null;
        foreach (JsonElement thumb in thumbnails.EnumerateArray())
        {
            if (thumb.ValueKind == JsonValueKind.Object)
            {
                string? candidate = GetOptionalString(thumb, "url");
                if (!string.IsNullOrWhiteSpace(candidate))
                {
                    result = candidate;
                }
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<string> DownloadAudioAsync(
        string url,
        string outputDirectory,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        EnsureYtDlpExists();
        EnsureFfmpegExists();

        Directory.CreateDirectory(outputDirectory);

        string outputTemplate = Path.Combine(outputDirectory, "%(title)s.%(ext)s");
        string? finalFilePath = null;
        var errorBuilder = new StringBuilder();

        List<string> args = BuildJsRuntimeArguments();
        args.AddRange([
            "-x",
            "--audio-format", "mp3",
            "--audio-quality", "0",
            "--no-playlist",
            "--windows-filenames",
            "--newline",
            "--progress",
            "--no-simulate",
            "--ffmpeg-location", _toolsDirectory,
            "--print", $"after_move:{FileMarkerPrefix}%(filepath)s",
            "-o", outputTemplate,
            url
        ]);

        CommandResult result = await Cli.Wrap(_ytDlpPath)
            .WithArguments(args)
            .WithStandardOutputPipe(PipeTarget.ToDelegate(line =>
            {
                if (line.StartsWith(FileMarkerPrefix, StringComparison.Ordinal))
                {
                    finalFilePath = line[FileMarkerPrefix.Length..].Trim();
                    return;
                }

                if (TryParseProgress(line, out double percent))
                {
                    progress?.Report(Math.Clamp(percent, 0.0, 100.0));
                }
            }, Encoding.UTF8))
            .WithStandardErrorPipe(PipeTarget.ToDelegate(line =>
            {
                if (errorBuilder.Length < MaxErrorOutputLength)
                {
                    errorBuilder.AppendLine(line);
                }
            }, Encoding.UTF8))
            .WithValidation(CommandResultValidation.None)
            .ExecuteAsync(ct)
            .ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            string error = errorBuilder.Length > 0
                ? errorBuilder.ToString().Trim()
                : $"yt-dlp finalizó con código {result.ExitCode}.";
            throw new InvalidOperationException($"Error al descargar el audio: {error}");
        }

        if (string.IsNullOrWhiteSpace(finalFilePath) || !File.Exists(finalFilePath))
        {
            throw new FileNotFoundException(
                "La descarga finalizó pero no se encontró el archivo de audio resultante.",
                finalFilePath);
        }

        progress?.Report(100.0);
        return finalFilePath;
    }

    /// <inheritdoc />
    public async Task<string> UpdateYtDlpAsync(CancellationToken ct = default)
    {
        EnsureYtDlpExists();

        BufferedCommandResult result = await Cli.Wrap(_ytDlpPath)
            .WithArguments(["-U"])
            .WithValidation(CommandResultValidation.None)
            .ExecuteBufferedAsync(Encoding.UTF8, Encoding.UTF8, ct)
            .ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            string error = string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardOutput.Trim()
                : result.StandardError.Trim();
            throw new InvalidOperationException($"No se pudo actualizar yt-dlp: {error}");
        }

        return result.StandardOutput.Trim();
    }

    private void EnsureYtDlpExists()
    {
        if (!File.Exists(_ytDlpPath))
        {
            throw new FileNotFoundException(
                $"No se encontró yt-dlp.exe en '{_toolsDirectory}'. Coloca yt-dlp.exe en esa carpeta.",
                _ytDlpPath);
        }
    }

    private void EnsureFfmpegExists()
    {
        if (!File.Exists(_ffmpegPath))
        {
            throw new FileNotFoundException(
                $"No se encontró ffmpeg.exe en '{_toolsDirectory}'. Coloca ffmpeg.exe en esa carpeta.",
                _ffmpegPath);
        }
    }

    private List<string> BuildJsRuntimeArguments()
    {
        (string Runtime, string ExeName)[] runtimes =
        [
            ("deno", "deno.exe"),
            ("node", "node.exe"),
            ("bun", "bun.exe"),
            ("quickjs", "qjs.exe")
        ];

        var args = new List<string>(runtimes.Length * 2);
        foreach ((string runtime, string exeName) in runtimes)
        {
            string bundledPath = Path.Combine(_toolsDirectory, exeName);
            args.Add("--js-runtimes");
            args.Add(File.Exists(bundledPath) ? $"{runtime}:{bundledPath}" : runtime);
        }

        return args;
    }

    private static string? GetOptionalString(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
    }
}
