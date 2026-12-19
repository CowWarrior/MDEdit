using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MDEdit.Editing;

namespace MDEdit.Services;

internal sealed class AppSettings
{
    public bool WordWrap { get; set; }
    public bool ShowLineNumbers { get; set; } = true;
    // "Light", "Dark", or "System" — parsed leniently by ThemeService.Parse.
    public string Theme { get; set; } = "System";
    // Live-preview ("WYSIWYG") editor mode toggle — see the View > Editor Mode menu.
    public bool LivePreview { get; set; }
    // Whether WYSIWYG mode fetches and renders http(s):// images (Requirements.md §5), from
    // View > Load Remote Images. Defaults to FALSE and must stay that way: fetching a remote
    // image just from having a document open discloses to its host that the document was opened —
    // the tracking-pixel concern email clients guard against. With this off MDEdit issues no
    // network request for a document's images at all; see ImageElementGenerator.RemoteEnabled
    // and RemoteImageLoader's class comment for how that is structurally guaranteed.
    // Deliberately NOT in EditorPreferences: that object is replaced wholesale by
    // PreferencesWindow's Cancel and Reset, and it is purely presentational — a privacy setting
    // must not be revertible by a dialog that never showed it.
    public bool LoadRemoteImages { get; set; }
    // Whether saving first replaces literal emoji characters with their catalogue shortcodes
    // (Requirements.md §1, View > Convert Emoji on Save), exactly as the Format menu command does.
    // Defaults to FALSE: this rewrites the document's own content, and a save that silently edits
    // what the user wrote has to be asked for rather than assumed.
    // Deliberately NOT in EditorPreferences, for the same reason as LoadRemoteImages and ZoomLevel:
    // that object is replaced wholesale by PreferencesWindow's Cancel and Reset, and a behaviour
    // setting must not be revertible by a dialog that never showed it.
    public bool ConvertEmojiOnSave { get; set; }
    // Most-recently-used file paths, newest first — see the File > Recent Files menu.
    // Kept in shape by Editing/RecentFiles, which also sanitizes it on load.
    public List<string> RecentFiles { get; set; } = [];
    // The release ("Major.Minor.Build") ReleaseNotes.md was last auto-shown for — see
    // MainWindow.MaybeShowReleaseNotesOnFirstRun and Editing/ReleaseNotesGate. Empty means never shown.
    public string LastReleaseNotesVersionShown { get; set; } = "";
    // Whether the one-time "make MDEdit your default app?" question has been asked (Requirements.md
    // §1, Editing/DefaultAppsGate). Asked once, ever — Help > Set Default Apps reaches the same
    // Settings page afterwards. Top-level like the others: nothing in PreferencesWindow shows it.
    public bool DefaultAppsPromptShown { get; set; }
    // How many characters the status bar's character count charges per line break — 0, 1, or 2
    // (Requirements.md §9). Defaults to 2 so an upgrading user's displayed count doesn't change:
    // that was the only behavior before this setting existed (Editor.Document.TextLength counts
    // a CRLF literally). See Editing/CharacterCounter.
    public int LineBreakCharWeight { get; set; } = 2;
    // Whether the status bar's word count includes Markdown markers such as "#", "-" and "**"
    // standing on their own (Requirements.md §9, View > Count Markdown Markers as Words). Defaults
    // to FALSE, so the count approximates what a reader of the rendered document sees. A view
    // setting the Preferences dialog never shows, hence top-level. See Editing/WordCounter.
    public bool CountMarkdownMarkersAsWords { get; set; }
    // Whether misspelled words are underlined (Requirements.md §2; false is Off under View > Spelling
    // and in the status-bar selector, anything else true). Defaults
    // to TRUE: it only ever draws, never changes the text, so having it on costs nothing a user
    // didn't see. Top-level for the same reason as the toggles above. See Services/WindowsSpellChecker.
    public bool CheckSpelling { get; set; } = true;
    // A language tag to check against alone (the status-bar selector), or null for Auto — every
    // language the user has added in Windows. Resolved through SpellCheckLanguages.ResolveForced, so
    // a tag Windows no longer offers falls back to Auto. Off is CheckSpelling, not a value here, so
    // choosing Off leaves the language chosen before in place.
    public string? SpellCheckLanguage { get; set; }
    // Editor zoom as a multiplier of the configured base sizes, 0.10–5.00 (Requirements.md §6,
    // View > Zoom). 1.0 means "exactly what Preferences says", so zoom is always relative to the
    // user's own styling rather than to a fixed point size. Deliberately NOT in EditorPreferences,
    // for the same reason as LoadRemoteImages above: that object is replaced wholesale by
    // PreferencesWindow's Cancel and Reset, and a view setting must not be reverted by a dialog
    // that never showed it. Sanitized on load via Editing/ZoomLevels; MainWindow.SetZoom is the
    // only writer, and it never touches EditorPreferences — zoom scales a copy at render time.
    public double ZoomLevel { get; set; } = ZoomLevels.Default;
    // WYSIWYG/code fonts and formatted-span colors (Requirements.md §6, View > Preferences).
    // See MainWindow.ApplyEditorPreferences.
    public EditorPreferences EditorPreferences { get; set; } = new();
}

