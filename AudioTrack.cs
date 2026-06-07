namespace Mp3Player;

public sealed record AudioTrack(string FilePath)
{
    public string FileName => Path.GetFileName(FilePath);

    public string Title => Path.GetFileNameWithoutExtension(FilePath);

    public string Folder => Path.GetDirectoryName(FilePath) ?? string.Empty;

    public string Extension => Path.GetExtension(FilePath).TrimStart('.').ToUpperInvariant();

    public override string ToString() => FileName;
}
