using System.Text.RegularExpressions;

namespace MDEdit.Editing;

/// <summary>
/// The status bar's word count (Requirements.md §9), for the whole document or a selection.
/// </summary>
/// <remarks>
/// <b>Two ways of counting, chosen from View → Count Markdown Markers as Words.</b>
/// <list type="bullet">
/// <item>Counting markers: every run of non-whitespace is a word, exactly as a plain-text counter
/// would see the file — so a heading's <c>#</c> and a list's <c>-</c> each count.</item>
/// <item>Not counting them (the default): the count approximates what a reader of the rendered
/// document sees. A run counts only if it contains at least one letter or digit, which drops
/// standalone markers wherever they sit (<c>-</c>, <c>**</c>, <c>|</c>, <c>---</c>, <c>&gt;</c>);
/// a line's leading block markers are stripped first, so a numbered list's <c>1.</c> and a task's
/// <c>[x]</c> don't count despite carrying a digit or letter; and fence lines are skipped whole,
/// since <c>```csharp</c> is syntax rather than prose.</item>
/// </list>
/// <para>
/// <b>Deliberately an approximation, not a renderer.</b> Inline markers attached to a word stay part
/// of it — <c>**bold**</c> is one word, as is <c>[link](url)</c> — which is the right count without
/// having to parse them. Text inside fenced code blocks, HTML comments and link URLs separated by
/// spaces still counts. A selection is counted as if it began a line, so selecting from the middle
/// of a line can treat a word-like <c>-</c> there as a list marker; the difference is at most a word.
/// </para>
/// <para>
/// Takes a <see cref="string"/> rather than a <c>TextDocument</c> because the caller already has the
/// text materialized for the byte count (<c>MainWindow.UpdateDocumentStats</c>), and a selection is
/// a string anyway. It walks the text once without splitting it, so a large document allocates
/// nothing per line.
/// </para>
/// </remarks>
internal static class WordCounter
{
    // A line's leading block markers, in the order they can stack: blockquote '>'s, then one of a
    // heading run, a bullet or a numbered marker, then a task box. Each marker must be followed by
    // whitespace or the end of the line, so "#hashtag", "-5" and "1.5" stay words.
    private static readonly Regex LeadingMarkers = new(
        @"^[ \t]*(?:>[ \t]*)*(?:(?:#{1,6}|[-*+]|\d{1,9}[.)])(?=[ \t]|$))?[ \t]*(?:\[[ xX]\](?=[ \t]|$))?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // An opening or closing fence: up to three spaces of indent, then ``` or ~~~.
    private static readonly Regex FenceLine = new(
        @"^ {0,3}(?:`{3,}|~{3,})",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static int Count(string text, bool countMarkers)
    {
        int words = 0;
        int lineStart = 0;

        while (lineStart <= text.Length)
        {
            int lineEnd = text.IndexOfAny(['\r', '\n'], lineStart);
            if (lineEnd < 0) lineEnd = text.Length;

            words += CountLine(text, lineStart, lineEnd - lineStart, countMarkers);

            if (lineEnd >= text.Length) break;
            // A CRLF is one break, not two empty lines.
            lineStart = lineEnd + (text[lineEnd] == '\r' && lineEnd + 1 < text.Length && text[lineEnd + 1] == '\n' ? 2 : 1);
        }

        return words;
    }

    private static int CountLine(string text, int start, int length, bool countMarkers)
    {
        if (length == 0) return 0;

        int position = start;
        int end = start + length;

        if (!countMarkers)
        {
            if (FenceLine.Match(text, start, length).Success) return 0;
            position += LeadingMarkers.Match(text, start, length).Length;
        }

        int words = 0;
        bool inWord = false;
        bool hasLetterOrDigit = false;

        for (; position < end; position++)
        {
            char c = text[position];
            if (char.IsWhiteSpace(c))
            {
                if (inWord && (countMarkers || hasLetterOrDigit)) words++;
                inWord = false;
                hasLetterOrDigit = false;
            }
            else
            {
                inWord = true;
                hasLetterOrDigit |= char.IsLetterOrDigit(c);
            }
        }

        if (inWord && (countMarkers || hasLetterOrDigit)) words++;
        return words;
    }
}
