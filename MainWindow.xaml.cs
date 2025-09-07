using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MediaEditWPF.ViewModels;
using System.Windows.Shapes;
using MediaEditWPF.Models;


namespace MediaEditWPF;

public partial class MainWindow : Window
{
    private bool _isDraggingHandle = false;
    private CutSegment? _draggedSegment;
    private string? _draggedHandleType;

    public MainWindow()
    {
        InitializeComponent();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(new ConsoleTraceListener());
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        DataContext = new MainViewModel();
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
        if (DataContext is MainViewModel vm)
        {
            vm.PlayerViewModel.IsUserDraggingSlider = true;
        }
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
        if (DataContext is not MainViewModel vm || vm.PlayerViewModel.Duration == 0)
        {
            return TimeSpan.Zero;
        }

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
            // Always seek on single click
            vm.PlayerViewModel.Seek(clickedTime);
        }
        else if (e.ClickCount == 2)
        {
            if (vm.CurrentScenarioViewModel is LosslessCutViewModel losslessCutVm)
            {
                // Let the ViewModel handle the logic of adding a new segment
                losslessCutVm.AddSegmentAt(clickedTime);
            }
        }
    }
    private void Handle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Rectangle handle && handle.DataContext is CutSegment segment)
        {
            _isDraggingHandle = true;
            _draggedSegment = segment;
            _draggedHandleType = handle.Tag as string;

            // Make this the active segment
            if (DataContext is MainViewModel { CurrentScenarioViewModel: LosslessCutViewModel lcvm })
            {
                lcvm.SelectedSegment = segment;
            }

            handle.CaptureMouse();
            e.Handled = true; // Prevent TimelineGrid's click event
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_isDraggingHandle && _draggedSegment != null && DataContext is MainViewModel vm)
        {
            var newTime = GetTimeFromPosition(e.GetPosition(TimelineGrid), TimelineGrid);

            // Update segment and seek player
            if (_draggedHandleType == "Start" && newTime < _draggedSegment.EndTime)
            {
                _draggedSegment.StartTime = newTime;
                vm.PlayerViewModel.Seek(newTime);
            }
            else if (_draggedHandleType == "End" && newTime > _draggedSegment.StartTime)
            {
                _draggedSegment.EndTime = newTime;
                vm.PlayerViewModel.Seek(newTime);
            }
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_isDraggingHandle)
        {
            _isDraggingHandle = false;
            _draggedSegment = null;
            _draggedHandleType = null;
            Mouse.Capture(null);
        }
    }
}