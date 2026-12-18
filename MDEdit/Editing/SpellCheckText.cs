using System.Text.RegularExpressions;
using ICSharpCode.AvalonEdit.Document;

namespace MDEdit.Editing;

/// <summary>A misspelled range, relative to the text that was checked.</summary>
internal readonly record struct SpellingRange(int Start, int Length)
{
    public int End => Start + Length;
}

/// <summary>
/// Decides what the spell checker gets to see (Requirements.md §2): prose only, with every piece of
/// Markdown that isn't prose blanked out.
/// </summary>
/// <remarks>
/// <b>Blanked with spaces, never removed</b>, so every offset in the masked text is still the offset
/// in the line — the checker's error positions map straight back onto the document with no
/// bookkeeping, and a blanked run can't glue two neighbouring words into one.
/// <para>
/// Detection reuses <see cref="MarkdownSyntax"/>, so "is this inline code" or "is this a link URL"
/// means exactly what it means to the highlighter and the live-preview generators. Blanked: inline
/// code, a link's or image's <c>[</c>/<c>![</c> and its <c>](url)</c>/<c>][ref]</c> tail (the link
/// text and an image's alt text are prose and stay), recognised emoji shortcodes, HTML tags
/// (<c>&lt;u&gt;</c>, autolinks, single-line comments' delimiters) and bare web addresses. Whole lines
/// inside fenced code blocks are skipped by the caller, via <see cref="FencedLines"/>, since fence
/// pairing is a document-wide property no single line can see. Markdown's own punctuation markers
/// (<c>#</c>, <c>**</c>, <c>&gt;</c>, <c>|</c>) need no blanking: the checker ignores punctuation.
/// </para>
/// </remarks>
internal static class SpellCheckText
{
    // Any single-line tag: <u>, </u>, <br/>, <https://example.com>, and the whole of a one-line
    // <!-- comment -->. It must open with a letter, '/' or '!' straight after '<', as HTML does, so
    // prose comparisons like "a < b and c > d" are never taken for a tag; the content class excludes
    // '<' so one tag can't swallow the next.
    private static readonly Regex HtmlTag = new(@"<[A-Za-z/!][^<>\n]*>", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // A bare web address. Stops at whitespace and at the brackets that commonly enclose one, so
    // "(see https://x.com)" leaves the closing parenthesis alone.
    private static readonly Regex BareUrl = new(
        @"(?:https?://|www\.)[^\s<>()\[\]]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>
    /// <paramref name="line"/>'s text with everything that isn't prose replaced by spaces. Always the
    /// same length as the line.
    /// </summary>
    public static string Mask(TextDocument doc, DocumentLine line)
    {
        var text = doc.GetText(line);
        if (text.Length == 0) return text;

        var chars = text.ToCharArray();
        int origin = line.Offset;

        void Blank(int start, int end)
        {
            start = Math.Max(0, start);
            end = Math.Min(chars.Length, end);
            for (int i = start; i < end; i++) chars[i] = ' ';
        }

        foreach (var span in MarkdownSyntax.FindEmphasisSpans(doc, line))
        {
            // Inline code is the one emphasis-family run whose content isn't prose.
            if (text[span.Start - origin] == '`') Blank(span.Start - origin, span.End - origin);
        }

        foreach (var link in MarkdownSyntax.FindLinkSpans(doc, line))
        {
            Blank(link.Start - origin, link.TextStart - origin);
            Blank(link.TextEnd - origin, link.End - origin);
        }

        foreach (var emoji in MarkdownSyntax.FindEmojiSpans(doc, line))
            Blank(emoji.Start - origin, emoji.End - origin);

        // Matched against the original text, so a tag or URL is found even where an earlier pass
        // already blanked part of it; blanking twice is harmless.
        foreach (Match m in HtmlTag.Matches(text)) Blank(m.Index, m.Index + m.Length);
        foreach (Match m in BareUrl.Matches(text)) Blank(m.Index, m.Index + m.Length);

        return new string(chars);
    }

    /// <summary>
    /// Which lines belong to a fenced code block, fences included, indexed by 1-based line number
    /// (index 0 unused). An unterminated fence runs to the end of the document, matching how the
    /// highlighter colours it.
    /// </summary>
    /// <remarks>
    /// One pass over the document rather than <see cref="MarkdownSyntax.TryGetEnclosingFenceBlock"/>
    /// per line, which walks from the top each time; the renderer caches the result per document
    /// version, so this runs once per edit, not once per visible line per redraw.
    /// </remarks>
    public static bool[] FencedLines(TextDocument doc)
    {
        var fenced = new bool[doc.LineCount + 1];
        int openStart = 0;
        char openChar = '\0';

        for (int n = 1; n <= doc.LineCount; n++)
        {
            var line = doc.GetLineByNumber(n);
            bool isFence = MarkdownSyntax.IsFenceDelimiterLine(doc, line);

            if (openChar == '\0')
            {
                if (isFence) { openChar = doc.GetCharAt(line.Offset); openStart = n; }
            }
            else if (isFence && doc.GetCharAt(line.Offset) == openChar)
            {
                for (int i = openStart; i <= n; i++) fenced[i] = true;
                openChar = '\0';
            }
        }

        if (openChar != '\0')
            for (int i = openStart; i <= doc.LineCount; i++) fenced[i] = true;

        return fenced;
    }

    /// <summary>The range in <paramref name="ranges"/> containing <paramref name="column"/>, if any —
    /// both edges inclusive, so a click just after the last letter still finds the word.</summary>
    public static SpellingRange? At(IReadOnlyList<SpellingRange> ranges, int column)
    {
        foreach (var range in ranges)
            if (column >= range.Start && column <= range.End) return range;
        return null;
    }
}
