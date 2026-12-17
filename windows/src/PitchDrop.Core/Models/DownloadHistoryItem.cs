namespace PitchDrop.Core.Models;

/// <summary>
/// Estado final o actual de un intento de descarga.
/// </summary>
public enum DownloadStatus
{
    /// <summary>
    /// La descarga está en progreso.
    /// </summary>
    InProgress,

    /// <summary>
    /// La descarga finalizó correctamente.
    /// </summary>
    Completed,

    /// <summary>
    /// La descarga falló con un error.
    /// </summary>
    Failed,

    /// <summary>
    /// La descarga fue cancelada por el usuario.
    /// </summary>
    Cancelled
}

/// <summary>
/// Representa un registro persistente de intento de descarga en el historial local.
/// </summary>
public class DownloadHistoryItem
{
    /// <summary>
    /// Identificador único del registro en la base de datos.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// URL de origen consultada o descargada.
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Título de la pista o recurso.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Artista o canal asociado al recurso.
    /// </summary>
    public string Artist { get; set; } = string.Empty;

    /// <summary>
    /// Estado de la descarga.
    /// </summary>
    public DownloadStatus Status { get; set; }

    /// <summary>
    /// Mensaje de error en caso de fallo, si aplica.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Ruta absoluta al archivo descargado cuando se completó con éxito.
    /// </summary>
    public string? FilePath { get; set; }

    /// <summary>
    /// Fecha y hora UTC de creación del registro.
    /// </summary>
    public DateTime CreatedAt { get; set; }
}