/// <summary>
/// User-customizable fonts and per-construct colors (Requirements.md §6). Every default below is
/// copied exactly from what was previously hardcoded in <c>MarkdownLineColorizer</c>,
/// <c>Resources/Markdown.xshd</c> (plus <c>MainWindow.DarkHighlightColors</c> for the dark half),
/// <c>BlockquoteAccentBarRenderer</c>, and <c>HorizontalRuleRenderer</c> — so a fresh or upgrading
/// install renders identically to before this setting existed, until the user opens Preferences.
/// Colors are hex strings (e.g. "#0057AE"), parsed via <c>ColorConverter.ConvertFromString</c>.
/// Only constructs that already had an assigned color are customizable — Bold/Italic/BoldItalic
/// (weight/style only) and Underline (a decoration, not a color) have nothing to customize, and
/// table grid lines/header shading are structural chrome, not a formatted span.
/// </summary>
internal sealed class EditorPreferences
{
    /// <summary>
    /// Schema version of the <c>settings.json</c> this came from — 0 for a file written before the
    /// stamp existed, <see cref="CurrentVersion"/> for anything this build has saved.
    /// </summary>
    /// <remarks>
    /// <b>Nothing reads this today, and it is kept deliberately.</b> The one-time fold of a
    /// pre-per-element file was removed once the affected installs stopped being worth ~500 lines
    /// (an unrecognized property is ignored by System.Text.Json, so such a file loads and lands on
    /// current defaults). What the stamp still buys is the ability to tell, later, what schema a
    /// file was written with — which any future migration or defaults-revision mechanism needs and
    /// cannot reconstruct after the fact. Dropping it would leave every file written from now on
    /// unidentifiable.
    /// <para>
    /// <b>Deliberately has no initializer, and is stamped by <see cref="SettingsService.Save"/>
    /// rather than by the constructor.</b> System.Text.Json leaves a property initializer in place
    /// when the property is absent from the JSON, so initializing this to
    /// <see cref="CurrentVersion"/> would make an unstamped file claim to be current — exactly the
    /// distinction the field exists to preserve. Stamping on write is also what the value honestly
    /// means: the schema the file was written with, not the schema some in-memory object believes in.
    /// </para>
    /// </remarks>
    public int Version { get; set; }

    public const int CurrentVersion = 3;

    /// <summary>
    /// The revision of this build's shipped defaults — see <see cref="ModeStyles.WysiwygDefaults"/>
    /// and <see cref="ModeStyles.SourceDefaults"/>. <b>Bump this whenever a shipped default value
    /// changes</b>; that is the entire mechanism by which the new value reaches an install whose
    /// <c>settings.json</c> was written before it.
    /// </summary>
    /// <remarks>
    /// History: 2 added the <c>searchMatch</c> element (the Find highlight). Its key is absent from
    /// any file written before it, and the bump is what makes
    /// <see cref="ModeStyles.ReapplyUntouchedDefaults"/> add it. 3 retuned its dark background
    /// (#1A5233 → #0B4B26) and added the <c>selection</c> element, whose defaults are all unset.
    /// </remarks>
    public const int CurrentDefaultsRevision = 3;

