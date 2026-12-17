using PitchDrop.Core.Models;

namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Define las operaciones de persistencia para pistas y presets en la biblioteca local.
/// </summary>
public interface ITrackRepository
{
    /// <summary>
    /// Obtiene todas las pistas registradas en la biblioteca.
    /// </summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Lista de pistas.</returns>
    Task<IReadOnlyList<Track>> GetAllTracksAsync(CancellationToken ct = default);

    /// <summary>
    /// Obtiene una pista por su identificador único.
    /// </summary>
    /// <param name="id">Identificador de la pista.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>La pista encontrada o null si no existe.</returns>
    Task<Track?> GetTrackByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Obtiene una pista por la ruta absoluta de su archivo de audio.
    /// </summary>
    /// <param name="filePath">Ruta absoluta al archivo de audio.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>La pista encontrada o null si no existe.</returns>
    Task<Track?> GetTrackByFilePathAsync(string filePath, CancellationToken ct = default);

    /// <summary>
    /// Busca pistas por título o artista, con filtro opcional de favoritos.
    /// </summary>
    /// <param name="query">Texto de búsqueda.</param>
    /// <param name="favoritesOnly">Si es true, devuelve únicamente pistas favoritas.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Lista de pistas que coinciden con el criterio.</returns>
    Task<IReadOnlyList<Track>> SearchTracksAsync(string query, bool favoritesOnly = false, CancellationToken ct = default);

    /// <summary>
    /// Agrega una nueva pista a la biblioteca.
    /// </summary>
    /// <param name="track">Entidad de pista a registrar.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>La pista registrada con su identificador asignado.</returns>
    Task<Track> AddTrackAsync(Track track, CancellationToken ct = default);

    /// <summary>
    /// Actualiza los datos de una pista existente.
    /// </summary>
    /// <param name="track">Entidad de pista con los cambios.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task UpdateTrackAsync(Track track, CancellationToken ct = default);

    /// <summary>
    /// Elimina una pista de la biblioteca por su identificador.
    /// </summary>
    /// <param name="id">Identificador de la pista a eliminar.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task DeleteTrackAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Obtiene todos los presets asociados a una pista.
    /// </summary>
    /// <param name="trackId">Identificador de la pista.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Lista de presets de la pista.</returns>
    Task<IReadOnlyList<TrackPreset>> GetPresetsByTrackIdAsync(int trackId, CancellationToken ct = default);

    /// <summary>
    /// Obtiene un preset por su identificador único.
    /// </summary>
    /// <param name="id">Identificador del preset.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>El preset encontrado o null si no existe.</returns>
    Task<TrackPreset?> GetPresetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Obtiene el último preset utilizado o actualizado para una pista.
    /// </summary>
    /// <param name="trackId">Identificador de la pista.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>El preset más reciente o null si la pista no tiene presets.</returns>
    Task<TrackPreset?> GetLatestPresetByTrackIdAsync(int trackId, CancellationToken ct = default);

    /// <summary>
    /// Agrega un nuevo preset a una pista.
    /// </summary>
    /// <param name="preset">Entidad de preset a registrar.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>El preset registrado con su identificador asignado.</returns>
    Task<TrackPreset> AddPresetAsync(TrackPreset preset, CancellationToken ct = default);

    /// <summary>
    /// Actualiza un preset existente.
    /// </summary>
    /// <param name="preset">Entidad de preset con los cambios.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task UpdatePresetAsync(TrackPreset preset, CancellationToken ct = default);

    /// <summary>
    /// Elimina un preset por su identificador.
    /// </summary>
    /// <param name="id">Identificador del preset a eliminar.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task DeletePresetAsync(int id, CancellationToken ct = default);
}
