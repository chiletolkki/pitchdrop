using System.IO;

namespace PitchDrop.Desktop.Services;

/// <summary>
/// Implementación de <see cref="IExternalToolsService"/> que valida <c>yt-dlp.exe</c> y <c>ffmpeg.exe</c>
/// en la subcarpeta <c>tools/</c> del directorio de salida.
/// </summary>
public sealed class ExternalToolsService : IExternalToolsService
{
    /// <inheritdoc />
    public string ToolsDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "tools");

    /// <inheritdoc />
    public bool IsYtDlpAvailable => File.Exists(Path.Combine(ToolsDirectory, "yt-dlp.exe"));

    /// <inheritdoc />
    public bool IsFfmpegAvailable => File.Exists(Path.Combine(ToolsDirectory, "ffmpeg.exe"));

    /// <inheritdoc />
    public bool AreAllToolsAvailable => IsYtDlpAvailable && IsFfmpegAvailable;

    /// <inheritdoc />
    public string GetMissingToolsMessage()
    {
        var missing = new List<string>(2);
        if (!IsYtDlpAvailable)
        {
            missing.Add("yt-dlp.exe");
        }

        if (!IsFfmpegAvailable)
        {
            missing.Add("ffmpeg.exe");
        }

        if (missing.Count == 0)
        {
            return string.Empty;
        }

        return $"Faltan binarios externos ({string.Join(", ", missing)}). " +
               $"Cópialos en '{ToolsDirectory}' (o en 'windows/tools/' y recompila) para habilitar descargas y exportación a MP3.";
    }
}
