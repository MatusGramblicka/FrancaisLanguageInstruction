namespace LanguagePlayer.Models;

/// <summary>One study item: the Slovak sentence, the word list, and the English sentence.</summary>
public sealed record Sentence(string Slovak, string Words, string Foreign);

/// <summary>A page of sentences. Its position in <see cref="Book.Pages"/> maps to the audio folder (index + 1).</summary>
public sealed record BookPage(IReadOnlyList<Sentence> Sentences);

public sealed record Book(string Name, IReadOnlyList<BookPage> Pages);
