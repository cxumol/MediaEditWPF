using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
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

}