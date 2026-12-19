# MDEdit — Business Requirements

MDEdit is a desktop application for creating and editing Markdown documents. It targets users who write in Markdown regularly and want a dedicated, lightweight editor that stays out of the way: fast to open, comfortable to type in, and aware enough of Markdown syntax to make formatting effortless. The editor supports both Markdown and plain text files, offers real-time syntax highlighting to keep the structure of a document visible while writing, and provides a full set of formatting commands so common Markdown constructs can be inserted without remembering the exact syntax. A WYSIWYG mode displays the formatted output directly in the editor rather than the raw syntax, revealing the underlying Markdown around the cursor so it stays editable at all times.

## 1. Document Management

- The user can create a new empty document at any time.
- The user can open a second editor window from the File menu, so more than one document can be
  worked on at once. Each window is independent: its own document, its own unsaved-changes prompt,
  and closing one leaves the others open. Independence extends to settings — each window reads them
  when it opens, so a change made in one window does not reach the others until they are reopened,
  and the last window to save a setting is the one whose choice persists.
- The user can open an existing Markdown file (`.md`, `.markdown`) or plain text file (`.txt`) from disk.
- Double-clicking a file MDEdit is associated with opens that file, and keeps doing so after the
  application updates.
- The user chooses whether MDEdit is their default app for `.md`, `.markdown` and `.txt`; the
  application never sets a default itself.
  - MDEdit is offered as a choice for all three in Windows' "Open with" list and Default apps settings.
  - On first run it asks once whether the user would like to make it their default, and if so opens
    the Windows Settings page where they choose. It does not ask again.
  - Help → Set Default Apps opens the same page at any time.
- The user can save the current document to its existing location.
- The user can save the current document to a new location and file type (Save As), choosing between Markdown and plain text formats.
- The user can have saving first convert literal emoji characters to their catalogue shortcodes,
  from a setting that persists between sessions. It applies to the whole document on every save,
  whether Save or Save As, and does exactly what the manual command does — leaving characters with
  no catalogue entry, and anything inside inline code or a fenced code block, untouched. **It is off
  by default**, since it rewrites the document's own content, and one undo reverses the conversion
  without undoing the save.
- When there are unsaved changes and the user attempts to create a new document, open another file, or close the application, the user is prompted to save, discard, or cancel the operation.
- The user can reopen a recently used document from an MRU (most recently used) list in the File menu.
  - The list holds the ten most recent documents, newest first, and persists between sessions.
  - A document joins the list when it is opened, and when it is saved to a new location via Save As.
    The same file never appears twice, however it was reached.
  - Choosing an entry prompts to save any unsaved changes first, exactly as Open does.
  - Choosing an entry whose file no longer exists reports this and offers to remove it from the list,
    rather than failing silently or leaving a dead entry behind.
  - The user can clear the list.
- The title bar and status bar always reflect the current filename and whether the document has unsaved changes.

## 2. Editing

- The user can type and edit text freely regardless of file format.
- The editor supports standard text operations: undo, redo, cut, copy, paste, and select all.
- The editor supports a find/search function within the current document, reachable via Ctrl+F or Edit → Find.
  The current match is selected, and every other match is highlighted in a colour that keeps its
  text readable in both themes; both colours can be changed in Preferences (§6).
- The user can replace text in the current document, reachable via Ctrl+H or Edit → Replace. Replace
  works from the same panel as find and shares its match options, so switching between searching and
  replacing does not mean re-entering the search term. The user can replace the current match and
  move to the next, or replace every match at once; replacing all is a single undo step, so one
  Ctrl+Z restores the document rather than unwinding the replacements one at a time *(planned)*
