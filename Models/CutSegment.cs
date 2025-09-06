using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.ComponentModel;

namespace MediaEditWPF.Models;

public partial class CutSegment : ObservableObject
{
    [ObservableProperty]
    private TimeSpan _startTime;

    [ObservableProperty]
    private TimeSpan _endTime;

    [ObservableProperty]
    private bool _isActive;
}