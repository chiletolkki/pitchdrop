namespace PitchDrop.Core.Models;

/// <summary>
/// Representa la relación ordenada entre una <see cref="Playlist"/> y una <see cref="Track"/>.
/// </summary>
public class PlaylistTrack
{
    /// <summary>
    /// Identificador único de la relación en la base de datos.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Identificador de la playlist contenedora.
    /// </summary>
    public int PlaylistId { get; set; }

    /// <summary>
    /// Playlist contenedora.
    /// </summary>
    public Playlist? Playlist { get; set; }

    /// <summary>
    /// Identificador de la pista asociada.
    /// </summary>
    public int TrackId { get; set; }

    /// <summary>
    /// Pista asociada.
    /// </summary>
    public Track? Track { get; set; }

    /// <summary>
    /// Posición de orden dentro de la playlist (base cero).
    /// </summary>
    public int OrderIndex { get; set; }
}
