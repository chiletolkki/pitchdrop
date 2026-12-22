namespace PitchDrop.Core.Models;

/// <summary>
/// Metadatos obtenidos de una URL multimedia antes de descargar el audio.
/// </summary>
/// <param name="Title">Título del video o pista.</param>
/// <param name="Channel">Nombre del canal o autor.</param>
/// <param name="Duration">Duración total del contenido.</param>
/// <param name="ThumbnailUrl">URL de la miniatura, si está disponible.</param>
/// <param name="SourceUrl">URL original consultada.</param>
public sealed record MediaMetadata(
    string Title,
    string Channel,
    TimeSpan Duration,
    string? ThumbnailUrl,
    string SourceUrl);

/// <summary>
/// Metadatos de una playlist junto con las pistas que contiene.
/// </summary>
/// <param name="Title">Título de la playlist.</param>
/// <param name="Entries">Lista ordenada de entradas multimedia.</param>
public sealed record MediaPlaylistMetadata(
    string Title,
    IReadOnlyList<MediaMetadata> Entries);
