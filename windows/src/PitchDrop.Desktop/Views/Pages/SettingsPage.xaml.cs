using System.Windows.Controls;
using PitchDrop.Desktop.ViewModels;
using Wpf.Ui.Abstractions.Controls;

namespace PitchDrop.Desktop.Views.Pages;

/// <summary>
/// Vista placeholder de configuración de la aplicación.
/// </summary>
public partial class SettingsPage : Page, INavigableView<SettingsViewModel>
{
    /// <summary>
    /// ViewModel asociado a la vista de configuración.
    /// </summary>
    public SettingsViewModel ViewModel { get; }

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="SettingsPage"/>.
    /// </summary>
    public SettingsPage(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();
    }
}
