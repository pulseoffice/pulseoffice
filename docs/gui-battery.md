# GUI test battery

A complete, hand-run battery over the whole graphical interface of PulseOffice, meant to be run by an AI tester
agent driving the app on a Windows 11 VM and on Linux (later also macOS). It covers the shell and the three modules
(Folio, Ledger, Deck): every menu, ribbon tab, group and command, context menu, dialog and the options in it, side
panels, status bar, title bar, settings pages, welcome page, notifications, modals, keyboard shortcuts, theming, the
five interface languages, window behaviour, slide show, printing, macro IDE, agent settings, updates and the splash.

It does not repeat [realistic-scenarios.md](realistic-scenarios.md) (end-to-end usage with released packages:
install, update, real files, printing on real printers, the agent from a client); where a check is a whole user
journey, this battery points there. It complements [direct-tests.md](direct-tests.md) (file fidelity across suites),
which stays manual and user-started.

The command names below are the English titles of the command registry (`command.*` keys of
`src/PulseOffice.Localization/Resources/en.json`); ribbon tab and group names are the `ribbon.*` keys, menu names the
`menu.*` keys and context menu names the `context.*` keys of the same file.

## How to run

1. **One sub-area at a time.** A sub-area (id like `F3.2`) is the unit run in one go, roughly 20–60 minutes of GUI
   work. Start it from a clean state: app closed, no recovery files pending, settings at their defaults unless the
   preconditions say otherwise (Settings → Reset all, or a fresh settings folder).
2. **Build under test.** On Windows, the installer of the latest release (or the build the coordinator names); on
   Linux, the released AppImage or a development build under `tools/uiprobe-linux` (one virtual display per agent).
   Record version (Help → About PulseOffice), system and display scale at the top of the run record.
3. **Sample documents.** Generated documents live under `tmp/test-documents/<module>/<category>/<format>/`
   (`./pulse-cmd.py direct generate`, run only when the user asks; if the folder is missing, ask the coordinator or
   create the document by hand as the preconditions describe). Work on a copy, never on the generated file itself.
4. **Record PASS / FAIL / SKIP per item**, one line each, in `docs/gui-battery/<date>-<platform>-<id>.md`
   (for example `2026-12-10-windows-F3.2.md`), with a one-line reason for FAIL and SKIP. Take a screenshot of every
   FAIL and of every dialog the first time it is opened in a run; describe in words in the record what the screenshot
   shows (records carry no images; screenshots are kept beside the record outside the repository).
5. **Standard pass criteria (STD).** Unless an item says otherwise, PASS means all of:
   - the command is enabled when it should be and disabled (greyed, not hidden) when it cannot apply;
   - it opens or acts within a second; a dialog opens as an integrated modal **with a veil** behind it, never a new
     window (except the slide show, the macro IDE window if detached, and system file pickers);
   - every option in the dialog is reachable, labelled, not clipped or overlapping, translated (no raw key such as
     `dialog.foo.title`, no English left in a non-English run);
   - the effect is applied correctly and visible on the canvas;
   - **Undo** (Ctrl+Z / ⌘Z) restores the previous state in one step, **Redo** reapplies it, for every command that
     changes content; the history panel shows a sensible step name;
   - **Cancel** (button and Esc) leaves the document unchanged and not marked modified;
   - the dialog is **keyboard reachable**: Tab order sensible, Enter confirms, Esc cancels, focus visible, access keys
     work; the ribbon command is reachable through key tips (Alt);
   - it looks right in **light and dark** (contrast, icons, no hard-coded white or black patches);
   - **no error or warning** related to it appears in the app log.
6. **Read the app log after each sub-area**: `%LOCALAPPDATA%\PulseOffice\logs` on Windows,
   `~/.local/state/PulseOffice/logs` on Linux, `~/Library/Logs/PulseOffice` on macOS. Every `ERR`/`WRN` line produced
   during the sub-area is either explained or recorded as a defect (attach the lines).
7. **Theme pass.** Run each sub-area in light theme; then repeat its dialog-opening items quickly in dark theme
   (Settings → Appearance → Theme). High contrast is covered in S4.2.
8. **Platform marks.** Every sub-area lists its platforms. Inside a sub-area, `[Win]` marks a Windows-only item,
   `[Linux]` a Linux-only item, `[Mac]` an item also run on macOS. Items only checkable on macOS are in area M.

### Defects

- **Severity**: **blocking** (crash, data loss, hang, the sub-area cannot continue, a file saved corrupted),
  **major** (a command or option does not work or gives a wrong result, no workaround), **minor** (works with a
  workaround, wrong state, missing undo, keyboard trap, untranslated text), **cosmetic** (clipping, alignment,
  colours, icons, spacing).
- **Flow**: a **blocking** defect is reported to the coordinator at once, with steps, screenshot description and log
  lines; the tester stops the sub-area or skips the affected items. **Non-blocking** defects are collected in the run
  record and fixed after the sub-area completes: the coordinator queues them in [audit-queue.md](audit-queue.md) under
  a section named after the run ("From the GUI battery, Windows, F3.2 (date)"), they are fixed with a test each, and the
  failing items are rerun.
- Update the **Status** column of the index below with `PASS`, `FAIL (n)` or `PARTIAL` and the date and platform.

## Index

| Id | Title | Platforms | Est. | Status |
|---|---|---|---|---|
| S1.1 | Splash, first start, welcome page | Win, Linux, Mac | 30 min | |
| S1.2 | Title bar, window chrome and window behaviour | Win, Linux | 40 min | |
| S1.3 | Document tabs, multiple windows, single instance | Win, Linux, Mac | 30 min | |
| S2.1 | File menu: new, open, recent, templates | Win, Linux, Mac | 40 min | |
| S2.2 | File menu: save, save as, copies, formats, reload, close | Win, Linux, Mac | 45 min | |
| S2.3 | Export, email, sharing, remote storage, scanner | Win, Linux, Mac | 40 min | |
| S2.4 | Document properties, versions, passwords, digital signatures | Win, Linux, Mac | 45 min | |
| S3.1 | Print dialog and print preview | Win, Linux, Mac | 45 min | |
| S3.2 | PDF export dialog | Win, Linux, Mac | 30 min | |
| S4.1 | Settings page: every setting | Win, Linux, Mac | 50 min | |
| S4.2 | Theme, density, command layout, bars | Win, Linux, Mac | 40 min | |
| S4.3 | Interface languages (spot checks) | Win, Linux | 50 min | |
| S5.1 | Command palette, keyboard shortcuts dialog, key tips | Win, Linux, Mac | 40 min | |
| S5.2 | Notifications, modals, recovery, unsaved changes, status bar | Win, Linux, Mac | 40 min | |
| S5.3 | Edit mode, undo, redo, repeat, history | Win, Linux, Mac | 25 min | |
| S6.1 | AutoCorrect, dictionaries, fonts, correct while typing | Win, Linux, Mac | 35 min | |
| S6.2 | U1.1 | UX wave 2: shell surfaces | Win, Linux, Mac | 60 min | |
| U1.2 | UX wave 2: Format panel, pictures, charts | Win, Linux, Mac | 60 min | |
| U1.3 | UX wave 2: Folio | Win, Linux, Mac | 60 min | |
| U1.4 | UX wave 2: Ledger | Win, Linux, Mac | 75 min | |
| U1.5 | UX wave 2: Deck | Win, Linux, Mac | 60 min | |
| U1.6 | Recheck of the Linux fixes on Windows | Win | 60 min | |
| Macro manager, macro IDE, recorder, macro security | Win, Linux, Mac | 60 min | |
| S6.3 | Agent settings and confirmations | Win, Linux, Mac | 30 min | |
| S6.4 | Updates and About | Win, Linux | 25 min | |
| S6.5 | Form design mode (shared) | Win, Linux, Mac | 30 min | |
| F1.1 | Folio Home: clipboard, font, character effects | Win, Linux, Mac | 45 min | |
| F1.2 | Folio Home: paragraph, lists, styles | Win, Linux, Mac | 50 min | |
| F1.3 | Folio find, replace, navigation, selection modes | Win, Linux, Mac | 30 min | |
| F2.1 | Folio Insert: breaks, special characters, fields | Win, Linux, Mac | 40 min | |
| F2.2 | Folio Insert: tables, images, media, objects, QR, formula, chart | Win, Linux, Mac | 50 min | |
| F2.3 | Folio Insert: shapes, drawing, frames, fontwork, gallery | Win, Linux, Mac | 45 min | |
| F2.4 | Folio links, bookmarks, cross-references, captions, signature line, envelope | Win, Linux, Mac | 35 min | |
| F3.1 | Folio Layout: page setup, margins, columns, sections, watermark | Win, Linux, Mac | 45 min | |
| F3.2 | Folio headers, footers, title page, page numbering | Win, Linux, Mac | 35 min | |
| F4.1 | Folio References: notes, TOC, indexes, bibliography | Win, Linux, Mac | 50 min | |
| F4.2 | Folio mail merge and master documents | Win, Linux, Mac | 40 min | |
| F5.1 | Folio tables: contextual Table tab and table menu | Win, Linux, Mac | 55 min | |
| F5.2 | Folio objects: contextual Object tab, anchor, wrap, arrange, image tools | Win, Linux, Mac | 55 min | |
| F6.1 | Folio Review: track changes, compare, merge | Win, Linux, Mac | 50 min | |
| F6.2 | Folio comments, proofing, language, protection | Win, Linux, Mac | 45 min | |
| F6.3 | Folio content controls and form controls | Win, Linux, Mac | 45 min | |
| F7.1 | Folio View: views, aids, spotlight, zoom, navigator | Win, Linux, Mac | 40 min | |
| F7.2 | Folio Tools: fields, word count, redaction, accessibility, AutoText, sort | Win, Linux, Mac | 45 min | |
| F7.3 | Folio file exports and context menus | Win, Linux, Mac | 35 min | |
| L1.1 | Ledger Home: clipboard, paste special, font, fill, borders | Win, Linux, Mac | 50 min | |
| L1.2 | Ledger Home: alignment, merge, numbers, cell styles, Format Cells | Win, Linux, Mac | 55 min | |
| L1.3 | Ledger cells, rows, columns, sheets | Win, Linux, Mac | 50 min | |
| L2.1 | Ledger formulas: entry, function wizard, names, auditing, calculation | Win, Linux, Mac | 55 min | |
| L3.1 | Ledger Data: sort, filters, validation, duplicates, text to columns | Win, Linux, Mac | 55 min | |
| L3.2 | Ledger Data: subtotals, outline, consolidate, pivot tables, data ranges | Win, Linux, Mac | 55 min | |
| L3.3 | Ledger analysis and external data | Win, Linux, Mac | 50 min | |
| L4.1 | Ledger conditional formatting and sparklines | Win, Linux, Mac | 40 min | |
| L4.2 | Ledger charts | Win, Linux, Mac | 50 min | |
| L4.3 | Ledger objects: images, shapes, drawing, form controls, anchoring | Win, Linux, Mac | 50 min | |
| L5.1 | Ledger Review: comments, changes, protection, spelling, text tools | Win, Linux, Mac | 45 min | |
| L5.2 | Ledger View, page layout, print ranges, breaks | Win, Linux, Mac | 45 min | |
| L5.3 | Ledger context menus and keyboard navigation | Win, Linux, Mac | 35 min | |
| D1.1 | Deck slides, layouts, sections, slide pane | Win, Linux, Mac | 45 min | |
| D1.2 | Deck Home: clipboard, text formatting, paragraphs, case | Win, Linux, Mac | 45 min | |
| D2.1 | Deck Insert: shapes, drawing, connectors, text, fields | Win, Linux, Mac | 50 min | |
| D2.2 | Deck Insert: tables, charts, images, media, objects, form controls | Win, Linux, Mac | 50 min | |
| D3.1 | Deck objects: arrange, align, convert, styles, image tools | Win, Linux, Mac | 50 min | |
| D3.2 | Deck Design: themes, masters, layouts, backgrounds, slide size, styles | Win, Linux, Mac | 45 min | |
| D4.1 | Deck transitions and animations | Win, Linux, Mac | 45 min | |
| D4.2 | Deck slide show, presenter view, rehearse, custom shows, media player | Win, Linux | 55 min | |
| D5.1 | Deck View: modes, panes, grid, guides, zoom, navigator | Win, Linux, Mac | 40 min | |
| D5.2 | Deck Review, tools, exports and context menus | Win, Linux, Mac | 45 min | |
| X1.1 | Cross-module exchange: copy, paste, paste special, drag and drop | Win, Linux, Mac | 45 min | |
| X1.2 | Embedded objects and shared image dialogs | Win, Linux, Mac | 40 min | |
| V1.1 | Visual check: shell, welcome, settings, shared dialogs and panels | Win, Linux, Mac | 60 min | |
| V1.2 | Visual check: Folio ribbon, menus, dialogs, panels | Win, Linux, Mac | 60 min | |
| V1.3 | Visual check: Ledger ribbon, menus, dialogs, panels | Win, Linux, Mac | 60 min | |
| V1.4 | Visual check: Deck ribbon, menus, dialogs, panels | Win, Linux, Mac | 60 min | |
| V2.1 | Interaction review: modals and flows that a modern pattern would serve better (proposals) | Win | 90 min | |
| M1.1 | macOS menu bar, application menu, ⌘ shortcuts | Mac | 35 min | |
| M1.2 | macOS window, Finder, Dock, Spaces | Mac | 35 min | |
| M1.3 | macOS platform services: keychain, media, video, Gatekeeper, update | Mac | 45 min | |