- Misspelled words are underlined with a red squiggle as the user types, in both editor modes,
  on by default. A selector at the right of the status bar, marked with a spell-check icon so its
  purpose is clear at a glance, shows the current state; it and View → Spelling offer the same
  choices, which are also how checking is switched on or off: **Off**, **Auto** (the user's own
  Windows languages, below) or one language alone: any of the user's languages, or, under More Languages, any other
  language Windows can check. Those others can only be used alone and are never part of Auto, since
  each extra language lets more typos through. Only languages Windows can actually check are listed.
  The choice is remembered between sessions. Spell checking
  never changes the text by itself:
  - **Windows' own spell checker only.** MDEdit uses the Windows Spell Checking API (Windows 8 and
    later) and ships no dictionary of its own. It checks against the languages the user has added in
    Windows (Settings → Time & language → Language), several at once, so English and French can be
    mixed in one document: a word is underlined only if none of those languages knows it. Where
    Windows has no dictionary for an exact language, the nearest variant of the same language is
    used (US English for Australian English, say). With no usable language at all, the menu item is
    disabled with an explanation and the status-bar selector is hidden. A language chosen alone that
    Windows later stops offering falls back to Auto.
  - **Only prose is checked.** Inline code and fenced code blocks, link and image targets, emoji
    shortcodes, HTML tags and bare web addresses are skipped. A link's text and an image's alt text
    are prose and are checked.
  - **Suggestions on request only.** Right-clicking an underlined word offers up to six suggestions;
    picking one replaces that word, as one undo step. Add to Dictionary adds the word to Windows' own
    per-user word list, so it stops being underlined in MDEdit and in other applications using the
    same Windows spell checker. Right-clicking anywhere else does nothing, as before.
- The user can copy the document as **World Anvil BBCode** from Edit → Copy as BBCode, for pasting
  into World Anvil's editor. It converts the lines the selection touches, or the whole document when
  nothing is selected, widened so a table or fenced code block is never cut in half. It is export
  only: the document is not changed, and MDEdit neither imports nor edits BBCode. Every construct
  MDEdit renders converts to its World Anvil tag, with these deliberate choices:
  - Headings of every level become `[h1]`–`[h6]`, though World Anvil documents only four.
  - Highlight becomes `[mark]`, which World Anvil restricts to its Grandmaster tier.
  - Task items become World Anvil's `[]` and `[c]` checkboxes inside a bulleted list.
  - A numbered list becomes `[ol]`, which World Anvil numbers itself, so the source's numbers are not kept.
  - A remote image becomes `[img:url]`. A local image becomes visible bold placeholder text,
    `IMAGE: path (alt text)`, since it must be uploaded to World Anvil by hand, which supplies the
    tag to paste over it.
  - Inline code and code blocks both become `[code]`, which World Anvil shows on a line of its own.
  - Emoji become icons, since World Anvil refuses to save an article containing emoji. Each emoji,
    whether written as a `:shortcode:` or typed directly, becomes a Font Awesome icon
    (`[section:fa-solid …] [/section]`, which World Anvil restricts to its Grandmaster tier), or one of
    World Anvil's free checklist icons for ✅ ❌ ➕ ➖. An emoji with no matching icon is kept as its
    `:shortcode:` text, inside code as well as everywhere else. An emoji MDEdit doesn't know at all is
    removed, so the article can always be saved.
  - HTML comments become World Anvil's hidden `/* … */` comments.
  - Plain text containing `[` is wrapped in `[noparse]` so World Anvil does not read it as a tag.
  - A hard line break becomes `[br]`. Table column alignment and reference-link URLs have no
    World Anvil equivalent and are dropped.

## 3. Markdown Formatting

The editor provides commands to insert or toggle Markdown formatting in any open document, regardless of file type. When text is selected, the command wraps the selection; when no text is selected, the command inserts the syntax and positions the cursor ready for input.

Commands that work on whole lines — bullet list, numbered list, task list, blockquote, and the
headings — apply to **every line the selection touches**, not only the first. Where a selection spans
a mixture, the command normalizes rather than flipping each line independently: it marks the lines
that aren't yet marked, so pressing it a second time clears them all. Blank lines inside a multi-line
selection are left alone, though the command still applies to a blank line when it is the only one
selected, since that is how a list is started. The whole affected block stays selected afterwards, and
one undo reverses the entire change.

