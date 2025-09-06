using System.Diagnostics;
using System.Windows;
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

}