using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibVLCSharp.Shared;
using Microsoft.VisualBasic;

namespace MediaEditWPF.ViewModels;

public partial class PlayerViewModel : ViewModelBase, IDisposable
{
    private readonly LibVLC _libVLC;
    private MediaPlayer _mediaPlayer;
    private Media? _media;
    public bool IsUserDraggingSlider { get; set; } = false;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayPauseCommand))]
    private bool _isMediaLoaded;

    [ObservableProperty]
    private long _time;

    [ObservableProperty]
    private string _formattedTime = "00:00:00.000";
    partial void OnTimeChanged(long value)
    {
        FormattedTime = TimeSpan.FromMilliseconds(value).ToString(@"hh\:mm\:ss\.fff");
    }

    [ObservableProperty]
    private long _duration; 
    [ObservableProperty]
    private string _formattedDuration  = "00:00:00.000";
    partial void OnDurationChanged(long value)
    {
        FormattedDuration = TimeSpan.FromMilliseconds(value).ToString(@"hh\:mm\:ss\.fff");
    }
    
    [ObservableProperty]
    private bool _isPlaying;

    public MediaPlayer MediaPlayer => _mediaPlayer;

    public PlayerViewModel()
    {
        _libVLC = new LibVLC();
        _mediaPlayer = new MediaPlayer(_libVLC);
        RegisterEvents(); 
    }
    
    public async Task LoadMediaAsync(string filePath)
    {
        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            _media = new Media(_libVLC, new Uri(filePath));
            _mediaPlayer.Media = _media;
            IsMediaLoaded = true;
            _mediaPlayer.Play();
        });
    }
    public void LoadMedia(string filePath) { /* Moved to LoadMediaAsync */ }
    public async Task UnloadMediaAsync()
    {
        if (!IsMediaLoaded) return;
        if (_mediaPlayer.IsPlaying)
        {
            await Task.Run(() => _mediaPlayer.Stop());
        }
        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            _mediaPlayer.Media = null;
            _media?.Dispose();
            _media = null;
            IsMediaLoaded = false;
            Time = 0;
            Duration = 0;
            IsPlaying = false;
        });
    }
    public void UnloadMedia() { /* Moved to UnloadMediaAsync */ }

    public void Seek(TimeSpan time)
    {
        if (IsMediaLoaded && _mediaPlayer.IsSeekable)
        {
            _mediaPlayer.Time = (long)time.TotalMilliseconds;
        }
    }

    [RelayCommand(CanExecute = nameof(CanPlayPause))]
    private void PlayPause()
    {
        if (_mediaPlayer.IsPlaying)
        {
            _mediaPlayer.Pause();
        }
        else
        {
            _mediaPlayer.Play();
        }
    }

    private bool CanPlayPause() => IsMediaLoaded;
    private void Player_TimeChanged(object? sender, MediaPlayerTimeChangedEventArgs e)
    { // Only update from player if the user is not dragging the slider
        if (!IsUserDraggingSlider)
        {
            Application.Current.Dispatcher.Invoke(() => Time = e.Time);
        }
    }
    private void Player_LengthChanged(object? sender, LibVLCSharp.Shared.MediaPlayerLengthChangedEventArgs e) =>
        Application.Current.Dispatcher.Invoke(() => Duration = e.Length);

    private void Player_Playing(object? sender, EventArgs e) =>
        Application.Current.Dispatcher.Invoke(() => IsPlaying = true);

    private void Player_Paused(object? sender, EventArgs e) => // same as Stopped
        Application.Current.Dispatcher.Invoke(() => IsPlaying = false);

    private void Player_EndReached(object? sender, EventArgs e)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            IsPlaying = false;
            Time = Duration;
        });
    }
    private void RegisterEvents()
    {
        _mediaPlayer.TimeChanged += Player_TimeChanged;
        _mediaPlayer.LengthChanged += Player_LengthChanged;
        _mediaPlayer.Playing += Player_Playing;
        _mediaPlayer.Paused += Player_Paused;
        _mediaPlayer.Stopped += Player_Paused;
        _mediaPlayer.EndReached += Player_EndReached;
    }

    private void UnregisterEvents()
    {
        _mediaPlayer.TimeChanged -= Player_TimeChanged;
        _mediaPlayer.LengthChanged -= Player_LengthChanged;
        _mediaPlayer.Playing -= Player_Playing;
        _mediaPlayer.Paused -= Player_Paused;
        _mediaPlayer.Stopped -= Player_Paused;
        _mediaPlayer.EndReached -= Player_EndReached;
    }

    public void Dispose()
    {
        UnregisterEvents();
        _mediaPlayer.Dispose();
        _libVLC.Dispose();
        GC.SuppressFinalize(this);
    }
}