    /// <summary>
    /// The defaults revision the <c>settings.json</c> this came from was written with — 0 for any
    /// file written before the mechanism existed.
    /// </summary>
    /// <remarks>
    /// <b>Deliberately separate from <see cref="Version"/>, not folded into it.</b>
    /// <see cref="Version"/> is the <i>schema</i>: it changes when the shape of this object changes,
    /// and a mismatch may need code to convert. This is the <i>content</i>: it changes when a shipped
    /// value changes, and a mismatch needs only <see cref="ModeStyles.ReapplyUntouchedDefaults"/>.
    /// Conflating them would mean every schema bump silently re-applied defaults, and every retuned
    /// colour had to claim to be a schema change.
    /// <para>No initializer, for exactly the reason given on <see cref="Version"/>.</para>
    /// </remarks>
    public int DefaultsRevision { get; set; }

    /// <summary>
    /// Per-element styling for WYSIWYG mode and for source mode, kept fully independent
    /// (Requirements.md §6): the two modes render the same document for different purposes, so a
    /// heading may be large and proportional in one and plain mono in the other.
    /// </summary>
    /// <remarks>
    /// The defaults reproduce today's rendering exactly — see
    /// <see cref="ModeStyles.WysiwygDefaults"/> for how each of the old special cases (heading
    /// scaling being WYSIWYG-only, code staying mono when the base font flips) becomes an ordinary
    /// default rather than a branch in rendering code.
    /// </remarks>
    public ModeStyles Wysiwyg { get; set; } = ModeStyles.WysiwygDefaults();
    public ModeStyles Source { get; set; } = ModeStyles.SourceDefaults();

    /// <summary>
    /// Replaces anything a hand-edited file may have nulled outright.
    /// </summary>
    /// <remarks>
    /// The non-nullable declarations do not stop System.Text.Json producing null, and everything
    /// downstream would NRE — which <see cref="SettingsService.Load"/>'s catch filter does not
    /// cover, so it would fail startup rather than fall back to defaults. Same hazard the
    /// <c>EditorPreferences</c> null-guard in <see cref="SettingsService.Deserialize"/> already
    /// covers, one level down.
    /// </remarks>
    internal void Normalize()
    {
        Wysiwyg ??= ModeStyles.WysiwygDefaults();
        Source ??= ModeStyles.SourceDefaults();
        Wysiwyg.Normalize();
        Source.Normalize();
    }

    /// <summary>
    /// Brings a just-deserialized instance up to this build's defaults: reconstructs
    /// <see cref="ModeStyles.TouchedElements"/> if the file predates it, then re-applies current
    /// defaults to every element the user has never set.
    /// </summary>
    /// <remarks>
    /// <b>The order is load-bearing.</b> A file written before touch tracking deserializes with an
    /// <i>empty</i> touched set, which reads as "the user has never set anything" — so re-applying
    /// defaults first would wipe every customization it holds. <see cref="Version"/> is what
    /// distinguishes such a file, and this is precisely the use the stamp was kept for when the
    /// one-time migration was deleted.
    /// </remarks>
    internal void UpgradeToCurrentDefaults()
    {
        if (Version < CurrentVersion)
        {
            Wysiwyg.InferTouchedElements(ModeStyles.WysiwygDefaults());
            Source.InferTouchedElements(ModeStyles.SourceDefaults());
        }

        if (DefaultsRevision >= CurrentDefaultsRevision) return;

        Wysiwyg.ReapplyUntouchedDefaults(ModeStyles.WysiwygDefaults());
        Source.ReapplyUntouchedDefaults(ModeStyles.SourceDefaults());
        DefaultsRevision = CurrentDefaultsRevision;
    }
}

/// <summary>
/// One editor mode's complete text styling (Requirements.md §6): a base font every element inherits
/// from, plus per-element overrides keyed by <see cref="StyledElements"/>'s stable keys.
/// </summary>
/// <remarks>
/// WYSIWYG and source mode each own one of these, fully independent. That independence is what lets
/// every special case in the old rendering code become an ordinary default here — see
/// <see cref="WysiwygDefaults"/>.
/// </remarks>
internal sealed class ModeStyles
{
    /// <summary>The family every element inherits unless it sets <see cref="ElementStyle.FontFamily"/>.</summary>
    public string BaseFontFamily { get; set; } = "";

    /// <summary>The size, in WPF device-independent units, that <see cref="ElementStyle.FontScale"/> multiplies.</summary>
    public double BaseFontSize { get; set; } = DefaultBaseFontSize;

