namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Define el contrato del motor de reproducción de audio con procesamiento DSP en tiempo real.
/// </summary>
public interface IAudioEngine : IDisposable
{
    /// <summary>
    /// Obtiene o establece el ajuste de tono en semitonos (-12.0 a +12.0).
    /// </summary>
    double PitchSemitones { get; set; }

    /// <summary>
    /// Obtiene o establece el porcentaje de velocidad/tempo (50.0 a 150.0).
    /// </summary>
    double TempoPercent { get; set; }

    /// <summary>
    /// Obtiene o establece el volumen de reproducción (0.0 a 1.0).
    /// </summary>
    float Volume { get; set; }

    /// <summary>
    /// Obtiene o establece el balance estéreo (-1.0 = solo izquierdo, 0.0 = centro, +1.0 = solo derecho).
    /// </summary>
    float Pan { get; set; }

    /// <summary>
    /// Indica si la atenuación de voz central está habilitada.
    /// </summary>
    bool IsVocalRemoverEnabled { get; set; }

    /// <summary>
    /// Establece la ganancia en dB (-12.0 a +12.0) de una banda del ecualizador (0 a 6).
    /// </summary>
    /// <param name="bandIndex">Índice de banda (0 = 60 Hz .. 6 = 12 kHz).</param>
    /// <param name="gainDb">Ganancia en decibelios.</param>
    void SetEqBandGain(int bandIndex, float gainDb);

    /// <summary>
    /// Obtiene la ganancia actual en dB de una banda del ecualizador (0 a 6).
    /// </summary>
    /// <param name="bandIndex">Índice de banda (0 a 6).</param>
    float GetEqBandGain(int bandIndex);

    /// <summary>
    /// Obtiene la posición actual de reproducción.
    /// </summary>
    TimeSpan CurrentTime { get; }

    /// <summary>
    /// Obtiene la duración total de la pista cargada.
    /// </summary>
    TimeSpan TotalTime { get; }

    /// <summary>
    /// Indica si el reproductor está reproduciendo audio actualmente.
    /// </summary>
    bool IsPlaying { get; }

    /// <summary>
    /// Obtiene o establece el punto de inicio del loop A-B.
    /// </summary>
    TimeSpan? LoopStart { get; set; }

    /// <summary>
    /// Obtiene o establece el punto de fin del loop A-B.
    /// </summary>
    TimeSpan? LoopEnd { get; set; }

    /// <summary>
    /// Obtiene o establece si el loop A-B está habilitado.
    /// </summary>
    bool IsLoopEnabled { get; set; }

    /// <summary>
    /// Se produce cuando la reproducción se detiene.
    /// </summary>
    event EventHandler? PlaybackStopped;

    /// <summary>
    /// Se produce cada vez que el loop A-B completa una iteración y vuelve al punto A.
    /// </summary>
    event EventHandler? LoopIterationCompleted;

    /// <summary>
    /// Carga un archivo de audio local para su reproducción.
    /// </summary>
    /// <param name="filePath">Ruta absoluta al archivo de audio.</param>
    void Load(string filePath);

    /// <summary>
    /// Libera la pista actualmente cargada y cierra los manejadores de archivo y salida de audio.
    /// </summary>
    void Unload();

    /// <summary>
    /// Inicia o reanuda la reproducción.
    /// </summary>
    void Play();

    /// <summary>
    /// Pausa la reproducción actual manteniendo la posición.
    /// </summary>
    void Pause();

    /// <summary>
    /// Detiene la reproducción y reinicia la posición al inicio.
    /// </summary>
    void Stop();

    /// <summary>
    /// Desplaza la reproducción a la posición indicada.
    /// </summary>
    /// <param name="position">Nueva posición dentro de la pista.</param>
    void Seek(TimeSpan position);
}
