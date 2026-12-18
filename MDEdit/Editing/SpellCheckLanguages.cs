namespace MDEdit.Editing;

/// <summary>
/// Which Windows spell-checking languages to check against (Requirements.md §2): the pure half of
/// <c>Services/WindowsSpellChecker</c>, kept apart so the choice is unit-testable.
/// </summary>
/// <remarks>
/// <b>The user's own Windows languages, not every language Windows can check.</b> A word passes if
/// any active language accepts it, so each extra language makes the checker more lenient; checking
/// against every installed dictionary would let a typo through whenever it happened to be a word
/// somewhere. The languages the user has added in Windows are the ones they actually write in.
/// <para>
/// An exact tag wins. Failing that, the first supported tag with the same primary language is used —
/// say <c>en-US</c> for <c>en-CA</c> — on the view that a near dialect flags far fewer real words than
/// no checking at all flags typos; its spellings may disagree on a few words (colour/color), which is
/// visible and harmless.
/// </para>
/// </remarks>
internal static class SpellCheckLanguages
{
    /// <param name="userLanguages">The user's Windows languages, in their preferred order.</param>
    /// <param name="supported">Every tag the Windows spell checker supports.</param>
    /// <param name="uiLanguage">Used only when <paramref name="userLanguages"/> is empty.</param>
    public static IReadOnlyList<string> Choose(
        IReadOnlyList<string> userLanguages, IReadOnlyList<string> supported, string uiLanguage)
    {
        var candidates = userLanguages.Count > 0 ? userLanguages : [uiLanguage];
        var chosen = new List<string>();

        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;

            var match = supported.FirstOrDefault(s => string.Equals(s, candidate, StringComparison.OrdinalIgnoreCase))
                ?? supported.FirstOrDefault(s => string.Equals(PrimaryLanguage(s), PrimaryLanguage(candidate), StringComparison.OrdinalIgnoreCase));

            if (match is not null && !chosen.Contains(match, StringComparer.OrdinalIgnoreCase))
                chosen.Add(match);
        }

        return chosen;
    }

    // "en" from "en-CA", "zh" from "zh-Hans-CN".
    private static string PrimaryLanguage(string tag)
    {
        int dash = tag.IndexOf('-');
        return dash < 0 ? tag : tag[..dash];
    }
}