The numbered list command numbers the selected lines in sequence — 1, 2, 3 — rather than repeating the
same number. Numbering continues across any blank lines within the selection, and a line that already
carries a number is renumbered in place.

### Inline formatting
- Bold
- Italic
- Strikethrough
- Inline code
- Highlight — `==text==`
- Superscript — `X^2^`
- Subscript — `H~2~O`
- Underline — `<u>text</u>`

### Block formatting
- Heading levels 1 through 6, grouped under a Heading submenu in the Format menu, each with its own
  keyboard shortcut. The toolbar carries 1–3 only, those being much the most frequently used
- Fenced code block
- Blockquote
- Bullet (unordered) list item
- Numbered (ordered) list item
- Task list item — `- [ ] todo` / `- [x] done`; the command inserts an unchecked item, adds a box to an existing bullet item, and toggles an existing task between checked and unchecked

### Insertions
- Hyperlink (inserts link syntax with placeholder text and URL)
- Table — inserts a starter table (header row, delimiter row, three body rows) with the cursor placed in the first header cell. Column alignment via `:---` (left), `:---:` (center), and `---:` (right) is supported in the delimiter row
- Emoji — inserts an emoji shortcode such as `:joy:`. Shortcodes are drawn from a catalogue shipped
  with the application; a `:name:` that is not in the catalogue is ordinary text, so everyday writing
  such as `10:30:45` is never mistaken for an emoji
- Emoji picker — the user can browse and search the shipped catalogue and insert an emoji from it,
  without having to remember the shortcode name. Selecting an entry inserts its **shortcode**, not the
  literal character, so the document stays consistent with emoji typed by hand
- Convert emoji to shortcodes — a command that replaces literal emoji characters with their catalogue
  shortcodes, across the selection if there is one and the whole document otherwise. This makes a
  pasted or imported document consistent with the shortcode form MDEdit writes, and keeps the source
  readable in editors that cannot display emoji. Characters with no catalogue entry are left alone,
  as is anything inside inline code or a fenced code block — the editor does not render a shortcode
  back into an emoji there, so it does not convert one either. Where a character has more than one
  shortcode, the catalogue's preferred name is used. The whole conversion is a single undo step

Highlight, superscript, subscript, task lists, tables, and emoji shortcodes are all *extended* Markdown syntax rather than part of the original specification. They are widely supported (GitHub, GitLab, and most modern renderers) but not universally, and a document using them may render as literal text elsewhere.

**Underline is a deliberate exception.** Markdown has no underline syntax in any dialect — underlining is conventionally reserved for hyperlinks, which is why no dialect added one. MDEdit therefore provides it as literal inline HTML: the command wraps the selection in `<u>` and `</u>`, relying on Markdown's own rule that inline HTML is passed through to the renderer untouched. Two consequences follow, and both are accepted rather than worked around:

- Underline renders only where the consuming renderer permits inline HTML. A renderer that strips or escapes HTML will drop the effect or show the tags as text.
- It is the only formatting command that emits HTML rather than Markdown, and the only one whose opening and closing markers differ from each other.

## 4. Syntax Highlighting

- When a Markdown file is open, the editor visually distinguishes Markdown elements using color and style cues (e.g. headings, bold, italic, code, links, blockquotes, list markers).
- When a plain text file is open, no syntax highlighting is applied.
- Highlighting updates in real time as the user types.
- Highlighted text is shown with a muted yellow background, in both the light and dark themes.
- Superscript and subscript text is raised or lowered from the baseline and shown smaller than the surrounding text, in both editor modes.
- Table rows are recognized when a header row sits directly above a delimiter row: the pipes and the
  delimiter row are visually muted so the cell content stays prominent. A row must start and end with
  a pipe to count — prose containing pipes is never mistaken for a table.
