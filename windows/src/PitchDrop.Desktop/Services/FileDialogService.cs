using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace PitchDrop.Desktop.Services;

/// <summary>
/// Implementación de <see cref="IFileDialogService"/> usando el diálogo nativo de Windows.
/// </summary>
public sealed class FileDialogService : IFileDialogService
{
    /// <inheritdoc />
    public string? OpenAudioFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Abrir archivo de audio",
            Filter = "Archivos de audio|*.mp3;*.m4a;*.wav;*.aac;*.wma;*.flac|MP3 (*.mp3)|*.mp3|M4A (*.m4a)|*.m4a|WAV (*.wav)|*.wav|Todos los archivos (*.*)|*.*",
            CheckFileExists = true
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> OpenAudioFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Agregar archivos de audio",
            Filter = "Archivos de audio|*.mp3;*.m4a;*.wav;*.aac;*.wma;*.flac;*.ogg|MP3 (*.mp3)|*.mp3|M4A (*.m4a)|*.m4a|WAV (*.wav)|*.wav|Todos los archivos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true
        };

        return dialog.ShowDialog() == true ? dialog.FileNames : [];
    }

    /// <inheritdoc />
    public string? SelectFolder(string? initialDirectory = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Seleccionar carpeta de descargas"
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && System.IO.Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    /// <inheritdoc />
    public string? SaveAudioFile(string suggestedFileName, string? initialDirectory = null)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Exportar audio procesado",
            FileName = suggestedFileName,
            DefaultExt = ".mp3",
            Filter = "MP3 (*.mp3)|*.mp3|WAV (*.wav)|*.wav",
            OverwritePrompt = true
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && System.IO.Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <inheritdoc />
    public void RevealInExplorer(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"")
        {
            UseShellExecute = true
        });
    }
}
