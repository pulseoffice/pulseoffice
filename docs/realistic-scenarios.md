# Realistic usage scenarios

Hand-run scenarios that use PulseOffice the way a person does, on a real system, with the released package (not a
development build). They complement the unit tests and the direct tests: the Windows 11 re-test of 2026-12-03 found
nine defects (read-only open, printing, media, console windows, shutdown) that neither had seen.

**Who runs them**

- **Windows**: the coordinator, on the `tinywin11` VM, with the installer from the latest release.
- **Linux**: the coordinator, with the released AppImage, on the desktop or under `tools/uiprobe-linux`.
- **macOS**: the user, by hand, on a Mac mini with the released dmg (arm64).

**How to record a run.** One line per scenario: `PASS`, `FAIL` (with what happened) or `SKIP` (with why). A `FAIL`
becomes an item in [audit-queue.md](audit-queue.md) under a section named after the run, for example
"From the macOS realistic run (2026-12-08)". Add a worklog entry with the totals. Keep the log of the app for every failure: `~/Library/Logs/PulseOffice` on macOS,
`%LOCALAPPDATA%\PulseOffice\logs` on Windows, `~/.local/state/PulseOffice/logs` on Linux.

Every scenario starts from a clean state: the app closed, no recovery files pending.

## A. Install, start, update (all systems)

| # | Scenario | Pass when |
|---|---|---|
| A1 | Install the package from the GitHub release page as a new user would (Windows installer, double-click the dmg and drag to Applications, AppImage made executable). Start it. | It starts without warnings beyond the system's usual first-run prompt; the welcome page shows in the system language; the window has its decorations and can be moved, resized, maximized. |
| A2 | Quit and start again, three times. | Second and later starts take a few seconds at most; quitting leaves no process behind (Task Manager / Activity Monitor / `ps`). |
| A3 | Install the previous release, then use **Help → Check for updates**. | The newer release is offered; "Install and restart" replaces the app and reopens the new version; the version in **About** is the new one. |
| A4 | Open a document by double-clicking it in the file manager (after associating the type with PulseOffice by hand where the system requires it). | The document opens in the right module, not read-only. |
| A5 | Switch the interface language to English, then back. | Every visible text changes; no `⟦key⟧` placeholders. |

## B. Folio (word processor)

| # | Scenario | Pass when |
|---|---|---|
| B1 | Write a one-page letter: sender block, date field, a heading, three paragraphs, a bulleted list, bold and italic words, one word in another font and size typed at a bare caret. | What is typed looks as chosen; undo and redo walk back and forward through every step. |
| B2 | Insert a picture from the disk, resize it, wrap text around it; insert a 3×4 table, merge two cells, colour a row. | Layout is stable while typing around them; nothing jumps between pages. |
| B3 | Add a header with the page number and a footer with the file name; make the document three pages long. | Header and footer appear on every page with the right numbers. |
| B4 | Save as ODT, close, reopen; save as DOCX, close, reopen; export as PDF and open the PDF in the system viewer. | Every copy looks like the original; the PDF has selectable text. |
| B5 | Print the letter to the system's PDF printer (Microsoft Print to PDF / Save as PDF / CUPS PDF), pages 2–3, two collated copies, landscape. | The print dialog lists the system's printers with the default chosen; the result has exactly pages 2,3,2,3 in landscape; no console window flashes. |
| B6 | Turn on track changes, edit a paragraph, add a comment, then accept one change and reject another. | Marks and comment show while editing; the accepted and rejected text end up right. |
| B7 | Check spelling in Italian and in English (set the paragraph language). | Misspelled words are underlined and suggestions make sense for each language. |
| B8 | Open a DOCX written by Word (any real one: a CV, a report) and a DOCX from the external corpus. | It opens editable, and layout, fonts and pictures are close to the original. |

## C. Ledger (spreadsheet)

| # | Scenario | Pass when |
|---|---|---|
| C1 | Build a monthly budget: 12 months × 8 rows, sums per row and column, a percentage column, currency format, conditional formatting on negatives. | Formulas recalculate as values change; formatting follows the interface language (decimal comma in Italian). |
| C2 | Sort and filter the table; freeze the header row; scroll 1000 rows down with the keyboard. | Header stays visible; sort and filter can be undone; scrolling is smooth. |
| C3 | Insert a column chart from the table; change its type to line; move it to another sheet. | Chart follows data changes. |
| C4 | Copy the chart and a range of cells, paste them into a Deck slide and into a Folio document. | Both arrive as editable objects with the right data. |
| C5 | Import a CSV with Italian accented text and semicolons; save as XLSX; reopen. | Accents and columns are right; the XLSX opens in another spreadsheet program unchanged. |
| C6 | Protect a sheet leaving two cells unlocked; try to edit a locked cell. | The edit is refused with a message; unlocked cells stay editable. |
| C7 | Open a real XLSX from Excel with several sheets, named ranges and charts. | Values and charts match the original. |

