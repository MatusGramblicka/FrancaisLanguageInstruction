namespace LanguagePlayer.Services;

public interface IAudioPlayer : IDisposable
{
    bool IsPlaying { get; }

    /// <summary>Plays the file in a loop at the given speed, replacing whatever was playing.</summary>
    void Play(string filePath, float speed);

    void Stop();

    /// <summary>Changes the speed of the sound that is playing now, if any.</summary>
    void SetSpeed(float speed);
}
