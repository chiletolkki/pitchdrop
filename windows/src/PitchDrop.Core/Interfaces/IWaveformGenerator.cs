namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Genera picos normalizados de forma de onda (waveform) a partir de un archivo de audio local.
/// </summary>
public interface IWaveformGenerator
{
    /// <summary>
    /// Extrae un arreglo normalizado de amplitudes pico (0.0 a 1.0) en segundo plano.
    /// </summary>
    /// <param name="filePath">Ruta absoluta al archivo de audio.</param>
    /// <param name="bucketCount">Cantidad de barras de la forma de onda.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Arreglo de picos normalizados entre 0.0 y 1.0.</returns>
    Task<float[]> GeneratePeaksAsync(string filePath, int bucketCount = 240, CancellationToken ct = default);
}