    /// <summary>
    /// Per-element overrides. An absent key inherits everything — equivalent to an
    /// <see cref="ElementStyle"/> with every property null, so nothing needs to enumerate
    /// <see cref="StyledElements.All"/> to stay valid.
    /// </summary>
    public Dictionary<string, ElementStyle> Elements { get; set; } = new();

    /// <summary>
    /// Keys of the elements the user has actually set in Preferences, as opposed to those still
    /// sitting at whatever this build ships as the default (Requirements.md §6). Read only by
    /// <see cref="ReapplyUntouchedDefaults"/>; nothing in the render path consults it.
    /// </summary>
    /// <remarks>
    /// <b>This exists because <see cref="ElementStyle"/>'s nullable fields cannot express it.</b>
    /// There, null means "inherit" — a rendering instruction — so "never set" and "deliberately set
    /// to a value that happens to equal the default" are indistinguishable. That is why retuning a
    /// shipped default used to reach nobody who had ever saved a <c>settings.json</c>: every element
    /// the file carried won over the code's defaults forever, and the only recovery was Preferences →
    /// Reset to Default, which discards the user's own work along with the stale value.
    /// <para>
    /// A separate set rather than making every field tri-state: it leaves the 20 × 9 style model and
    /// <c>StyleResolver</c> completely untouched, and <c>ModeStyleEditor</c> becomes the single place
    /// that records a touch — one writer, rather than nine per element.
    /// </para>
    /// </remarks>
    public HashSet<string> TouchedElements { get; set; } = [];

    /// <summary>
    /// The style for one element, created on demand. For <b>editing</b> only — rendering reads
    /// <see cref="Elements"/> directly, since creating entries during a redraw would mutate the
    /// settings from the render loop.
    /// </summary>
    public ElementStyle Style(string key)
    {
        if (!Elements.TryGetValue(key, out var style))
            Elements[key] = style = new ElementStyle();
        return style;
    }

    /// <summary>
    /// This mode's styling with every size multiplied by <paramref name="factor"/> — how zoom is
    /// applied (Requirements.md §6).
    /// </summary>
    /// <remarks>
    /// Scaling <see cref="BaseFontSize"/> alone scales <i>everything</i>, because every other size is
    /// a multiple of it: <c>StyleResolver.EmSize</c> resolves each element as
    /// <c>BaseFontSize * FontScale</c>, and <c>Editor.FontSize</c> — which every generator reads back
    /// as <c>GlobalTextRunProperties.FontRenderingEmSize</c> — is set from it too. So headings, code,
    /// table cells, the drawn task checkbox, bullets and emoji all follow with no per-construct work,
    /// and the relative sizes the user configured are preserved exactly.
    /// <para>
    /// <b>Returns a copy and never mutates this instance</b> — the spec makes non-destructiveness
    /// explicit, so zoom must never be able to become a permanent edit to the user's Preferences.
    /// </para>
    /// <para>
    /// <b><see cref="Elements"/> is shared by reference, not cloned</b>, which is deliberate: the
    /// render path only ever reads it (see the remarks on <see cref="Style"/> — that is the one
    /// mutating accessor and it is for editing only), so a live Preferences edit shows through
    /// without anything having to re-clone or invalidate. The copy is rebuilt on every apply anyway.
    /// </para>
    /// </remarks>
    public ModeStyles Scaled(double factor) => new()
    {
        BaseFontFamily = BaseFontFamily,
        BaseFontSize = BaseFontSize * factor,
        Elements = Elements,
        // Shared by reference for the same reason as Elements above. Nothing on the render path
        // reads it, but a copy carrying an empty set would look authoritative and read as "the user
        // has never set anything" to any future caller that did.
        TouchedElements = TouchedElements,
    };

    /// <summary>Replaces collections a hand-edited file may have nulled — see <see cref="EditorPreferences.Normalize"/>.</summary>
    internal void Normalize()
    {
        Elements ??= new();
        TouchedElements ??= [];
    }

