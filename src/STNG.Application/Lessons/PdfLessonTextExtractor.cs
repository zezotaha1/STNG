using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace STNG.Lessons;

public sealed class PdfExtractionOptions
{
    public int MaximumPages { get; set; } = 500;
    public int MaximumCharacters { get; set; } = 1_000_000;
}

internal static class PdfLessonTextExtractor
{
    internal static (IReadOnlyList<PdfTextPage> Pages, string? Failure) Read(Stream input, PdfExtractionOptions limits, CancellationToken token)
    {
        try
        {
            using var document = PdfDocument.Open(input);
            if (document.IsEncrypted) return ([], "EncryptedPdf");
            if (document.NumberOfPages > limits.MaximumPages) return ([], "ExtractionLimit");
            var pages = new List<PdfTextPage>();
            var characters = 0L;
            foreach (var page in document.GetPages())
            {
                token.ThrowIfCancellationRequested();
                var text = ReadPage(page);
                if (text == null) return ([], "UnsupportedTextLayout");
                if (string.IsNullOrWhiteSpace(text)) return ([], "MissingTextLayer");
                characters += text.Length;
                if (characters > limits.MaximumCharacters) return ([], "ExtractionLimit");
                pages.Add(new PdfTextPage(page.Number,text));
            }
            return pages.Count == 0 ? ([], "MissingTextLayer") : (pages, null);
        }
        catch (PdfDocumentEncryptedException) { return ([], "EncryptedPdf"); }
        catch (PdfDocumentFormatException) { return ([], "InvalidPdf"); }
    }

    private static string? ReadPage(Page page)
    {
        var text = ContentOrderTextExtractor.GetText(page).Trim();
        if (!text.Any(c => c is >= '\u0600' and <= '\u06FF' or >= '\uFB50' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFC')) return text;

        // PDF generators can paint shaped Arabic glyphs left-to-right. Recover
        // horizontal Arabic lines in reading order while retaining each glyph's mapping.
        var letters = page.Letters;
        if (letters.Any(l => l.Value.Any(c => !IsArabic(c) && !char.IsWhiteSpace(c)) ||
            Math.Abs(l.StartBaseLine.Y - l.EndBaseLine.Y) > 0.1)) return null;
        var lines = letters.GroupBy(l => Math.Round(l.StartBaseLine.Y,1)).OrderByDescending(g => g.Key);
        return string.Join("\n",lines.Select(line => string.Concat(line.OrderByDescending(l => l.StartBaseLine.X)
            .Select(l => l.Value)).Normalize(NormalizationForm.FormKC).Trim())).Trim();
    }

    private static bool IsArabic(char c) => c is >= '\u0621' and <= '\u063A' or >= '\u0641' and <= '\u064A'
        or >= '\uFB50' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFC';
}