Seven areas (S shell, F Folio, L Ledger, D Deck, X cross-module, V visual and interaction, M macOS only), 72 sub-areas; about 47 hours of GUI work per
platform (Windows or Linux), plus about 2 hours of macOS-only work.

---

## S — Shell and common surfaces

### S1.1 Splash, first start, welcome page

Preconditions: fresh settings folder (rename the existing one); no document. Platforms: Win, Linux, Mac.

- [ ] Start the app (`PULSEOFFICE_SPLASH` unset; under uiprobe set `UIPROBE_SPLASH=1`) → splash appears centred,
  borderless, no taskbar entry, shows mark, name, version, a status line and a determinate bar that only moves forward
  → closes after the main window is drawn; log has one `Startup step … took` line per stage.
- [ ] Splash in dark theme (set theme dark, restart) → palette dark; language Italian → status line in Italian.
- [ ] Start with a file argument → splash, then the document opens directly (no welcome page flash).
- [ ] Second launch with a file while running → no splash, file opens as a tab in the running instance, second
  process exits.
- [ ] Welcome page: new Folio / Ledger / Deck tiles create a blank document of each module (accent switches to
  blue / green / red).
- [ ] Welcome page: Open… → system file picker; recent documents list (open three documents first) shows name, path,
  module icon; pinned entries (File → Pin Current Document to Recent List) stay on top; a missing recent file gives a
  clear message and can be removed.
- [ ] Welcome page templates section → opens the template gallery per module (see S2.1).
- [ ] Welcome page keyboard: Tab through tiles and recents, Enter opens; resize the window narrow and wide → layout
  reflows without clipping.
- [ ] Close the last document → welcome page returns; no stale ribbon.

### S1.2 Title bar, window chrome and window behaviour

Preconditions: one Folio document open. Platforms: Win, Linux.

- [ ] Title bar shows document name and modified marker; menus and search box in the title bar are clickable.
- [ ] [Win] [Linux] Our caption buttons (46 px): minimize, maximize/restore (restore glyph when maximized), close
  (red on hover); tooltips translated.
- [ ] [Win] Hover the maximize button → Windows 11 snap layouts flyout appears; snap left/right works.
- [ ] Drag the window by the title bar empty area; dragging from a menu or button does not move the window;
  double-click the title bar toggles maximize.
- [ ] Resize from all four edges and corners; minimum size keeps the ribbon usable.
- [ ] [Linux] Drawn frame and shadow present (X11 and GNOME Wayland through XWayland); no second title bar from the
  window manager; content inset correctly, no transparent gap; maximized → no shadow margin.
