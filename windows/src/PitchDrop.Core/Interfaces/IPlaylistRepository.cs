using PitchDrop.Core.Models;

namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Define las operaciones de persistencia para playlists y su orden de pistas.
/// </summary>
public interface IPlaylistRepository
{
    /// <summary>
    /// Obtiene todas las playlists registradas con sus pistas ordenadas.
    /// </summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Lista de playlists.</returns>
    Task<IReadOnlyList<Playlist>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Obtiene una playlist por su identificador incluyendo sus pistas ordenadas.
    /// </summary>
    /// <param name="id">Identificador de la playlist.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>La playlist encontrada o <see langword="null"/> si no existe.</returns>
    Task<Playlist?> GetByIdWithTracksAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Crea una nueva playlist.
    /// </summary>
    /// <param name="name">Nombre de la playlist.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>La playlist creada con su identificador asignado.</returns>
    Task<Playlist> AddAsync(string name, CancellationToken ct = default);

    /// <summary>
    /// Renombra una playlist existente.
    /// </summary>
    /// <param name="id">Identificador de la playlist.</param>
    /// <param name="newName">Nuevo nombre.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task RenameAsync(int id, string newName, CancellationToken ct = default);

    /// <summary>
    /// Elimina una playlist por su identificador.
    /// </summary>
    /// <param name="id">Identificador de la playlist.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task DeleteAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Agrega una pista al final de la playlist indicada (si no está ya incluida).
    /// </summary>
    /// <param name="playlistId">Identificador de la playlist.</param>
    /// <param name="trackId">Identificador de la pista.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task AddTrackAsync(int playlistId, int trackId, CancellationToken ct = default);

    /// <summary>
    /// Quita una pista de la playlist indicada y compacta los índices de orden.
    /// </summary>
    /// <param name="playlistId">Identificador de la playlist.</param>
    /// <param name="trackId">Identificador de la pista.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task RemoveTrackAsync(int playlistId, int trackId, CancellationToken ct = default);

    /// <summary>
    /// Reordena las pistas de una playlist según la secuencia de identificadores de pista indicada.
    /// </summary>
    /// <param name="playlistId">Identificador de la playlist.</param>
    /// <param name="orderedTrackIds">Lista ordenada de identificadores de pista.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task ReorderTracksAsync(int playlistId, IReadOnlyList<int> orderedTrackIds, CancellationToken ct = default);
}
