using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MediaEditWPF.ViewModels;


namespace MediaEditWPF;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(new ConsoleTraceListener());
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        DataContext = new MainViewModel();
    }

    private void Grid_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && DataContext is MainViewModel vm)
            {
                vm.LoadMediaFiles(files);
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

private void TimelineGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
{
    if (sender is not Grid grid || DataContext is not MainViewModel vm || vm.PlayerViewModel.Duration == 0)
    {
        return;
    }

    // Calculate the position of the click as a percentage of the grid's width
    double clickPosition = e.GetPosition(grid).X;
    double gridWidth = grid.ActualWidth;
    double progressRatio = clickPosition / gridWidth;

    // Ensure the ratio is within bounds [0, 1]
    progressRatio = Math.Clamp(progressRatio, 0.0, 1.0);

    // Calculate the target time
    long targetMilliseconds = (long)(vm.PlayerViewModel.Duration * progressRatio);
    var targetTime = TimeSpan.FromMilliseconds(targetMilliseconds);

    if (e.ClickCount == 1)
    { // Single-click: Command the player to seek
        vm.PlayerViewModel.Seek(targetTime);
    }
    else if (e.ClickCount == 2)
    { // Double-click: Update the nearest segment handle in the ViewModel
        if (vm.CurrentScenarioViewModel is LosslessCutViewModel losslessCutVm)
        {
            losslessCutVm.UpdateNearestSegmentHandle(targetTime);
        }
    }
}
}