- [ ] [Win] Window keeps the system shadow; at 125 % and 150 % display scale nothing is blurry or clipped.
- [ ] View → Full screen (and its shortcut) → enters and leaves full screen; Esc or the same command leaves.
- [ ] Move the window between two monitors with different scale (if available) → redraws at the right scale.
- [ ] Close with unsaved changes → unsaved-changes modal (Save / Don't save / Cancel), each option behaves.
- [ ] [Win] No console window flashes at any point (start, print, media, update).

### S1.3 Document tabs, multiple windows, single instance

Preconditions: three documents of different modules. Platforms: Win, Linux, Mac.

- [ ] Document tabs visible (setting "Show the document tabs"); click switches module and accent; close button on tab.
- [ ] Window → Next document / Previous document (and shortcuts) cycle the tabs. In Folio's text Ctrl+Tab inserts a
  tab character by design (as in other word processors): click outside the text or use the Window menu there.
- [ ] Window → Move tab left / Move tab right reorder tabs.
- [ ] Window → New view → a second view of the same document in its own tab (not a second OS window, by decision);
  each view has its own module context (select a range in Ledger in view 1, ribbon state follows the focused view).
- [ ] Window → Close window closes only that window; File → Close closes the document; File → Exit asks for unsaved
  documents in all windows.
- [ ] Open the same file twice → focuses the existing tab, no duplicate.

### S2.1 File menu: new, open, recent, templates

Preconditions: any module. Platforms: Win, Linux, Mac.

- [ ] File → New blank document, New Folio document, New Ledger document, New Deck document → each creates the right
  module.
- [ ] File → Open… (`dialog.open.title`) → system picker; filter list includes ODF, OOXML, CSV, text, PDF where
  supported; open one file of each format from `tmp/test-documents`.
- [ ] Open a password-protected ODF → password prompt; wrong password → clear error; right password opens.
- [ ] Open a read-only file → title shows read-only, Edit Mode command toggles it (S5.3).
- [ ] Recent documents submenu (`menu.file.recent`) → lists recents; Pin Current Document to Recent List works.
- [ ] File → New from Template… → template gallery with first-page thumbnails, filter by module, large preview;
  create from each module's template.
- [ ] File → Folio templates…, Ledger templates…, Deck templates… → gallery pre-filtered.
- [ ] File → Open Template… → opens a template for editing (title shows template).
- [ ] File → Save as Template… → name, category; the new template appears in the gallery; cancel leaves nothing.
- [ ] Open a corrupt file (`tmp/test-documents/cross/edge-cases`) → error message, no crash, log entry in English.

### S2.2 File menu: save, save as, copies, formats, reload, close

Preconditions: new document of each module with some content. Platforms: Win, Linux, Mac.

- [ ] File → Save on a new document → Save dialog (`dialog.save.title`): name, folder, format list (ODF default);
  saved file reopens identical.
- [ ] Save as… in OOXML → if "Ask for confirmation when saving in a non-native format" is on, the format prompt
  appears (keep format / use ODF); off → no prompt.
- [ ] File → Save in Microsoft Office Format… (`dialog.save.interchange.title`) → saves docx / xlsx / pptx.
- [ ] File → Save a Copy… (`dialog.save.copy.title`) → copy written, current document name unchanged.
- [ ] File → Save All → every modified document saved (Ledger also has its own Save all).
- [ ] File → Reload → asks if modified; reloads from disk.
- [ ] File → Embed system fonts in the document (toggle) → state shown; saved file carries fonts (size grows).
- [ ] File → Close; File → Exit (shortcuts Ctrl+W, Ctrl+Q / Alt+F4 [Win]).
- [ ] Autosave: set "Save automatically every" to 1 min, edit, wait → recovery data written (see S5.2).

### S2.3 Export, email, sharing, remote storage, scanner

Preconditions: one document per module. Platforms: Win, Linux, Mac.

- [ ] File → Export Directly as PDF → PDF written next to the document, notification with open action.
- [ ] File → Preview in web browser → default browser opens an HTML rendering.
- [ ] File → Email…, Email as PDF…, Email as OpenDocument…, Email as Microsoft Office… → system mail client opens with
  attachment, or a clear message if none is configured.
- [ ] File → Send via Bluetooth… → system dialog or clear "not available" message, no crash.
- [ ] File → Share document… → sharing options shown; cancel leaves nothing.
- [ ] File → Open from remote storage… / Save to remote storage… → remote dialog: add, edit and remove a connection
  (WebDAV or the configured kinds), credentials stored only in the system store; browse, open, save; error on a wrong
  URL is clear. Check out, Check in…, Cancel check-out… enabled only for a remote document supporting them.
- [ ] Tools/Insert → Acquire from scanner…, Select source… → device list or "No device found on this system."; with a
  device, scan inserts an image.

### S2.4 Document properties, versions, passwords, digital signatures

Preconditions: saved ODF document per module. Platforms: Win, Linux, Mac.

- [ ] File → Document properties… → tabs General, Description, Custom, Statistics; edit title, subject, keywords; add
  and remove a custom property of each type; values survive save and reopen.
- [ ] File → Versions… → save a version with a comment; list shows date, author, comment; open and compare a version;
  delete one.
- [ ] File → Protect with Password… → set, confirm mismatch error, save, reopen asks for it; remove password.
- [ ] File → Digital Signatures… → list empty; sign with a test certificate (from the system store); list shows status
  icon valid; modify the document → status broken on reopen; certificate details in sections.
- [ ] File → Sign Existing PDF… → pick PDF, certificate, output written; cancel leaves nothing.
- [ ] Tools → Macro Signature… → sign the document's macros; status shown.
- [ ] [Win] [Linux] Certificates are listed from the platform store; no certificate → clear message.

### S3.1 Print dialog and print preview

Preconditions: Folio 3-page document, Ledger sheet with print range, Deck 5 slides. A printer or PDF printer
installed. Platforms: Win, Linux, Mac.

- [ ] File → Print… (`dialog.print.title`) → preview on the left, options: printer, copies, collation, page range
  (all, current, selection, custom ranges like `1,3-4`), paper size, orientation, pages per sheet, scaling.
- [ ] Changing each option updates the preview; preview page navigation works.
- [ ] Ledger: sheets (active, all, selection), print ranges respected; Deck: slides, notes, handouts, outline;
  Folio: Print comments at the end (`folio.print` toggle).
- [ ] File → Printer Settings… → printer list ([Win] native list, default printer marked; [Linux] `lp` printers),
  properties.
- [ ] File → Print preview → full-window preview, zoom, page navigation, close returns to the document.
- [ ] Print to a PDF printer → output matches the preview. Real-printer checks are in realistic-scenarios.md.
- [ ] Cancel at every stage leaves nothing; no printer installed → clear message.

### S3.2 PDF export dialog

Preconditions: as S3.1. Platforms: Win, Linux, Mac.

- [ ] File → Export as PDF… (`dialog.exportPdf.title`) → preview and sections General, Images, Security, Links:
  range, image quality and resolution, PDF/A, tagged PDF, bookmarks, comments, form fields, password and permissions,
  links handling.
- [ ] Every option changes the output (inspect with a PDF viewer: tags, bookmarks, password asked).
- [ ] Keyboard and dark theme as STD.

### S4.1 Settings page: every setting

Preconditions: any document. Platforms: Win, Linux, Mac.

Open Tools → Settings… (`dialog.settings.title`). For every setting: change it, see the "Changed" mark, use "Restore
the default value", check the effect, check "Requires restart" settings after a restart.

- [ ] Search settings: "dark", "python", "scanner", "lingua" find the right rows; no match → "No setting matches the
  search."
- [ ] General: Language (System, English, Italiano, Deutsch, Español, Français); Recent documents to remember.
- [ ] User: Your name, Initials → used as author of comments and changes.
- [ ] Appearance: Theme (Light, Dark, High contrast, Same as system); Interface density (Comfortable, Compact, Touch
  friendly).
- [ ] Interface: Command layout (Ribbon, Compact); Show the ribbon; Show the status bar; Show the document tabs.
- [ ] Documents: Default format (ODF, Office Open XML); Ask for confirmation when saving in a non-native format; Save
  automatically every N min (range shown "From … to …").
- [ ] Security: Allow formulas to reach the network (WEBSERVICE gives an error when off).
- [ ] Macros: Macro security level (Low, Medium, High, Very high); Python engine (IronPython included, CPython).
- [ ] Scanner: Default scanner (device list or none), Scan resolution (dpi), Scan in colour.
- [ ] Agent: Let an AI agent use PulseOffice; What the agent may do; Local port; Connection (see S6.3).
- [ ] Updates: Check for updates automatically.
- [ ] Diagnostics: Logging detail (Errors only, Warnings and errors, Normal, Detailed) → log level changes.
- [ ] Modules: Folio changes (Colour of moved text, Moved-from text, Moved-to text); Ledger Open cell hyperlinks with a
  click.
- [ ] Advanced settings section reachable; "Set by your administrator" lock shown for a policy-locked setting (if a
  policy file can be placed).
- [ ] Reset all → "Click again to reset all" → resets; Done closes.

### S4.2 Theme, density, command layout, bars

Preconditions: one document of each module. Platforms: Win, Linux, Mac.

- [ ] Light, Dark, High contrast, Same as system: switch live; ribbon, menus, dialogs, panels, canvas chrome, status
  bar, scroll bars, tooltips, document tabs all follow; no element stays in the old theme.
- [ ] Same as system: change the system theme while running ([Win] Settings → Personalisation → Colours; [Linux]
  GNOME dark style) → app follows.
- [ ] Each module accent (blue, green, red) correct in both themes; focus rings visible.
- [ ] Density Compact / Comfortable / Touch friendly: ribbon and lists resize, nothing clipped.
- [ ] Command layout Compact ↔ Ribbon; View → Sidebar toggle; ribbon, status bar and document tabs are always shown
  (no setting, command, shortcut or double click hides or collapses them, decision of 2026-12-22), also in a short window.
- [ ] Ribbon gallery Next row / Previous row; colour pickers (Theme colours, Standard
  colours, Automatic, None, More colours…).

### S4.3 Interface languages (spot checks)

Preconditions: one document per module. Platforms: Win, Linux.

For each of Italiano, Deutsch, Español, Français (then back to English):

- [ ] Switch language (restart if asked) → menus, ribbon tabs and groups, status bar, welcome page translated.
- [ ] Open five dialogs per module (Folio: Paragraph…, Page setup…, Table Properties…; Ledger: Format cells…, Sort…,
  Data validation…; Deck: Slide Transition…, Animation…, Slide Size…; shell: Settings…, Print…) → no English, no raw
  keys, longest German labels not clipped.
- [ ] Ledger formula separators: English uses commas and `{1,2;3,4}`; Italian/German/Spanish/French use `;`, `|` and
  decimal comma in cell entry, formula bar and function wizard; files unchanged.
- [ ] Number and date display follow the language (decimal comma in Italian).
- [ ] Spelling uses the bundled dictionary of the language (misspelt word underlined).

### S5.1 Command palette, keyboard shortcuts dialog, key tips

Preconditions: one document per module. Platforms: Win, Linux, Mac.

- [ ] View → Command palette… (and its shortcut) → rows with icon, path, shortcut drawn as keys; empty palette shows
  "Recent"; search by name and synonym; Enter runs; Esc closes.
- [ ] Help → Shortcut list… → list for the current module, searchable.
- [ ] Tools → Keyboard shortcuts… (`dialog.shortcuts.title`) → assign a new shortcut, conflict warning, reset one,
  reset all; new shortcut works and survives a restart.
- [ ] Press Alt → key tips on ribbon tabs, then on commands, including galleries ("{0} options").
- [ ] Core shortcuts in every module: Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S, Ctrl+P, Ctrl+Z, Ctrl+Y / Ctrl+Shift+Z,
  Ctrl+X/C/V, Ctrl+A, Ctrl+F, Ctrl+Shift+H (replace), Ctrl+B/I/U, F7 (spelling), F11 / full screen, Ctrl+Tab
  (in Folio's text Ctrl+Tab inserts a tab character by design, not a defect).
- [ ] Module shortcuts listed in Help → Shortcut list… → spot-check ten per module.

### S5.2 Notifications, modals, recovery, unsaved changes, status bar

Preconditions: autosave at 1 min. Platforms: Win, Linux, Mac.

- [ ] Notifications (toasts): appear, have actions, close button, auto-dismiss, stack; readable in both themes.
- [ ] Any modal: veil behind, clicks on the veil do not reach the document; an open modal blocks agent edits.
- [ ] Kill the app process after editing → restart shows Document recovery (`dialog.recovery.title`): recover, discard,
  per-document choice; recovered content correct.
- [ ] Status bar per module: Folio page/word count, language, zoom slider and zoom popup (presets 50–200, Fit page, Fit
  width); Ledger selection sum/average/count, mode; Deck slide n of m, layout; history badge; each item clickable where
  it should be.
- [ ] Zoom… (`*.zoom`) prompt: presets as swatches and slider.
- [ ] Choice prompts, text prompts, colour prompt (`ColorPromptView`): keyboard and veil as STD.

### S5.3 Edit mode, undo, redo, repeat, history

Preconditions: a document per module. Platforms: Win, Linux, Mac.

- [ ] Edit → Undo, Redo, Repeat the last action; ribbon undo dropdown lists steps; undo several at once.
- [ ] History panel: step names translated; click a step jumps back.
- [ ] Edit Mode toggle on a read-only file: read-only blocks edits with a status message; toggling allows editing.
- [ ] Protection changes (sheet protection, record changes) are not undo steps (marked modified anyway).

### S6.1 AutoCorrect, dictionaries, fonts, correct while typing

Preconditions: Folio document. Platforms: Win, Linux, Mac.

- [ ] Tools → AutoCorrect… → replacement table (add, edit, delete, search), exceptions, options (capitalise first
  letter, two initial capitals, quotes), per language.
- [ ] Tools → Correct While Typing toggle → typing `teh ` becomes `the ` only when on.
- [ ] Tools → Dictionaries… → bundled dictionaries listed for the five languages with licence; user dictionary add and
  remove words; system dictionaries win over bundled ([Linux] system Hunspell folder).
- [ ] Tools → Fonts… → installed fonts listed, preview, search; substitution table if present.

### S6.2 Macro manager, macro IDE, recorder, macro security

Preconditions: Ledger document; `tmp/test-documents/ledger/macros-scripts`. Platforms: Win, Linux, Mac.

- [ ] Tools → Macro Manager… (each module) → list of macros in document and in `Documents/PulseOffice/Macros`; run,
  edit, new, delete, rename.
- [ ] Macro IDE: JavaScript and Python (IronPython) editors; completion from the catalog, symbol colouring, run,
  stop, output pane, error with line number.
- [ ] Python engine CPython (Settings) → restart notice; run a numpy macro if CPython is available, else clear message.
- [ ] Macro tries to read a file → sandbox error. Grant file writing from the IDE → modal with veil names the macro;
  after the grant it writes only under the Macros folder; edit the code → grant lapses.
- [ ] Time cap: an infinite loop is stopped with a message.
- [ ] Tools → Record Macro → record a few actions, stop, macro appears and replays.
- [ ] Macro security level High/Very high: opening a document with macros warns or blocks as documented.
- [ ] Sheet Events… (Ledger) binds a macro to an event; Interaction… (Deck) runs a macro on click.

### S6.3 Agent settings and confirmations

Preconditions: any document. Platforms: Win, Linux, Mac. The client side is in realistic-scenarios.md, section F.

- [ ] Settings → Agent: off by default; enable → connection details (address, port, where the access code file is) are
  shown, no code displayed in clear in logs.
- [ ] Level Read only / Read and edit / Edit, files and network; port change applies.
- [ ] With `tools/mcp-client`, a mutating call shows as «Agente: …» history step; an irreversible call raises a modal
  confirmation; an open modal makes edits refused.
- [ ] [Win] access code file is owner-only (check ACL).

### S6.4 Updates and About

Preconditions: installed package (not a development build). Platforms: Win, Linux. The install itself is in
realistic-scenarios.md, section A.

- [ ] Help → About PulseOffice → version, licence (GPL-3.0), credits for bundled assets and dictionaries; links work.
- [ ] Help → Check for Updates… → "up to date" or the update modal (install and restart / later / skip this version);
  each button behaves; skip is remembered.
- [ ] Development build → only points to the download page.
- [ ] Failed or cancelled install ([Win] decline UAC) → warning with retry action on next start.

### S6.5 Form design mode (shared)

Preconditions: Folio, Ledger and Deck documents. Platforms: Win, Linux, Mac.

- [ ] Design Mode toggle, Open in Design Mode, Automatic Control Focus in each module; Control Properties…, Form
  Properties…, Activation Order… dialogs (all tabs and options); controls clickable in run mode only.

---

## F — Folio (word processor)

Sample documents: `tmp/test-documents/folio/<category>/{odt,docx}`; otherwise a new document with three paragraphs of
text, a heading and a list.

### F1.1 Folio Home: clipboard, font, character effects

Preconditions: `folio/text-formatting`. Platforms: Win, Linux, Mac.

- [ ] Clipboard group: Cut, Copy, Paste, Paste Unformatted Text, Paste Special… (format list with descriptions), Paste
  as Nested Table, Paste as Rows Above, Paste as Columns Before (the last three with a table on the clipboard).
- [ ] Font box (search, recent fonts), Font size box, Grow font, Shrink font, Font colour (palette, Automatic, More
  colours…), Highlighting.
- [ ] Bold, Italic, Underline, Double underline, Strikethrough, Overline, Small capitals, Shadow, Outline, Superscript,
  Subscript: toggle state shown on the ribbon follows the caret.
- [ ] Clear formatting; Clone Formatting (single and sticky by double-click).
- [ ] Format → Character… → every tab: font, font effects, position (scale, spacing, rotation), highlighting, borders,
  hyperlink; preview updates.
- [ ] Case: UPPERCASE, lowercase, Sentence case, Capitalise Every Word, Cycle case, Half-width, Full-width, Hiragana,
  Katakana.
- [ ] Format → Asian Phonetic Guide… → ruby text applied.

### F1.2 Folio Home: paragraph, lists, styles

Preconditions: `folio/paragraph-formatting`, `folio/lists`, `folio/styles`. Platforms: Win, Linux, Mac.

- [ ] Align left, Centre, Align right, Justify; Left-to-right text, Right-to-left text (on an Arabic or Hebrew
  paragraph: caret moves visually).
- [ ] Increase/Decrease indent, Increase/Decrease spacing, Line spacing menu, Paragraph shading, Paragraph border, Keep
  with next, Page break before.
- [ ] Format → Paragraph… every tab: indents and spacing, alignment, text flow, outline and list, tabs, drop caps,
  borders, area, transparency.
- [ ] Format → Tabs…, Paragraph Borders and Area…, Drop Caps… stand-alone dialogs.
- [ ] Lists: Bulleted list, Numbered list, the six list styles (Bullet •, 123, ABC, abc, IVX, ivx), Demote / Promote One
  Level, with Subpoints, Move Item Up / Down (with Subpoints), Unnumbered Entry, Restart Numbering, Add to List, No List,
  To Next / Previous Paragraph in Level.
- [ ] Bullets and Numbering… (all tabs, custom bullet via symbol picker, image bullet); Heading Numbering….
- [ ] Styles: Paragraph styles gallery, Heading 1–3, Body Text, character styles (No Character Style, Emphasis, Strong
  Emphasis, Quotation, Source Text); Horizontal Line.
- [ ] Styles side panel (View/Styles): filter, apply, new from selection, edit, update selected; New Style from
  Selection…, Update Selected Style, Edit Style… (all tabs), Load Styles from Template….
- [ ] Format → Theme… → theme applied to styles; Format → Comments Format….

### F1.3 Folio find, replace, navigation, selection modes

Preconditions: 10-page document. Platforms: Win, Linux, Mac.

- [ ] Find… (find bar: next, previous, match case, whole words, highlight all), Find next.
- [ ] Find and replace… (`dialog.findReplace.title`): replace, replace all, regular expressions, attributes and
  formats, search in selection, similarity search; result count in status bar; undo of replace all is one step.
- [ ] Go to Page…; Select All; Standard Selection, Block Selection, Direct Cursor (View).
- [ ] Keyboard navigation: Ctrl+arrows, Home/End, Ctrl+Home/End, PageUp/Down, Shift selections, double/triple click.

### F2.1 Folio Insert: breaks, special characters, fields

Preconditions: blank document. Platforms: Win, Linux, Mac.

- [ ] Page break, Column break, Line Break, Landscape Page Break, Manual Break… (type, page style, page number).
- [ ] Symbol… (shared symbol picker: font, subset, search, recent); Non-breaking space, Narrow non-breaking space,
  Non-breaking hyphen, Soft hyphen, Zero-width space, Word joiner, Left-to-right mark, Right-to-left mark (visible with
  Formatting Marks).
- [ ] Fields: Page number, Page count, Date, Time, Title, Author, File name, Section number, Pages in section; More
  Fields… (every tab and field type); Edit Field…; field shading toggles with View → Field Shadings; View → Field Names.
- [ ] Page Number Wizard… (position, alignment, format, include count).

### F2.2 Folio Insert: tables, images, media, objects, QR, formula, chart

Preconditions: blank document; an image, an mp4 and an ods file at hand. Platforms: Win, Linux, Mac.

- [ ] Table… (rows, columns, heading, style preview) and the ribbon grid picker.
- [ ] Image… (`dialog.insertImage.title`, link option); Audio or Video… (`dialog.insertMedia.title`); Object from
  File… (`dialog.insertObject.title`); Text from Document…; Linked Sub-document….
- [ ] Chart… → inserts a chart; Edit Chart… opens the shared chart editor (see L4.2 for its options).
- [ ] Formula… → formula editor, inserted as object, editable.
- [ ] QR and Barcode… → type, text, error correction, colours; preview; edit later.
- [ ] Gallery… → asset picker (icons and stickers by collection, licence shown, search).

### F2.3 Folio Insert: shapes, drawing, frames, fontwork, gallery

Preconditions: blank document. Platforms: Win, Linux, Mac.

- [ ] Shape…, Basic Shapes…, Block Arrows…, Symbol Shapes…, Stars…, Callouts…, Flowcharts…, Line, Dimension line:
  each gallery opens, insert one of each, resize handles work.
- [ ] Drawing: Freeform Line (Filled), Curve (Filled), Polygon (Filled), Polygon (45°) (Filled); Straight / Elbow /
  Curved Connector glue to shapes.
- [ ] Text Frame, Draw a Frame; Link Frames…, Unlink Frames (text flows between frames).
- [ ] Fontwork… → gallery and edit; Text along Path….

### F2.4 Folio links, bookmarks, cross-references, captions, signature line, envelope

Preconditions: `folio/links-bookmarks`. Platforms: Win, Linux, Mac.

- [ ] Hyperlink… (internet, mail, document, new document; text, target, frame); Open Hyperlink, Remove Hyperlink;
  Ctrl+click opens.
- [ ] Bookmark… (add, rename, delete, go to); Cross-reference… (types, reference formats); updates after edits.
- [ ] Caption… on an image and a table (category, numbering, separator, position).
- [ ] Signature Line… (signer, title, instructions, preview); Envelope… (addressee, sender, format, printer tabs).
- [ ] Links to External Files… (Edit menu): list, update, break link.

### F3.1 Folio Layout: page setup, margins, columns, sections, watermark

Preconditions: `folio/page-setup`, `folio/sections-columns`. Platforms: Win, Linux, Mac.

- [ ] Portrait, Landscape, Margins presets, Columns presets.
- [ ] Page setup… (`dialog.pageSetup.title`): page, margins, layout, header, footer, borders, area, columns, footnote,
  text grid tabs.
- [ ] Page Borders and Area…, Columns… (count, width, spacing, separator line).
- [ ] Insert → Section… and Format → Sections… (columns, indents, protection, hide, footnotes).
- [ ] Watermark… (text, font, angle, transparency, colour); removal.
- [ ] Hyphenation…, Line Numbering… dialogs (all options); Tools → Repaginate.

### F3.2 Folio headers, footers, title page, page numbering

Preconditions: 5-page document. Platforms: Win, Linux, Mac.

- [ ] Header, Footer (on/off, different first page, odd/even); View → Header and Footer Menu.
- [ ] Title Page… (insert or convert, numbering restart); page numbers in header update.

### F4.1 Folio References: notes, TOC, indexes, bibliography

Preconditions: `folio/notes-comments`, `folio/fields-toc`. Platforms: Win, Linux, Mac.

- [ ] Footnote, Endnote, Special Footnote or Endnote…, Footnote or Endnote… (edit), Footnote and Endnote Settings….
- [ ] Table of Contents (ribbon), Table of Contents, Index or Bibliography… (type, entries, styles, columns,
  background tabs); Edit Index…, Update Index, Delete Index; Update All Indexes.
- [ ] Index Entry…, Edit Index Entry…; Bibliography Entry…, Edit Citation…, Bibliography Database….

### F4.2 Folio mail merge and master documents

Preconditions: a CSV or ods data source with 3 records. Platforms: Win, Linux, Mac.

- [ ] Mail merge data source…, Insert merge field…, Preview results, First / Previous / Next / Last record, Mail
  merge… (output to document, files, print); View → Data Sources.
- [ ] File → Master Document; Linked Sub-document; Outline to Clipboard; Outline to Presentation; Create
  AutoAbstract…; AutoAbstract to Presentation…; HTML Document.

### F5.1 Folio tables: contextual Table tab and table menu

Preconditions: `folio/tables`. Platforms: Win, Linux, Mac.

- [ ] Contextual tab "Table" appears with caret in a table (groups Rows & Columns, Merge, Size, Alignment, Design,
  Data); disappears outside.
- [ ] Insert row above / below, column left / right, Insert Rows…, Insert Columns…; Delete row, column, table.
- [ ] Select Cell / Row / Column / Table; Merge Cells, Split Cells…, Split Table…, Merge Table.
- [ ] Row Height…, Optimal / Minimal Row Height, Distribute Rows Evenly; Column Width…, Optimal / Minimal Column
  Width, Distribute Columns Evenly.
- [ ] Table Styles…; All / Outer / Inner Borders, Thick Outer Thin Inner, No Borders; Align Top / Center Vertically /
  Bottom.
- [ ] Repeat Heading Rows Across Pages, Allow Row to Break Across Pages; Protect / Unprotect Cells.
- [ ] Sort…, Formula…, Number Format…, Number Recognition; Convert Table to Text…, Convert Text to Table….
- [ ] Table Properties… (table, text flow, columns, borders, background tabs).
- [ ] Context menu "Cell" (`context.foliocell.*`: clipboard, format, rows, columns, table, cells).

### F5.2 Folio objects: contextual Object tab, anchor, wrap, arrange, image tools

Preconditions: `folio/images-shapes`. Platforms: Win, Linux, Mac.

- [ ] Object tab groups: Anchor (To Page, To Paragraph, To Character, As Character), Wrap (No Wrap, Parallel,
  Optimal, Before, After, Through, In Background, Contour, First Paragraph Only, Edit Contour…, Text Wrap…).
- [ ] Arrange: To Foreground, To Background, Bring to Front, Bring Forward, Send Backward, Send to Back, Group,
  Ungroup, Enter / Exit Group, Select next object, Align Top / Middle / Bottom.
- [ ] Rotate 90° Left / Right, Rotate 180°, Reset Rotation, Flip Horizontally / Vertically.
- [ ] Object Properties…, Position and Size…, Area…, Line…, Text Attributes…, Connector Attributes…, Alt Text…,
  Name…, Shape fill, Shape outline, shape style gallery; Original size; Delete object.
- [ ] Object Hyperlink…, Open / Remove Object Hyperlink; Open Embedded Object.
- [ ] Image tools: Picture Corrections… (sliders, before/after), Color…, Graphic Size Check…, Edit with External
  Tool, filters (Grayscale, Sepia, Invert colors, Mosaic, Charcoal Sketch, Pop Art, Posterize, Relief, Remove Noise,
  Sharpen, Smooth, Solarize), Crop…, Replace Image…, Compress Image… (resolution, quality, delete cropped areas, all
  pictures), Save Image…, Image map…, Replace Colours….
- [ ] Keyboard move and resize: arrows, Alt+arrows fine step, Shift-size commands (all sixteen Move/Reduce/Increase
  commands).
- [ ] Context menu "Object" (`context.folioobject.*`).

### F6.1 Folio Review: track changes, compare, merge

Preconditions: `folio/tracked-changes`; user name set. Platforms: Win, Linux, Mac.

- [ ] Record changes, Show changes; Protect change tracking… (password).
- [ ] Next / Previous change; Accept / Reject change; Accept / Reject and move to next; Accept all, Reject all; Reject
  but track (and move to next); Reject all but track.
- [ ] Manage changes… (list, filter by author and date, comment, accept/reject from list); Comment on change….
- [ ] Nested revision: delete inside another author's insertion → shown in deleter's colour; review panel says whose
  insertion; accept and reject behave as documented.
- [ ] Moved text colours and styles follow the Modules settings.
- [ ] Compare document…, Merge document… → result with changes; Apply and Track Changes (AutoFormat).

### F6.2 Folio comments, proofing, language, protection

Preconditions: `folio/notes-comments`. Platforms: Win, Linux, Mac.

- [ ] Comment…, Reply to comment…, Edit comment…, Resolve or reopen, Delete comment, Delete comments by author…,
  Delete all comments, Next / Previous comment, Promote reply to root; View → Comments in margin, Resolved comments.
- [ ] Spelling and grammar… (suggestions, ignore, ignore all, add to dictionary, change all, language), Automatic
  spell checking, Thesaurus… (meanings and synonyms).
- [ ] Language for selection…, for paragraph…, for all text…; Chinese Conversion…, Hangul/Hanja Conversion….
- [ ] Protect document… (restrictions: read only, comments, tracked changes, forms; password); Protect Fields,
  Protect Bookmarks; a protected section refuses edits with a status message.

### F6.3 Folio content controls and form controls

Preconditions: `folio/content-controls`. Platforms: Win, Linux, Mac.

- [ ] Insert each content control: Rich Text, Plain Text, Check Box, Drop-Down List, Combo Box, Date, Picture;
  Choose Control Value…, Content Control Properties… (title, tag, lock, items), Remove Content Control.
- [ ] Forms-only protection: only unlocked control contents editable.
- [ ] Form controls (`folio.form.*`): Label, Text Box, Check Box, Option Button, List Box, Combo Box, Push Button,
  Image Button, Formatted Field, Date Field, Time Field, Numerical Field, Currency Field, Pattern Field, Group Box,
  Image Control, File Selection, Table Control, Navigation Bar, Spin Button, Scrollbar; Control Properties…, Form
  Properties….

### F7.1 Folio View: views, aids, spotlight, zoom, navigator

Preconditions: 10-page document with headings and images. Platforms: Win, Linux, Mac.

- [ ] Print Layout, Web View, Draft View; Single Page per Row, Multiple Pages per Row, Book View; Show Whitespace.
- [ ] Rulers, Vertical Ruler, Horizontal / Vertical Scroll Bar, Formatting Marks, Text Boundaries, Images and Charts,
  Grid, Snap to Grid, Helplines While Moving, Baseline Grid, Hidden Paragraphs.
- [ ] Spotlight Paragraph Styles, Character Styles, Direct Formatting.
- [ ] Navigator (headings, tables, images, bookmarks, comments; drag a heading to move a chapter).
- [ ] Zoom In, Zoom Out, Fit Page, Fit Width, Zoom 100%, Zoom…, Zoom slider.

### F7.2 Folio Tools: fields, word count, redaction, accessibility, AutoText, sort

Preconditions: any long document. Platforms: Win, Linux, Mac.

- [ ] Word count… (selection and document, live update); Update Fields, Update Selected Field, Update All, Convert
  Field to Text, Update Links, Update Charts, Calculate Selection.
- [ ] Apply AutoFormat; Sort… (keys, order, direction).
- [ ] Redact Selection, Auto-Redact… (patterns, metadata cleanup, authors neutralised; one undo step).
- [ ] Accessibility Check… (issues list, go to, fix), Automatic Accessibility Checking.
- [ ] AutoText… (categories, new, insert), Expand AutoText (shortcut).

### F7.3 Folio file exports and context menus

Preconditions: document with images. Platforms: Win, Linux, Mac.

- [ ] Export as EPUB… (`dialog.exportEpub.title`, all options), Export Directly as EPUB, Export as XHTML….
- [ ] Context menu "Text" (`context.foliotext.*`: clipboard, format, paragraph, insert, content control) at a word,
  on a misspelt word (suggestions first), on a hyperlink, on a field, on a comment anchor.

---

## L — Ledger (spreadsheet)

Sample documents: `tmp/test-documents/ledger/<category>/{ods,xlsx}`.

### L1.1 Ledger Home: clipboard, paste special, font, fill, borders

Preconditions: `ledger/cell-formatting`. Platforms: Win, Linux, Mac.

- [ ] Copy, Cut, Paste (marching ants, Esc clears), Paste values only, Paste formulas only, Paste formatting only,
  Paste text only, Paste transposed, Paste link.
- [ ] Paste special… (`dialog.pasteSpecial.*`): parts, operation, skip blank cells, transpose; overwrite prompt
  (`dialog.cellsOverwrite.title`).
- [ ] Font, Font size, Font colour, Increase / Decrease size, Bold, Italic, Underline, Double Underline,
  Strikethrough, Overline, Outline, Shadow, Superscript, Subscript, Clear formatting, Clone Formatting.
- [ ] Fill colour, Green / Red / Yellow background, No background; Fill down, up, left, right; Fill Series… (linear,
  growth, date, autofill, step, end value); fill handle drag.
- [ ] Borders dropdown: all eighteen border commands (All, Outside, Thick outside, Inside, Inside horizontal, Inside
  vertical, Left, Right, Top, Bottom, Top and bottom, Double bottom, Thick bottom, Diagonal up, Diagonal down, No
  border), Line style, Line colour, More borders….

### L1.2 Ledger Home: alignment, merge, numbers, cell styles, Format Cells

Preconditions: `ledger/cell-formatting`. Platforms: Win, Linux, Mac.

- [ ] Align left, Center, Align right, Justify, Automatic alignment, Align top / middle / bottom, Increase / Decrease
  indent, Wrap text.
- [ ] Merge cells, Merge and centre, Unmerge cells (data-loss prompt when cells are not empty).
- [ ] Number format box (General, Number, Currency, Accounting, Short date, Long date, Time, Percentage, Fraction,
  Scientific, Text, More number formats…); Currency, Percentage, Thousands Separator, Increase / Decrease decimals,
  Whole number, Number with decimals, Date, Time, Scientific, Text commands.
- [ ] Format cells… every tab: numbers (categories, format code, preview), font, font effects, alignment (rotation,
  direction), Asian typography, borders, background, cell protection.
- [ ] Cell styles… (`dialog.style.title`), New style from selection… (`dialog.styleCreate.title`), Update style from
  selection; Styles in the sidebar; Table Styles…; Theme….
- [ ] Format → Paragraph… (in cell edit mode).

### L1.3 Ledger cells, rows, columns, sheets

Preconditions: `ledger/multi-sheet-names`. Platforms: Win, Linux, Mac.

- [ ] Insert cells… / Delete cells… (shift options); Insert rows above / below, columns before / after; Delete rows,
  columns.
- [ ] Row height… / Column width… (`dialog.rowHeight.*`, `dialog.columnWidth.*`), Optimal Row Height…, Optimal Column
  Width…; Hide / Show rows and columns; hidden indicator (View → Show Hidden Row/Column Indicator).
- [ ] Worksheet: Insert sheet, Delete sheet (confirmation), Duplicate sheet, Rename sheet… (`dialog.sheetRename.title`,
  invalid names rejected), Tab colour… (`dialog.sheetColour.title`), Hide sheet, Show sheet… (`dialog.sheetShow.title`),
  Move left / right, Move or Copy Sheet… (to another document too), Go to sheet…, Insert Sheet from File…, Fill
  Sheets…, Sheet Right-To-Left, Define Labels….
- [ ] Sheet tab bar: drag to reorder, double-click to rename, right-click "Sheet" context menu (`context.sheet.*`),
  scroll buttons.
- [ ] Select: Select row, column, data area, array formula, All Sheets, Sheets…, to Next / Previous Sheet, Unprotected
  Cells, Visible Rows Only, Visible Columns Only.
- [ ] Reload from file, Save a copy…, Save all, Links to External Files…, Protect Structure….

### L2.1 Ledger formulas: entry, function wizard, names, auditing, calculation

Preconditions: `ledger/formulas`, `ledger/functions`. Platforms: Win, Linux, Mac.

- [ ] Formula bar (View → Formula bar toggle, expand), Go to Formula Bar, Go to Name Box; name box navigation.
- [ ] Insert function… (category list, search, argument fields with live result, help text) for five functions of
  different categories; autocomplete in cell; Cycle reference type (F4).
- [ ] Define name…, Manage names… (scope, edit, delete, filter), Create names from headers.
- [ ] Trace precedents, Trace dependents, Remove Precedents / Dependents, Remove arrows, Trace the error, Refresh
  Traces, AutoRefresh Traces, Fill Mode, Mark Invalid Data.
- [ ] Automatic calculation toggle, Recalculate, Recalculate hard, Iterations, Formula to value, Find labels.
- [ ] Show formulas; error values show tooltip.

### L3.1 Ledger Data: sort, filters, validation, duplicates, text to columns

Preconditions: `ledger/filters-sorting`, `ledger/validation`, `ledger/data-tools`. Platforms: Win, Linux, Mac.

- [ ] Sort ascending, Sort descending, Sort… (keys, header row, options: case, natural, custom list, left to right).
- [ ] AutoFilter (dropdown: values with search, sort, colour filter, top 10, standard), Clear filters, Standard
  Filter…, Advanced filter….
- [ ] Data validation… (`dialog.validation.title`): criteria, input help, error alert (stop, warning, info),
  `dialog.validationAlert.title` on wrong input; Mark Invalid Data.
- [ ] Remove duplicates (`dialog.removeDuplicates.title`); Text to columns… (`dialog.textToColumns.title`: separators,
  fixed width, column types, preview).
- [ ] Data Form…; Random Numbers…; Shuffle; Find…; Find and replace… (sheet/all sheets, values/formulas, regex).

### L3.2 Ledger Data: subtotals, outline, consolidate, pivot tables, data ranges

Preconditions: `ledger/pivot`, `ledger/large-data`. Platforms: Win, Linux, Mac.

- [ ] Subtotals… (`dialog.subtotals.title`: groups, functions, options).
- [ ] Group rows, Group columns, Ungroup, AutoOutline, Remove outline, Collapse / Expand group; outline buttons in the
  margin.
- [ ] Consolidate…; Multiple operations…; Statistics… (`dialog.statistics.title`: every tool).
- [ ] Pivot table… (`dialog.pivot.title`): source, fields drag to rows/columns/data/filters, functions, options;
  Edit pivot table (`dialog.pivot.editTitle`), Calculated Field…, Pivot Chart, Refresh pivot tables, Delete Pivot
  Table; pivot group and outline commands from the Data menu.
- [ ] Define data range…, Select data range…, Refresh data ranges, Rename table…, Table….

### L3.3 Ledger analysis and external data

Preconditions: `ledger/formulas`; a SQLite file and a CSV at hand. Platforms: Win, Linux, Mac.

- [ ] Goal seek… (`dialog.goalSeek.title`), Solver… (`dialog.solver.title`: objective, variables, constraints, engine,
  options, result), Scenarios… (`dialog.scenarios.title`: add, show, edit, delete).
- [ ] Manage connections… (generic ODBC and the four native kinds: SQL Server, PostgreSQL, MySQL, SQLite; credentials
  only in the system store), Import external data…, Refresh the data table, Refresh external data, External Links…,
  Data Provider…, Refresh Data Provider, Data Streams…, XML Source….
- [ ] [Win] ODBC data sources listed from the system; [Linux] unixODBC or a clear message.
- [ ] Compare documents…, Merge documents….

### L4.1 Ledger conditional formatting and sparklines

Preconditions: `ledger/conditional-formatting`. Platforms: Win, Linux, Mac.

- [ ] Highlight high values, Highlight negatives, Data bars, Colour scale; New rule… (`dialog.condition.title`: every
  condition type, icon sets, formulas, style); Manage rules… (order, edit, delete, range); Clear conditional
  formatting.
- [ ] Sparkline… (type, range, location, colours, markers), Edit sparkline group…, Group / Ungroup sparklines, Delete
  sparkline.

### L4.2 Ledger charts

Preconditions: `ledger/charts`. Platforms: Win, Linux, Mac.

- [ ] Column, Bar, Line, Area, Pie, Doughnut; More charts… (`dialog.chartGallery.title`: every type and subtype).
- [ ] Edit the chart… (`dialog.chartEdit.title`): data range and per-series ranges on other sheets, titles, legend,
  axes (bounds, units, logarithmic, reversed, crossing, number format, secondary axis), series format (line, marker,
  trendline, error bars), data labels, colours.
- [ ] Context menu "Chart" (`context.object.chart`); Move chart to a new sheet; Delete chart.
- [ ] Insert/delete rows in the source → chart updates; undo restores.

### L4.3 Ledger objects: images, shapes, drawing, form controls, anchoring

Preconditions: `ledger/objects`, `ledger/drawings`. Platforms: Win, Linux, Mac.

- [ ] Image from file…, SVG image…, Icons and stickers… (`dialog.assetPicker.title`), Audio or video…, Object from
  file…, Mathematical formula…, QR and Barcode…, Insert Fontwork…, Signature Line…, Text Box.
- [ ] Shapes: Rectangle, Rounded rectangle, Ellipse, Triangle, 5-point star, Right arrow, Line, Dimension line, Shape…
  (`dialog.shapeGallery.title`), Edit shape… (`dialog.shapeEdit.title`); Callout / Flowchart / Symbol Shapes… galleries.
- [ ] Drawing: Curve, Freeform Line, Polygon (each filled variant), Polygon (45°), Edit Points; connectors and
  Connector Ends… (`dialog.connectorSites.title`).
- [ ] Object arrange: align six ways, distribute, order four ways, rotate, flip, group, Enter / Exit Group, Rename
  object…, Position and Size…, Shape fill, Shape outline, sixteen keyboard move/resize commands.
- [ ] Anchor… (Move and size with cells, Move, Fixed) → resize rows above → object follows as chosen.
- [ ] Image tools: Crop… (`dialog.crop.*`), Remove crop, Fit to cell, Original size, Compress Image…
  (`dialog.compress.*`), Alt text… (`dialog.altText.*`), Replace image…, Save image… (`dialog.imageSave.title`), Export
  as Image…, Color…, Picture Corrections…, filters, Image map…, Replace Colours…, Edit with an external tool.
- [ ] Object Hyperlink…, Open / Remove Object Hyperlink; Open the object.
- [ ] Form controls (`ledger.form.*`): all twenty-one controls, Control Properties…, Activation Order….
- [ ] Shape text: Bullets and Numbering…, Left-to-right text, Right-to-left text.

### L5.1 Ledger Review: comments, changes, protection, spelling, text tools

Preconditions: `ledger/comments-links`. Platforms: Win, Linux, Mac.

- [ ] Comment… (`dialog.comment.title`), Show comment, Show / Hide all comments, Delete comment, Delete all comments.
- [ ] Record changes, Show changes, Manage changes…, Comment on Change…, Protect Changes….
- [ ] Protect sheet (options for each permission, password; locked cells refuse edits with status message), Protect
  Structure….
- [ ] Spelling…, Auto Spellcheck, Thesaurus…, Hyphenation…, Language for Selection… / for All Text….
- [ ] Text case commands (UPPERCASE, lowercase, Sentence case, Capitalize Every Word, tOGGLE cASE, Cycle Case,
  Full-width, Half-width, Hiragana, Katakana), Chinese conversion…, Hangul/Hanja conversion….
- [ ] Redact the selection…, Auto-redact…; Media Player.
- [ ] Hyperlink… in a cell; Open Hyperlink; "Open cell hyperlinks with a click" setting respected.
- [ ] Insert: current date, current time, Date, Document Title, sheet name, special characters (No-break Space, Narrow
  No-break Space, Non-breaking Hyphen, Soft Hyphen, Zero-width Space, Word Joiner, LTR / RTL marks), Symbol….

### L5.2 Ledger View, page layout, print ranges, breaks

Preconditions: `ledger/sheet-settings`, `ledger/large-data`. Platforms: Win, Linux, Mac.

- [ ] Normal View, Page Break view (drag breaks); Show grid lines, Row and column headers, Sheet tabs, Formula bar,
  Column/Row Highlighting, Value highlighting, Snap to Grid, Helplines While Moving, Gallery, Navigator.
- [ ] Freeze up to selection, Freeze first row, Freeze first column, Unfreeze panes; Split the view, Remove the split.
- [ ] Zoom in / out, Zoom 50–200%, Zoom to 100%, Optimal, Entire Page, Page Width, Zoom….
- [ ] Page setup… (page, margins, header/footer editor with fields, sheet: order, print options, scaling), Define
  print range, Add to print range, Clear print range, Repeat rows at the top; Insert / Remove row and column break.

### L5.3 Ledger context menus and keyboard navigation

Preconditions: any workbook. Platforms: Win, Linux, Mac.

- [ ] Context menus: "Cell" (`context.cell.*`: clipboard, cells, fill, format, alignment, case, merge, notes, language,
  data, object, arrange, order), "Row", "Column", "Sheet"; every entry runs.
- [ ] Keyboard: arrows, Ctrl+arrows (data edges), Ctrl+Home/End, PageUp/Down, Alt+PageUp/Down, Ctrl+PageUp/Down (sheets),
  Shift and Ctrl+Space / Shift+Space, F2 edit, Enter/Tab movement, Ctrl+Enter fill, Alt+Enter new line in cell, Ctrl+;
  date, F9 recalculate.
- [ ] Large sheet (`ledger/large-data`): scroll smoothly, no frozen UI over 1 s.

---

## D — Deck (presentations)

Sample documents: `tmp/test-documents/deck/<category>/{odp,pptx}`.

### D1.1 Deck slides, layouts, sections, slide pane

Preconditions: `deck/layouts-masters`, `deck/sections-hidden`. Platforms: Win, Linux, Mac.

- [ ] New Slide, Duplicate Slide, Delete Slide, Move Slide Up / Down, Move to Beginning / End, Hide slide, Rename
  slide…, Insert Slides from File…, Summary Slide, Expand Slide.
- [ ] Layout gallery: all twenty layouts (Title slide, Title and content, Section header, Two content, Comparison,
  Title only, Blank, Content with caption, Picture with caption, Vertical text, Vertical title and text, Centered Text,
  Three Boxes both ways, Two Boxes (1 over 1), Three Boxes (2 on Top over 1), Four Boxes, Six Boxes, Vertical Title Text
  Chart, Title Two Vertical Boxes).
- [ ] Sections: Add section, Rename section, Remove section, Remove empty sections, Remove / Rename empty section
  here; collapse sections in the slide pane.
- [ ] Slide pane: drag reorder, multi-select, context menu "Slide" (`context.slide.*`); navigate First, Previous,
  Next, Last slide, Go to slide…, Last edited slide.

### D1.2 Deck Home: clipboard, text formatting, paragraphs, case

Preconditions: `deck/text-formatting`. Platforms: Win, Linux, Mac.

- [ ] Copy, Cut, Paste, Paste Unformatted Text, Paste Special….
- [ ] Font, Font size, Increase / Decrease Font Size, Bold, Italic, Underline, Double underline, Strikethrough,
  Overline, Shadow, Outline, Small capitals, Superscript, Subscript, Text colour (Accent, Blue, Green, Red, Default),
  Text highlight colour, Clear Formatting, Character…, Paragraph…, Text Format…, Text along Path….
- [ ] Align Left, Center, Align Right, Justify, Align Start, Align End, Left-to-right / Right-to-left text, Align Text
  Top / Middle / Bottom, Line spacing 1 / 1.5 / 2 and menu, Increase / Decrease Spacing, Increase / Decrease Indent,
  Move Up / Down, Bulleted List, Numbered List, Bullets and Numbering….
- [ ] Case commands (UPPERCASE … Katakana, Cycle Case).

### D2.1 Deck Insert: shapes, drawing, connectors, text, fields

Preconditions: blank presentation. Platforms: Win, Linux, Mac.

- [ ] Rectangle, Rounded Rectangle, Ellipse, Triangle, Diamond, Hexagon, Star, Arrow, Chevron, Callout, Line,
  Dimension line, Shape…, Symbol Shapes…, Flowchart Shapes…, Insert Fontwork….
- [ ] Draw: Polygon (filled, 45°), Curve (filled), Freeform line (filled); Edit Points, Insert / Delete Point, Corner
  Point, Smooth / Symmetric Transition, Close or Open Path, Glue Points; context menu "Points".
- [ ] Straight / Elbow / Curved connector, Connector Ends….
- [ ] Text Box; Insert symbol; Insert field; Slide number, Slide count, Slide title, Date, Time, Date (fixed), Time
  (fixed), Author, File name; Edit Field…; special characters (No-break space … Right-to-left mark); Header and Footer
  dialog (date, footer, slide number, not on title slide, notes and handouts tab); Hyperlink…; Comment.

### D2.2 Deck Insert: tables, charts, images, media, objects, form controls

Preconditions: blank presentation; image, mp4, mp3 at hand. Platforms: Win, Linux, Mac.

- [ ] Table, then the table commands: Add row, Insert row above, Remove row, Add column, Insert column to the left,
  Remove column, Select Row / Column, Merge / Split cells, Align top / Center vertically / bottom, Optimal / Minimal
  Row Height and Column Width, Distribute Rows / Columns Evenly, Sort Ascending / Descending, Sort…, Table Styles…,
  Table Style Options…, Table Borders…, Cell margins and text direction, Edit table…, Delete table.
- [ ] Chart, Edit chart… (shared chart editor).
- [ ] Image…, Linked Image…, Animated Image…, Photo Album…, Gallery…, Media… (Media Options…: trim, loop, mute,
  fades, volume), QR Code…, Formula…, Insert Object…, Open Embedded Object.
- [ ] Form controls (`deck.control.*`, all twenty-one), Add Field, Control Properties…, Activation Order….

### D3.1 Deck objects: arrange, align, convert, styles, image tools

Preconditions: `deck/shapes-text`, `deck/images`. Platforms: Win, Linux, Mac.

- [ ] Align left / center / right / top / middle / bottom; Distribution…; Bring to front, Bring forward, Send
  backward, Send to back, In Front of Object, Behind Object, Reverse order.
- [ ] Rotate right / left 90°, Flip horizontal / vertical, Group, Ungroup, Enter / Exit Group, Hide object, Show
  hidden objects, Name…, Alt Text…, Interaction…, Delete Object.
- [ ] Convert: To Curve, To Polygon, To Contour, To 3D, To 3D Rotation Object, To Bitmap, To Metafile.
- [ ] Shape Style…, Quick styles, Shape fill, Shape outline, Area…, Line…, Shadow and Effects…, Text Attributes…,
  Position and Size…; sixteen keyboard move/resize commands.
- [ ] Image tools: Crop…, Original size, Color…, Picture Corrections…, Graphic Size Check…, No filter and the twelve
  filters, Replace Image…, Compress Image…, Save Image…, Image map…, Replace Colours…, Edit with External Tool.
- [ ] Context menus "Object", "Text", "Canvas", "Image", "Table" (`context.object.*`, `context.text.*`,
  `context.canvas.*`, `context.slide.image`, `context.slide.table`).

### D3.2 Deck Design: themes, masters, layouts, backgrounds, slide size, styles

Preconditions: `deck/backgrounds`, `deck/layouts-masters`. Platforms: Win, Linux, Mac.

- [ ] Themes gallery, Theme… (colours, fonts).
- [ ] Master view: New Master…, Delete Master…, Change Slide Master…, Master Elements…, Master Background, Master
  Objects; Layout, Rename Layout…, Duplicate Layout, Delete Layout; Notes Master, Handout Master.
- [ ] Background fill…, Background Image…, Remove Background Image, Save Background Image….
- [ ] Slide Size… (presets, custom, orientation, scaling prompt).
- [ ] Styles, New Style from Selection…, Update Selected Style, Edit Style…, Manage Styles….

### D4.1 Deck transitions and animations

Preconditions: `deck/transitions-animations`. Platforms: Win, Linux, Mac.

- [ ] Transitions gallery: None, Cut, Fade, Push, Wipe, Split, Uncover, Cover, Zoom, Dissolve, Morph; Slide
  Transition… (variant, duration, sound, advance on click / after time, apply to all); preview plays.
- [ ] Add Animation (entrance, emphasis, exit, motion path galleries), Animation… (effect options, timing, trigger,
  text animation, order in the animation pane), Play; an unknown preset from a pptx survives and is listed.

### D4.2 Deck slide show, presenter view, rehearse, custom shows, media player

Preconditions: `deck/media-show`, `deck/speaker-notes`; two displays if possible. Platforms: Win, Linux.

- [ ] Present, Present from current slide, Present with presenter view (notes, timer, next slide, slide picker),
  Present a custom show.
- [ ] In show: click, Space, arrows, PageUp/Down, Home/End, number+Enter, B/W black/white screen, pen/pointer if
  available, Esc ends; transitions and animations play.
- [ ] Media in the show: plays in-app (BGRA video, audio) with trim, loop, fades; [Win] Media Foundation and waveOut;
  [Linux] ffmpeg and paplay/pw-cat; no backend → system player fallback; no console window.
- [ ] Set Up Show (type, slides, loop, pen colour, display), Rehearse timings (timings saved), Custom shows… (new,
  edit, copy, delete), Remote Control….
- [ ] Tools → Media Player (stand-alone player panel).

### D5.1 Deck View: modes, panes, grid, guides, zoom, navigator

Preconditions: any presentation. Platforms: Win, Linux, Mac.

- [ ] Normal, Outline, Notes, Slide Sorter, Master views; Slide Pane, Notes Pane, Show Comments, Color Bar,
  Color / Grayscale / Black and White.
- [ ] Rulers, Grid, Snap to grid, Guides, Add horizontal / vertical guide, Clear guides, Snap Guide…, Snap to Snap
  Guides, Object Border, Object Points, Page Margins, Grid to Front, Snap Guides to Front, Helplines While Moving.
- [ ] Zoom In / Out, Fit to Window, Fit Width, Zoom 50–200%, Zoom…, Zoom Previous / Next, Object Zoom, Shift, Zoom &
  Pan; Navigator….

### D5.2 Deck Review, tools, exports and context menus

Preconditions: any presentation. Platforms: Win, Linux, Mac.

- [ ] Review panel; comments add, reply, resolve.
- [ ] Spelling…, Automatic Spell Checking, Thesaurus…, Language for All Text…, Hyphenation; Chinese Conversion…,
  Hangul/Hanja Conversion…, Redact Selected Text…, Auto-Redact….
- [ ] Find…, Find and Replace…, Select all, Duplicate…, External Links….
- [ ] Export as images (format, size, range), Export to HTML, Export as video ([Win] Media Foundation, [Linux] ffmpeg
  encoder choice; progress and cancel; result plays).
- [ ] Macro Manager… (see S6.2).

---

## X — Cross-module

### X1.1 Cross-module exchange: copy, paste, paste special, drag and drop

Preconditions: one document per module, `tmp/test-documents/cross/embedded-objects`. Platforms: Win, Linux, Mac.

- [ ] Ledger range → Folio (table / linked / image / text via Paste Special); → Deck (table / object).
- [ ] Ledger chart → Folio and Deck; Deck shape → Folio and Ledger; Folio table → Ledger cells.
- [ ] Paste from and to an external app (text editor, browser HTML, image viewer PNG): formats listed in Paste
  Special match the clipboard ([Win] and [Linux] platform format names).
- [ ] Drag with Ctrl+Alt (⌃⌥ on Mac) between windows; drop a file on the window opens it.

### X1.2 Embedded objects and shared image dialogs

Preconditions: `cross/embedded-objects`. Platforms: Win, Linux, Mac.

- [ ] Open Embedded Object in each module → edits in place, closing returns; undo is one step.
- [ ] Shared dialogs look and behave the same in all three modules: Crop, Compress, Alt Text, Picture Corrections,
  Replace Colours, Image map, symbol picker, asset picker, chart editor, shape gallery.

---

## V — Visual quality and interaction (user request, 2026-12-09)

Run after the functional areas of a platform. Every surface is captured in the light and the dark theme, at 100% and
125% display scale where the platform allows it; findings are defects like any other and go to the fix agents, except
V2.1, whose findings are proposals for the user to decide.

### V1.1 Visual check: shell, welcome, settings, shared dialogs and panels

- [ ] No clipped text: labels, buttons, tabs, combo items, column headers, tooltips and status messages show in full in all
  five languages (check Italian and German, the longest).
- [ ] No overlapping or misaligned controls: label and field columns line up, buttons share a baseline and size, groups
  have consistent spacing and margins, nothing touches the dialog edge.
- [ ] Contrast and theme: every surface, preview and swatch is readable in the dark theme; no white islands; focus rings
  visible and not clipped.
- [ ] Sizing: dialogs fit their content without needless scroll bars, resize sensibly, stay centred on the window.
- [ ] Icons crisp and consistent in size and weight; disabled states recognisable.

### V1.2 Visual check: Folio ribbon, menus, dialogs, panels

- [ ] The V1.1 checks on every Folio ribbon tab, context menu, side panel and dialog (open each from the palette).

### V1.3 Visual check: Ledger ribbon, menus, dialogs, panels

- [ ] The V1.1 checks on every Ledger ribbon tab, context menu, side panel and dialog, plus grid headers, sheet tabs,
  formula bar and status bar.

### V1.4 Visual check: Deck ribbon, menus, dialogs, panels

- [ ] The V1.1 checks on every Deck ribbon tab, context menu, side panel and dialog, plus slide pane, notes pane and
  presenter view.

### V2.1 Interaction review (proposals)

- [ ] For each modal of the three modules, judge whether a more modern pattern would serve the task better: side panel
  with live preview instead of a blocking modal, in-place editing, gallery instead of a drop-down, progressive
  disclosure of advanced options, inline validation, fewer steps. Write each proposal with the surface, the current flow,
  the proposed flow and its expected benefit, ordered by impact, in `docs/gui-battery/<date>-ux-proposals.md`. Nothing is
  changed without the user's decision.

## U — UX redesign, wave 2 (user rule, 2026-12-16)

Run on Windows and Linux (macOS by the user) after the redesign of `docs/ux-plan.md` ("Interaction redesign, wave 2")
and its automated tests. Every new surface is checked against this common list, then the sub-area items:

- **Common checks for every new surface:** opens from ribbon, menu, context menu, command palette and shortcut where it
  has one; placement near window edges and on a narrow window; Tab, Enter, Esc and arrows; focus returns to the document;
  screen-reader names; light and dark themes; 125% scale where the platform allows; Italian and German labels not clipped.
- **Removed modals:** every option of the old modal is found again in its new place (the redesign log in
  `docs/worklog.md` lists what moved where); nothing applies when the document changed under a non-modal surface.
- **History:** one undo step per committed change, redo works, a cancelled preview leaves nothing in the history.
- **Files:** what a panel changed survives a save and reopen in ODF and in OOXML.
- **Automation:** macros and the MCP agent still reach the same command ids.

### U1.1 Shell surfaces

- [ ] Contextual ribbon tabs (Object, Picture, Chart, Table, Pivot) appear and leave with the selection in the three
  modules and never take the current tab; Folio's Object tab only with an object selected.
- [ ] Document tab context menu (close, close others, close to the right, move to a new window) and View › Move to New
  Window; the new window works, closes, and its status bar does not show another window's state.
- [ ] One Find panel with the folded Replace row in the three modules; Ctrl+H opens it unfolded; format and style choices;
  Replace and Replace all are one undo step each.
- [ ] Popovers beside their button: zoom, column width and row height, insert and delete cells, go to sheet; from the
  palette or keyboard the old dialog still appears.
- [ ] Password protection in one dialog; F1 opens the shortcut editor; picture resolution check in the status bar.
- [ ] One print surface for Print, Print preview and Printer setup: options left, live pages right, Esc back; print to
  PDF; Export PDF; Save as default.
- [ ] Command palette: an exact title ranks first even when disabled, Enter shows the reason; each row shows its place.

### U1.2 Format panel, pictures and charts (all modules)

- [ ] Format panel sections follow the selection (fill, line, effects, text box, size and position, anchoring and wrap,
  wrap options, media, name and alt text); live changes; aspect lock updates the other field at once.
- [ ] Protected Ledger sheet: only name and alt text editable.
- [ ] Crop with handles on the picture (Enter, click outside, Esc); numeric crop in the panel; Picture section
  (corrections, colour, transparency, greyscale); Replace colours rows, add another, eyedropper.
- [ ] Chart panel: type, titles, legend, axes, series, labels, data; double click on a chart part opens its section.

### U1.3 Folio

- [ ] Styles panel: paragraph, character, list and table styles edited in sections with the document as preview;
  cancel restores; confirm is one step; returns to the Styles page.
- [ ] Tables in place: edge "+" buttons, Table and Insert sections of the Format panel, style gallery on the Table tab;
  new tables have borders.
- [ ] Comments typed in the balloon (insert, reply, edit); Esc gives up; an empty comment is never created.
- [ ] Ribbon options: hyphenation, title page, AutoAbstract groups and their number boxes.
- [ ] List panels: accessibility check (fix), bibliography (delete as a row command), AutoText (categories), sections.
- [ ] Mail merge as a stepped side panel (source, fields, preview, recipients, result) with going back.

### U1.4 Ledger

- [ ] AutoFilter popup under the column button (sort, search, values with counts, folded conditions, colours, top items);
  Esc and click outside close; Enter applies. Standard and Advanced filter share the condition builder.
- [ ] Conditional formatting gallery with hover preview on the cells, value popover; rules panel (order, stop if true,
  duplicate, delete, edit with preview).
- [ ] Pivot: create places a starter table and opens the field panel; zones, drag and keyboard moves, value settings,
  update later.
- [ ] List panels: named ranges, scenarios, accessibility check.
- [ ] Guided flows: Import data (source, preview, result); text to columns, remove duplicates and subtotals preview on
  the sheet.
- [ ] Issue #5 features: Insert rows/columns with a count; search box in validation lists; selection move after Enter
  setting; Fill to…; Hide outside used area and Show all (save and reopen in ODS and XLSX); previous/next sheet buttons;
  data form search and criteria.

### U1.5 Deck

- [ ] Animations: ribbon gallery with slide preview on hover; panel with direction, animate text, sound, play from here;
  transition options all in the panel.
- [ ] Tables in place: cell editing on the slide, edge "+" buttons, Table section.
- [ ] Design panels with the slide as preview: header and footer, background, theme, masters; outline as a tab of the
  slide pane; custom shows inside the show settings.
- [ ] Onion skin of the previous slide (View); neutral focus ring on fields; the right panel closes on a narrow window and
  reopens when wide again.
- [ ] Thesaurus works in the five languages without system packages (also in Folio and Ledger).

### U1.6 Recheck of the Linux battery fixes on Windows

- [ ] Every item that FAILed in `docs/gui-battery/2026-12-15-linux-*.md` and was fixed since: recheck it on Windows.

---

## M — macOS only

Run when a Mac is available (released dmg, arm64 and x64 if possible). Platforms: Mac.

### M1.1 macOS menu bar, application menu, ⌘ shortcuts

- [ ] Native menu bar replaces the in-window menus; every top-level menu of each module present and translated.
- [ ] Application menu: About PulseOffice, Check for Updates…, Settings… (⌘,), Services, Hide (⌘H), Hide Others,
  Quit (⌘Q) with unsaved-changes prompt.
- [ ] ⌘ shortcuts throughout (⌘N, ⌘O, ⌘S, ⌘Z, ⌘⇧Z, ⌘C/X/V, ⌘F, ⌘P, ⌘W, ⌘`); shortcuts drawn with ⌘⌥⇧⌃ symbols
  in palette and menus.
- [ ] Window menu lists open windows.

### M1.2 macOS window, Finder, Dock, Spaces

- [ ] Traffic lights native, aligned with our title bar; green button enters full-screen Space; leaving restores.
- [ ] Open from Finder (double-click odt, ods, odp, docx, xlsx, pptx), Open With, drag a file on the Dock icon;
  running instance receives it.
- [ ] Dock menu, Dock badge if any; minimise to Dock and restore.

### M1.3 macOS platform services: keychain, media, video, Gatekeeper, update

- [ ] Remote storage and data connection credentials stored in the keychain; deleting a connection removes them.
- [ ] Slide show media through AVFoundation and AudioQueue; video export through VideoToolbox.
- [ ] Gatekeeper: first open of the notarized dmg shows no warning beyond the standard download notice.
- [ ] Notarized update: update modal installs, the bundle is swapped after exit, same Developer ID team checked, app
  reopens and reports the installed version.
- [ ] Printing through the macOS print system; PDF signing with a keychain certificate.
