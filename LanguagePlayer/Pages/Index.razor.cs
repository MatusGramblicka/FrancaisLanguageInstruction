#nullable enable

using System.Globalization;
using LanguagePlayer.Models;
using LanguagePlayer.Services;
using Microsoft.AspNetCore.Components;

namespace LanguagePlayer.Pages;

public partial class Index : IDisposable
{
    private const string LanguageFolder = "/storage/emulated/0/Jazyky/Francais";

    // Kept as "MyKey" so the position saved by older versions is still read.
    private const string PositionStorageKey = "MyKey";

    // Book opened when no position is saved yet; falls back to the first book if it is missing.
    private const string DefaultBook = "10000";

    private const string SpeedPreferenceKey = "Speed";
    private const string DefaultSpeed = "1.0";

    private static readonly string[] Speeds = { "0.8", "0.9", DefaultSpeed, "1.1", "1.2" };

    [Inject] private IAudioPlayer Audio { get; set; } = default!;

    private List<string> _books = new();
    private Book? _book;
    private int _pageIndex;
    private int _sentenceIndex;
    private string _speed = DefaultSpeed;
    private bool _showTranslation;
    private string? _error;

    private Sentence? CurrentSentence =>
        _book is null ? null : _book.Pages[_pageIndex].Sentences[_sentenceIndex];

    private int SentenceCount => _book?.Pages[_pageIndex].Sentences.Count ?? 0;

    /// <summary>Zero-based indexes of pages that have at least one sentence.</summary>
    private IEnumerable<int> SelectablePages =>
        _book is null
            ? Enumerable.Empty<int>()
            : Enumerable.Range(0, _book.Pages.Count).Where(HasSentences);

    protected override Task OnInitializedAsync()
    {
        _speed = LoadSpeed();
        return InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        _error = null;
        _books = DiscoverBooks();
        if (_books.Count == 0)
        {
            _error ??= $"No books (*.txt) found in {LanguageFolder}.";
            return;
        }

        var (book, page, sentence) = await ReadSavedPositionAsync();
        if (book is null || !_books.Contains(book))
        {
            (book, page, sentence) = (_books.Contains(DefaultBook) ? DefaultBook : _books[0], 0, 0);
        }

        await LoadBookAsync(book, page, sentence);
    }

    private List<string> DiscoverBooks()
    {
        try
        {
            return Directory.EnumerateFiles(LanguageFolder, "*.txt")
                .Select(Path.GetFileNameWithoutExtension)
                .OfType<string>()
                .OrderBy(name => int.TryParse(name, out var n) ? n : int.MaxValue)
                .ThenBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = $"Cannot read {LanguageFolder}. Allow \"All files access\" for this app, then press Retry. ({ex.Message})";
            return new List<string>();
        }
    }

    private async Task LoadBookAsync(string name, int page, int sentence)
    {
        Audio.Stop();
        _error = null;

        try
        {
            var text = await File.ReadAllTextAsync(Path.Combine(LanguageFolder, name + ".txt"));
            var book = BookParser.Parse(name, text);
            if (!book.Pages.Any(p => p.Sentences.Count > 0))
            {
                throw new InvalidDataException("the file has no sentences");
            }

            _book = book;
        }
        catch (Exception ex)
        {
            _book = null;
            _error = $"Cannot load book {name}: {ex.Message}";
            return;
        }

        await GoToAsync(page, sentence);
    }

    /// <summary>Moves to the given position, clamped to a valid one, and saves it.</summary>
    private async Task GoToAsync(int page, int sentence)
    {
        if (_book is null)
        {
            return;
        }

        page = Math.Clamp(page, 0, _book.Pages.Count - 1);
        if (!HasSentences(page))
        {
            page = FindPage(page, +1) ?? FindPage(page, -1) ?? 0;
        }

        _pageIndex = page;
        _sentenceIndex = Math.Clamp(sentence, 0, SentenceCount - 1);

        await SavePositionAsync();
    }

    private async Task OnNextClick()
    {
        Audio.Stop();

        if (_sentenceIndex + 1 < SentenceCount)
        {
            await GoToAsync(_pageIndex, _sentenceIndex + 1);
        }
        else if (FindPage(_pageIndex + 1, +1) is { } next)
        {
            await GoToAsync(next, 0);
        }
    }

