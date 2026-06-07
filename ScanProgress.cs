namespace Mp3Player;

public sealed record ScanProgress(
    string CurrentPath,
    int FoundCount,
    int ScannedDirectories,
    int SkippedDirectories,
    bool Completed = false);
