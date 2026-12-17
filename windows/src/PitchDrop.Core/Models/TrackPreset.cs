namespace PitchDrop.Core.Models;

/// <summary>
/// Representa un preset de reproducción (tono, velocidad y loop A-B) asociado a una pista.
/// </summary>
public class TrackPreset
{
    /// <summary>
    /// Identificador único del preset en la base de datos.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Identificador de la pista a la que pertenece el preset.
    /// </summary>
    public int TrackId { get; set; }

    /// <summary>
    /// Pista asociada al preset.
    /// </summary>
    public Track? Track { get; set; }

    /// <summary>
    /// Nombre descriptivo del preset.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Desplazamiento de tono en semitonos (rango -12.0 a +12.0).
    /// </summary>
    public double PitchSemitones { get; set; }

    /// <summary>
    /// Porcentaje de velocidad/tempo (rango 50.0 a 150.0).
    /// </summary>
    public double TempoPercent { get; set; } = 100.0;

    /// <summary>
    /// Balance estéreo (-1.0 = solo izquierdo, 0.0 = centro, +1.0 = solo derecho).
    /// </summary>
    public float Pan { get; set; }

    /// <summary>
    /// Punto de inicio del loop A-B en segundos, o null si no está definido.
    /// </summary>
    public double? LoopStartSeconds { get; set; }

    /// <summary>
    /// Punto de fin del loop A-B en segundos, o null si no está definido.
    /// </summary>
    public double? LoopEndSeconds { get; set; }

    /// <summary>
    /// Fecha y hora UTC de la última actualización del preset.
    /// </summary>
    public DateTime UpdatedAt { get; set; }
}
