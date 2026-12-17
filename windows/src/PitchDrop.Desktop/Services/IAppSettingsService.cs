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
    /// Se produce cuando la configuración persistente cambia.
    /// </summary>
    event EventHandler? SettingsChanged;

    /// <summary>
    /// Persiste la configuración actual en disco.
    /// </summary>
    void Save();
}
