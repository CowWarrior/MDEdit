using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using MDEdit.Editing;
using Microsoft.Win32;

namespace MDEdit.Services;

/// <summary>
/// Spell checking through the <b>Windows Spell Checking API</b> (Requirements.md §2), the checker
/// built into Windows since Windows 8 — the only one MDEdit uses. Nothing is bundled: the
/// dictionaries are those of the languages installed in Windows, and words the user adds go to
/// Windows' own per-user word list (<c>%AppData%\Microsoft\Spelling</c>), not to anything MDEdit keeps.
/// </summary>
/// <remarks>
/// <b>Several languages at once, and a word is misspelled only if every one of them says so.</b>
/// A bilingual writer mixes languages freely, so checking against one would flag every word of the
/// other; accepting a word any active dictionary knows is what makes English and French in the same
/// document workable. The cost — a typo that happens to be a real word in the other language goes
/// unflagged — is the one any multi-language checker pays.
/// <para>
/// <b>Never fails the editor.</b> <see cref="TryCreate"/> returns null when the API or every language
/// is unavailable, and every call into it is caught: spell checking is an aid, and a COM error must
/// cost the underline, not the document.
/// </para>
/// <para>
/// Every call happens on the UI thread, which created the objects; checks are per line and cached by
/// the renderer, so they are short and infrequent enough not to need a worker.
/// </para>
/// </remarks>
internal sealed class WindowsSpellChecker : IDisposable
{
    // ---- COM declarations, from spellcheck.h (Windows SDK 10.0.26100.0) ----
    // Method order is the vtable order and must match the header exactly; property getters are
    // declared as get_ methods so their slots are explicit.

    private static readonly Guid SpellCheckerFactoryClsid = new("7AB36653-1796-484B-BDFA-E74F1DB7C1DC");

