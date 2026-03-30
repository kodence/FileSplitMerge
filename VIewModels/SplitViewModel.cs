using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kode.FileSplitMerge.Models;
using kode.FileSplitMerge.Services;
using Microsoft.Win32;

namespace kode.FileSplitMerge.ViewModels;

public partial class SplitViewModel : ObservableObject
{
    private readonly FileSplitMergeService _service;
    private CancellationTokenSource? _cts;
    private long _sourceFileSizeBytes;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SplitCommand))]
    private string _sourceFilePath = string.Empty;

    [ObservableProperty]
    private string _sourceFileInfo = "No file selected";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SplitCommand))]
    private string _outputDirectory = string.Empty;

    [ObservableProperty]
    private int _splitCount = 2;

    [ObservableProperty]
    private ObservableCollection<SplitPartEntry> _splitParts = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SplitCommand))]
    private bool _isRunning;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _statusMessage = "Ready — select a file to begin.";

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenOutputFolderCommand))]
    private bool _isComplete;

    public SplitViewModel(FileSplitMergeService service) => _service = service;

    partial void OnSourceFilePathChanged(string value)
    {
        IsComplete = false;
        if (!File.Exists(value))
        {
            _sourceFileSizeBytes = 0;
            SourceFileInfo = "File not found.";
            return;
        }

        var info = new FileInfo(value);
        _sourceFileSizeBytes = info.Length;
        SourceFileInfo = $"{info.Name}   ·   {SplitPartEntry.FormatBytes(info.Length)}   ·   {info.DirectoryName}";
        OutputDirectory = info.DirectoryName ?? string.Empty;
        RegenerateParts();
        StatusMessage = "Ready — configure split options below.";
    }

    partial void OnSplitCountChanged(int value)
    {
        if (value < 2) { SplitCount = 2; return; }
        if (value > 999) { SplitCount = 999; return; }
        RegenerateParts();
    }

    partial void OnOutputDirectoryChanged(string value) => UpdatePartDirectories(value);

    private void UpdatePartDirectories(string dir)
    {
        foreach (var part in SplitParts)
            part.OutputDirectory = dir;
    }

    private void RegenerateParts()
    {
        if (_sourceFileSizeBytes == 0 || SplitCount < 2) return;

        string baseName = Path.GetFileNameWithoutExtension(SourceFilePath);
        string ext = Path.GetExtension(SourceFilePath);

        long baseSize = _sourceFileSizeBytes / SplitCount;
        long remainder = _sourceFileSizeBytes % SplitCount;

        SplitParts.Clear();
        long offset = 0;

        for (int i = 1; i <= SplitCount; i++)
        {
            long size = baseSize + (i == SplitCount ? remainder : 0);
            SplitParts.Add(new SplitPartEntry
            {
                PartNumber = i,
                FileName = $"{baseName}.part{i:D3}{ext}",
                OutputDirectory = OutputDirectory,
                StartByte = offset,
                SizeBytes = size
            });
            offset += size;
        }
    }

    [RelayCommand]
    private void BrowseSource()
    {
        var dlg = new OpenFileDialog { Title = "Select file to split", Filter = "All Files (*.*)|*.*" };
        if (dlg.ShowDialog() == true) SourceFilePath = dlg.FileName;
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select output folder",
            InitialDirectory = OutputDirectory
        };
        if (dlg.ShowDialog() == true) OutputDirectory = dlg.FolderName;
    }

    [RelayCommand]
    private void IncrementSplitCount() => SplitCount++;

    [RelayCommand]
    private void DecrementSplitCount() => SplitCount = Math.Max(2, SplitCount - 1);

    private bool CanSplit() =>
        !string.IsNullOrEmpty(SourceFilePath) &&
        File.Exists(SourceFilePath) &&
        _sourceFileSizeBytes > 0 &&
        SplitCount >= 2 &&
        !string.IsNullOrEmpty(OutputDirectory) &&
        !IsRunning;

    [RelayCommand(CanExecute = nameof(CanSplit))]
    private async Task SplitAsync()
    {
        if (SplitParts.Any(p => string.IsNullOrWhiteSpace(p.FileName)))
        {
            StatusMessage = "Error: One or more output file names are empty.";
            HasError = true;
            return;
        }

        _cts = new CancellationTokenSource();
        IsRunning = true;
        IsComplete = false;
        HasError = false;
        Progress = 0;
        StatusMessage = "Splitting…";

        try
        {
            var parts = SplitParts
                .Select(p => (p.FullOutputPath, p.SizeBytes))
                .ToList();

            var progressReporter = new Progress<double>(v =>
            {
                Progress = v;
                StatusMessage = $"Splitting…  {v * 100:F0}%";
            });

            await _service.SplitFileAsync(SourceFilePath, parts, progressReporter, _cts.Token);

            Progress = 1.0;
            IsComplete = true;
            StatusMessage = $"Done — {SplitCount} parts written to: {OutputDirectory}";
        }
        catch (OperationCanceledException)
        {
            Progress = 0;
            StatusMessage = "Cancelled.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
            HasError = true;
        }
        finally
        {
            IsRunning = false;
            _cts = null;
            SplitCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private void Cancel() => _cts?.Cancel();

    private bool CanOpenOutputFolder() =>
        IsComplete && !string.IsNullOrEmpty(OutputDirectory) && Directory.Exists(OutputDirectory);

    [RelayCommand(CanExecute = nameof(CanOpenOutputFolder))]
    private void OpenOutputFolder() =>
        Process.Start("explorer.exe", $"\"{OutputDirectory}\"");
}
