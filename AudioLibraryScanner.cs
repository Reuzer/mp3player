using System.Diagnostics;
using System.Security;

namespace Mp3Player;

public sealed class AudioLibraryScanner
{
    private const int BatchSize = 64;

    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3",
        ".flac"
    };

    private static readonly HashSet<string> ExcludedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "AppData",
        "Application Data",
        "Local Settings",
        "Cookies",
        "NetHood",
        "PrintHood",
        "Recent",
        "SendTo",
        "Start Menu",
        "Templates"
    };

    public static string SupportedExtensionsText => "MP3, FLAC";

    public Task ScanAllAsync(
        IProgress<IReadOnlyList<AudioTrack>> foundTracks,
        IProgress<ScanProgress>? scanProgress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(foundTracks);

        return Task.Run(() =>
        {
            var state = new ScannerState(foundTracks, scanProgress, cancellationToken);
            var usersRoot = GetUsersRoot();

            if (Directory.Exists(usersRoot))
            {
                cancellationToken.ThrowIfCancellationRequested();
                ScanRoot(usersRoot, state);
            }

            state.Flush();
            scanProgress?.Report(state.CreateProgress("Готово", completed: true));
        }, cancellationToken);
    }

    public static bool IsSupportedAudioPath(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Length > 0 && AudioExtensions.Contains(extension);
    }

    public static string GetUsersRoot()
    {
        var systemDrive = Environment.GetEnvironmentVariable("SystemDrive");
        return Path.Combine(string.IsNullOrWhiteSpace(systemDrive) ? "C:" : systemDrive, "Users");
    }

    private static void ScanRoot(string root, ScannerState state)
    {
        var directories = new Stack<string>();
        directories.Push(root);

        while (directories.Count > 0)
        {
            state.CancellationToken.ThrowIfCancellationRequested();

            var currentDirectory = directories.Pop();
            state.ScannedDirectories++;

            if (ShouldSkipDirectory(currentDirectory))
            {
                state.SkippedDirectories++;
                continue;
            }

            ScanFilesInDirectory(currentDirectory, state);
            QueueSubdirectories(currentDirectory, directories, state);
            state.ReportOccasionally(currentDirectory);
        }
    }

    private static void ScanFilesInDirectory(string directory, ScannerState state)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                state.CancellationToken.ThrowIfCancellationRequested();

                if (IsSupportedAudioPath(file))
                {
                    state.Add(new AudioTrack(file));
                }
            }
        }
        catch (Exception exception) when (IsSkippableFileSystemException(exception))
        {
            state.SkippedDirectories++;
        }
    }

    private static void QueueSubdirectories(string directory, Stack<string> directories, ScannerState state)
    {
        try
        {
            foreach (var subdirectory in Directory.EnumerateDirectories(directory))
            {
                state.CancellationToken.ThrowIfCancellationRequested();

                if (ShouldSkipDirectory(subdirectory))
                {
                    state.SkippedDirectories++;
                    continue;
                }

                directories.Push(subdirectory);
            }
        }
        catch (Exception exception) when (IsSkippableFileSystemException(exception))
        {
            state.SkippedDirectories++;
        }
    }

    private static bool ShouldSkipDirectory(string path)
    {
        var directoryName = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return ExcludedDirectoryNames.Contains(directoryName) || IsReparsePoint(path);
    }

    private static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception exception) when (IsSkippableFileSystemException(exception))
        {
            return true;
        }
    }

    private static bool IsSkippableFileSystemException(Exception exception)
    {
        return exception is IOException
            or UnauthorizedAccessException
            or SecurityException
            or PathTooLongException
            or DirectoryNotFoundException;
    }

    private sealed class ScannerState(
        IProgress<IReadOnlyList<AudioTrack>> foundTracks,
        IProgress<ScanProgress>? scanProgress,
        CancellationToken cancellationToken)
    {
        private readonly List<AudioTrack> _batch = new(BatchSize);
        private readonly Stopwatch _progressStopwatch = Stopwatch.StartNew();

        public CancellationToken CancellationToken { get; } = cancellationToken;

        public int FoundCount { get; private set; }

        public int ScannedDirectories { get; set; }

        public int SkippedDirectories { get; set; }

        public void Add(AudioTrack track)
        {
            FoundCount++;
            _batch.Add(track);

            if (_batch.Count >= BatchSize)
            {
                Flush();
            }
        }

        public void Flush()
        {
            if (_batch.Count == 0)
            {
                return;
            }

            foundTracks.Report(_batch.ToArray());
            _batch.Clear();
        }

        public void ReportOccasionally(string currentPath)
        {
            if (_progressStopwatch.ElapsedMilliseconds < 250)
            {
                return;
            }

            scanProgress?.Report(CreateProgress(currentPath));
            _progressStopwatch.Restart();
        }

        public ScanProgress CreateProgress(string currentPath, bool completed = false)
        {
            return new ScanProgress(
                currentPath,
                FoundCount,
                ScannedDirectories,
                SkippedDirectories,
                completed);
        }
    }
}