- Underlined text is shown underlined, in both editor modes.

## 5. WYSIWYG Mode

- The user can toggle between a syntax-highlighted source view and a WYSIWYG view that displays the formatted output directly in the editor.
- The toggle is accessible from the View menu, under Editor Mode (Source / WYSIWYG).
- The chosen editor mode persists between sessions.
- In WYSIWYG mode the document's Markdown text remains the single source of truth — the mode changes only how that text is displayed. Nothing is rewritten, and switching modes never alters the document.
- Syntax markers are hidden rather than deleted: they still occupy their position in the document, so selection, undo, and the saved file are unaffected.
- Hidden syntax is revealed again around the cursor so it stays directly editable. The amount revealed suits the construct: the whole line for headings, blockquotes, list items, and horizontal rules; the individual run for bold, italic, strikethrough, inline code, and links; and both fences of a fenced code block whenever the cursor is anywhere inside it.
- Constructs are rendered rather than merely stripped of their markers where that aids readability: headings display at a larger size per level, bullet items display a bullet glyph, blockquotes are indented with a vertical accent bar spanning the quote, one bar per nesting level, and a horizontal rule displays as a single drawn line spanning the width of the editor, reverting to its source text (`---`, `***`, and the like) while the cursor is on that line.
- A recognized emoji shortcode displays as the emoji character it stands for, reverting to the
  shortcode while the cursor is inside it. The character renders in monochrome rather than colour —
  a limitation of the underlying UI framework, not a defect in the editor.
- A task list item displays as a checkbox, ticked or empty according to its state, reverting to the source text while the cursor is on that line.
- An image reference (`![alt](path)`) whose target is a local file — relative to the document's
  own location, or an absolute path — displays as the rendered picture in place of its Markdown,
  at its natural size up to a height cap, reverting to the source syntax while the cursor is
  inside it — the same reveal-and-render treatment as an emoji shortcode. A local image that
  cannot be loaded (missing file, unreadable format) shows a broken-image placeholder with the
  alt text; an image in a document that has not yet been saved anywhere, or whose target is
  neither a local file nor a remote `http(s)://` URL, displays as its alt text the way a link
  does.
- Images from a remote `http(s)://` URL are **off by default** and switched on per user from
  View → Load Remote Images, because fetching one automatically discloses to its host that the
  document was opened — the same tracking-pixel concern email clients guard against. While the
  setting is off, no remote image is ever requested and each one displays as its alt text. While
  it is on, a remote image displays as the rendered picture on the same terms as a local one,
  showing a loading placeholder while it is being fetched and the broken-image placeholder if
  the fetch or the decode fails.
- Document text displays in a proportional document font, so writing feels like editing a document
  rather than code. Code blocks and inline code keep the editor's fixed-width font. Markdown
  revealed around the cursor — a heading, list, or blockquote line being edited, a table
  reverted to its source, or an inline run (bold, link, emoji, and the like) showing its
  markers — also shows in the fixed-width font, signalling that source text is being edited
  there. The source view is unaffected and remains entirely fixed-width.
- A table displays as a grid: columns sized to their widest cell, a bold shaded header row, the
  delimiter row taking up no vertical space at all while its column alignments are honored, so the
  header sits directly above the body. Moving the cursor into
  the table reverts the whole table to its source text — like a fenced code block — so it is always
  edited as raw Markdown. Inline formatting inside a cell renders on the same terms as it does
  outside one — bold, italic, strikethrough, highlight, inline code, underline, links, emoji and
  super/subscript all display formatted with their markers hidden, and column widths are measured
  from what is displayed rather than from the raw text. An image inside a cell shows its alt text
  rather than the picture.
- Underlined text displays as underlined, with its `<u>` and `</u>` tags hidden, on the same terms as the other inline constructs.

## 6. View Options

- The user can toggle line numbers on or off.
- The user can toggle word wrap on or off.
- The user can choose the application theme: Light, Dark, or System (follows the Windows app theme, including live OS theme changes).
- The user can choose how the status bar's character count charges a line break: as 0, 1, or 2
  characters (§9).
