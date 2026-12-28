using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace RAG_SSC.Server.Services;

/// <summary>A part of a document that a chunk must not cross, named so that it can be cited.</summary>
public record TextSection(string Name, string Text);

public record ExtractedDocument(string Title, string ContentType, IReadOnlyList<TextSection> Sections);

/// <summary>
/// Turns a file into named sections: the headings of a Markdown file, or the pages of a PDF.
/// </summary>
public partial class DocumentTextExtractor
{
    [GeneratedRegex(@"^#{1,6}[ \t]+(.+?)[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberPattern();

    /// <exception cref="InvalidDataException">The file type is not supported or the file cannot be read.</exception>
    public ExtractedDocument Extract(byte[] file, string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => ReadPdf(file, name),
            ".md" => ReadMarkdown(DecodeText(file), name),
            ".txt" => new ExtractedDocument(
                name, "text/plain; charset=utf-8", [new TextSection(name, DecodeText(file))]),
            _ => throw new InvalidDataException("Only .pdf, .md and .txt files are supported.")
        };
    }

    /// <summary>Reads strict UTF-8, so that a wrongly encoded file fails instead of losing å, ä and ö.</summary>
    private static string DecodeText(byte[] file)
    {
        string text;
        try
        {
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            text = utf8.GetString(file).TrimStart('\uFEFF').ReplaceLineEndings("\n");
        }
        catch (DecoderFallbackException)
        {
            throw new InvalidDataException("The file is not valid UTF-8.");
        }

        return text.Contains('\0') ? throw new InvalidDataException("The file is not a text file.") : text;
    }

    /// <summary>The title is the first level 1 heading, if there is one.</summary>
    private static ExtractedDocument ReadMarkdown(string text, string fileName)
    {
        var title = text.Split('\n').FirstOrDefault(line => line.StartsWith("# "))?[2..].Trim() ?? fileName;
        var sections = new List<TextSection>();
        var heading = title;
        var start = 0;

        foreach (Match match in HeadingPattern().Matches(text))
        {
            sections.Add(new TextSection(heading, text[start..match.Index]));
            heading = match.Groups[1].Value;
            start = match.Index + match.Length;
        }

        sections.Add(new TextSection(heading, text[start..]));
        return new ExtractedDocument(title, "text/markdown; charset=utf-8", sections);
    }

    /// <summary>One section per page, so that an answer can point to the page in the original file.</summary>
    private static ExtractedDocument ReadPdf(byte[] file, string fileName)
    {
        try
        {
            using var pdf = PdfDocument.Open(file);
            var pages = pdf.GetPages()
                .Select(page => ContentOrderTextExtractor.GetText(page)
                    .Replace("\0", "")
                    .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                .ToList();

            var running = FindRunningLines(pages);
            var sections = pages
                .Select((lines, index) => new TextSection(
                    $"Sida {index + 1}",
                    string.Join('\n', lines.Where((line, i) =>
                        !(IsAtEdge(i, lines.Length) && running.Contains(WithoutNumbers(line)))))))
                .ToList();

            var title = pdf.Information.Title?.Trim();
            return new ExtractedDocument(
                string.IsNullOrEmpty(title) ? fileName : title, "application/pdf", sections);
        }
        catch (Exception exception)
        {
            // PdfPig throws many different exception types for damaged or protected files.
            throw new InvalidDataException("The PDF could not be read. It may be damaged or protected.", exception);
        }
    }

    /// <summary>
    /// A line that opens or closes most pages is a running header or footer, not content.
    /// Numbers are ignored, so that changing page numbers still count as the same line.
    /// </summary>
    private static HashSet<string> FindRunningLines(List<string[]> pages) =>
        pages.Count < 3
            ? []
            : pages
                .SelectMany(lines => lines
                    .Where((_, i) => IsAtEdge(i, lines.Length))
                    .Select(WithoutNumbers)
                    .Distinct())
                .GroupBy(line => line)
                .Where(group => group.Count() > pages.Count / 2)
                .Select(group => group.Key)
                .ToHashSet();

    private static bool IsAtEdge(int index, int lineCount) => index < 2 || index >= lineCount - 2;

    private static string WithoutNumbers(string line) => NumberPattern().Replace(line, "#");
}
