using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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
    /// ViewModel compartido de playlists para el panel lateral derecho.
    /// </summary>
    public PlaylistsViewModel Playlists { get; }

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="PlayerPage"/>.
    /// </summary>
    public PlayerPage(PlayerViewModel viewModel, PlaylistsViewModel playlistsViewModel)
    {
        ViewModel = viewModel;
        Playlists = playlistsViewModel;
        DataContext = this;
        InitializeComponent();
    }

    private void WaveformBar_SeekStarted(object? sender, EventArgs e)
    {
        ViewModel.BeginSeekCommand.Execute(null);
    }

    private void WaveformBar_SeekCompleted(object? sender, double targetSeconds)
    {
        ViewModel.EndSeekCommand.Execute(targetSeconds);
    }

    private void PlayerScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        ForwardMouseWheelIfNotScrollable(PlayerScrollViewer, e);
    }

    private void PlaylistSidebarScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        ForwardMouseWheelIfNotScrollable(PlaylistSidebarScrollViewer, e);
    }

    private static void ForwardMouseWheelIfNotScrollable(ScrollViewer scrollViewer, MouseWheelEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        bool canScrollUp = e.Delta > 0 && scrollViewer.VerticalOffset > 0;
        bool canScrollDown = e.Delta < 0 && scrollViewer.VerticalOffset < scrollViewer.ScrollableHeight;

        if (scrollViewer.ScrollableHeight > 0 && (canScrollUp || canScrollDown))
        {
            return;
        }

        e.Handled = true;
        if (VisualTreeHelper.GetParent(scrollViewer) is UIElement parent)
        {
            var forwarded = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = scrollViewer
            };
            parent.RaiseEvent(forwarded);
        }
    }
}
