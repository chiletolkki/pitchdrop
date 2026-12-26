namespace PitchDrop.Desktop.Services;

/// <summary>
/// Gestiona la configuración persistente de la aplicación.
/// </summary>
public interface IAppSettingsService
{
    /// <summary>
    /// Directorio donde se guardan las pistas descargadas.
    /// </summary>
    string DownloadDirectory { get; set; }

    /// <summary>
    /// Indica si el modo avanzado del reproductor está activado.
    /// </summary>
    bool IsAdvancedMode { get; set; }

    /// <summary>
    /// Identificador de la última playlist seleccionada.
    /// </summary>
    int? LastPlaylistId { get; set; }

    /// <summary>
    /// Ruta del último archivo de audio cargado en el reproductor.
    /// </summary>
    string? LastTrackFilePath { get; set; }

    /// <summary>
    /// Porcentaje de volumen del reproductor (0.0 a 100.0).
    /// </summary>
    double VolumePercent { get; set; }

    /// <summary>
    /// Orden personalizado de las tarjetas de práctica en el reproductor.
    /// </summary>
    List<string> PracticeCardOrder { get; set; }

    /// <summary>
    /// Ganancias en dB (-12.0 a +12.0) de las 7 bandas del ecualizador gráfico.
    /// </summary>
    double[] EqBandGains { get; set; }

    /// <summary>
    /// Indica si la atenuación de voz central (Vocal Remover) está activa.
    /// </summary>
    bool IsVocalRemoverEnabled { get; set; }

    /// <summary>
    /// Indica si el panel lateral de playlist junto al reproductor está visible.
    /// </summary>
    bool IsPlaylistPanelVisible { get; set; }

    /// <summary>
    /// Se produce cuando la configuración persistente cambia.
    /// </summary>
    event EventHandler? SettingsChanged;

    /// <summary>
    /// Persiste la configuración actual en disco.
    /// </summary>
    void Save();
}