- The user can zoom the editor text in, out, and back to normal, from the View menu and with the
  usual shortcuts (Ctrl+= , Ctrl+- , Ctrl+0) or Ctrl and the mouse wheel. Zoom scales everything
  proportionally — body text, headings, code and drawn elements alike — so the relative sizes set in
  Preferences are preserved at every level. **Zoom is a view setting and never rewrites those
  Preferences values**: returning to normal restores exactly the configured appearance, so zooming
  cannot quietly become a permanent change to the user's styling. The level persists between
  sessions.
  - Zoom runs from 10% to 500% in steps of 10%, and 100% means whatever base size Preferences is
    set to, so zoom is always relative to the user's own styling rather than to a fixed size.
  - The status bar shows the current level, marked with a magnifying-glass icon to match the
    spell-checking selector beside it, with buttons either side to step it and a list of
    common levels — 50%, 75%, 100%, 125%, 150% — on clicking the level itself.
- The user can customize the editor's appearance from a Preferences window, opened via View →
  Preferences. Changes apply immediately, with no separate Apply step.
  - **WYSIWYG mode and source mode are styled independently**, on one tab each. The same document is
    read for different purposes in the two modes, so a heading can be large and proportional in one
    and plain monospaced in the other.
  - The first element on each tab is **Normal** — default body text, which everything else inherits
    from. Its font family and size are that tab's base, set in points rather than as a multiplier,
    and it also carries weight, italic and text color. Text decoration and background are not
    offered for it: a decoration would apply to every line of the document, and the background of
    body text is the editor surface, which the theme already sets.
  - Each of the other nineteen **elements** — headings 1 through 6, blockquote, horizontal rule,
    code block, inline code, list marker, bold, italic, bold+italic, strikethrough, highlight,
    underline, hyperlink and HTML comment — can override Normal with its own font family, size,
    weight, italic, text decoration, and text and background colors for both the light and dark
    themes.
  - **Selection** sets the text and background colours of selected text, which is also how Find
    shows its current match. Only those two colours are offered, for both themes. Left unset, the
    default, the selection uses the system highlight colour from Windows.
  - The last element is **Find match**: the highlight drawn behind every other match while the Find
    panel is open. Only its background colour is offered, for both themes, since the highlight is drawn
    beneath the text and leaves the text's own style unchanged; the other settings are shown but
    disabled. It cannot be left unset, since a match with no highlight would be invisible. Its
    default colours keep the text readable in both themes.
  - Any override can be left unset, in which case the element inherits it. Size is set as a
    multiplier of the base size, so changing the base rescales everything proportionally; the
    resulting point size is shown alongside.
  - Monospaced font families are listed first in every font drop-down, above the full list.
  - A Reset to Default action restores every element on both tabs in one step, and each element can
    be reset on its own.
  - Two limits follow from the editor component and are surfaced rather than worked around:
    underline and strikethrough cannot be combined on one element, so they are offered as a single
    choice; and for the inline elements (everything except headings, blockquote and horizontal rule)
    the resolved size is rounded to a whole point.

## 7. Keyboard Shortcuts

All common operations are accessible via keyboard shortcuts. Where an equivalent operation exists in
common word processors, its established shortcut is used in preference to inventing one:

