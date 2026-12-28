using System.Text.RegularExpressions;

namespace RAG_SSC.Server.Services;

public record TextChunk(string SourceSection, string Content);

/// <summary>
/// Splits sections into pieces small enough to search. A chunk never crosses a section,
/// so it can always be cited. Long sections are split into overlapping chunks.
/// </summary>
public partial class ChunkingService
{
    private const int MaxWords = 500;
    private const int OverlapWords = 50;

    [GeneratedRegex(@"\S+")]
    private static partial Regex WordPattern();

    public IReadOnlyList<TextChunk> Split(IEnumerable<TextSection> sections) =>
        sections.SelectMany(SplitSection).ToList();

    private static IEnumerable<TextChunk> SplitSection(TextSection section)
    {
        var words = WordPattern().Matches(section.Text);
        if (words.Count == 0)
        {
            yield break;
        }

        // Pick a size that gives evenly sized chunks, so the last one is not a tiny leftover.
        var count = words.Count <= MaxWords
            ? 1
            : (int)Math.Ceiling((words.Count - OverlapWords) / (double)(MaxWords - OverlapWords));
        var size = (int)Math.Ceiling((words.Count + (count - 1) * OverlapWords) / (double)count);

        for (var first = 0; ; first += size - OverlapWords)
        {
            var last = Math.Min(first + size, words.Count) - 1;

            // Cut from the original text, which keeps line breaks and lists intact.
            var content = section.Text[words[first].Index..(words[last].Index + words[last].Length)];
            yield return new TextChunk(section.Name, content);

            if (last == words.Count - 1)
            {
                yield break;
            }
        }
    }
}
