using System.Windows.Controls;
using PitchDrop.Desktop.ViewModels;
using Wpf.Ui.Abstractions.Controls;

namespace PitchDrop.Desktop.Views.Pages;

/// <summary>
/// Vista placeholder de la biblioteca local.
/// </summary>
public partial class LibraryPage : Page, INavigableView<LibraryViewModel>
{
    /// <summary>
    /// ViewModel asociado a la vista de biblioteca.
    /// </summary>
    public LibraryViewModel ViewModel { get; }

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="LibraryPage"/>.
    /// </summary>
    public LibraryPage(LibraryViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();
    }
}
