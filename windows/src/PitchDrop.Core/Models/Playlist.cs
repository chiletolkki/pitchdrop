namespace PitchDrop.Core.Models;

/// <summary>
/// Representa una lista de reproducción personalizada en la biblioteca local.
/// </summary>
public class Playlist
{
    /// <summary>
    /// Identificador único de la playlist en la base de datos.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Nombre visible de la playlist.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Fecha y hora UTC de creación.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Entradas ordenadas de pistas pertenecientes a esta playlist.
    /// </summary>
    public ICollection<PlaylistTrack> Tracks { get; set; } = [];
}
