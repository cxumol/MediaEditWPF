using CommunityToolkit.Mvvm.Input;
using MediaEditWPF.Models;
using MediaEditWPF.Services;

namespace MediaEditWPF.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly SettingsService _settingsService;

    public ApplicationSettings Settings { get; }

    public SettingsViewModel(SettingsService settingsService, ApplicationSettings settings)
    {
        _settingsService = settingsService;
        Settings = settings;
    }

    [RelayCommand]
    private void SaveSettings()
    {
        _settingsService.Save(Settings);
        // TODO: log UI "Settings Saved" message 
    }
}