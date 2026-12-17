using System.IO;
using System.Windows;
using System.Windows.Controls;
using PitchDrop.Desktop.ViewModels;
using Wpf.Ui.Abstractions.Controls;

namespace PitchDrop.Desktop.Views.Pages;

/// <summary>
/// Vista para gestionar playlists, agregar archivos por diálogo o Drag &amp; Drop y reproducción continua.
/// </summary>
public partial class PlaylistsPage : Page, INavigableView<PlaylistsViewModel>
{
    private static readonly HashSet<string> SupportedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".m4a", ".wav", ".aac", ".wma", ".flac", ".ogg"
    };

    /// <summary>
    /// ViewModel asociado a la vista de playlists.
    /// </summary>
    public PlaylistsViewModel ViewModel { get; }

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="PlaylistsPage"/>.
    /// </summary>
    public PlaylistsPage(PlaylistsViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();
    }

    private void PlaylistDropZone_DragEnter(object sender, DragEventArgs e)
    {
        UpdateDragState(e);
    }

    private void PlaylistDropZone_DragOver(object sender, DragEventArgs e)
    {
        UpdateDragState(e);
    }

    private void PlaylistDropZone_DragLeave(object sender, DragEventArgs e)
    {
        ViewModel.IsDragOver = false;
    }

    private void PlaylistDropZone_Drop(object sender, DragEventArgs e)
    {
        ViewModel.IsDragOver = false;

        IReadOnlyList<string> audioFiles = ExtractAudioFiles(e.Data);
        if (audioFiles.Count == 0)
        {
            return;
        }

        e.Handled = true;
        ViewModel.AddDroppedFilesCommand.Execute(audioFiles);
    }

    private void UpdateDragState(DragEventArgs e)
    {
        IReadOnlyList<string> audioFiles = ExtractAudioFiles(e.Data);
        if (audioFiles.Count > 0)
        {
            ViewModel.IsDragOver = true;
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            return;
        }

        ViewModel.IsDragOver = false;
    }

    private static IReadOnlyList<string> ExtractAudioFiles(IDataObject data)
    {
        if (!data.GetDataPresent(DataFormats.FileDrop))
        {
            return [];
        }

        if (data.GetData(DataFormats.FileDrop) is not string[] files)
        {
            return [];
        }

        return files
            .Where(path => !string.IsNullOrWhiteSpace(path)
                && File.Exists(path)
                && SupportedAudioExtensions.Contains(Path.GetExtension(path)))
            .ToList();
    }
}
