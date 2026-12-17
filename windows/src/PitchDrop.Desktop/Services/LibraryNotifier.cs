namespace PitchDrop.Desktop.Services;

/// <summary>
/// Implementación en memoria de <see cref="ILibraryNotifier"/>.
/// </summary>
public sealed class LibraryNotifier : ILibraryNotifier
{
    /// <inheritdoc />
    public event EventHandler? LibraryChanged;

    /// <inheritdoc />
    public void NotifyChanged()
    {
        LibraryChanged?.Invoke(this, EventArgs.Empty);
    }
}
