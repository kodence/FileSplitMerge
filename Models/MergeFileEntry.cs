using CommunityToolkit.Mvvm.ComponentModel;
using System.IO;

namespace kode.FileSplitMerge.Models;

public partial class MergeFileEntry : ObservableObject
{
    [ObservableProperty]
    private int _order;

    public string FilePath { get; init; } = string.Empty;
    public string FileName => Path.GetFileName(FilePath);
    public long SizeBytes { get; init; }
    public string SizeDisplay => SplitPartEntry.FormatBytes(SizeBytes);
}
