using Microsoft.CSharp.RuntimeBinder;
using System.Runtime.InteropServices;

namespace Mp3Player;

public enum PlaybackState
{
    Closed,
    Playing,
    Paused,
    Stopped,
    Ended
}

public sealed class MciAudioPlayer : IDisposable
{
    private object? _playerObject;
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

    private dynamic Player => _playerObject ??= CreatePlayer();

    public void Open(string filePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!AudioLibraryScanner.IsSupportedAudioPath(filePath))
        {
            throw new NotSupportedException($"Поддерживаются только форматы: {AudioLibraryScanner.SupportedExtensionsText}.");
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Аудиофайл не найден.", filePath);
        }

        Close();

        try
        {
            Player.URL = filePath;
            SetVolume(_volume);
            _isOpen = true;
            CurrentFilePath = filePath;
            ThrowIfPlayerError();
        }
        catch (Exception exception) when (exception is not NotSupportedException and not FileNotFoundException)
        {
            _isOpen = false;
            CurrentFilePath = null;
            throw new InvalidOperationException("Не удалось открыть медиафайл через Windows Media Player.", exception);
        }
    }

    public void Play()
    {
        EnsureOpen();
        Player.controls.play();
        ThrowIfPlayerError();
    }

    public void PlayFrom(TimeSpan position)
    {
        EnsureOpen();
        Player.controls.currentPosition = ToSeconds(position);
        Player.controls.play();
        ThrowIfPlayerError();
    }

    public void Pause()
    {
        EnsureOpen();
        Player.controls.pause();
    }

    public void Resume()
    {
        Play();
    }

    public void Stop()
    {
        if (!_isOpen)
        {
            return;
        }

        Player.controls.stop();
        TrySetPosition(TimeSpan.Zero);
    }

    public void Seek(TimeSpan position, bool playAfterSeek)
    {
        EnsureOpen();
        Player.controls.currentPosition = ToSeconds(position);

        if (playAfterSeek)
        {
            Player.controls.play();
        }
    }

    public TimeSpan GetPosition()
    {
        if (!_isOpen)
        {
            return TimeSpan.Zero;
        }

        return TimeSpan.FromSeconds(Math.Max(0, Convert.ToDouble(Player.controls.currentPosition)));
    }

    public TimeSpan GetDuration()
    {
        if (!_isOpen)
        {
            return TimeSpan.Zero;
        }

        try
        {
            var media = Player.currentMedia;
            return media is null
                ? TimeSpan.Zero
                : TimeSpan.FromSeconds(Math.Max(0, Convert.ToDouble(media.duration)));
        }
        catch (RuntimeBinderException)
        {
            return TimeSpan.Zero;
        }
        catch (COMException)
        {
            return TimeSpan.Zero;
        }
    }

    public PlaybackState GetState()
    {
        if (!_isOpen)
        {
            return PlaybackState.Closed;
        }

        var state = Convert.ToInt32(Player.playState);

        return state switch
        {
            2 => PlaybackState.Paused,
            8 => PlaybackState.Ended,
            3 or 4 or 5 or 6 or 7 or 9 or 10 or 11 => PlaybackState.Playing,
            _ => PlaybackState.Stopped
        };
    }

    public void Close()
    {
        if (!_isOpen && _playerObject is null)
        {
            return;
        }

        try
        {
            Player.controls.stop();
            Player.URL = string.Empty;
        }
        catch (COMException)
        {
        }
        catch (RuntimeBinderException)
        {
        }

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

        if (_playerObject is not null && Marshal.IsComObject(_playerObject))
        {
            Marshal.FinalReleaseComObject(_playerObject);
        }

        _playerObject = null;
        _disposed = true;
    }

    private void SetVolume(int value)
    {
        _volume = Math.Clamp(value, 0, 100);

        if (_playerObject is not null)
        {
            Player.settings.volume = _volume;
        }
    }

    private void TrySetPosition(TimeSpan position)
    {
        try
        {
            Player.controls.currentPosition = ToSeconds(position);
        }
        catch (COMException)
        {
        }
        catch (RuntimeBinderException)
        {
        }
    }

    private void EnsureOpen()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_isOpen)
        {
            throw new InvalidOperationException("Нет открытого аудиофайла.");
        }
    }

    private void ThrowIfPlayerError()
    {
        try
        {
            var error = Player.error;
            var errorCount = Convert.ToInt32(error.errorCount);

            if (errorCount == 0)
            {
                return;
            }

            var errorItem = error.get_Item(0);
            var description = Convert.ToString(errorItem.errorDescription);

            try
            {
                error.clearErrorQueue();
            }
            catch (RuntimeBinderException)
            {
            }
            catch (COMException)
            {
            }

            throw new InvalidOperationException(string.IsNullOrWhiteSpace(description)
                ? "Windows Media Player не смог открыть этот файл."
                : description);
        }
        catch (RuntimeBinderException)
        {
        }
        catch (COMException)
        {
        }
    }

    private static object CreatePlayer()
    {
        var playerType = Type.GetTypeFromProgID("WMPlayer.OCX");

        if (playerType is null)
        {
            throw new InvalidOperationException("В системе не найден Windows Media Player.");
        }

        var player = Activator.CreateInstance(playerType)
            ?? throw new InvalidOperationException("Не удалось создать Windows Media Player.");

        dynamic dynamicPlayer = player;
        dynamicPlayer.settings.autoStart = false;
        dynamicPlayer.settings.volume = 80;
        return player;
    }

    private static double ToSeconds(TimeSpan position)
    {
        return Math.Max(0, position.TotalSeconds);
    }
}
