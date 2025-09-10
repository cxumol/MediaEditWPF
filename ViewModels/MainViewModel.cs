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
    [ObservableProperty] private string _mainWindowTitle = "MediaEditWPF";

    // --- Services and Settings ---
    public ApplicationSettings Settings => _settings; // Expose settings for binding in AI/SilenceCut views
    public ProcessExecutionService ProcessExecutionService => _processExecutionService; // Expose for SilenceCut view
    private readonly AIService _aiService;
    private readonly SettingsService _settingsService;
    private readonly ProcessExecutionService _processExecutionService;
    private readonly FfprobeService _ffprobeService;
    private readonly ApplicationSettings _settings;
    // --- ViewModels for different scenarios (Singleton pattern) ---
    public partial class ScenarioInfo : ObservableObject
    {
        [ObservableProperty]
        private bool _isActive;

        public string DisplayName { get; }
        public ViewModelBase ViewModelInstance { get; }

        public ScenarioInfo(string displayName, ViewModelBase viewModelInstance)
        {
            DisplayName = displayName;
            ViewModelInstance = viewModelInstance;
        }
    }
    public ObservableCollection<ScenarioInfo> Scenarios { get; } = new();
    private readonly LosslessCutViewModel _losslessCutViewModel;
    private readonly ConcatViewModel _concatViewModel;
    private readonly AIEditViewModel _aiEditViewModel;
    private readonly LoudnessNormViewModel _loudnessNormViewModel;
    private readonly RemuxDemuxViewModel _remuxDemuxViewModel;
    private readonly SilenceCutViewModel _silenceCutViewModel;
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
        _ffprobeService = new FfprobeService(_processExecutionService);
        _aiService = new AIService();

        PlayerViewModel = new PlayerViewModel();

        _losslessCutViewModel = new LosslessCutViewModel { Player = this.PlayerViewModel };
        _concatViewModel = new ConcatViewModel();
        _silenceCutViewModel = new SilenceCutViewModel(_settings, _processExecutionService, Tasks, () => SelectedTabIndex = 2);
        _loudnessNormViewModel = new LoudnessNormViewModel();
        _remuxDemuxViewModel = new RemuxDemuxViewModel();
        _aiEditViewModel = new AIEditViewModel(_aiService);
        _settingsViewModel = new SettingsViewModel(_settingsService, _settings);

        Scenarios.Add(new ScenarioInfo("Lossless Cut", _losslessCutViewModel));
        Scenarios.Add(new ScenarioInfo("Silence Cut", _silenceCutViewModel));
        Scenarios.Add(new ScenarioInfo("Loudness Norm", _loudnessNormViewModel));
        Scenarios.Add(new ScenarioInfo("Remux/Demux", _remuxDemuxViewModel));
        Scenarios.Add(new ScenarioInfo("Concat", _concatViewModel));
        Scenarios.Add(new ScenarioInfo("AI Edit", _aiEditViewModel));
        Scenarios.Add(new ScenarioInfo("Settings", _settingsViewModel));

        PlayerViewModel.PropertyChanged += (sender, args) =>
        {
            if (args.PropertyName == nameof(PlayerViewModel.Duration))
            {
                // Prioritize VLC's duration over ffprobe's
                if (CurrentMediaFileIndex >= 0 && CurrentMediaFileIndex < MediaFiles.Count)
                {
                    var currentFile = MediaFiles[CurrentMediaFileIndex];
                    var vlcDuration = TimeSpan.FromMilliseconds(PlayerViewModel.Duration);

                    // avoid excessive notifications.
                    if (Math.Abs((currentFile.Duration - vlcDuration).TotalMilliseconds) > 1000) currentFile.Duration = vlcDuration;
                }
            }
        };

        CurrentScenarioViewModel = _losslessCutViewModel; // default scenario
        ReviewMessages.Add("Application ready. Please drag and drop media files.");
    }

    public void UpdateGeneratedCommands()
    {
        ReviewMessages.Clear();
        if (CurrentScenarioViewModel is IScenarioViewModel scenario)
        {
            GeneratedCommands = scenario.GenerateCommands(MediaFiles, _settings);
        }
        else
        { // For scenarios like Settings that don't generate commands
            GeneratedCommands = "This view does not generate commands.";
        }
        CheckMediaCompatibility();
        if (!ReviewMessages.Any())
        {
            if (MediaFiles.Any())
            {
                ReviewMessages.Add($"Ready. {MediaFiles.Count} file(s) loaded. Current scenario: {CurrentScenarioViewModel?.GetType().Name.Replace("ViewModel", "") ?? "N/A"}.");
            }
            else
            {
                ReviewMessages.Add("Application ready. Please drag and drop media files.");
            }
        }
    }

    private void CheckMediaCompatibility()
    {
        if (!MediaFiles.Any()) return;

        if (CurrentScenarioViewModel is ConcatViewModel)
        {
            if (MediaFiles.Count < 2)
            {
                ReviewMessages.Add("INFO: Add at least one more file to concatenate.");
            }
            else
            {
                var firstFileMeta = MediaFiles.First().Metadata;
                if (firstFileMeta == null)
                {
                    ReviewMessages.Add("WARNING: Could not read metadata for the first file. Compatibility check skipped.");
                    return;
                }
                
                var warnings = new List<string>();
                for (int i = 1; i < MediaFiles.Count; i++)
                {
                    var currentMeta = MediaFiles[i].Metadata;
                    if (currentMeta == null)
                    {
                        warnings.Add($"Could not read metadata for {Path.GetFileName(MediaFiles[i].FilePath)}.");
                        continue;
                    }

                    if (currentMeta.Resolution != firstFileMeta.Resolution)
                        warnings.Add($"Resolution mismatch: '{Path.GetFileName(MediaFiles[i].FilePath)}' ({currentMeta.Resolution}) differs from first file ({firstFileMeta.Resolution}).");
                    if (currentMeta.FrameRate != firstFileMeta.FrameRate)
                        warnings.Add($"Frame rate mismatch: '{Path.GetFileName(MediaFiles[i].FilePath)}' ({currentMeta.FrameRate}) differs from first file ({firstFileMeta.FrameRate}).");
                    if (currentMeta.AudioChannels != firstFileMeta.AudioChannels)
                        warnings.Add($"Audio channels mismatch: '{Path.GetFileName(MediaFiles[i].FilePath)}' ({currentMeta.AudioChannels}) differs from first file ({firstFileMeta.AudioChannels}).");
                }
                
                if (warnings.Any())
                {
                    ReviewMessages.Add("WARNING: Potential issues found for concatenation. Results may be unexpected.");
                    foreach (var warning in warnings) ReviewMessages.Add($"- {warning}");
                    ReviewMessages.Add("Consider using the 'Concat Protocol (.ts)' method as it is more robust against these differences.");
                }
                else
                {
                    ReviewMessages.Add("SUCCESS: All media files appear to be compatible for concatenation.");
                }
            }
        }
    }

    // --- Run command ---

    [ObservableProperty]
    private int _selectedTabIndex = 0; // 0=Review, 1=Command, 2=Logs

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task RunAsync(CancellationToken cancellationToken)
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
            if (cancellationToken.IsCancellationRequested)
            {
                task.Status = FfmpegTask.TaskStatus.Canceled;
                task.LogOutput += "--- CANCELLATION REQUESTED BEFORE START ---";
                continue;
            }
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

            await _processExecutionService.ExecuteAsync(task, executable, arguments, cancellationToken);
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
            var mediaFile = new MediaFile { FilePath = file };

            var probeTask = new FfmpegTask { Command = $"ffprobe analysis for {Path.GetFileName(file)}" };
            Tasks.Add(probeTask);
            SelectedTask = probeTask; // Auto-select to show logs
            SelectedTabIndex = 2; // Switch to logs view
            var (metadata, streams) = await _ffprobeService.GetMediaDetailsAsync(_settings.FfprobePath, file);

            mediaFile.Metadata = metadata;
            mediaFile.Streams = streams;
            // if (MediaFiles.Count == 0) _remuxDemuxViewModel.UpdateMediaStreams(streams);
            MediaFiles.Add(mediaFile);
        }
        CurrentMediaFileIndex = MediaFiles.Any() ? 0 : -1;
        // UI updates
        UpdateGeneratedCommands();
        UnloadAllMediaCommand.NotifyCanExecuteChanged();
    }

    partial void OnCurrentMediaFileIndexChanged(int value)
    {
        _ = UpdatePlayerMediaAsync(value);
    }
    private async Task UpdatePlayerMediaAsync(int newIndex)
    {
        MediaFile? fileToLoad = null;
        if (newIndex >= 0 && newIndex < MediaFiles.Count)
        {
            fileToLoad = MediaFiles[newIndex];
            await PlayerViewModel.LoadMediaAsync(fileToLoad.FilePath);
            MainWindowTitle = $"MediaEditWPF: {Path.GetFileName(fileToLoad.FilePath)}";
        }
        else
        { // unload if -1
            await PlayerViewModel.UnloadMediaAsync();
            MainWindowTitle = "MediaEditWPF";
        }

        if (CurrentScenarioViewModel is IActiveMediaDependent dependentVm) dependentVm.SetActiveMediaFile(fileToLoad);
        if (CurrentScenarioViewModel is RemuxDemuxViewModel rdvm) rdvm.UpdateMediaStreams(fileToLoad?.Streams ?? new ObservableCollection<StreamInfo>());
        UpdateGeneratedCommands();
    }

    // --- Scenario Switching ---

    public bool IsPlayerVisible => CurrentScenarioViewModel is not ConcatViewModel;
    public bool IsMediaReorderListVisible => CurrentScenarioViewModel is ConcatViewModel;
    partial void OnCurrentScenarioViewModelChanged(ViewModelBase? oldValue, ViewModelBase? newValue)
    {
        foreach (var scenario in Scenarios) scenario.IsActive = (scenario.ViewModelInstance == newValue);

        OnPropertyChanged(nameof(IsPlayerVisible));
        OnPropertyChanged(nameof(IsMediaReorderListVisible));
        OnPropertyChanged(nameof(ActiveSegments));

        // Unsubscribe from the old ViewModel
        if (oldValue is IScenarioViewModel oldVm)
        {
            oldVm.ParametersChanged -= UpdateGeneratedCommands;
            oldVm.PauseRequested -= PlayerViewModel.Pause;
            oldVm.ReviewMessageRequested -= OnReviewMessageRequested;
        }
        if (oldValue is LosslessCutViewModel oldLosslessVm) oldLosslessVm.SeekRequested -= PlayerViewModel.Seek;
        if (oldValue is SilenceCutViewModel oldSCVm) oldSCVm.SeekRequested -= PlayerViewModel.Seek;

        // Subscribe to the new ViewModel
        if (newValue is IScenarioViewModel newVm)
        {
            newVm.ParametersChanged += UpdateGeneratedCommands;
            newVm.PauseRequested += PlayerViewModel.Pause;
            newVm.ReviewMessageRequested += OnReviewMessageRequested;
        }
        if (newValue is LosslessCutViewModel newLosslessVm) newLosslessVm.SeekRequested += PlayerViewModel.Seek;
        if (newValue is SilenceCutViewModel newSCVm) newSCVm.SeekRequested += PlayerViewModel.Seek;

        var currentFile = (CurrentMediaFileIndex >= 0 && CurrentMediaFileIndex < MediaFiles.Count)
            ? MediaFiles[CurrentMediaFileIndex]
            : null;
        if (newValue is IActiveMediaDependent dependentVm) dependentVm.SetActiveMediaFile(currentFile);
         if (newValue is RemuxDemuxViewModel rdvm) rdvm.UpdateMediaStreams(currentFile?.Streams ?? new ObservableCollection<StreamInfo>());

        UpdateGeneratedCommands();
    }

    [RelayCommand]
    private void SwitchScenario(ViewModelBase? targetViewModel)
    {
        if (targetViewModel != null) CurrentScenarioViewModel = targetViewModel;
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

    [ObservableProperty] private FfmpegTask? _selectedTask;
    

    public ObservableCollection<string> ReviewMessages { get; } = new();
    private void OnReviewMessageRequested(object sender, IEnumerable<string> messages)
    {
        ReviewMessages.Clear();
        foreach (var message in messages) ReviewMessages.Add(message);
        SelectedTabIndex = 0; // Switch to Review tab
    }

    [ObservableProperty]
    private string _generatedCommands = "No commands generated yet. Select a scenario and load files.";
}