    /// <summary>
    /// Copies <paramref name="defaults"/> over every element the user has never set, leaving those
    /// in <see cref="TouchedElements"/> exactly as they are.
    /// </summary>
    /// <remarks>
    /// Elements present here but absent from <paramref name="defaults"/> are left alone: the defaults
    /// tables define every key in <c>StyledElements.All</c>, so that can only be junk from a
    /// hand-edited file, and deleting a key nothing renders from buys nothing.
    /// </remarks>
    internal void ReapplyUntouchedDefaults(ModeStyles defaults)
    {
        // Normal's family and size live on the mode rather than in its ElementStyle, so they follow
        // Normal's touch mark — the same coupling "Reset this element" already has to honour.
        if (!TouchedElements.Contains(StyledElements.Normal))
        {
            BaseFontFamily = defaults.BaseFontFamily;
            BaseFontSize = defaults.BaseFontSize;
        }

        foreach (var (key, fallback) in defaults.Elements)
        {
            if (TouchedElements.Contains(key)) continue;
            Style(key).CopyFrom(fallback);
        }
    }

    /// <summary>
    /// Best-effort reconstruction of <see cref="TouchedElements"/> for a <c>settings.json</c> written
    /// before the set existed: an element differing from <paramref name="defaults"/> was necessarily
    /// set by hand, so it is marked touched and protected from <see cref="ReapplyUntouchedDefaults"/>.
    /// </summary>
    /// <remarks>
    /// <b>Conservative in the one direction that matters.</b> An element the user set to a value that
    /// happens to equal the current default is read as untouched, costing at worst a later default
    /// change reaching a value they had chosen anyway. The reverse mistake would silently discard
    /// real customization, so it is the one this must never make.
    /// <para>
    /// Comparing against <i>current</i> defaults rather than a frozen historical table is what keeps
    /// the deleted baseline-table approach out of this codebase, and it degrades safely if defaults
    /// have moved since the file was written: an element sitting at a superseded default differs from
    /// the current one, so it is preserved rather than overwritten. Such a file simply doesn't
    /// benefit from that particular revision — it is never damaged by it.
    /// </para>
    /// </remarks>
    internal void InferTouchedElements(ModeStyles defaults)
    {
        if (BaseFontFamily != defaults.BaseFontFamily || BaseFontSize != defaults.BaseFontSize)
            TouchedElements.Add(StyledElements.Normal);

        foreach (var (key, style) in Elements)
        {
            if (!defaults.Elements.TryGetValue(key, out var fallback) || !style.Matches(fallback))
                TouchedElements.Add(key);
        }
    }

    // The editor's pre-Requirements-§6 hardcoded values, kept as the defaults so an unmodified or
    // upgrading install renders identically. MainWindow.xaml's editor carries the same two.
    internal const string CodeFontStack = "Cascadia Code, Consolas, Courier New";
    internal const string ProseFont = "Arial";
    internal const double DefaultBaseFontSize = 14.0;

    /// <summary>
    /// Source mode: all-mono, no heading scaling — code and prose share one fixed-width base, which
    /// is why nothing here overrides <see cref="ElementStyle.FontFamily"/> or
    /// <see cref="ElementStyle.FontScale"/>.
    /// </summary>
    public static ModeStyles SourceDefaults() => new()
    {
        BaseFontFamily = CodeFontStack,
        BaseFontSize = DefaultBaseFontSize,
        Elements = SharedElementDefaults(),
    };

    /// <summary>
    /// WYSIWYG mode: identical to <see cref="SourceDefaults"/> apart from the base family and the
    /// two deltas applied below. Written as "source defaults plus deltas" rather than as a second
    /// full table on purpose — the differences between the modes are the interesting part, and this
    /// way they can't drift apart silently when a color changes.
    /// </summary>
    public static ModeStyles WysiwygDefaults()
    {
        var elements = SharedElementDefaults();

        // Typora-ish heading scaling, previously MarkdownLineColorizer.HeadingScale gated on
        // LivePreviewEnabled. Expressing it as a WYSIWYG-only default is what retires that gate:
        // source mode simply leaves FontScale null, which resolves to 1.0.
        elements[StyledElements.Heading1].FontScale = 1.6;
        elements[StyledElements.Heading2].FontScale = 1.4;
        elements[StyledElements.Heading3].FontScale = 1.25;
        elements[StyledElements.Heading4].FontScale = 1.15;
        elements[StyledElements.Heading5].FontScale = 1.05;
        // Heading 6 stays at 1.0 — left null rather than set explicitly, matching HeadingScale's
        // own default arm.

        // Code keeps the fixed-width family when the base flips to a proportional one. This was
        // Markdown.xshd pinning fontFamily on InlineCode/CodeBlock in *both* modes; as a per-mode
        // default it needs no pinning in source mode, where the base is already mono.
        elements[StyledElements.InlineCode].FontFamily = CodeFontStack;
        elements[StyledElements.CodeBlock].FontFamily = CodeFontStack;

        // Hyperlinks underline in WYSIWYG only: there the markers are hidden and the link text
        // reads as a document's link, where underlining is the near-universal convention. In source
        // mode the surrounding [text](url) is visible and already says "link", so underlining it as
        // well would just be noise on syntax the user is looking straight at.
        elements[StyledElements.Link].Decoration = ElementStyle.DecorationUnderline;

        // Both modes strike (see SharedElementDefaults); WYSIWYG additionally drops the grey, so
        // struck text reads at ordinary document colour rather than doubly deleted. Source keeps the
        // grey, where dimming is a useful second cue while reading raw syntax.
        var strikethrough = elements[StyledElements.Strikethrough];
        strikethrough.ForegroundLight = null;
        strikethrough.ForegroundDark = null;

        return new ModeStyles
        {
            BaseFontFamily = ProseFont,
            BaseFontSize = DefaultBaseFontSize,
            Elements = elements,
        };
    }

