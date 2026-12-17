namespace PitchDrop.Desktop.Services;

/// <summary>
/// Notifica a las vistas interesadas cuando se agregan, actualizan o eliminan pistas de la biblioteca.
/// </summary>
public interface ILibraryNotifier
{
    /// <summary>
    /// Se produce cuando cambia el contenido de la biblioteca local.
    /// </summary>
    event EventHandler? LibraryChanged;

    /// <summary>
    /// Emite una notificación de cambio en la biblioteca.
    /// </summary>
    void NotifyChanged();
}
