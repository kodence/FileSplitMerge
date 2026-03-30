using System.Windows;
using System.Windows.Input;
using kode.FileSplitMerge.Services;
using kode.FileSplitMerge.ViewModels;

namespace kode.FileSplitMerge;

public partial class MainWindow : Window
{
    public SplitViewModel SplitVm { get; }
    public MergeViewModel MergeVm { get; }

    public MainWindow()
    {
        var service = new FileSplitMergeService();
        SplitVm = new SplitViewModel(service);
        MergeVm = new MergeViewModel(service);

        InitializeComponent();
        DataContext = this;
    }

    // ──────────────────────────────────────────────────── SPLIT TAB — drag source file

    private void SplitDrop_DragOver(object sender, DragEventArgs e)
    {
        if (SplitVm.IsRunning || !e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        // Accept only a single file (not a folder)
        e.Effects = files.Length == 1 && System.IO.File.Exists(files[0])
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void SplitDrop_Drop(object sender, DragEventArgs e)
    {
        if (SplitVm.IsRunning) return;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        if (files.Length == 1 && System.IO.File.Exists(files[0]))
            SplitVm.SourceFilePath = files[0];
    }

    // ──────────────────────────────────────────────────── MERGE TAB — drag files list

    private void MergeDrop_DragEnter(object sender, DragEventArgs e)
    {
        if (MergeVm.IsRunning || !e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        MergeVm.IsDragOver = true;
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void MergeDrop_DragOver(object sender, DragEventArgs e)
    {
        if (MergeVm.IsRunning || !e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void MergeDrop_DragLeave(object sender, DragEventArgs e)
    {
        MergeVm.IsDragOver = false;
        e.Handled = true;
    }

    private void MergeDrop_Drop(object sender, DragEventArgs e)
    {
        MergeVm.IsDragOver = false;
        if (MergeVm.IsRunning) return;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        MergeVm.AddFilePaths(files);
        e.Handled = true;
    }
}
