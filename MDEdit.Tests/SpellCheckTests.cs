using ICSharpCode.AvalonEdit.Document;
using MDEdit.Editing;
using Xunit;

namespace MDEdit.Tests;

/// <summary>
/// The pure halves of spell checking (Requirements.md §2): which Windows languages are chosen, and
/// what text the checker is allowed to see. The Windows API itself is not exercised — that would be
/// executing the OS checker, and its answers vary by machine.
/// </summary>
public class SpellCheckTests
{
    private static readonly string[] Supported = ["en-US", "en-GB", "en-CA", "fr-FR", "fr-CA", "es-ES"];

    // ---- SpellCheckLanguages.Choose ----

    [Fact]
    public void Choose_TakesEveryUserLanguage_InTheirOrder()
    {
        var chosen = SpellCheckLanguages.Choose(["en-CA", "fr-CA"], Supported, "en-US");
        Assert.Equal(["en-CA", "fr-CA"], chosen);
    }

    [Fact]
    public void Choose_IgnoresSupportedLanguagesTheUserDoesNotWriteIn()
    {
        // Every extra language makes the checker more lenient, so installed-but-unused ones stay out.
        var chosen = SpellCheckLanguages.Choose(["fr-CA"], Supported, "en-US");
        Assert.Equal(["fr-CA"], chosen);
    }

    [Fact]
    public void Choose_FallsBackToTheSamePrimaryLanguage()
    {
        var chosen = SpellCheckLanguages.Choose(["en-AU", "fr-BE"], Supported, "en-US");
        Assert.Equal(["en-US", "fr-FR"], chosen);
    }

    [Fact]
    public void Choose_MatchesTagsCaseInsensitively_AndReturnsTheSupportedSpelling()
    {
        var chosen = SpellCheckLanguages.Choose(["EN-ca"], Supported, "en-US");
        Assert.Equal(["en-CA"], chosen);
    }

    [Fact]
    public void Choose_DoesNotRepeatALanguageReachedTwice()
    {
        // en-AU and en-NZ both fall back to en-US.
        var chosen = SpellCheckLanguages.Choose(["en-AU", "en-NZ"], Supported, "fr-CA");
        Assert.Equal(["en-US"], chosen);
    }

    [Fact]
    public void Choose_UsesTheUiLanguage_OnlyWhenTheUserListIsEmpty()
    {
        Assert.Equal(["fr-CA"], SpellCheckLanguages.Choose([], Supported, "fr-CA"));
        Assert.Equal(["en-CA"], SpellCheckLanguages.Choose(["en-CA"], Supported, "fr-CA"));
    }

    [Fact]
    public void Choose_ReturnsNothing_WhenNoLanguageIsSupported()
    {
        Assert.Empty(SpellCheckLanguages.Choose(["ja-JP", ""], Supported, "ja-JP"));
    }

    // ---- SpellCheckLanguages.Others ----

    [Fact]
    public void Others_ExcludesAutosLanguages_AndSortsTheRest()
    {
        var others = SpellCheckLanguages.Others(["fr-FR", "en-CA", "es-ES", "fr-CA", "de-DE"], ["en-CA", "fr-CA"]);
        Assert.Equal(["de-DE", "es-ES", "fr-FR"], others);
    }

    [Fact]
    public void Others_IgnoresCaseAndDuplicates()
    {
        var others = SpellCheckLanguages.Others(["EN-ca", "es-ES", "ES-es", ""], ["en-CA"]);
        Assert.Equal(["es-ES"], others);
    }

    // ---- SpellCheckLanguages.ResolveForced ----

    [Fact]
    public void ResolveForced_NullOrBlankMeansAuto()
    {
        Assert.Null(SpellCheckLanguages.ResolveForced(null, ["en-CA", "fr-CA"]));
        Assert.Null(SpellCheckLanguages.ResolveForced("  ", ["en-CA", "fr-CA"]));
    }

    [Fact]
    public void ResolveForced_ReturnsTheAvailableSpelling()
    {
        Assert.Equal("fr-CA", SpellCheckLanguages.ResolveForced("FR-ca", ["en-CA", "fr-CA"]));
    }

