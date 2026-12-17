namespace PitchDrop.Desktop.Services;

/// <summary>
/// Servicio de notificaciones no intrusivas mediante <c>Snackbar</c>.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Muestra una notificación de éxito.
    /// </summary>
    void ShowSuccess(string title, string message, int durationSeconds = 3);

    /// <summary>
    /// Muestra una notificación informativa.
    /// </summary>
    void ShowInfo(string title, string message, int durationSeconds = 3);

    /// <summary>
    /// Muestra una notificación de advertencia.
    /// </summary>
    void ShowWarning(string title, string message, int durationSeconds = 4);

    /// <summary>
    /// Muestra una notificación de error.
    /// </summary>
    void ShowError(string title, string message, int durationSeconds = 5);
}
