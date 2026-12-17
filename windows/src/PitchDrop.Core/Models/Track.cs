namespace PitchDrop.Core.Models;

/// <summary>
/// Representa una pista de audio registrada en la biblioteca local de PitchDrop.
/// </summary>
public class Track
{
    /// <summary>
    /// Identificador único de la pista en la base de datos.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Título de la pista.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Artista o canal de origen de la pista.
    /// </summary>
    public string Artist { get; set; } = string.Empty;

    /// <summary>
    /// URL original desde la que se descargó la pista, si aplica.
    /// </summary>
    public string? SourceUrl { get; set; }

    /// <summary>
    /// Ruta absoluta al archivo de audio local.
    /// </summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>
    /// Duración total de la pista en segundos.
    /// </summary>
    public double DurationSeconds { get; set; }

    /// <summary>
    /// Ruta local a la imagen de miniatura, si está disponible.
    /// </summary>
    public string? ThumbnailPath { get; set; }

    /// <summary>
    /// Indica si la pista está marcada como favorita.
    /// </summary>
    public bool IsFavorite { get; set; }

    /// <summary>
    /// Fecha y hora UTC de creación del registro.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Presets de tono, velocidad y loop asociados a esta pista.
    /// </summary>
    public ICollection<TrackPreset> Presets { get; set; } = [];
}
