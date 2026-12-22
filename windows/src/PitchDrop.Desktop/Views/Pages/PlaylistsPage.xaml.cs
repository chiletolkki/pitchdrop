using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PitchDrop.Desktop.ViewModels;
using Wpf.Ui.Abstractions.Controls;

namespace PitchDrop.Desktop.Views.Pages;

/// <summary>
/// Vista para gestionar playlists, agregar archivos por diálogo o Drag &amp; Drop y reproducción continua.
/// </summary>
public partial class PlaylistsPage : Page, INavigableView<PlaylistsViewModel>
{
    private const string TrackDragFormat = "PitchDrop.PlaylistTrackItem";

    private static readonly HashSet<string> SupportedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".m4a", ".wav", ".aac", ".wma", ".flac", ".ogg"
    };

    private Point? _dragStartPoint;
    private PlaylistTrackListItem? _draggedTrackItem;
    private Border? _activeDropIndicator;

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

        if (e.Data.GetDataPresent(TrackDragFormat))
        {
            SetActiveDropIndicator(null);
            return;
        }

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
        if (e.Data.GetDataPresent(TrackDragFormat))
        {
            ViewModel.IsDragOver = false;
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            return;
        }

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

    private void TracksScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        ForwardMouseWheelIfNotScrollable(TracksScrollViewer, TracksScrollViewer, e);
    }

    private void PlaylistsListBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ListBox listBox)
        {
            return;
        }

        ScrollViewer? innerScrollViewer = FindVisualChild<ScrollViewer>(listBox);
        if (innerScrollViewer is not null)
        {
            ForwardMouseWheelIfNotScrollable(innerScrollViewer, listBox, e);
        }
    }

    private static void ForwardMouseWheelIfNotScrollable(
        ScrollViewer scrollViewer,
        UIElement eventSource,
        MouseWheelEventArgs e)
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
        if (VisualTreeHelper.GetParent(eventSource) is UIElement parent)
        {
            var forwarded = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = eventSource
            };
            parent.RaiseEvent(forwarded);
        }
    }

    private void TrackItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject))
        {
            _dragStartPoint = null;
            _draggedTrackItem = null;
            return;
        }

        _dragStartPoint = e.GetPosition(null);
        _draggedTrackItem = (sender as FrameworkElement)?.DataContext as PlaylistTrackListItem;
    }

    private void TrackItem_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _dragStartPoint = null;
            _draggedTrackItem = null;
            return;
        }

        if (_dragStartPoint is null || _draggedTrackItem is null || sender is not FrameworkElement element)
        {
            return;
        }

        Vector diff = e.GetPosition(null) - _dragStartPoint.Value;
        if (Math.Abs(diff.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(diff.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        PlaylistTrackListItem dragged = _draggedTrackItem;
        _dragStartPoint = null;
        element.Opacity = 0.5;

        try
        {
            DragDrop.DoDragDrop(element, new DataObject(TrackDragFormat, dragged), DragDropEffects.Move);
        }
        finally
        {
            element.Opacity = 1.0;
            _draggedTrackItem = null;
            SetActiveDropIndicator(null);
        }
    }

    private void TrackItem_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(TrackDragFormat))
        {
            return;
        }

        e.Effects = DragDropEffects.Move;
        e.Handled = true;

        if (sender is FrameworkElement container)
        {
            bool insertAfter = e.GetPosition(container).Y > container.ActualHeight / 2.0;
            Border? indicator = container.FindName(insertAfter ? "BottomDropIndicator" : "TopDropIndicator") as Border;
            SetActiveDropIndicator(indicator);

            AutoScrollDuringDrag(e);
        }
    }

    private void TrackItem_DragLeave(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(TrackDragFormat) || sender is not FrameworkElement container)
        {
            return;
        }

        Border? top = container.FindName("TopDropIndicator") as Border;
        Border? bottom = container.FindName("BottomDropIndicator") as Border;
        if (ReferenceEquals(_activeDropIndicator, top) || ReferenceEquals(_activeDropIndicator, bottom))
        {
            SetActiveDropIndicator(null);
        }
    }

    private void TrackItem_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(TrackDragFormat))
        {
            return;
        }

        SetActiveDropIndicator(null);
        e.Handled = true;

        if (e.Data.GetData(TrackDragFormat) is not PlaylistTrackListItem sourceItem
            || sender is not FrameworkElement container
            || container.DataContext is not PlaylistTrackListItem targetItem
            || ReferenceEquals(sourceItem, targetItem))
        {
            return;
        }

        int oldIndex = ViewModel.SelectedTracks.IndexOf(sourceItem);
        int targetRowIndex = ViewModel.SelectedTracks.IndexOf(targetItem);
        if (oldIndex < 0 || targetRowIndex < 0)
        {
            return;
        }

        bool insertAfter = e.GetPosition(container).Y > container.ActualHeight / 2.0;
        int rawInsertIndex = insertAfter ? targetRowIndex + 1 : targetRowIndex;
        int newIndex = oldIndex < rawInsertIndex ? rawInsertIndex - 1 : rawInsertIndex;

        if (newIndex != oldIndex)
        {
            _ = ViewModel.MoveTrackToIndexAsync(sourceItem, newIndex);
        }
    }

    private void AutoScrollDuringDrag(DragEventArgs e)
    {
        ScrollViewer? scrollViewer = TracksScrollViewer.ScrollableHeight > 0
            ? TracksScrollViewer
            : FindScrollableAncestor(TracksScrollViewer);

        if (scrollViewer is null || scrollViewer.ScrollableHeight <= 0)
        {
            return;
        }

        const double edgeThreshold = 40.0;
        const double scrollStep = 24.0;
        double pointerY = e.GetPosition(scrollViewer).Y;

        if (pointerY < edgeThreshold)
        {
            scrollViewer.ScrollToVerticalOffset(Math.Max(0, scrollViewer.VerticalOffset - scrollStep));
        }
        else if (pointerY > scrollViewer.ActualHeight - edgeThreshold)
        {
            scrollViewer.ScrollToVerticalOffset(
                Math.Min(scrollViewer.ScrollableHeight, scrollViewer.VerticalOffset + scrollStep));
        }
    }

    private void SetActiveDropIndicator(Border? indicator)
    {
        if (ReferenceEquals(_activeDropIndicator, indicator))
        {
            return;
        }

        if (_activeDropIndicator is not null)
        {
            _activeDropIndicator.Visibility = Visibility.Collapsed;
        }

        _activeDropIndicator = indicator;
        if (_activeDropIndicator is not null)
        {
            _activeDropIndicator.Visibility = Visibility.Visible;
        }
    }

    private static bool IsInsideButton(DependencyObject? element)
    {
        DependencyObject? current = element;
        while (current is not null)
        {
            if (current is ButtonBase)
            {
                return true;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private static ScrollViewer? FindScrollableAncestor(DependencyObject? element)
    {
        DependencyObject? current = VisualTreeHelper.GetParent(element);
        while (current is not null)
        {
            if (current is ScrollViewer sv && sv.ScrollableHeight > 0)
            {
                return sv;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed)
            {
                return typed;
            }

            T? result = FindVisualChild<T>(child);
            if (result is not null)
            {
                return result;
            }
        }

        return null;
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