    // Every color, weight, style and decoration that applied in both editor modes before this
    // setting existed — copied from MarkdownLineColorizer, Resources/Markdown.xshd and the old
    // MainWindow.DarkHighlightColors. EditorPreferencesTests pins each one.
    private static Dictionary<string, ElementStyle> SharedElementDefaults() => new()
    {
        // Body text: everything inherits. Its family and size are the mode's base rather than
        // fields here, so this entry carries only weight/italic/colour — all unset, which leaves
        // the editor at normal weight in the theme's own foreground, exactly as before §6.
        [StyledElements.Normal] = new(),

        // All six heading levels share one color; only the weight differs, and it splits at 3 —
        // exactly MarkdownLineColorizer's old "level <= 3 ? Bold : SemiBold". SemiBold is why
        // weight is a named value rather than a bold checkbox.
        [StyledElements.Heading1] = Heading(ElementStyle.WeightBold),
        [StyledElements.Heading2] = Heading(ElementStyle.WeightBold),
        [StyledElements.Heading3] = Heading(ElementStyle.WeightBold),
        [StyledElements.Heading4] = Heading(ElementStyle.WeightSemiBold),
        [StyledElements.Heading5] = Heading(ElementStyle.WeightSemiBold),
        [StyledElements.Heading6] = Heading(ElementStyle.WeightSemiBold),

        // Weight is pinned Normal, not left to inherit, because the old ColorLine call forced it:
        // a "> **bold**" line rendered entirely at normal weight, the line-wide styling flattening
        // the emphasis inside it. Set explicitly so an unmodified install still does — but now
        // reachable, so anyone who wants bold to survive inside a quote can set it to inherit.
        [StyledElements.Blockquote] = new()
        {
            FontWeight = ElementStyle.WeightNormal,
            Italic = true,
            ForegroundLight = "#6A737D",
            ForegroundDark = "#8B949E",
        },

        // Also drives the table's delimiter row and pipe dimming — one color for several structural
        // marks, as before this setting existed. Weight pinned Normal for the same reason as
        // blockquote above.
        [StyledElements.HorizontalRule] = new()
        {
            FontWeight = ElementStyle.WeightNormal,
            ForegroundLight = "#BBBBBB",
            ForegroundDark = "#484F58",
        },

        [StyledElements.Bold] = new() { FontWeight = ElementStyle.WeightBold },
        [StyledElements.Italic] = new() { Italic = true },
        [StyledElements.BoldItalic] = new() { FontWeight = ElementStyle.WeightBold, Italic = true },

        // Actually struck, in both modes. Before per-element styling this was grey text and nothing
        // more — AvalonEdit could always draw the strike, nothing ever asked it to. Source mode
        // keeps the grey alongside it (the WYSIWYG delta drops it; see WysiwygDefaults).
        [StyledElements.Strikethrough] = new()
        {
            Decoration = ElementStyle.DecorationStrikethrough,
            ForegroundLight = "#888888",
            ForegroundDark = "#8B949E",
        },

        // Background only — highlighted text keeps the editor's standard foreground.
        [StyledElements.Highlight] = new()
        {
            BackgroundLight = "#F5E7A3",
            BackgroundDark = "#6A5E2E",
        },

        [StyledElements.Underline] = new() { Decoration = ElementStyle.DecorationUnderline },

        [StyledElements.InlineCode] = CodeColors(),
        [StyledElements.CodeBlock] = CodeColors(),

        [StyledElements.Link] = new()
        {
            ForegroundLight = "#0065BD",
            ForegroundDark = "#58A6FF",
        },

        [StyledElements.ListMarker] = new()
        {
            ForegroundLight = "#005CC5",
            ForegroundDark = "#79C0FF",
        },

        [StyledElements.Comment] = new()
        {
            Italic = true,
            ForegroundLight = "#888888",
            ForegroundDark = "#8B949E",
        },

        // The Find highlight, painted under the text, so only the background means anything (see
        // StyledElements.SearchMatch). Light keeps AvalonEdit's own LightGreen, unchanged and
        // already legible under dark text (11.8:1 against body text). Dark replaces it: LightGreen
        // under the dark theme's #DCDCDC body text was 1.03:1, i.e. matches were unreadable. A deep
        // green keeps the colour association while giving 7.5:1 against body text, 4.1:1 against
        // the heading/link blue and 5.6:1 against the amber code text, and still stands out from
        // the #1E1E1E editor surface (1.6:1). Chosen by the owner from a sample, over an earlier
        // #1A5233. Deliberately not yellow, which Highlight (==text==) already uses.
        [StyledElements.SearchMatch] = new()
        {
            BackgroundLight = "#90EE90",
            BackgroundDark = "#0B4B26",
        },

        // Everything unset: that restores AvalonEdit's own selection style (the system highlight
        // colour at 70% opacity, system highlight-text colour), which the owner judged legible in
        // both themes. An explicit value would also pin one blue for every machine, where the
        // system colour follows the user's own Windows setting.
        [StyledElements.Selection] = new(),
    };

