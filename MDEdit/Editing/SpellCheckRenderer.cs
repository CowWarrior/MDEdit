using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace MDEdit.Editing;

/// <summary>
/// Draws a red squiggle under each misspelled word (Requirements.md §2). Only ever draws: it never
/// touches the document, so spell checking can't change a single character of what the user wrote.
/// </summary>
/// <remarks>
/// <b>A background renderer, like the table grid and the accent bar</b>, because it decorates text
/// without reserving space for anything; on <see cref="KnownLayer.Selection"/>, the layer AvalonEdit's
/// own search highlight uses, which sits under the glyphs, so a squiggle in the descender area never
/// covers a letter. <c>BackgroundGeometryBuilder.GetRectsForSegment</c> gives the word's on-screen
/// rectangles in both editor modes, already accounting for markers WYSIWYG hides and for wrapping.
/// <para>
/// <b>Checks lazily, only what is on screen, and caches by masked line text</b>: a line is checked
/// the first time it is drawn and then answered from <see cref="_cache"/> until its text changes, so
/// typing costs one check for the edited line rather than one per visible line per keystroke. Keying
/// by text rather than line number means an unchanged line keeps its result however lines above it
/// move. <see cref="Invalidate"/> clears it when the answers themselves change (a word added to the
/// dictionary).
/// </para>
/// <para>
/// The squiggle is a fixed pixel size rather than scaling with zoom, like the 1px table hairlines:
/// it marks a word rather than being part of the text.
/// </para>
/// </remarks>
internal sealed class SpellCheckRenderer : IBackgroundRenderer
{
    private const int CacheLimit = 5000;
    private const double WaveStep = 2.0;

    private static readonly Pen SquigglePen = CreatePen();

    private readonly Func<string, IReadOnlyList<SpellingRange>> _check;
    private readonly Dictionary<string, IReadOnlyList<SpellingRange>> _cache = new(StringComparer.Ordinal);
    private ITextSourceVersion? _fencedVersion;
    private bool[] _fenced = [];

    public SpellCheckRenderer(Func<string, IReadOnlyList<SpellingRange>> check) => _check = check;

    /// <summary>Whether squiggles are drawn at all — anything but Off under View → Spelling.</summary>
    public bool Enabled { get; set; }

    public KnownLayer Layer => KnownLayer.Selection;

    /// <summary>Forgets every cached answer, after the checker's answers have changed.</summary>
    public void Invalidate() => _cache.Clear();

    /// <summary>
    /// The misspelled ranges on <paramref name="line"/>, relative to its start — empty for a line
    /// inside a code fence. Shared with the right-click menu, so the menu offers suggestions for
    /// exactly the words that are underlined.
    /// </summary>
    public IReadOnlyList<SpellingRange> ErrorsOn(TextDocument doc, DocumentLine line)
    {
        if (line.Length == 0 || IsFenced(doc, line.LineNumber)) return [];

        var masked = SpellCheckText.Mask(doc, line);
        if (string.IsNullOrWhiteSpace(masked)) return [];
        if (_cache.TryGetValue(masked, out var cached)) return cached;

        if (_cache.Count >= CacheLimit) _cache.Clear();
        var errors = _check(masked);
        _cache[masked] = errors;
        return errors;
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (!Enabled || !textView.VisualLinesValid || textView.Document is not { } doc) return;

        foreach (var visualLine in textView.VisualLines)
        {
            // A visual line can span several document lines (a collapsed table delimiter row).
            for (var line = visualLine.FirstDocumentLine; line is not null; line = line.NextLine)
            {
                foreach (var error in ErrorsOn(doc, line))
                {
                    var segment = new TextSegment { StartOffset = line.Offset + error.Start, Length = error.Length };
                    foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
                        DrawSquiggle(drawingContext, rect);
                }
                if (line == visualLine.LastDocumentLine) break;
            }
        }
    }

    private bool IsFenced(TextDocument doc, int lineNumber)
    {
        // Recomputed once per document version, not per line: see SpellCheckText.FencedLines.
        if (!ReferenceEquals(_fencedVersion, doc.Version) || _fenced.Length != doc.LineCount + 1)
        {
            _fenced = SpellCheckText.FencedLines(doc);
            _fencedVersion = doc.Version;
        }
        return lineNumber < _fenced.Length && _fenced[lineNumber];
    }

    private static void DrawSquiggle(DrawingContext drawingContext, Rect rect)
    {
        if (rect.Width < 1) return;

        double y = rect.Bottom - 1;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(rect.Left, y), isFilled: false, isClosed: false);
            bool up = true;
            for (double x = rect.Left + WaveStep; x <= rect.Right; x += WaveStep, up = !up)
                context.LineTo(new Point(x, up ? y - WaveStep : y), isStroked: true, isSmoothJoin: false);
        }
        geometry.Freeze();
        drawingContext.DrawGeometry(null, SquigglePen, geometry);
    }

    private static Pen CreatePen()
    {
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35)), 1.0);
        pen.Freeze();
        return pen;
    }
}
