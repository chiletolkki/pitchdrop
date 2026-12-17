namespace PitchDrop.Core.Interfaces;

/// <summary>
/// Define el contrato para exportar archivos de audio con cambios de tono y velocidad aplicados offline.
/// </summary>
public interface IAudioExporter
{
    /// <summary>
    /// Exporta una pista procesada a un archivo de salida en el formato especificado por su extensión.
    /// </summary>
    /// <param name="inputPath">Ruta al archivo de audio de origen.</param>
    /// <param name="outputPath">Ruta de destino del archivo exportado (.mp3 o .wav).</param>
    /// <param name="pitchSemitones">Desplazamiento de tono en semitonos (-12.0 a +12.0).</param>
    /// <param name="tempoPercent">Porcentaje de velocidad/tempo (50.0 a 150.0).</param>
    /// <param name="pan">Balance estéreo (-1.0 a +1.0).</param>
    /// <param name="progress">Progreso porcentual de la exportación (0 a 100).</param>
    /// <param name="ct">Token de cancelación.</param>
    Task ExportAsync(
        string inputPath,
        string outputPath,
        double pitchSemitones,
        double tempoPercent,
        float pan = 0.0f,
        IProgress<double>? progress = null,
        CancellationToken ct = default);
}
