using System.IO;

namespace kode.FileSplitMerge.Services;

public class FileSplitMergeService
{
    private const int BufferSize = 1024 * 1024 * 4; // 4 MB

    /// <summary>
    /// Splits a source file into multiple parts based on the provided output paths and sizes.
    /// </summary>
    public async Task SplitFileAsync(
        string sourcePath,
        IReadOnlyList<(string OutputPath, long Bytes)> parts,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        long totalBytes = parts.Sum(p => p.Bytes);
        long bytesWritten = 0;
        var buffer = new byte[BufferSize];

        await using var source = new FileStream(
            sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true);

        for (int i = 0; i < parts.Count; i++)
        {
            ct.ThrowIfCancellationRequested();

            var (outputPath, partBytes) = parts[i];
            string? dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            await using var dest = new FileStream(
                outputPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);

            long remaining = partBytes;
            while (remaining > 0)
            {
                ct.ThrowIfCancellationRequested();
                int toRead = (int)Math.Min(remaining, buffer.Length);
                int read = await source.ReadAsync(buffer.AsMemory(0, toRead), ct);
                if (read == 0) break;
                await dest.WriteAsync(buffer.AsMemory(0, read), ct);
                remaining -= read;
                bytesWritten += read;
                progress?.Report((double)bytesWritten / totalBytes);
            }
        }
    }

    /// <summary>
    /// Merges multiple source files into a single output file in order.
    /// </summary>
    public async Task MergeFilesAsync(
        IReadOnlyList<string> sourcePaths,
        string outputPath,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        long totalBytes = sourcePaths.Sum(p => new FileInfo(p).Length);
        long bytesRead = 0;
        var buffer = new byte[BufferSize];

        string? dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        await using var dest = new FileStream(
            outputPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);

        foreach (string srcPath in sourcePaths)
        {
            ct.ThrowIfCancellationRequested();
            await using var source = new FileStream(
                srcPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true);

            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                await dest.WriteAsync(buffer.AsMemory(0, read), ct);
                bytesRead += read;
                progress?.Report(totalBytes > 0 ? (double)bytesRead / totalBytes : 0);
            }
        }
    }
}
