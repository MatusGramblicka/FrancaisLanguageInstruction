using LanguagePlayer.Models;

namespace LanguagePlayer.Services;

/// <summary>
/// Parses a book text file:
/// pages are separated by "--NEW_PAGE--", sentences within a page by a blank line.
/// In each sentence block the first line is Slovak, the last line is English,
/// and everything between them is the word list.
/// </summary>
public static class BookParser
{
    private const string PageSeparator = "--NEW_PAGE--";

    public static Book Parse(string name, string text)
    {
        // Accept both Windows (\r\n) and Unix (\n) line endings.
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');

        var pages = normalized
            .Split(PageSeparator)
            .Select(ParsePage)
            .ToList();

        // A trailing separator produces an empty last page; drop those so the page list ends at real content.
        // Empty pages elsewhere are kept so page index -> audio folder mapping stays unchanged.
        while (pages.Count > 0 && pages[^1].Sentences.Count == 0)
        {
            pages.RemoveAt(pages.Count - 1);
        }

        return new Book(name, pages);
    }

    private static BookPage ParsePage(string pageText)
    {
        var sentences = new List<Sentence>();

        foreach (var block in pageText.Split("\n\n"))
        {
            var lines = block
                .Split('\n')
                .Select(l => l.Trim())
                .SkipWhile(l => l.Length == 0)
                .Reverse().SkipWhile(l => l.Length == 0).Reverse()
                .ToArray();

            if (lines.Length == 0)
            {
                continue;
            }

            var slovak = lines[0];
            // TODO (book 5000): get rid of * and -- in the foreign sentence.
            var foreign = lines.Length > 1 ? lines[^1] : string.Empty;
            var words = lines.Length > 2 ? string.Join('\n', lines[1..^1]) : string.Empty;

            sentences.Add(new Sentence(slovak, words, foreign));
        }

        return new BookPage(sentences);
    }
}
