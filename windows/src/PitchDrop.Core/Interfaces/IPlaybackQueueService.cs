using PitchDrop.Core.Models;

namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Gestiona la cola activa de reproducción continua y la navegación entre pistas.
/// </summary>
public interface IPlaybackQueueService
{
    /// <summary>
    /// Lista ordenada de pistas en la cola actual.
    /// </summary>
    IReadOnlyList<Track> Items { get; }

    /// <summary>
    /// Índice actual dentro de la cola, o -1 si la cola está vacía.
    /// </summary>
    int CurrentIndex { get; }

    /// <summary>
    /// Pista actualmente seleccionada en la cola, o <see langword="null"/> si no hay ninguna.
    /// </summary>
    Track? CurrentTrack { get; }

    /// <summary>
    /// Indica si existe una pista siguiente en la cola.
    /// </summary>
    bool HasNext { get; }

    /// <summary>
    /// Indica si existe una pista anterior en la cola.
    /// </summary>
    bool HasPrevious { get; }

    /// <summary>
    /// Se produce cuando cambia el contenido o la posición de la cola.
    /// </summary>
    event EventHandler? QueueChanged;

    /// <summary>
    /// Reemplaza la cola actual con las pistas indicadas y posiciona el índice inicial.
    /// </summary>
    /// <param name="tracks">Pistas de la cola.</param>
    /// <param name="startIndex">Índice inicial dentro de <paramref name="tracks"/>.</param>
    void SetQueue(IReadOnlyList<Track> tracks, int startIndex = 0);

    /// <summary>
    /// Limpia la cola de reproducción actual.
    /// </summary>
    void Clear();

    /// <summary>
    /// Avanza a la siguiente pista de la cola si existe.
    /// </summary>
    /// <returns>La siguiente pista, o <see langword="null"/> si no hay más pistas.</returns>
    Track? MoveNext();

    /// <summary>
    /// Retrocede a la pista anterior de la cola si existe.
    /// </summary>
    /// <returns>La pista anterior, o <see langword="null"/> si está al inicio.</returns>
    Track? MovePrevious();

    /// <summary>
    /// Elimina de la cola cualquier entrada correspondiente al identificador de pista indicado.
    /// </summary>
    /// <param name="trackId">Identificador de la pista eliminada.</param>
    void RemoveTrack(int trackId);
}