    private async Task OnPreviousClick()
    {
        Audio.Stop();

        if (_sentenceIndex > 0)
        {
            await GoToAsync(_pageIndex, _sentenceIndex - 1);
        }
        else if (FindPage(_pageIndex - 1, -1) is { } previous)
        {
            await GoToAsync(previous, int.MaxValue); // clamped to the last sentence
        }
    }

    private void OnPlayStopClick()
    {
        if (Audio.IsPlaying)
        {
            Audio.Stop();
        }
        else
        {
            PlayCurrent();
        }
    }

    private async Task OnPageChanged(ChangeEventArgs e)
    {
        if (int.TryParse(e.Value?.ToString(), out var pageNumber))
        {
            await GoToAsync(pageNumber - 1, 0);
            PlayCurrent();
        }
    }

    private async Task OnSentenceChanged(ChangeEventArgs e)
    {
        if (int.TryParse(e.Value?.ToString(), out var sentenceNumber))
        {
            Audio.Stop();
            await GoToAsync(_pageIndex, sentenceNumber - 1);
        }
    }

    private async Task OnBookChanged(ChangeEventArgs e)
    {
        var name = e.Value?.ToString();
        if (name is not null && name != _book?.Name)
        {
            await LoadBookAsync(name, 0, 0);
        }
    }

    private void OnSpeedChanged(ChangeEventArgs e)
    {
        _speed = e.Value?.ToString() ?? _speed;
        Audio.SetSpeed(ParseSpeed(_speed));
        Preferences.Default.Set(SpeedPreferenceKey, _speed);
    }

    /// <summary>The speed chosen last time, or 1.0 if none was saved or it is no longer in the list.</summary>
    private static string LoadSpeed()
    {
        var saved = Preferences.Default.Get(SpeedPreferenceKey, DefaultSpeed);
        return Speeds.Contains(saved) ? saved : DefaultSpeed;
    }

    private void PlayCurrent()
    {
        if (_book is null)
        {
            return;
        }

        // Audio layout: <LanguageFolder>/<book>/<page number>/SentenceNN.MP3
        var path = Path.Combine(LanguageFolder, _book.Name, (_pageIndex + 1).ToString(),
            $"Sentence{_sentenceIndex + 1:D2}.MP3");

        try
        {
            Audio.Play(path, ParseSpeed(_speed));
            _error = null;
        }
        catch (Exception ex)
        {
            _error = $"Cannot play {path}: {ex.Message}";
        }
    }

    private bool HasSentences(int page) => _book!.Pages[page].Sentences.Count > 0;

    /// <summary>First page with sentences, starting at <paramref name="from"/> and moving in <paramref name="step"/>.</summary>
    private int? FindPage(int from, int step)
    {
        for (var p = from; _book is not null && p >= 0 && p < _book.Pages.Count; p += step)
        {
            if (HasSentences(p))
            {
                return p;
            }
        }

        return null;
    }

    private static float ParseSpeed(string speed) =>
        float.TryParse(speed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 1f;

    private async Task<(string? Book, int Page, int Sentence)> ReadSavedPositionAsync()
    {
        try
        {
            // Format: "<book>;<page index>;<sentence index>"
            var saved = await SecureStorage.Default.GetAsync(PositionStorageKey);
            var parts = saved?.Split(';');
            if (parts is { Length: 3 }
                && int.TryParse(parts[1], out var page)
                && int.TryParse(parts[2], out var sentence))
            {
                return (parts[0], page, sentence);
            }
        }
        catch (Exception)
        {
            // Unreadable storage (e.g. after a reinstall): start from the beginning.
        }

        return (null, 0, 0);
    }

    private async Task SavePositionAsync()
    {
        if (_book is null)
        {
            return;
        }

        try
        {
            await SecureStorage.Default.SetAsync(PositionStorageKey, $"{_book.Name};{_pageIndex};{_sentenceIndex}");
        }
        catch (Exception)
        {
            // Losing the saved position is not worth interrupting the lesson.
        }
    }

    public void Dispose() => Audio.Stop();
}
