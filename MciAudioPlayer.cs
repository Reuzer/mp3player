using System.Runtime.InteropServices;
using System.Text;

namespace Mp3Player;

public enum PlaybackState
{
    Closed,
    Playing,
    Paused,
    Stopped
}

public sealed class MciAudioPlayer : IDisposable
{
    private const string Alias = "mp3player_track";
    private bool _disposed;
    private bool _isOpen;
    private int _volume = 80;

    public bool IsOpen => _isOpen;

    public string? CurrentFilePath { get; private set; }

    public int Volume
    {
        get => _volume;
        set => SetVolume(value);
    }

    public void Open(string filePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!AudioLibraryScanner.IsSupportedAudioPath(filePath))
        {
            throw new NotSupportedException($"Поддерживаются только музыкальные форматы: {AudioLibraryScanner.SupportedExtensionsText}.");
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Аудиофайл не найден.", filePath);
        }

        Close();

        try
        {
            OpenDevice(filePath);
            _isOpen = true;
            CurrentFilePath = filePath;
            TrySend($"set {Alias} time format milliseconds");
            SetVolume(_volume);
        }
        catch
        {
            TrySend($"close {Alias}");
            _isOpen = false;
            CurrentFilePath = null;
            throw;
        }
    }

    public void Play()
    {
        EnsureOpen();
        Send($"play {Alias}");
    }

    public void PlayFrom(TimeSpan position)
    {
        EnsureOpen();
        Send($"play {Alias} from {ToMilliseconds(position)}");
    }

    public void Pause()
    {
        EnsureOpen();
        Send($"pause {Alias}");
    }

    public void Resume()
    {
        EnsureOpen();

        if (!TrySend($"resume {Alias}"))
        {
            Play();
        }
    }

    public void Stop()
    {
        if (!_isOpen)
        {
            return;
        }

        TrySend($"stop {Alias}");
        TrySend($"seek {Alias} to start");
    }

    public void Seek(TimeSpan position, bool playAfterSeek)
    {
        EnsureOpen();
        var milliseconds = ToMilliseconds(position);
        Send($"seek {Alias} to {milliseconds}");

        if (playAfterSeek)
        {
            Send($"play {Alias} from {milliseconds}");
        }
    }

    public TimeSpan GetPosition()
    {
        return GetTimeStatus("position");
    }

    public TimeSpan GetDuration()
    {
        return GetTimeStatus("length");
    }

    public PlaybackState GetState()
    {
        if (!_isOpen)
        {
            return PlaybackState.Closed;
        }

        var mode = Send($"status {Alias} mode").Trim().ToLowerInvariant();

        return mode switch
        {
            "playing" => PlaybackState.Playing,
            "paused" => PlaybackState.Paused,
            _ => PlaybackState.Stopped
        };
    }

    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        TrySend($"stop {Alias}");
        TrySend($"close {Alias}");
        _isOpen = false;
        CurrentFilePath = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Close();
        _disposed = true;
    }

    private void SetVolume(int value)
    {
        _volume = Math.Clamp(value, 0, 100);

        if (_isOpen)
        {
            TrySend($"setaudio {Alias} volume to {_volume * 10}");
        }
    }

    private static void OpenDevice(string filePath)
    {
        Exception? lastException = null;

        foreach (var command in BuildOpenCommands(filePath))
        {
            try
            {
                Send(command);
                return;
            }
            catch (InvalidOperationException exception)
            {
                lastException = exception;
                TrySend($"close {Alias}");
            }
        }

        throw new InvalidOperationException("Не удалось открыть аудиофайл через Windows MCI.", lastException);
    }

    private static IEnumerable<string> BuildOpenCommands(string filePath)
    {
        var quotedPath = Quote(filePath);
        var extension = Path.GetExtension(filePath);

        if (string.Equals(extension, ".mp3", StringComparison.OrdinalIgnoreCase))
        {
            yield return $"open {quotedPath} type mpegvideo alias {Alias}";
        }

        yield return $"open {quotedPath} alias {Alias}";
    }

    private TimeSpan GetTimeStatus(string statusItem)
    {
        if (!_isOpen)
        {
            return TimeSpan.Zero;
        }

        var value = Send($"status {Alias} {statusItem}");
        return long.TryParse(value, out var milliseconds)
            ? TimeSpan.FromMilliseconds(Math.Max(0, milliseconds))
            : TimeSpan.Zero;
    }

    private static int ToMilliseconds(TimeSpan position)
    {
        return (int)Math.Clamp(position.TotalMilliseconds, 0, int.MaxValue);
    }

    private static string Quote(string value)
    {
        return $"\"{value}\"";
    }

    private void EnsureOpen()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_isOpen)
        {
            throw new InvalidOperationException("Нет открытого аудиофайла.");
        }
    }

    private static bool TrySend(string command)
    {
        try
        {
            Send(command);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static string Send(string command)
    {
        var buffer = new StringBuilder(256);
        var error = mciSendString(command, buffer, buffer.Capacity, IntPtr.Zero);

        if (error == 0)
        {
            return buffer.ToString().Trim();
        }

        throw new InvalidOperationException(GetErrorMessage(error));
    }

    private static string GetErrorMessage(int error)
    {
        var buffer = new StringBuilder(256);
        return mciGetErrorString(error, buffer, buffer.Capacity)
            ? buffer.ToString()
            : $"MCI error {error}";
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(
        string command,
        StringBuilder returnValue,
        int returnLength,
        IntPtr callback);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern bool mciGetErrorString(
        int error,
        StringBuilder errorText,
        int errorTextLength);
}
