namespace PitchDrop.Desktop.Services;

/// <summary>
/// Implementación en memoria de <see cref="IPlaylistNotifier"/>.
/// </summary>
public sealed class PlaylistNotifier : IPlaylistNotifier
{
    /// <inheritdoc />
    public event EventHandler? PlaylistsChanged;

    /// <inheritdoc />
    public void NotifyChanged()
    {
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
    }
}
