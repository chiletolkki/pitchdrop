namespace PitchDrop.Desktop.Services;

/// <summary>
/// Permite abrir una URL en la vista de descargas y lanzar su previsualización.
/// </summary>
public interface IDownloaderLauncher
{
    /// <summary>
    /// Establece la URL en el módulo de descargas y navega hacia él.
    /// </summary>
    /// <param name="url">URL multimedia a cargar.</param>
    /// <param name="autoPreview">Indica si debe iniciar la previsualización automáticamente.</param>
    void OpenUrl(string url, bool autoPreview = true);
}
