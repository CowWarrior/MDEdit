using MDEdit.Editing;

namespace MDEdit.Tests;

// WordCounter (Requirements.md §9): the status bar's word count in both modes — counting Markdown
// markers as words, or (the default) approximating the text a reader of the rendered document sees.
public class WordCounterTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("   \t  ", 0)]
    [InlineData("one", 1)]
    [InlineData("one two  three", 3)]
    [InlineData("one\ntwo\r\nthree\rfour", 4)]
    [InlineData("trailing break\n", 2)]
    public void PlainText_CountsTheSameEitherWay(string text, int expected)
    {
        Assert.Equal(expected, WordCounter.Count(text, countMarkers: false));
        Assert.Equal(expected, WordCounter.Count(text, countMarkers: true));
    }

    [Theory]
    [InlineData("# Heading here", 2, 3)]
    [InlineData("###### Six", 1, 2)]
    [InlineData("- bullet item", 2, 3)]
    [InlineData("* star item", 2, 3)]
    [InlineData("1. numbered item", 2, 3)]
    [InlineData("12) other numbering", 2, 3)]
    [InlineData("- [ ] open task", 2, 5)]
    [InlineData("- [x] done task", 2, 4)]
    [InlineData("> quoted text", 2, 3)]
    [InlineData("> > - nested quote list", 3, 6)]
    public void LeadingBlockMarkers_CountOnlyWhenAskedFor(string line, int withoutMarkers, int withMarkers)
    {
        Assert.Equal(withoutMarkers, WordCounter.Count(line, countMarkers: false));
        Assert.Equal(withMarkers, WordCounter.Count(line, countMarkers: true));
    }

    [Theory]
    // A marker must be followed by whitespace to be one, so these stay ordinary words.
    [InlineData("#hashtag", 1)]
    [InlineData("-5 degrees", 2)]
    [InlineData("1.5 metres", 2)]
    [InlineData("2026 was good", 3)]
    public void MarkerLookalikes_StillCountAsWords(string line, int expected)
    {
        Assert.Equal(expected, WordCounter.Count(line, countMarkers: false));
    }

    [Theory]
    // Inline markers attached to a word are part of it, so it counts once in either mode.
    [InlineData("some **bold** and _italic_ text", 5)]
    [InlineData("a [link](https://example.com) here", 3)]
    [InlineData("an `inline code` span", 4)]
    public void AttachedInlineMarkers_DoNotChangeTheCount(string line, int expected)
    {
        Assert.Equal(expected, WordCounter.Count(line, countMarkers: false));
        Assert.Equal(expected, WordCounter.Count(line, countMarkers: true));
    }

    [Theory]
    [InlineData("---", 0, 1)]
    [InlineData("* * *", 0, 3)]
    [InlineData("word ** spaced ** word", 3, 5)]
    [InlineData("| Name | Age |", 2, 5)]
    [InlineData("| --- | :-: |", 0, 5)]
    public void StandaloneMarkers_CountOnlyWhenAskedFor(string line, int withoutMarkers, int withMarkers)
    {
        Assert.Equal(withoutMarkers, WordCounter.Count(line, countMarkers: false));
        Assert.Equal(withMarkers, WordCounter.Count(line, countMarkers: true));
    }

    [Fact]
    public void FenceLines_AreSkippedButCodeInsideCounts()
    {
        const string text = "```csharp\nvar x = 1;\n```";

        // "var", "x", "1;" — the '=' has no letter or digit.
        Assert.Equal(3, WordCounter.Count(text, countMarkers: false));
        // Every run: "```csharp", "var", "x", "=", "1;", "```".
        Assert.Equal(6, WordCounter.Count(text, countMarkers: true));
    }

    [Fact]
    public void MultiLineDocument_SumsItsLines()
    {
        const string text = "# Title\r\n\r\nFirst paragraph here.\r\n\r\n- one\r\n- two\r\n";

        Assert.Equal(6, WordCounter.Count(text, countMarkers: false));
        Assert.Equal(9, WordCounter.Count(text, countMarkers: true));
    }
}
