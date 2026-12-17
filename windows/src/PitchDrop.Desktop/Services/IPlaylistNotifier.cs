namespace PitchDrop.Desktop.Services;

/// <summary>
/// Notifica a las vistas interesadas cuando se crean, modifican o eliminan playlists.
/// </summary>
public interface IPlaylistNotifier
{
    /// <summary>
    /// Se produce cuando cambia alguna playlist o su contenido.
    /// </summary>
    event EventHandler? PlaylistsChanged;

    /// <summary>
    /// Emite una notificación de cambio en las playlists.
    /// </summary>
    void NotifyChanged();
}
