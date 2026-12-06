#nullable enable

using Android.Media;
using LanguagePlayer.Services;

namespace LanguagePlayer;

public sealed class AndroidAudioPlayer : IAudioPlayer
{
    private MediaPlayer? _player;

    public bool IsPlaying => _player?.IsPlaying == true;

    public void Play(string filePath, float speed)
    {
        Release();

        var player = new MediaPlayer();
        try
        {
            player.SetDataSource(filePath);
            player.Prepare();
            player.Looping = true;
            ApplySpeed(player, speed);
            player.Start();
        }
        catch
        {
            player.Release();
            player.Dispose();
            throw;
        }

        _player = player;
    }

    public void Stop()
    {
        if (IsPlaying)
        {
            _player!.Stop();
        }
    }

    public void SetSpeed(float speed)
    {
        // Setting PlaybackParams on a stopped player would start it, so only touch a playing one.
        if (IsPlaying)
        {
            ApplySpeed(_player!, speed);
        }
    }

    public void Dispose() => Release();

    private static void ApplySpeed(MediaPlayer player, float speed)
    {
        player.PlaybackParams = (player.PlaybackParams ?? new PlaybackParams()).SetSpeed(speed)
                                ?? throw new InvalidOperationException("Could not set playback speed.");
    }

    private void Release()
    {
        if (_player is null)
        {
            return;
        }

        if (_player.IsPlaying)
        {
            _player.Stop();
        }

        _player.Release();
        _player.Dispose();
        _player = null;
    }
}
