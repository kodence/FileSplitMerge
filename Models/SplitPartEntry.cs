using CommunityToolkit.Mvvm.ComponentModel;
using System.IO;

namespace kode.FileSplitMerge.Models;

public partial class SplitPartEntry : ObservableObject
{
    [ObservableProperty]
    private int _partNumber;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullOutputPath))]
    private string _fileName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullOutputPath))]
    private string _outputDirectory = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeDisplay))]
    private long _sizeBytes;

    [ObservableProperty]
    private long _startByte;

    public string FullOutputPath => Path.Combine(OutputDirectory, FileName);
    public string SizeDisplay => FormatBytes(SizeBytes);

    public static string FormatBytes(long bytes) => bytes switch
    {
        >= 1_073_741_824 => $"{bytes / 1_073_741_824.0:F2} GB",
        >= 1_048_576     => $"{bytes / 1_048_576.0:F2} MB",
        >= 1024          => $"{bytes / 1024.0:F2} KB",
        _                => $"{bytes} B"
    };
}
