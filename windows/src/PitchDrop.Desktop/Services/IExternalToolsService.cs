namespace PitchDrop.Desktop.Services;

/// <summary>
/// Verifica la disponibilidad de los binarios externos requeridos (<c>yt-dlp.exe</c> y <c>ffmpeg.exe</c>).
/// </summary>
public interface IExternalToolsService
{
    /// <summary>
    /// Ruta al directorio donde se buscan los binarios externos.
    /// </summary>
    string ToolsDirectory { get; }

    /// <summary>
    /// Indica si <c>yt-dlp.exe</c> existe en <see cref="ToolsDirectory"/>.
    /// </summary>
    bool IsYtDlpAvailable { get; }

    /// <summary>
    /// Indica si <c>ffmpeg.exe</c> existe en <see cref="ToolsDirectory"/>.
    /// </summary>
    bool IsFfmpegAvailable { get; }

    /// <summary>
    /// Indica si todos los binarios externos requeridos están disponibles.
    /// </summary>
    bool AreAllToolsAvailable { get; }

    /// <summary>
    /// Devuelve un mensaje descriptivo con los binarios faltantes y dónde colocarlos.
    /// </summary>
    string GetMissingToolsMessage();
}
