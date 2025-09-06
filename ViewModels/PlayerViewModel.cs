using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibVLCSharp.Shared;

namespace MediaEditWPF.ViewModels;

public partial class PlayerViewModel : ViewModelBase, IDisposable
{
    private readonly LibVLC _libVLC;
    private MediaPlayer _mediaPlayer;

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
    
    public void LoadMedia(string filePath)
    {
        _mediaPlayer.Stop();
        
        using var media = new Media(_libVLC, new Uri(filePath));
        _mediaPlayer.Media = media;
        IsMediaLoaded = true;
        
        PlayPause();
    }
    
    public void UnloadMedia()
    {
        _mediaPlayer.Stop();
        _mediaPlayer.Media = null;
        IsMediaLoaded = false;
        Time = 0;
        Duration = 0;
        IsPlaying = false;
    }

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

    private void RegisterEvents()
    {
        _mediaPlayer.TimeChanged += (s, e) => Application.Current.Dispatcher.Invoke(() => Time = e.Time);
        _mediaPlayer.LengthChanged += (s, e) => Application.Current.Dispatcher.Invoke(() => Duration = e.Length);
        _mediaPlayer.Playing += (s, e) => Application.Current.Dispatcher.Invoke(() => IsPlaying = true);
        _mediaPlayer.Paused += (s, e) => Application.Current.Dispatcher.Invoke(() => IsPlaying = false);
        _mediaPlayer.Stopped += (s, e) => Application.Current.Dispatcher.Invoke(() => IsPlaying = false);
        _mediaPlayer.EndReached += (s, e) => Application.Current.Dispatcher.Invoke(() => { IsPlaying = false; Time = Duration; });
    }

    private void UnregisterEvents()
    {
        // ...
    }

    public void Dispose()
    {
        UnregisterEvents();
        _mediaPlayer.Dispose();
        _libVLC.Dispose();
        GC.SuppressFinalize(this);
    }
}