## D. Deck (presentations)

| # | Scenario | Pass when |
|---|---|---|
| D1 | Make a six-slide talk from a theme: title slide, bullets, two-column, picture, chart (from C4), closing slide. | Layouts and theme apply; text fits. |
| D2 | Add entrance animations and transitions; run the show from the start, go back and forward with arrows and clicks. | Animations play in order; the show fills the screen; Esc leaves it. |
| D3 | Insert a sound and a short video (MP4, H.264) on one slide; play both in the show, clicking the sound icon after the video has played. | Both play inside the show with sound; the sound icon stays clickable; no error dialog. |
| D4 | Present on two screens (where available): presenter view on the laptop, slides on the external screen. | Notes, timer and next slide show on the presenter screen. |
| D5 | Export the talk as PDF and as MP4 video. | The PDF has one page per slide; the video plays in the system player with transitions. |
| D6 | Open a real PPTX from PowerPoint with layouts, animations and media. | It opens; animations and media are kept after save and reopen. |

## E. Files and safety (all systems)

| # | Scenario | Pass when |
|---|---|---|
| E1 | Open a document from a USB stick or network share, edit it, save. | Saved in place, not read-only. |
| E2 | Open a file that another person or app already has open (shared folder). | PulseOffice says who holds it ("Already in use by …") and offers it read-only. |
| E3 | Kill the app (Task Manager / Force Quit / `kill -9`) with an unsaved document, then start it again. | Recovery offers the document with the last edits. |
| E4 | Sign a document with a certificate, save, reopen; change one word and reopen. | The signature is valid, then reported as broken after the change. |
| E5 | Open a document with a macro from the internet. | The macro does not run without consent; the sandbox blocks file access. |
| E6 | Fill the disk or save into a read-only folder. | A clear error; the original file is untouched. |

## F. AI agent (all systems)

| # | Scenario | Pass when |
|---|---|---|
| F1 | Turn the agent on at the "read" level; connect Claude Desktop or Claude Code as in [agent-plan.md](agent-plan.md); ask for the values of a sheet range. | The values come back; nothing changes in the document. |
| F2 | Raise the level to "edit"; ask the agent to add a chart and rewrite a paragraph. | Each change is one "Agent: …" undo step. |
| F3 | Ask the agent to open a file from disk at the "files" level. | A confirmation says it will read a file and shows the real path; refusing stops it. |
| F4 | Check the access-code file's permissions (`icacls` on Windows, `ls -l` elsewhere). | Only the current user can read it. |

## G. System-specific

**Windows**

| # | Scenario | Pass when |
|---|---|---|
| GW1 | Use the app with display scaling at 150% and with a dark Windows theme. | Text is sharp; the theme follows the system when set to "System". |
| GW2 | Snap the window with Win+arrows and the snap-layout menu on the maximize button. | Snap layouts appear and work. |
| GW3 | Print to a real printer (if one is shared with the VM). | Pages come out right; the queue shows one job. |
| GW4 | Uninstall from Settings → Apps. | The app and its shortcuts are removed; user documents are kept. |

**Linux**

| # | Scenario | Pass when |
|---|---|---|
| GL1 | Run the AppImage under GNOME Wayland and under an X11 session. | Window decorations, shadow and resizing work in both. |
| GL2 | Integrate the AppImage with Gear Lever or AppImageLauncher. | The menu entry and icon come from the image; PulseOffice adds no entry of its own; an entry left by an older version is cleaned once. |
| GL3 | Print through CUPS to a PDF printer and to a real printer. | As B5. |
| GL4 | Play the media of D3 on a system with PipeWire only and on one with PulseAudio. | Sound plays in both. |

**macOS**

| # | Scenario | Pass when |
|---|---|---|
| GM1 | First start after downloading the dmg from the browser. | Gatekeeper accepts it (signed and notarized), no "damaged" message. |
| GM2 | Use the native menu bar: PulseOffice, File, Edit, Help menus; ⌘ shortcuts (⌘S, ⌘Z, ⌘P, ⌘W, ⌘Q). | Every menu item works; ⌘Q with unsaved documents asks once per document. |
| GM3 | Full screen with the green button; a second window in its own Space. | Both windows work; the menu bar follows the focused window. |
| GM4 | Drop a document on the Dock icon and use **Open With** in Finder. | It opens in the right module. |
| GM5 | Slide show media (D3) with AVFoundation; export MP4 (D5) with VideoToolbox. | Sound and video play; the MP4 plays in QuickTime. |
| GM6 | Keychain: connect Ledger to an external data source that stores a password. | The password is stored in the keychain and reused at the next start. |
| GM7 | Dark mode and accent colour from System Settings. | The app follows them when set to "System". |
| GM8 | Update from the previous release (A3) on macOS. | The bundle is replaced and reopens; Gatekeeper raises no new prompt. |
