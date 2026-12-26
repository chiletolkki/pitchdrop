using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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

    private void SettingsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        bool canScrollUp = e.Delta > 0 && SettingsScrollViewer.VerticalOffset > 0;
        bool canScrollDown = e.Delta < 0 && SettingsScrollViewer.VerticalOffset < SettingsScrollViewer.ScrollableHeight;

        if (SettingsScrollViewer.ScrollableHeight > 0 && (canScrollUp || canScrollDown))
        {
            return;
        }

        e.Handled = true;
        if (VisualTreeHelper.GetParent(SettingsScrollViewer) is UIElement parent)
        {
            var forwarded = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = SettingsScrollViewer
            };
            parent.RaiseEvent(forwarded);
        }
    }
}