| Action | Shortcut |
|---|---|
| New | Ctrl+N |
| New Window | Ctrl+Shift+N |
| Open | Ctrl+O |
| Save | Ctrl+S |
| Save As | Ctrl+Shift+S |
| Bold | Ctrl+B |
| Italic | Ctrl+I |
| Underline | Ctrl+U |
| Subscript | Ctrl+Shift+_ |
| Superscript | Ctrl+Shift++ |
| Heading 1 | Ctrl+1 |
| Heading 2 | Ctrl+2 |
| Heading 3 | Ctrl+3 |
| Heading 4 | Ctrl+4 |
| Heading 5 | Ctrl+5 |
| Heading 6 | Ctrl+6 |
| Find | Ctrl+F |
| Zoom In | Ctrl+= (or Ctrl and the mouse wheel) |
| Zoom Out | Ctrl+- (or Ctrl and the mouse wheel) |
| Reset Zoom | Ctrl+0 |
| Undo | Ctrl+Z |
| Redo | Ctrl+Y |
| Cut | Ctrl+X |
| Copy | Ctrl+C |
| Paste | Ctrl+V |
| Select All | Ctrl+A |

## 8. Toolbar

A toolbar provides one-click access to the most common formatting operations: bold, italic, strikethrough, highlight, superscript, subscript, underline, headings 1–3, inline code, code block, link, table, emoji, bullet list, task list, numbered list, and blockquote. File operations (new, open, save) and the word wrap toggle are available from the menu and keyboard shortcuts rather than the toolbar.

- The toolbar's first section, ahead of the formatting operations, is a single toggle button
  switching between Source and WYSIWYG editor mode — the toolbar equivalent of View → Editor Mode,
  kept in sync with it either way.

- Toolbar buttons show icons rather than plain text/symbol labels. The Source/WYSIWYG toggle's icon
  and tooltip reflect the mode a click would switch *to*, not the current mode: an open eye with
  "Toggle to WYSIWYG view" while in Source, a closed eye with "Toggle to code view" while in WYSIWYG.

- The toolbar's last section, after every formatting operation, is a single button opening the
  Preferences window (§6) — a faster path to the same dialog View → Preferences already opens, not
  a separate feature.

## 9. Status Bar

A status bar is always visible and displays:
- The document's size, as `512 bytes`, `1.5 KB`, `2.4 MB` and so on — bytes below one kilobyte, and
  one decimal place above it. Units are 1024-based and labelled KB/MB/GB, matching what Windows
  Explorer reports, so the two figures agree for a saved file.
- The document's character count.
- The document's word count, to the right of the character count.
- When text is selected, the number of characters and of words selected, each in parentheses right
  after its own count; hidden entirely when nothing is selected. The pipe separates only the kinds
  of information: `2.1 KB | 1,234 characters | 210 words`, or with a selection
  `2.1 KB | 1,234 characters (56 selected) | 210 words (12 selected)`.
- The current cursor position (line and column number).
- The current zoom level (§6), marked with a magnifying-glass icon, with a button either side to step
  it down or up, and a list of common levels shown by clicking the level itself.
- The spell-checking selector (§2), marked with a spell-check icon. It and the zoom controls are the
  only parts of the status bar the user can interact with; everything else is a readout.

The filename and the unsaved-changes indicator are deliberately **not** shown in the status bar — the
title bar already carries both, and repeating them wastes the space.

The size, the character count and the word count all reflect the document as it currently stands,
including unsaved edits, rather than the file as last written to disk.

- The character count charges each line break — however many raw characters it actually is —
  according to a user-chosen weight of 0, 1, or 2 characters, set from View → Line Breaks Count.
  The default is 2, matching a literal CRLF, so an existing document's displayed count is
  unaffected unless the user changes the setting.
