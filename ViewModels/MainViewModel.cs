using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MediaEditWPF.Models;
using MediaEditWPF.Services;

namespace MediaEditWPF.ViewModels;


// ViewModelBase inhereted [ObservableObject]
public partial class MainViewModel : ViewModelBase
{
    public string TestMessage { get; set; } = "DataContext is working!";
    // --- ViewModels for different scenarios (Singleton pattern) ---
    private readonly LosslessCutViewModel _losslessCutViewModel;
    private readonly SettingsViewModel _settingsViewModel;

    private readonly FfmpegService _ffmpegService;

    /// <summary>
    /// The currently active scenario ViewModel, bound to the ContentControl in the right panel.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveSegments))] // To notify ActiveSegments has changed
    private ViewModelBase? _currentScenarioViewModel;

    /// <summary>
    /// The ViewModel that controls the media player.
    /// </summary>
    public PlayerViewModel PlayerViewModel { get; }

    // --- Media File Management ---
    public ObservableCollection<MediaFile> MediaFiles { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextFileCommand))]
    [NotifyCanExecuteChangedFor(nameof(PrevFileCommand))]
    [NotifyPropertyChangedFor(nameof(CurrentMediaFileIndexForDisplay))]
    private int _currentMediaFileIndex = -1; // -1 means no file is loaded/selected

    /// <summary>
    /// A display string for the current file index, e.g., "1 / 5".
    /// </summary>
    public string CurrentMediaFileIndexForDisplay => MediaFiles.Any()
        ? $"{CurrentMediaFileIndex + 1} / {MediaFiles.Count}"
        : "No file loaded";

    // --- CutSegment ---

    /// <summary>
    /// Exposes the segments of the active scenario if it supports them.
    /// Used for binding the timeline overlay in the View.
    /// </summary>
    public ObservableCollection<CutSegment>? ActiveSegments =>
    (CurrentScenarioViewModel as LosslessCutViewModel)?.Segments;

    public MainViewModel()
    {
        // init services
        _ffmpegService = new FfmpegService();
        // Instantiate all scenario ViewModels once
        _losslessCutViewModel = new LosslessCutViewModel();
        _settingsViewModel = new SettingsViewModel();


        // Instantiate the player ViewModel
        PlayerViewModel = new PlayerViewModel();
        PlayerViewModel.PropertyChanged += (sender, args) =>
        {
            if (args.PropertyName == nameof(PlayerViewModel.Duration))
            {
                if (CurrentScenarioViewModel is LosslessCutViewModel vm)
                {
                    vm.UpdateAllSegmentsDuration(PlayerViewModel.Duration);
                }
            }
        };

        // Set the default scenario on startup
        CurrentScenarioViewModel = _losslessCutViewModel;
        // UpdateGeneratedCommands(); // The OnCurrentScenarioViewModelChanged handler will now manage subscriptions.
    }

    private void UpdateGeneratedCommands()
    {
        ReviewMessages += $"\nDEBUG: {CurrentScenarioViewModel}";
        if (CurrentScenarioViewModel is IScenarioViewModel scenario)
        {
            GeneratedCommands = scenario.GenerateCommands(MediaFiles);
        }
        else
        {
            // For scenarios like Settings that don't generate commands
            GeneratedCommands = "This view does not generate commands.";
        }
    }

    /// <summary>
    /// Loads a list of media files dropped by the user.
    /// </summary>
    /// <param name="filePaths">An array of absolute file paths.</param>
    public void LoadMediaFiles(string[] filePaths)
    {
        MediaFiles.Clear();
        foreach (var file in filePaths)
        {
            // In a real scenario, you might use ffprobe here to get duration
            MediaFiles.Add(new MediaFile { FilePath = file });
        }

        if (MediaFiles.Any())
        {
            CurrentMediaFileIndex = 0; // Load the first file
        }
        else
        {
            CurrentMediaFileIndex = -1; // No files loaded
        }
        UpdateGeneratedCommands();
    }

    /// <summary>
    /// This method is auto-called by the CommunityToolkit when CurrentMediaFileIndex changes.
    /// </summary>
    partial void OnCurrentMediaFileIndexChanged(int value)
    {
        if (value >= 0 && value < MediaFiles.Count)
        {
            var fileToLoad = MediaFiles[value];
            PlayerViewModel.LoadMedia(fileToLoad.FilePath);
        }
        else
        {
            PlayerViewModel.UnloadMedia();
        }
        UpdateGeneratedCommands();
    }

    // --- Scenario Switching ---

    partial void OnCurrentScenarioViewModelChanged(ViewModelBase? oldValue, ViewModelBase? newValue)
    {
        // Unsubscribe from the old ViewModel
        if (oldValue is IScenarioViewModel oldVm)
        {
            oldVm.ParametersChanged -= UpdateGeneratedCommands;
        }
        if (oldValue is LosslessCutViewModel oldLosslessVm)
        {
            oldLosslessVm.SeekRequested -= PlayerViewModel.Seek;
        }

        // Subscribe to the new ViewModel
        if (newValue is IScenarioViewModel newVm)
        {
            newVm.ParametersChanged += UpdateGeneratedCommands;
        }
        if (newValue is LosslessCutViewModel newLosslessVm)
        {
            newLosslessVm.SeekRequested += PlayerViewModel.Seek;
        }

        UpdateGeneratedCommands();
    }

    [RelayCommand]
    private void ShowLosslessCutView()
    {
        CurrentScenarioViewModel = _losslessCutViewModel;
    }

    [RelayCommand]
    private void ShowSettingsView()
    {
        CurrentScenarioViewModel = _settingsViewModel;
    }

    // --- Commands for Media Pager ---

    [RelayCommand(CanExecute = nameof(CanGoPrev))]
    private void PrevFile()
    {
        CurrentMediaFileIndex--;
    }
    private bool CanGoPrev() => CurrentMediaFileIndex > 0;

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void NextFile()
    {
        CurrentMediaFileIndex++;
    }
    private bool CanGoNext() => CurrentMediaFileIndex < MediaFiles.Count - 1;

    // --- Bottom TabControl ---
    public ObservableCollection<FfmpegTask> Tasks { get; } = new();

    [ObservableProperty]
    private FfmpegTask? _selectedTask;

    [ObservableProperty]
    private string _reviewMessages = "Application ready. Please drag and drop media files.";

    [ObservableProperty]
    private string _generatedCommands = "No commands generated yet. Select a scenario and load files.";

    // --- Run command ---

    [RelayCommand]
    private async Task Run() // It's async, keep the name for simple xaml binding
    {
        var commandsToRun = GeneratedCommands.Split(
            new[] { Environment.NewLine },
            StringSplitOptions.RemoveEmptyEntries);

        if (!commandsToRun.Any())
        {
            ReviewMessages = "No commands to execute.";
            return;
        }

        ReviewMessages = $"Starting {commandsToRun.Length} tasks...";

        // Create all task objects first and add them to the list
        var newTasks = new List<FfmpegTask>();
        foreach (var command in commandsToRun)
        {
            var task = new FfmpegTask
            {
                Command = command,
                Status = FfmpegTask.TaskStatus.Waiting
            };
            Tasks.Add(task);
            newTasks.Add(task);
        }

        // Execute tasks serially
        foreach (var task in newTasks)
        {
            await _ffmpegService.ExecuteAsync(task);
        }

        ReviewMessages = "All tasks completed.";
    }
}