using PitchDrop.Core.Models;

namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Define el contrato para consultar metadatos y descargar audio desde plataformas externas.
/// </summary>
public interface IMediaDownloader
{
    /// <summary>
    /// Obtiene los metadatos de un recurso multimedia sin descargarlo.
    /// </summary>
    /// <param name="url">URL del video o pista.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Metadatos del recurso multimedia.</returns>
    Task<MediaMetadata> GetMetadataAsync(string url, CancellationToken ct = default);

    /// <summary>
    /// Obtiene el listado de pistas de una playlist sin descargar los archivos.
    /// </summary>
    /// <param name="url">URL de la playlist o video con parámetro de lista.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Metadatos de la playlist y sus entradas.</returns>
    Task<MediaPlaylistMetadata> GetPlaylistEntriesAsync(string url, CancellationToken ct = default);

    /// <summary>
    /// Descarga el audio de la URL especificada en el directorio indicado.
    /// </summary>
    /// <param name="url">URL del video o pista.</param>
    /// <param name="outputDirectory">Directorio de destino para el archivo descargado.</param>
    /// <param name="progress">Progreso porcentual de la descarga (0 a 100).</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Ruta absoluta del archivo de audio descargado.</returns>
    Task<string> DownloadAudioAsync(
        string url,
        string outputDirectory,
        IProgress<double>? progress = null,
        CancellationToken ct = default);

    /// <summary>
    /// Actualiza el binario externo de yt-dlp.
    /// </summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Salida informativa de la actualización.</returns>
    Task<string> UpdateYtDlpAsync(CancellationToken ct = default);
}
