using PitchDrop.Core.Models;

namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Define las operaciones de persistencia para el historial de descargas.
/// </summary>
public interface IDownloadHistoryRepository
{
    /// <summary>
    /// Obtiene todos los registros del historial ordenados del más reciente al más antiguo.
    /// </summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Lista de elementos del historial.</returns>
    Task<IReadOnlyList<DownloadHistoryItem>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Registra un nuevo intento de descarga en el historial.
    /// </summary>
    /// <param name="item">Elemento del historial a guardar.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>El elemento guardado con su identificador asignado.</returns>
    Task<DownloadHistoryItem> AddAsync(DownloadHistoryItem item, CancellationToken ct = default);

    /// <summary>
    /// Actualiza un registro existente del historial.
    /// </summary>
    /// <param name="item">Elemento del historial con los cambios.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task UpdateAsync(DownloadHistoryItem item, CancellationToken ct = default);

    /// <summary>
    /// Elimina todos los registros del historial de descargas.
    /// </summary>
    /// <param name="ct">Token de cancelación.</param>
    Task ClearAsync(CancellationToken ct = default);
}
