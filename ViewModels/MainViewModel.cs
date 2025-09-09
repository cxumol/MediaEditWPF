using System.Collections;
using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MediaEditWPF.Models;
using MediaEditWPF.Services;

namespace MediaEditWPF.ViewModels;


// ViewModelBase inhereted [ObservableObject]
public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _mainWindowTitle = "MediaEditWPF";

    // --- Services and Settings ---
    private readonly SettingsService _settingsService;
    private readonly ProcessExecutionService _processExecutionService;
    private readonly ApplicationSettings _settings;
    // --- ViewModels for different scenarios (Singleton pattern) ---
    public partial class ScenarioInfo : ObservableObject
    {
        [ObservableProperty]
        private bool _isActive;

        public string DisplayName { get; }
        public ViewModelBase ViewModelInstance { get; }
        public IRelayCommand SwitchCommand { get; }

        public ScenarioInfo(string displayName, ViewModelBase viewModelInstance, IRelayCommand switchCommand)
        {
            DisplayName = displayName;
            ViewModelInstance = viewModelInstance;
            SwitchCommand = switchCommand;
        }
    }
    public ObservableCollection<ScenarioInfo> Scenarios { get; } = new();
    private readonly LosslessCutViewModel _losslessCutViewModel;
    private readonly SettingsViewModel _settingsViewModel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveSegments))]
    private ViewModelBase? _currentScenarioViewModel;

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
    (CurrentScenarioViewModel as ISegmentProvider)?.Segments;

    public MainViewModel()
    {
        _settingsService = new SettingsService();
        _settings = _settingsService.Load();
        _processExecutionService = new ProcessExecutionService();

        PlayerViewModel = new PlayerViewModel();

        _losslessCutViewModel = new LosslessCutViewModel { Player = this.PlayerViewModel };
        _settingsViewModel = new SettingsViewModel(_settingsService, _settings);

        Scenarios.Add(new ScenarioInfo("Lossless Cut", _losslessCutViewModel, ShowLosslessCutViewCommand));
        Scenarios.Add(new ScenarioInfo("Settings", _settingsViewModel, ShowSettingsViewCommand));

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

        CurrentScenarioViewModel = _losslessCutViewModel; // default scenario
        ReviewMessages.Add("Application ready. Please drag and drop media files.");
    }

    private void UpdateGeneratedCommands()
    {
        // ReviewMessages += $"\nDEBUG: {CurrentScenarioViewModel}";
        if (CurrentScenarioViewModel is IScenarioViewModel scenario)
        {
            GeneratedCommands = scenario.GenerateCommands(MediaFiles, _settings);
        }
        else
        { // For scenarios like Settings that don't generate commands
            GeneratedCommands = "This view does not generate commands.";
        }
    }

    // --- Run command ---

    [ObservableProperty]
    private int _selectedTabIndex = 0; // 0=Review, 1=Command, 2=Logs

    [RelayCommand]
    private async Task Run() // It's async, keep the name for simple xaml binding
    {
        var commandsToRun = GeneratedCommands.Split(
            new[] { Environment.NewLine },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        ReviewMessages.Clear();
        if (!commandsToRun.Any())
        {
            ReviewMessages.Add("No commands to execute.");
            return;
        }

        ReviewMessages.Add($"Starting {commandsToRun.Length} tasks...");
        SelectedTabIndex = 2;

        // Create all task objects first and add them to the list
        var newTasks = new List<FfmpegTask>();
        foreach (var command in commandsToRun)
        {
            var task = new FfmpegTask { Command = command, Status = FfmpegTask.TaskStatus.Waiting };
            Tasks.Add(task);
            newTasks.Add(task);
        }

        foreach (var task in newTasks)
        {
            string executable, arguments;
            var command = task.Command.Trim();
            
            if (command.StartsWith("\"")) // Path with spaces
            {
                var endQuoteIndex = command.IndexOf('"', 1);
                if (endQuoteIndex == -1) { /* Handle error */ continue; }
                executable = command[1..endQuoteIndex];
                arguments = command[(endQuoteIndex + 1)..].TrimStart();
            }
            else // Simple path or command like cmd.exe
            {
                var firstSpaceIndex = command.IndexOf(' ');
                if (firstSpaceIndex == -1)
                {
                    executable = command;
                    arguments = string.Empty;
                }
                else
                {
                    executable = command[..firstSpaceIndex];
                    arguments = command[(firstSpaceIndex + 1)..];
                }
            }

            await _processExecutionService.ExecuteAsync(task, executable, arguments);
        }

        ReviewMessages.Add("All tasks completed.");
    }
    [RelayCommand]
    private void RemoveSelectedTasks(object? selectedItems)
    {
        if (selectedItems is not IList items) return;

        // Create a copy to avoid issues with modifying the collection while iterating
        var tasksToRemove = items.OfType<FfmpegTask>().ToList();

        foreach (var task in tasksToRemove)
        {
            Tasks.Remove(task);
        }
    }

    // --- Media Life Cycle ---

    /// <summary>
    /// Loads a list of media files dropped by the user.
    /// </summary>
    /// <param name="filePaths">An array of absolute file paths.</param>
    public async Task LoadMediaFilesAsync(string[] filePaths)
    {
        CurrentMediaFileIndex = -1; // trigger unload all
        await PlayerViewModel.UnloadMediaAsync(); // ensure unload completion before load new

        MediaFiles.Clear();
        foreach (var file in filePaths)
        {
            MediaFiles.Add(new MediaFile { FilePath = file });
        }
        CurrentMediaFileIndex = MediaFiles.Any() ? 0 : -1;
        // UI updates
        ReviewMessages.Clear();
        ReviewMessages.Add($"{filePaths.Length} file(s) loaded.");
        UpdateGeneratedCommands();
        UnloadAllMediaCommand.NotifyCanExecuteChanged();
    }

    partial void OnCurrentMediaFileIndexChanged(int value)
    {
        _ = UpdatePlayerMediaAsync(value);
    }
    private async Task UpdatePlayerMediaAsync(int newIndex)
    {
        if (newIndex >= 0 && newIndex < MediaFiles.Count)
        {
            var fileToLoad = MediaFiles[newIndex];
            await PlayerViewModel.LoadMediaAsync(fileToLoad.FilePath);
            MainWindowTitle = $"MediaEditWPF: {Path.GetFileName(fileToLoad.FilePath)}";
        }
        else
        { // unload if -1
            await PlayerViewModel.UnloadMediaAsync();
            MainWindowTitle = "MediaEditWPF";
        }
        UpdateGeneratedCommands();
    }

    // --- Scenario Switching ---

    partial void OnCurrentScenarioViewModelChanged(ViewModelBase? oldValue, ViewModelBase? newValue)
    {
        foreach (var scenario in Scenarios) scenario.IsActive = (scenario.ViewModelInstance == newValue);

        // Unsubscribe from the old ViewModel
        if (oldValue is IScenarioViewModel oldVm)
        {
            oldVm.ParametersChanged -= UpdateGeneratedCommands;
            oldVm.PauseRequested -= PlayerViewModel.Pause;
        }
        if (oldValue is LosslessCutViewModel oldLosslessVm) oldLosslessVm.SeekRequested -= PlayerViewModel.Seek;

        // Subscribe to the new ViewModel
        if (newValue is IScenarioViewModel newVm)
        {
            newVm.ParametersChanged += UpdateGeneratedCommands;
            newVm.PauseRequested += PlayerViewModel.Pause;
        }
        if (newValue is LosslessCutViewModel newLosslessVm) newLosslessVm.SeekRequested += PlayerViewModel.Seek;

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

    [RelayCommand(CanExecute = nameof(CanUnloadAllMedia))]
    private void UnloadAllMedia()
    {
        MediaFiles.Clear();
        CurrentMediaFileIndex = -1; // triggers OnCurrentMediaFileIndexChanged, calls PlayerViewModel.UnloadMedia()
        ReviewMessages.Clear();
        ReviewMessages.Add("All media files have been unloaded.");
        UnloadAllMediaCommand.NotifyCanExecuteChanged();
    }
    private bool CanUnloadAllMedia() => MediaFiles.Any();

    // --- Bottom TabControl ---
    public ObservableCollection<FfmpegTask> Tasks { get; } = new();

    [ObservableProperty]
    private FfmpegTask? _selectedTask;

    public ObservableCollection<string> ReviewMessages { get; } = new();

    [ObservableProperty]
    private string _generatedCommands = "No commands generated yet. Select a scenario and load files.";
}