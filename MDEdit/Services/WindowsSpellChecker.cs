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

    private readonly List<ISpellChecker> _checkers;

    /// <summary>The language tags actually being checked against, in the order they were chosen.</summary>
    public IReadOnlyList<string> Languages { get; }

    private WindowsSpellChecker(List<ISpellChecker> checkers, List<string> languages)
    {
        _checkers = checkers;
        Languages = languages;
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

            return checkers.Count == 0 ? null : new WindowsSpellChecker(checkers, languages);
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
            foreach (var checker in _checkers)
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
            foreach (var checker in _checkers)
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
    /// language flags it again — here or in any other application using the same API.
    /// </summary>
    public void AddToDictionary(string word)
    {
        foreach (var checker in _checkers)
        {
            try { checker.Add(word); }
            catch (COMException) { /* best effort per language */ }
        }
    }

    public void Dispose()
    {
        foreach (var checker in _checkers)
            Marshal.FinalReleaseComObject(checker);
        _checkers.Clear();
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
