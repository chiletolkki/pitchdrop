using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using PitchDrop.Desktop.ViewModels;
using Wpf.Ui.Abstractions.Controls;

namespace PitchDrop.Desktop.Views.Pages;

/// <summary>
/// Vista principal del reproductor de audio local con controles DSP en tiempo real.
/// </summary>
public partial class PlayerPage : Page, INavigableView<PlayerViewModel>
{
    /// <summary>
    /// ViewModel asociado a la vista del reproductor.
    /// </summary>
    public PlayerViewModel ViewModel { get; }

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="PlayerPage"/>.
    /// </summary>
    public PlayerPage(PlayerViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();

        // IsMoveToPointEnabled="True" marca PreviewMouseLeftButtonDown como Handled antes de los handlers XAML.
        SeekSlider.AddHandler(
            UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(SeekSlider_PreviewMouseLeftButtonDown),
            handledEventsToo: true);

        SeekSlider.AddHandler(
            UIElement.PreviewMouseLeftButtonUpEvent,
            new MouseButtonEventHandler(SeekSlider_PreviewMouseLeftButtonUp),
            handledEventsToo: true);

        SeekSlider.AddHandler(
            Thumb.DragStartedEvent,
            new DragStartedEventHandler(SeekSlider_DragStarted),
            handledEventsToo: true);

        SeekSlider.AddHandler(
            Thumb.DragCompletedEvent,
            new DragCompletedEventHandler(SeekSlider_DragCompleted),
            handledEventsToo: true);
    }

    private void SeekSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ViewModel.BeginSeekCommand.Execute(null);
    }

    private void SeekSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        ViewModel.EndSeekCommand.Execute(SeekSlider.Value);
    }

    private void SeekSlider_DragStarted(object sender, DragStartedEventArgs e)
    {
        ViewModel.BeginSeekCommand.Execute(null);
    }

    private void SeekSlider_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        ViewModel.EndSeekCommand.Execute(SeekSlider.Value);
    }
}