    [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellCheckerFactory
    {
        IEnumString get_SupportedLanguages();
        [return: MarshalAs(UnmanagedType.Bool)]
        bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string languageTag);
        ISpellChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string languageTag);
    }

    [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellChecker
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_LanguageTag();
        IEnumSpellingError Check([MarshalAs(UnmanagedType.LPWStr)] string text);
        IEnumString Suggest([MarshalAs(UnmanagedType.LPWStr)] string word);
        void Add([MarshalAs(UnmanagedType.LPWStr)] string word);
        void Ignore([MarshalAs(UnmanagedType.LPWStr)] string word);
        void AutoCorrect([MarshalAs(UnmanagedType.LPWStr)] string from, [MarshalAs(UnmanagedType.LPWStr)] string to);
        byte GetOptionValue([MarshalAs(UnmanagedType.LPWStr)] string optionId);
        IEnumString get_OptionIds();
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Id();
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_LocalizedName();
        uint add_SpellCheckerChanged(IntPtr handler);
        void remove_SpellCheckerChanged(uint eventCookie);
        IntPtr GetOptionDescription([MarshalAs(UnmanagedType.LPWStr)] string optionId);
        IEnumSpellingError ComprehensiveCheck([MarshalAs(UnmanagedType.LPWStr)] string text);
    }

    [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumSpellingError
    {
        // S_OK with an error, S_FALSE at the end — so the HRESULT has to be seen, not thrown.
        [PreserveSig] int Next(out ISpellingError? value);
    }

    [ComImport, Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellingError
    {
        uint get_StartIndex();
        uint get_Length();
        CorrectiveAction get_CorrectiveAction();
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Replacement();
    }

    private enum CorrectiveAction
    {
        None = 0,
        GetSuggestions = 1,
        Replace = 2,
        Delete = 3,
    }

    private const int SOk = 0;
    private const int MaxSuggestions = 6;

    // ---- Wrapper ----

    private readonly ISpellCheckerFactory _factory;
    // Auto's checkers, one per entry in Languages, created up front.
    private readonly List<ISpellChecker> _checkers;
    // Checkers for OtherLanguages, created the first time one is forced and kept: Windows may offer
    // many dictionaries, and opening every one at startup would be waste for languages never used.
    private readonly Dictionary<string, ISpellChecker> _others = new(StringComparer.OrdinalIgnoreCase);
    // The subset Check/Suggest/AddToDictionary use: Auto's checkers, or the one forced language's.
    private List<ISpellChecker> _active;

    /// <summary>The user's own Windows languages that can be checked — what Auto checks against.</summary>
    public IReadOnlyList<string> Languages { get; }

    /// <summary>
    /// Every other language Windows can check, offered only to be forced alone and never part of
    /// Auto, since each language in Auto makes it more lenient.
    /// </summary>
    public IReadOnlyList<string> OtherLanguages { get; }

    /// <summary><see cref="Languages"/> then <see cref="OtherLanguages"/>: every tag that can be forced.</summary>
    public IReadOnlyList<string> AllLanguages => [.. Languages, .. OtherLanguages];

    private WindowsSpellChecker(ISpellCheckerFactory factory, List<ISpellChecker> checkers, List<string> languages, IReadOnlyList<string> others)
    {
        _factory = factory;
        _checkers = checkers;
        _active = checkers;
        Languages = languages;
        OtherLanguages = others;
    }

    /// <summary>
    /// Checks against <paramref name="languageTag"/> alone, or against every language in
    /// <see cref="Languages"/> when it is null (Auto). Callers resolve the tag through
    /// <see cref="SpellCheckLanguages.ResolveForced"/> against <see cref="AllLanguages"/> first, so an
    /// unknown tag means Auto here too. Returns false, and falls back to Auto, when a language from
    /// <see cref="OtherLanguages"/> fails to open.
    /// </summary>
    public bool SetActiveLanguage(string? languageTag)
    {
        _active = _checkers;
        if (languageTag is null) return true;

        for (int i = 0; i < Languages.Count; i++)
        {
            if (!string.Equals(Languages[i], languageTag, StringComparison.OrdinalIgnoreCase)) continue;
            _active = [_checkers[i]];
            return true;
        }

        if (!OtherLanguages.Contains(languageTag, StringComparer.OrdinalIgnoreCase)) return false;
        if (!_others.TryGetValue(languageTag, out var checker))
        {
            try { checker = _factory.CreateSpellChecker(languageTag); }
            catch (COMException) { return false; }
            _others[languageTag] = checker;
        }
        _active = [checker];
        return true;
    }

    /// <summary>
    /// A checker for the user's Windows languages (<see cref="SpellCheckLanguages.Choose"/>), or null
    /// when the API is missing or none of those languages has a Windows dictionary.
    /// </summary>
    public static WindowsSpellChecker? TryCreate()
    {
        try
        {
            if (Type.GetTypeFromCLSID(SpellCheckerFactoryClsid) is not { } type
                || Activator.CreateInstance(type) is not ISpellCheckerFactory factory)
                return null;

            var supported = ReadAll(factory.get_SupportedLanguages());
            var chosen = SpellCheckLanguages.Choose(ReadWindowsUserLanguages(), supported, CurrentUiLanguage());

            var checkers = new List<ISpellChecker>();
            var languages = new List<string>();
            foreach (var tag in chosen)
            {
                try
                {
                    checkers.Add(factory.CreateSpellChecker(tag));
                    languages.Add(tag);
                }
                catch (COMException) { /* that one language is unusable; keep the rest */ }
            }

            // With none of the user's own languages usable, Auto would check nothing, so the feature
            // stays unavailable rather than showing a selector whose default does nothing.
            if (checkers.Count == 0) return null;
            return new WindowsSpellChecker(factory, checkers, languages, SpellCheckLanguages.Others(supported, languages));
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or TypeLoadException or PlatformNotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// The misspelled ranges in <paramref name="text"/> — those every active language flags.
    /// Ranges are relative to <paramref name="text"/>.
    /// </summary>
    public IReadOnlyList<SpellingRange> Check(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];

        try
        {
            HashSet<SpellingRange>? common = null;
            foreach (var checker in _active)
            {
                var flagged = ReadErrors(checker.Check(text));
                if (common is null) common = flagged;
                else common.IntersectWith(flagged);
                if (common.Count == 0) return [];
            }

            if (common is null) return [];
            var result = common.ToList();
            result.Sort((a, b) => a.Start.CompareTo(b.Start));
            return result;
        }
        catch (COMException)
        {
            return [];
        }
    }

    /// <summary>
    /// Suggested replacements for <paramref name="word"/>, gathered from each language that flags
    /// it, without duplicates and capped at a handful — a context menu, not a thesaurus.
    /// </summary>
    public IReadOnlyList<string> Suggest(string word)
    {
        var suggestions = new List<string>();
        try
        {
            foreach (var checker in _active)
            {
                if (ReadErrors(checker.Check(word)).Count == 0) continue; // this language accepts it
                foreach (var suggestion in ReadAll(checker.Suggest(word)))
                {
                    if (suggestions.Count >= MaxSuggestions) return suggestions;
                    if (!suggestions.Contains(suggestion, StringComparer.Ordinal)) suggestions.Add(suggestion);
                }
            }
        }
        catch (COMException) { /* return whatever was gathered */ }
        return suggestions;
    }

    /// <summary>
    /// Adds <paramref name="word"/> to Windows' user dictionary for every active language, so no
    /// language flags it again — here or in any other application using the same API. With a forced
    /// language, only that language's list gets it: a French name added while checking French alone
    /// shouldn't quietly become English too.
    /// </summary>
    public void AddToDictionary(string word)
    {
        foreach (var checker in _active)
        {
            try { checker.Add(word); }
            catch (COMException) { /* best effort per language */ }
        }
    }

    public void Dispose()
    {
        foreach (var checker in _checkers.Concat(_others.Values))
            Marshal.FinalReleaseComObject(checker);
        _checkers.Clear();
        _others.Clear();
        _active = [];
        Marshal.FinalReleaseComObject(_factory);
    }

    private static HashSet<SpellingRange> ReadErrors(IEnumSpellingError errors)
    {
        var ranges = new HashSet<SpellingRange>();
        while (errors.Next(out var error) == SOk && error is not null)
        {
            // CorrectiveAction.None marks no problem at all; everything else is something the user
            // should look at (a misspelling, an autocorrect candidate, a repeated word).
            if (error.get_CorrectiveAction() != CorrectiveAction.None)
                ranges.Add(new SpellingRange((int)error.get_StartIndex(), (int)error.get_Length()));
        }
        return ranges;
    }

    private static List<string> ReadAll(IEnumString strings)
    {
        var result = new List<string>();
        var buffer = new string[1];
        while (strings.Next(1, buffer, IntPtr.Zero) == SOk)
            result.Add(buffer[0]);
        return result;
    }

    // The user's languages as Windows lists them under Settings → Time & language → Language, in
    // their preferred order. Undocumented as an API but stable since Windows 8; an absent value just
    // means falling back to the UI language.
    private static IReadOnlyList<string> ReadWindowsUserLanguages()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\International\User Profile");
            return key?.GetValue("Languages") as string[] ?? [];
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static string CurrentUiLanguage() => System.Globalization.CultureInfo.CurrentUICulture.Name;
}
