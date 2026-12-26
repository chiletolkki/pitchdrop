namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Reproduce clics audibles de cuenta regresiva (Count-in) antes de iniciar la reproducción.
/// </summary>
public interface ICountInService : IDisposable
{
    /// <summary>
    /// Reproduce un clic corto de metrónomo.
    /// </summary>
    /// <param name="accent">Si es <see langword="true"/>, reproduce el pulso acentuado (tiempo 1).</param>
    /// <param name="volume">Volumen lineal entre 0.0 y 1.0.</param>
    void PlayClick(bool accent, float volume = 0.8f);
}