    private static ElementStyle Heading(string weight) => new()
    {
        FontWeight = weight,
        ForegroundLight = "#0057AE",
        ForegroundDark = "#58A6FF",
    };

    // Inline code and fenced code blocks share one palette, as they always have. A fresh instance
    // per element rather than a shared one: they are independently editable in Preferences.
    //
    // A deliberate terminal look, chosen rather than inherited: green on black in light theme,
    // amber on the dark surface in dark theme. These are NOT the pre-§6 values (#C7254E on #FEF2F2
    // / #FF7B72), so they are the one place the "unmodified install renders identically" bar is
    // knowingly given up — an upgrading install lands on these too.
    private static ElementStyle CodeColors() => new()
    {
        ForegroundLight = "#00FF33",
        ForegroundDark = "#FFB000",
        BackgroundLight = "#000000",
        BackgroundDark = "#30363D",
    };
}

/// <summary>
/// One element's style overrides within a single editor mode. <b>Every property is nullable and
/// null means inherit</b> — that distinction is load-bearing: a value equal to the base today must
/// not silently become pinned, or changing the base font would stop propagating to it.
/// </summary>
/// <remarks>
/// The nullable shape maps 1:1 onto AvalonEdit's own semantics, verified against
/// <c>HighlightingColorizer.ApplyColorToElement</c> (tag v6.3.1, the release this project's
/// 6.3.1.120 package ships): it rebuilds the typeface from the element's *current* one for whichever
/// of family/style/weight are null, so an unset field costs nothing and inherits correctly with no
/// code here.
/// </remarks>
internal sealed class ElementStyle
{
    public const string WeightNormal = "Normal";
    public const string WeightSemiBold = "SemiBold";
    public const string WeightBold = "Bold";

    public const string DecorationNone = "None";
    public const string DecorationUnderline = "Underline";
    public const string DecorationStrikethrough = "Strikethrough";

    /// <summary>Null inherits the mode's <see cref="ModeStyles.BaseFontFamily"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FontFamily { get; set; }

    /// <summary>
    /// Multiplier on the mode's base size; null means 1.0. A multiplier rather than an absolute
    /// point size so it survives a change to the base — the same shape heading scaling already had.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? FontScale { get; set; }

    /// <summary>Null inherits; otherwise one of the <c>Weight*</c> constants.</summary>
    /// <remarks>
    /// Named rather than a bool specifically to keep <see cref="WeightSemiBold"/> expressible —
    /// headings 4–6 are SemiBold today, and a Bold checkbox would default them to Normal and render
    /// them lighter than they are now.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FontWeight { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Italic { get; set; }