- The word count counts what a reader of the rendered document sees by default: Markdown markers
  standing on their own (`#`, `-`, `**`, `>`, a table's `|`, a horizontal rule) are not words, nor
  are a line's leading list or task markers (`1.`, `[x]`) or a code fence's delimiter lines.
  Markers attached to a word, as in `**bold**`, leave it one word. View → Count Markdown Markers as
  Words switches to counting every run of non-space characters instead, as a plain-text counter
  would. The count is an approximation, not a full Markdown parse.

## 10. Sample Documents

- A `ReleaseNotes.md` that greets the user and doubles as the changelog is installed alongside the
  application. Further sample documents demonstrating supported Markdown constructs were
  considered and deliberately dropped — they add no value to the product.
- `ReleaseNotes.md` carries a "Recent changes" section describing what changed in each released version,
  as a bullet list per version, so a user who receives an automatic update can see what is new at a
  glance. It is updated as part of every release, and lists user-visible changes only.
- The samples are reachable at any time from Help → Release Notes, without the user needing to know
  where they were installed.
- The installed copy of `ReleaseNotes.md` is read-only, so it can't be overwritten by accident: attempting
  to save over it fails with a message pointing at Save As, which writes the edited copy to a location of
  the user's choosing instead. This only protects a single session's edits, not edits across an
  upgrade — the installed copy is replaced wholesale whenever the application updates regardless.

### First run

- `ReleaseNotes.md` opens automatically the first time the application is run after being installed, and
  again the first time it is run after being updated to a new version — so a returning user sees what has
  changed rather than the same greeting on every launch.
- It opens once per installed version, never on an ordinary launch.
- It opens as a normal, unmodified document: the user is not prompted to save it on exit unless they have
  actually edited it.
- If the application was launched to open a specific file — from a file association, a "send to", or a
  command-line argument — that file takes precedence and the release notes are not shown. The user's
  intent to open a particular document is never overridden.

## 11. Markdown Conformance

The constructs MDEdit understands are those listed in the sections above. Several standard CommonMark
and GFM constructs beyond them are not recognised. Closing these gaps is *(planned)*, in the order
below.

**Text that renders wrongly is always closed ahead of syntax that is merely unsupported.** An
unrecognised construct displays as its literal source, which is harmless and obvious; a misrendered
one silently changes the meaning of what the user wrote, and looks like a defect in the editor. Both
cases of the former have now been closed, and are described here as the behaviour they are:

- A backslash escapes the character after it, so `\*not emphasis\*` displays the asterisks literally
  rather than rendering as italic. This holds for every construct's markers, in both editor modes.
  Inline code is the one exception, matching CommonMark: a backslash inside backticks is literal.
- An underscore inside a word neither opens nor closes emphasis, so identifiers such as
  `snake_case_name` display unchanged. This is CommonMark's flanking rule, which exists for this
  case. Asterisks are deliberately unaffected — `foo*bar*` is emphasis in CommonMark and stays so.

The following standard constructs are **not yet recognised**, and are to be handled as they are
elsewhere:

- Setext headings — a line of text underlined with `===` or `---`.
- Indented code blocks — four leading spaces — alongside the fenced form already supported.
- Autolinks (`<https://example.com>`, `<user@example.com>`) and bare URLs written without any markup.
- The shortcut (`[text]`) and collapsed (`[text][]`) forms of reference links; the full `[text][ref]`
  form is already recognised. Reference definitions (`[ref]: url "title"`) stop appearing as ordinary
  body text, as they do in any renderer.
- Closing sequences on ATX headings, so `### Heading ###` renders without the trailing hashes.

Two boundaries are deliberate. Emphasis spanning a line break is **out of scope** here: it is an
architectural change to how the editor models spans, not a conformance fix, and is decided
separately. Constructs that are extensions rather than part of CommonMark or GFM — footnotes,
definition lists, custom heading IDs — are also out of scope, so that this requirement stays finite
and shippable rather than becoming a standing obligation to match every dialect.

## Potential future directions

Ideas recorded for consideration. **These are explicitly not commitments**, and deliberately do not
appear in the user-facing "Planned" lists in `README.md` and `MDEdit/samples/ReleaseNotes.md` — those
carry only items marked *(planned)* in the numbered sections above. An entry leaves this section by
being decided and promoted to a numbered requirement, not by someone starting work on it.

(Spell checking was promoted from here to a requirement in §2, now implemented. The word count
before it went to §9, also implemented. Before that, BBCode
support was decided as export-only Copy as BBCode in World Anvil's dialect, now in §2; BBCode
import, other dialects, and BBCode as a first-class editing markup were not taken up.)
