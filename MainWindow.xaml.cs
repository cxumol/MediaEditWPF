using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MediaEditWPF.ViewModels;
using MediaEditWPF.Models;
using MediaEditWPF.Utils;

namespace MediaEditWPF;

public partial class MainWindow : Window
{
    private Point? _dragStartPoint;

    public MainWindow()
    {
        InitializeComponent();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(new ConsoleTraceListener());
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        DataContext = new MainViewModel();
    }
    private void ListViewItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
    }

    private async void Grid_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && DataContext is MainViewModel vm)
            {
                await vm.LoadMediaFilesAsync(files);
            }
        }
    }

    private void MainSlider_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.PlayerViewModel.IsUserDraggingSlider = true;
    }

    private void MainSlider_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (DataContext is MainViewModel vm && sender is Slider slider)
        {
            vm.PlayerViewModel.Seek(TimeSpan.FromMilliseconds(slider.Value));
            vm.PlayerViewModel.IsUserDraggingSlider = false;
        }
    }

    private TimeSpan GetTimeFromPosition(Point position, FrameworkElement container)
    {
        if (DataContext is not MainViewModel vm || vm.PlayerViewModel.Duration == 0) return TimeSpan.Zero;

        double progressRatio = Math.Clamp(position.X / container.ActualWidth, 0.0, 1.0);
        long targetMilliseconds = (long)(vm.PlayerViewModel.Duration * progressRatio);
        return TimeSpan.FromMilliseconds(targetMilliseconds);
    }

    private void TimelineGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Grid grid || DataContext is not MainViewModel vm) return;

        var clickedTime = GetTimeFromPosition(e.GetPosition(grid), grid);

        if (e.ClickCount == 1)
        {
            vm.PlayerViewModel.Seek(clickedTime);
        }
        else if (e.ClickCount == 2)
        {
            if (vm.CurrentScenarioViewModel is ITimelineInteractive timelineVm) timelineVm.AddSegmentAt(clickedTime);
        }
    }

    private void Handle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement handle &&
            handle.DataContext is CutSegment segment &&
            DataContext is MainViewModel { CurrentScenarioViewModel: ITimelineInteractive timelineVm })
        {
            timelineVm.StartSegmentDrag(segment, handle.Tag as string); // Notify VM
            handle.CaptureMouse();
            e.Handled = true; // Prevent TimelineGrid's click event
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        // Timeline Drag-Drop
        if (e.LeftButton == MouseButtonState.Pressed &&
            DataContext is MainViewModel { CurrentScenarioViewModel: ITimelineInteractive timelineVm } &&
            timelineVm.IsDraggingSegment)
        {
            var newTime = GetTimeFromPosition(e.GetPosition(TimelineGrid), TimelineGrid);
            timelineVm.UpdateSegmentDrag(newTime); // Notify VM of position change
        }
        // ListView Drag-Drop
        if (e.LeftButton == MouseButtonState.Pressed && _dragStartPoint.HasValue)
        {
            Point position = e.GetPosition(null);
            if (Math.Abs(position.X - _dragStartPoint.Value.X) > SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(position.Y - _dragStartPoint.Value.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                if (e.OriginalSource is DependencyObject source && 
                    VisualTreeHelpers.FindAncestor<ListViewItem>(source) is ListViewItem listViewItem &&
                    DataContext is MainViewModel vm)
                {
                    DragDrop.DoDragDrop(listViewItem, listViewItem.DataContext, DragDropEffects.Move);
                }
            }
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (DataContext is MainViewModel { CurrentScenarioViewModel: ITimelineInteractive timelineVm } &&
            timelineVm.IsDraggingSegment)
        {
            timelineVm.EndSegmentDrag(); // Notify VM
            Mouse.Capture(null); // Release mouse capture from the window
        }
    }

    private void ListViewItem_Drop(object sender, DragEventArgs e)
    {
        if (sender is ListViewItem droppedOnItem)
        {
            var sourceItem = e.Data.GetData(typeof(MediaFile)) as MediaFile;
            var targetItem = droppedOnItem.DataContext as MediaFile;

            if (sourceItem != null && targetItem != null && DataContext is MainViewModel vm)
            {
                int sourceIndex = vm.MediaFiles.IndexOf(sourceItem);
                int targetIndex = vm.MediaFiles.IndexOf(targetItem);

                if (sourceIndex != -1 && targetIndex != -1 && sourceIndex != targetIndex)
                {
                    vm.MediaFiles.Move(sourceIndex, targetIndex);
                    // After reordering, the commands need to be updated
                    vm.UpdateGeneratedCommands();
                }
            }
        }
    }
}