    /// <summary>Null inherits; otherwise one of the <c>Decoration*</c> constants.</summary>
    /// <remarks>
    /// One field rather than separate Underline and Strikethrough flags because AvalonEdit cannot
    /// render both: <c>ApplyColorToElement</c>'s second <c>SetTextDecorations</c> call *replaces*
    /// the first rather than merging, so setting both would silently yield strikethrough alone.
    /// Making them mutually exclusive here means the UI can never express something that won't
    /// render.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Decoration { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ForegroundLight { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ForegroundDark { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BackgroundLight { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BackgroundDark { get; set; }

    /// <summary>
    /// Overwrites every property from <paramref name="other"/>, in place.
    /// </summary>
    /// <remarks>
    /// In place rather than returning a copy because callers hand out references to these — the
    /// Preferences editor holds one for the selected element — so replacing the instance would
    /// leave the editor writing into an object nothing reads any more.
    /// </remarks>
    public void CopyFrom(ElementStyle other)
    {
        FontFamily = other.FontFamily;
        FontScale = other.FontScale;
        FontWeight = other.FontWeight;
        Italic = other.Italic;
        Decoration = other.Decoration;
        ForegroundLight = other.ForegroundLight;
        ForegroundDark = other.ForegroundDark;
        BackgroundLight = other.BackgroundLight;
        BackgroundDark = other.BackgroundDark;
    }

    /// <summary>
    /// Whether every property equals <paramref name="other"/>'s — the comparison behind
    /// <see cref="ModeStyles.InferTouchedElements"/>.
    /// </summary>
    /// <remarks>
    /// A named method rather than an <c>Equals</c> override or a record: these are mutable and handed
    /// out by reference (the Preferences editor holds one for the selected element and writes through
    /// it), so value-equality semantics would be actively misleading for a type used as an identity
    /// everywhere else.
    /// </remarks>
    public bool Matches(ElementStyle other)
        => FontFamily == other.FontFamily
        && FontScale == other.FontScale
        && FontWeight == other.FontWeight
        && Italic == other.Italic
        && Decoration == other.Decoration
        && ForegroundLight == other.ForegroundLight
        && ForegroundDark == other.ForegroundDark
        && BackgroundLight == other.BackgroundLight
        && BackgroundDark == other.BackgroundDark;
}

internal static class SettingsService
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MDEdit", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return Deserialize(File.ReadAllText(SettingsPath));
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Missing, corrupt, or unreadable — fall back to defaults rather than fail startup.
        }
        return new AppSettings();
    }

    /// <summary>
    /// Parses settings JSON into a usable <see cref="AppSettings"/>. Split out from
    /// <see cref="Load"/>, which owns the fixed file path, so this is reachable from tests without
    /// touching <c>%AppData%</c>.
    /// </summary>
    /// <remarks>
    /// A file written before per-element styling needs no conversion: its flat properties are simply
    /// unrecognized, which System.Text.Json ignores, so it loads and lands on current defaults. That
    /// is the whole recovery story now — see <see cref="EditorPreferences.Version"/>.
    /// </remarks>
    internal static AppSettings Deserialize(string json)
    {
        var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();

        // An explicit "editorPreferences": null in a hand-edited file deserializes as null despite
        // the non-nullable declaration, and everything downstream would hit an NRE — which Load's
        // catch filter doesn't cover, so it would fail startup rather than fall back to defaults.
        settings.EditorPreferences ??= new EditorPreferences();
        settings.EditorPreferences.Normalize();

        // Re-applies any default this build has changed to the elements the user has never set —
        // without this, a file that has been saved once wins over the code's defaults forever.
        settings.EditorPreferences.UpgradeToCurrentDefaults();

        return settings;
    }

    public static void Save(AppSettings settings)
    {
        // Stamp the schema the file is being written with, so the next Load can tell a
        // per-element file from a pre-per-element one. See EditorPreferences.Version for why this
        // can't be a property initializer instead.
        settings.EditorPreferences.Version = EditorPreferences.CurrentVersion;
        // Likewise the defaults the file is being written against, so the next Load can tell whether
        // any shipped default has moved since.
        settings.EditorPreferences.DefaultsRevision = EditorPreferences.CurrentDefaultsRevision;

        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings));
    }
}
