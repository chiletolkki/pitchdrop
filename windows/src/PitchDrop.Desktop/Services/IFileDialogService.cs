namespace PitchDrop.Desktop.Services;

/// <summary>
/// Define un servicio para seleccionar archivos locales desde la interfaz de usuario.
/// </summary>
public interface IFileDialogService
{
    /// <summary>
    /// Muestra un diálogo para seleccionar un archivo de audio local.
    /// </summary>
    /// <returns>La ruta absoluta del archivo seleccionado, o <see langword="null"/> si se canceló.</returns>
    string? OpenAudioFile();

    /// <summary>
    /// Muestra un diálogo para seleccionar uno o varios archivos de audio locales.
    /// </summary>
    /// <returns>Lista de rutas absolutas seleccionadas (vacía si se canceló).</returns>
    IReadOnlyList<string> OpenAudioFiles();

    /// <summary>
    /// Muestra un diálogo para seleccionar una carpeta local.
    /// </summary>
    /// <param name="initialDirectory">Directorio inicial sugerido.</param>
    /// <returns>La ruta absoluta de la carpeta seleccionada, o <see langword="null"/> si se canceló.</returns>
    string? SelectFolder(string? initialDirectory = null);

    /// <summary>
    /// Muestra un diálogo para guardar un archivo de audio exportado.
    /// </summary>
    /// <param name="suggestedFileName">Nombre de archivo sugerido.</param>
    /// <param name="initialDirectory">Directorio inicial sugerido.</param>
    /// <returns>La ruta absoluta elegida por el usuario, o <see langword="null"/> si se canceló.</returns>
    string? SaveAudioFile(string suggestedFileName, string? initialDirectory = null);

    /// <summary>
    /// Abre el Explorador de Windows seleccionando el archivo especificado.
    /// </summary>
    /// <param name="filePath">Ruta absoluta del archivo a mostrar.</param>
    void RevealInExplorer(string filePath);
}
