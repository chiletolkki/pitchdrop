using PitchDrop.Core.Models;

namespace PitchDrop.Desktop.Services;

/// <summary>
/// Permite cargar o descargar una pista en el reproductor y navegar hacia la vista de reproducción.
/// </summary>
public interface IPlayerLauncher
{
    /// <summary>
    /// Carga la pista indicada en el reproductor y navega a la pantalla principal de reproducción.
    /// </summary>
    /// <param name="filePath">Ruta absoluta al archivo de audio.</param>
    /// <param name="autoPlay">Indica si debe iniciar la reproducción automáticamente.</param>
    /// <param name="track">Entidad de pista asociada si ya existe en la biblioteca.</param>
    void LoadTrack(string filePath, bool autoPlay = false, Track? track = null);

    /// <summary>
    /// Libera la pista actual del reproductor si coincide con el identificador especificado.
    /// </summary>
    /// <param name="trackId">Identificador de la pista.</param>
    void UnloadIfCurrent(int trackId);

    /// <summary>
    /// Alterna entre reproducir y pausar la pista actual.
    /// </summary>
    void TogglePlayPause();

    /// <summary>
    /// Detiene la reproducción actual.
    /// </summary>
    void Stop();

    /// <summary>
    /// Desplaza la reproducción de forma relativa al tiempo actual.
    /// </summary>
    /// <param name="delta">Desplazamiento positivo o negativo.</param>
    void SeekRelative(TimeSpan delta);

    /// <summary>
    /// Desplaza la reproducción al porcentaje indicado de la pista actual (0.0 a 1.0).
    /// </summary>
    /// <param name="ratio">Proporción entre 0.0 (inicio) y 1.0 (final).</param>
    void SeekToPercent(double ratio);

    /// <summary>
    /// Ajusta el volumen de forma relativa en porcentaje.
    /// </summary>
    /// <param name="deltaPercent">Cambio porcentual de volumen.</param>
    void AdjustVolume(double deltaPercent);

    /// <summary>
    /// Alterna el silencio del reproductor.
    /// </summary>
    void ToggleMute();

    /// <summary>
    /// Ajusta la velocidad (tempo) de forma relativa en porcentaje.
    /// </summary>
    /// <param name="deltaPercent">Cambio porcentual de velocidad.</param>
    void AdjustTempo(double deltaPercent);

    /// <summary>
    /// Avanza a la siguiente pista de la cola o biblioteca.
    /// </summary>
    void NextTrack();

    /// <summary>
    /// Retrocede a la pista anterior de la cola o biblioteca.
    /// </summary>
    void PreviousTrack();

    /// <summary>
    /// Ajusta el tono de forma relativa en semitonos.
    /// </summary>
    /// <param name="deltaSemitones">Cambio en semitonos.</param>
    void AdjustPitch(double deltaSemitones);

    /// <summary>
    /// Marca el punto A del loop en la posición actual.
    /// </summary>
    void SetLoopA();

    /// <summary>
    /// Marca el punto B del loop en la posición actual.
    /// </summary>
    void SetLoopB();

    /// <summary>
    /// Navega a la vista del reproductor.
    /// </summary>
    void OpenPlayer();

    /// <summary>
    /// Carga una cola de pistas para reproducción continua y reproduce desde el índice indicado.
    /// </summary>
    /// <param name="tracks">Lista ordenada de pistas.</param>
    /// <param name="startIndex">Índice inicial dentro de <paramref name="tracks"/>.</param>
    void PlayQueue(IReadOnlyList<Track> tracks, int startIndex = 0);
}
