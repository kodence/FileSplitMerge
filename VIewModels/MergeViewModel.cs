using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kode.FileSplitMerge.Models;
using kode.FileSplitMerge.Services;
using Microsoft.Win32;

namespace kode.FileSplitMerge.ViewModels;

public partial class MergeViewModel : ObservableObject
{
    private readonly FileSplitMergeService _service;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    private ObservableCollection<MergeFileEntry> _mergeFiles = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveDownCommand))]
    private MergeFileEntry? _selectedFile;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MergeCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenOutputFolderCommand))]
    private string _outputFilePath = string.Empty;

    [ObservableProperty]
    private string _totalSizeDisplay = "—";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MergeCommand))]
    private bool _isRunning;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _statusMessage = "Ready — add files, or drop them from Explorer.";

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenOutputFolderCommand))]
    private bool _isComplete;

    [ObservableProperty]
    private bool _isDragOver;

    public MergeViewModel(FileSplitMergeService service)
    {
        _service = service;
        MergeFiles.CollectionChanged += (_, _) => RefreshState();
    }

    private void RefreshState()
    {
        long total = MergeFiles.Sum(f => f.SizeBytes);
        TotalSizeDisplay = MergeFiles.Count > 0 ? SplitPartEntry.FormatBytes(total) : "—";
        MergeCommand.NotifyCanExecuteChanged();
        RemoveSelectedCommand.NotifyCanExecuteChanged();
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Called by the View's Drop handler with file paths (from DnD or dialog).</summary>
    public void AddFilePaths(IEnumerable<string> paths)
    {
        bool added = false;
        foreach (string path in paths.Where(File.Exists)
                                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            if (MergeFiles.Any(f => string.Equals(f.FilePath, path, StringComparison.OrdinalIgnoreCase)))
                continue;
            var info = new FileInfo(path);
            MergeFiles.Add(new MergeFileEntry
            {
                Order = MergeFiles.Count + 1,
                FilePath = path,
                SizeBytes = info.Length
            });
            added = true;
        }

        if (added) UpdateOrders();

        if (added && string.IsNullOrEmpty(OutputFilePath) && MergeFiles.Count > 0)
            SuggestOutputPath();

        StatusMessage = MergeFiles.Count > 0
            ? $"{MergeFiles.Count} file{(MergeFiles.Count > 1 ? "s" : "")} queued — verify order, then merge."
            : "Ready — add files, or drop them from Explorer.";
    }

    private void SuggestOutputPath()
    {
        var first = MergeFiles[0];
        string dir = Path.GetDirectoryName(first.FilePath) ?? string.Empty;
        string nameNoExt = Path.GetFileNameWithoutExtension(first.FileName);
        string ext = Path.GetExtension(first.FileName);
        nameNoExt = Regex.Replace(nameNoExt, @"\.part\d+$", "", RegexOptions.IgnoreCase);
        if (Regex.IsMatch(ext, @"^\.part\d+$", RegexOptions.IgnoreCase)) ext = string.Empty;
        OutputFilePath = Path.Combine(dir, nameNoExt + "_merged" + ext);
    }

    [RelayCommand]
    private void AddFiles()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select files to merge",
            Filter = "All Files (*.*)|*.*",
            Multiselect = true
        };
        if (dlg.ShowDialog() == true) AddFilePaths(dlg.FileNames);
    }

    private bool CanRemoveSelected() => SelectedFile is not null;
    private bool CanMoveUp()   => SelectedFile is not null && MergeFiles.IndexOf(SelectedFile) > 0;
    private bool CanMoveDown() => SelectedFile is not null && MergeFiles.IndexOf(SelectedFile) < MergeFiles.Count - 1;

    [RelayCommand(CanExecute = nameof(CanRemoveSelected))]
    private void RemoveSelected()
    {
        if (SelectedFile is null) return;
        MergeFiles.Remove(SelectedFile);
        SelectedFile = null;
        UpdateOrders();
    }

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp()
    {
        if (SelectedFile is null) return;
        int idx = MergeFiles.IndexOf(SelectedFile);
        if (idx <= 0) return;
        MergeFiles.Move(idx, idx - 1);
        UpdateOrders();
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown()
    {
        if (SelectedFile is null) return;
        int idx = MergeFiles.IndexOf(SelectedFile);
        if (idx < 0 || idx >= MergeFiles.Count - 1) return;
        MergeFiles.Move(idx, idx + 1);
        UpdateOrders();
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void Clear()
    {
        MergeFiles.Clear();
        SelectedFile = null;
        OutputFilePath = string.Empty;
        Progress = 0;
        IsComplete = false;
        HasError = false;
        IsDragOver = false;
        StatusMessage = "Ready — add files, or drop them from Explorer.";
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dlg = new SaveFileDialog
        {
            Title = "Select output file location",
            Filter = "All Files (*.*)|*.*",
            FileName = Path.GetFileName(OutputFilePath),
            InitialDirectory = string.IsNullOrEmpty(OutputFilePath)
                ? null : Path.GetDirectoryName(OutputFilePath)
        };
        if (dlg.ShowDialog() == true) OutputFilePath = dlg.FileName;
    }

    private bool CanOpenOutputFolder() =>
        IsComplete && !string.IsNullOrEmpty(OutputFilePath);

    [RelayCommand(CanExecute = nameof(CanOpenOutputFolder))]
    private void OpenOutputFolder()
    {
        string? dir = Path.GetDirectoryName(OutputFilePath);
        if (dir is null || !Directory.Exists(dir)) return;
        if (File.Exists(OutputFilePath))
            Process.Start("explorer.exe", $"/select,\"{OutputFilePath}\"");
        else
            Process.Start("explorer.exe", $"\"{dir}\"");
    }

    private bool CanMerge() =>
        MergeFiles.Count >= 2 &&
        !string.IsNullOrEmpty(OutputFilePath) &&
        !IsRunning;

    [RelayCommand(CanExecute = nameof(CanMerge))]
    private async Task MergeAsync()
    {
        _cts = new CancellationTokenSource();
        IsRunning = true;
        IsComplete = false;
        HasError = false;
        Progress = 0;
        StatusMessage = "Merging…";

        try
        {
            var paths = MergeFiles.Select(f => f.FilePath).ToList();
            var prog = new Progress<double>(v =>
            {
                Progress = v;
                StatusMessage = $"Merging…  {v * 100:F0}%";
            });
            await _service.MergeFilesAsync(paths, OutputFilePath, prog, _cts.Token);
            Progress = 1.0;
            IsComplete = true;
            StatusMessage = $"Done — {OutputFilePath}";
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
            MergeCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private void Cancel() => _cts?.Cancel();

    private void UpdateOrders()
    {
        for (int i = 0; i < MergeFiles.Count; i++)
            MergeFiles[i].Order = i + 1;
    }
}