    [Fact]
    public void ResolveForced_AStaleTagFallsBackToAuto_NotToNothing()
    {
        // A language removed from Windows must not leave the checker with no language at all.
        Assert.Null(SpellCheckLanguages.ResolveForced("de-DE", ["en-CA", "fr-CA"]));
    }

    // ---- SpellCheckText.Mask ----

    private static string Mask(string line)
    {
        var doc = new TextDocument(line);
        return SpellCheckText.Mask(doc, doc.GetLineByNumber(1));
    }

    // In the expected strings '~' stands for a blanked character, so the blanks can be counted.
    [Theory]
    [InlineData("plain prose stays", "plain prose stays")]
    [InlineData("a `codez` b", "a ~~~~~~~ b")]
    [InlineData("see [the docz](https://x.com/pagez) now", "see ~the docz~~~~~~~~~~~~~~~~~~~~~~ now")]
    [InlineData("an ![alt textz](imagez.png) here", "an ~~alt textz~~~~~~~~~~~~~ here")]
    [InlineData("ha :joy: ha", "ha ~~~~~ ha")]
    [InlineData("<u>underlinez</u> done", "~~~underlinez~~~~ done")]
    [InlineData("go to https://examplez.com/pathz now", "go to ~~~~~~~~~~~~~~~~~~~~~~~~~~ now")]
    [InlineData("or www.examplez.com", "or ~~~~~~~~~~~~~~~~")]
    public void Mask_BlanksEverythingButProse(string line, string expected)
    {
        Assert.Equal(line.Length, expected.Length); // guards the test data itself
        Assert.Equal(expected.Replace('~', ' '), Mask(line));
    }

    [Fact]
    public void Mask_AlwaysKeepsTheLineLength()
    {
        const string line = "# Title with `code`, a [link](url), <b>tag</b> and :smile:";
        Assert.Equal(line.Length, Mask(line).Length);
    }

    [Fact]
    public void Mask_LeavesUncataloguedShortcodesAsText()
    {
        // Not an emoji, so it's prose like any other word — the checker may flag it.
        Assert.Equal("a :notanemojiz: b", Mask("a :notanemojiz: b"));
    }

    [Fact]
    public void Mask_KeepsEmphasisContent()
    {
        // The checker ignores the punctuation; the words inside must still be checked.
        Assert.Equal("**boldz** and _italz_", Mask("**boldz** and _italz_"));
    }

    [Fact]
    public void Mask_DoesNotTreatComparisonsAsATag()
    {
        Assert.Equal("a < b and c > d", Mask("a < b and c > d"));
    }

    // ---- SpellCheckText.FencedLines ----

    [Fact]
    public void FencedLines_MarksTheFencesAndEverythingBetween()
    {
        var doc = new TextDocument("prose\n```\ncodez\n```\nmore");
        var fenced = SpellCheckText.FencedLines(doc);
        Assert.Equal([false, false, true, true, true, false], fenced);
    }

    [Fact]
    public void FencedLines_AnUnterminatedFenceRunsToTheEnd()
    {
        var doc = new TextDocument("prose\n~~~\ncodez\nmore");
        Assert.Equal([false, false, true, true, true], SpellCheckText.FencedLines(doc));
    }

    [Fact]
    public void FencedLines_ATildeFenceIsNotClosedByBackticks()
    {
        var doc = new TextDocument("~~~\n```\ncodez\n~~~\nprose");
        Assert.Equal([false, true, true, true, true, false], SpellCheckText.FencedLines(doc));
    }

    // ---- SpellCheckText.At ----

    [Fact]
    public void At_FindsTheRange_InclusiveOfBothEdges()
    {
        SpellingRange[] ranges = [new(2, 4), new(10, 3)];
        Assert.Equal(new SpellingRange(2, 4), SpellCheckText.At(ranges, 2));
        Assert.Equal(new SpellingRange(2, 4), SpellCheckText.At(ranges, 6));
        Assert.Equal(new SpellingRange(10, 3), SpellCheckText.At(ranges, 11));
        Assert.Null(SpellCheckText.At(ranges, 8));
    }
}
