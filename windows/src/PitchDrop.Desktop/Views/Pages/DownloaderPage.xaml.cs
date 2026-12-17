using System.Windows.Controls;
using PitchDrop.Desktop.ViewModels;
using Wpf.Ui.Abstractions.Controls;

namespace PitchDrop.Desktop.Views.Pages;

/// <summary>
/// Vista placeholder de descargas.
/// </summary>
public partial class DownloaderPage : Page, INavigableView<DownloaderViewModel>
{
    /// <summary>
    /// ViewModel asociado a la vista de descargas.
    /// </summary>
    public DownloaderViewModel ViewModel { get; }

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="DownloaderPage"/>.
    /// </summary>
    public DownloaderPage(DownloaderViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();
    }
}
