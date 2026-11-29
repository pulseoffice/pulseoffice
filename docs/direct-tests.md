# Direct tests

A **manual** battery that opens generated documents in PulseOffice, in the reference suite and in OnlyOffice, on
virtual displays, drives them with keyboard and mouse, takes screenshots and checks that every document opens
correctly. PulseOffice's result decides pass or fail; the other two apps are recorded for information only.

The direct tests are **never run automatically**: not by `tools/run-tests.py` (any mode), not by CI, not by agents or
the audit cycle on their own. They are started only when the user asks.

## Commands

The primary way in is `pulse-cmd.py`:

```bash
./pulse-cmd.py direct generate [args]   # tools/direct-tests/generate.py: writes tmp/test-documents
./pulse-cmd.py direct run [args]        # tools/direct-tests/run.py: runs the battery, writes the results
./pulse-cmd.py direct run --help
```

Every argument after `generate` or `run` is passed to the script unchanged and the script's exit code is returned.

`run` options:

| Option | Meaning |
|---|---|
| `--all` | every group and category, without asking |
| `--group G[,G…]` | `folio`, `ledger`, `deck`, `cross` |
| `--category C[,C…]` | categories of the chosen group(s) |
| `--format F[,F…]` | `odt`, `docx`, `ods`, `xlsx`, `odp`, `pptx`… |
| `--limit N` | at most N documents per group |
| `--apps A[,A…]` | `pulseoffice`, `reference` (the reference suite; the vendor's lower-case name is accepted too), `onlyoffice`; default all three |
| `--documents DIR` | folder of the generated documents (default `tmp/test-documents`) |
| `--no-build` | use the existing Debug build |
| `--document-seconds S` | hard time limit per document and app (default 180) |
| `--document PATH[,PATH…]` | only these generated documents (document or manifest path, absolute, relative to the current folder or to the documents folder); repeatable; overrides the group, category, format and limit selection |
| `--failed [RESULTS_JSON]` | rerun only the documents with at least one failed check in an earlier run: without a value the most recent `docs/direct-tests/<stamp>-<selection>.json` (analysis files are ignored), otherwise the given file; the documents folder recorded in that file is used (else the default); combines with `--group`, `--category`, `--format`, `--apps` and `--no-build`, never asks, and exits 0 when nothing failed |
| `--list` | print the selected documents and exit without building or running |

Interactive selection: without `--all` and without `--group`, `run` lists the groups found under `tmp/test-documents`
plus `all`, then (if `--category` is not given) the categories of the chosen group plus `all / none`; Enter takes the
default (all). With `--group` (and optionally `--category`) nothing is asked. When standard input is not a terminal and
neither `--all` nor `--group` is given, `run` stops with an error instead of taking everything.

`run` builds `src/PulseOffice.Desktop` and `tests/PulseOffice.DirectTests` in Debug with the low-memory flags
(`-m:2`, `-nodeReuse:false`, `-p:UseSharedCompilation=false`, `MSBUILDDISABLENODEREUSE=1`, then
`dotnet build-server shutdown`), then runs the test assembly once per selected group with its own xUnit v3 runner
(`dotnet exec PulseOffice.DirectTests.dll -trait Group=<group>`); the selection reaches the tests through
`DIRECT_TESTS_*` environment variables. The test process has an overall limit of documents × apps × the per-document
limit plus two minutes.

## Layout of `tmp/`

`tmp/` is ignored by git.

- `tmp/test-documents/<group>/<category>/<format>/<file>`, a manifest `<file>.json` beside each document and an index
  `tmp/test-documents/index.json`, all written by the generator. The tests only read them; if the folder is missing they
  fail at once and say to run `direct generate` first.
- `tmp/direct-test-runs/<timestamp>/`: `results/<document>.json` (every check of every app), `<app>/<document>/`
  (screenshots `01-opened.png`, `page-NN.png`, `sheet-NN.png`, `slide-NN.png`, the app's console output and, for
  PulseOffice, its log), `profiles/` (isolated profiles), `xunit-<group>.xml`.

## Groups and categories

| Group | Formats | Categories |
|---|---|---|
| folio | odt, docx | text-formatting, styles, lists, tables, images-shapes, notes-comments, tracked-changes, sections-columns, headers-footers, fields-toc, paragraph-formatting, links-bookmarks, page-setup, document-properties, content-controls |
| ledger | ods, xlsx | formulas, charts, conditional-formatting, validation, pivot, filters-sorting, multi-sheet-names, large-data, macros-scripts, functions, cell-formatting, comments-links, sheet-settings, objects |
| deck | odp, pptx | layouts-masters, shapes-text, tables, charts, images, transitions-animations, speaker-notes, text-formatting, sections-hidden, backgrounds (slide fills, gradients, images, master background and objects), media-show (audio and video options, show settings, footer dates and slide numbers) |
| cross | any | embedded-objects, edge-cases |

The manifest's `expect` object lists what the document must show: `pages`, `sheets`, `slides`, `texts`, `cells`
(sheet, reference, formula, value, tolerance), `charts` (where, type, series), and the counts `shapes`, `images`,
`tables`, `comments`, `notes`, `tracked_changes`, `conditional_formats`, `validations`, `named_ranges` (names),
`transitions`, `animations`, `scripts`. A null value is not checked. A `cross` document is checked by the module that
opens its format.

## How each app is driven

Each app runs on its own Xvfb display (1600×1000×24): PulseOffice on `:101`, the reference suite on `:102`, OnlyOffice
on `:103`, one app at a time, the display started and stopped around every document. xdotool sends keys and places
windows; ImageMagick `import` captures the display and `magick` measures the captures.

### PulseOffice

Started from the Debug build with the document as its argument, under `dbus-run-session` with a private bus
configuration that has no service directories (`tests/PulseOffice.DirectTests/session-bus.conf`): a default session
bus would start the desktop portals, and the document portal started that way unmounts the user's own
`/run/user/<uid>/doc` when it exits, which breaks every flatpak app of the session. The profile
(`PULSEOFFICE_DATA_HOME`) is new for every document, with interface in English, light theme, no update check and the
**MCP agent server enabled** on a free port at the *edit* level. Only reading tools are called, plus the two
navigation calls `ledger_doc_Activate` (choose a sheet) and `deck_deck_GoTo`; nothing is written and nothing is saved.

Checks, in order:

1. The agent answers within 90 s, and `list_documents` shows the document open, by path, in the module of its format
   (not the welcome page, not another module).
2. Exactly one window on the display (no stray dialog window), placed at 0,0 and sized to the display.
3. Screenshot of the opened view; the document area (below the ribbon) must not be blank: grey standard deviation of at
   least 0.004 and at least three colours.
4. Content against the manifest (below).
5. Navigation with screenshots, each checked for blankness, at most six per document: Folio pages with Ctrl+Home then
   Page Down; Ledger sheets one by one (`ledger_doc_Activate`, then Ctrl+Home); Deck slides with Page Down, checking
   the current slide through the agent, falling back to `deck_deck_GoTo` with a note when the key did not move.
6. The app is still running, and its log has no `[ERR]` or `[FTL]` line (warnings are recorded as notes).

What is checked per module:

| Expectation | Folio | Ledger | Deck |
|---|---|---|---|
| pages | `pageCount` of `render_page` | printed pages, same way | — |
| sheets | — | `SheetNames`, same order | — |
| slides | — | — | `SlideCount` |
| texts | `folio_doc_Find`, case-sensitive, body and tables | `ledger_sheet_Find` on every sheet | the text of every shape (`deck_deck_Shapes`), table cell and speaker notes |
| cells | — | per sheet: `ledger_sheet_Formula` compared without spaces, `$` and case; numbers with `ledger_sheet_Number` within the tolerance (default 1e-9 relative); text and booleans with `ledger_sheet_Read` | — |
| charts, shapes, images | `folio_doc_Objects`: shapes (with groups and text boxes) and images counted exactly; each chart matched by type and series count | object count per sheet summed over sheets must be at least charts + shapes + images; chart type and series are unverifiable | `deck_deck_Shapes` and `deck_deck_Groups` on every slide: drawn shapes outside groups, top-level groups and images counted exactly; each chart matched by type and series count on its slide |
| tables | `TableCount` | unverifiable | table objects counted with `deck_deck_Shapes` |
| tracked_changes | `ChangeCount` | — | — |
| conditional_formats | unverifiable | rule count summed over sheets | — |
| validations | unverifiable | validation count summed over sheets | — |
| named_ranges | — | every name in the document's `Names` | — |
| notes | footnotes and endnotes from `folio_doc_Notes` | — | slides with non-empty speaker notes |
| comments | top-level comments from `folio_doc_Comments` (replies not counted) | unverifiable | `deck_deck_Comments` summed over slides |
| transitions, animations | — | — | slides whose `deck_deck_Transition` is not None; `deck_deck_Animations` summed over slides |
| scripts | `MacroCount` | `MacroCount` | `MacroCount` |

Folio and Deck manifests also carry optional detail fields (`runs`, `paragraphs`, `table_details`, `comment_details`,
`slide_details`, `shape_details` and others, listed in `tools/direct-tests/README.md`), checked one entry at a time by
`FolioDetailVerifier` and `DeckDetailVerifier` through the agent's readers (`folio_doc_ParagraphInfo`, `TableInfo`,
`Objects`, `Comments`, `Notes`, `Changes`, `Fields`, `Hyperlinks`, `Bookmarks`, `ContentControls`, `Sections`,
`PageStyles`, `StyleInfo`, `DocumentInfo`; `deck_deck_SlideInfo`, `Shapes`, `Transition`, `Animations`, `Comments`,
`Sections`, `ShowSettings`). Comment details carry `resolved` and, for replies, `reply_to` (the parent's text, matched
against `replyTo`); paragraph details carry `line_spacing` (the proportional factor); object details carry `wrap` and
`rotation`; Deck animation details carry `category`, `trigger` and `delay_ms`; `paragraph_details` gives the alignment of
Deck text-box paragraphs, and a `shape_details` entry of type `media` asks for a media object on its slide. Folio and Deck
manifests may also carry `probes`, in the same form as the Ledger probes (tool, arguments, JSON path, expected value,
comparison), checked by the shared `ReaderProbeVerifier`: document protection, change recording, macro modules and
protected fields in Folio; custom shows, show loop, footer text and slide numbers, slide backgrounds (`deck_deck_Background`), media options (`deck_deck_Shapes`), show kind, range, advance, pen colour and footer dates in Deck. Where a format cannot hold a feature the generator leaves the probe out of that copy and says so in the manifest notes: ODP has no attributes for media trim and fades, kiosk mode, the last slide of the show range or the pen colour; PPTX has no flag that hides the master background on one slide. Which feature each field covers is in [direct-tests-coverage.md](direct-tests-coverage.md), whose generated tables are refreshed with `tools/direct-tests/coverage.py --write`.

*Unverifiable* means the agent API has no reader for it; such checks are listed in the results, never counted as
passed or failed. Adding a reader to the macro API (`ScriptApiCatalog`) makes the agent expose it, and then the
corresponding verifier in `tests/PulseOffice.DirectTests/Apps/ContentVerifiers.cs` can check it.

### The reference suite and OnlyOffice

Each is started from its flatpak (`flatpak run --no-documents-portal --nosocket=wayland --socket=x11`, the run folder
and the document's folder exposed); the reference suite with a profile of its own in the run folder. The runner waits
up to 60 s (the reference suite) or 75 s (OnlyOffice) for a window whose title contains the document's name, places
every window, captures the display and records: window with the document shown, no window whose title speaks of an
error, warning, repair, corruption or recovery, and a capture that is not blank. "Opened" needs all three. These
results never change PulseOffice's verdict.

## Verdicts and results

A document passes when PulseOffice opened it and none of its decided checks failed; a run of any app is killed at the
per-document limit and counts as failed. The xUnit test of a document fails with the list of failed PulseOffice checks.

Each run writes `docs/direct-tests/<YYYY-MM-DD-HHMM>-<selection>.md`: date, selection, environment (app versions),
PulseOffice totals and percentages overall, per group, per category and per format, the open rate of the other two
apps, a table of every failed PulseOffice check (document, check, expected, actual), the bugs found described in words,
the checks that could not be verified, comparison notes between the apps, and one row per document with the path of
its screenshots. No image is embedded: screenshots stay under `tmp/` and are referenced by path. One line per run is
appended to [direct-test-worklog.md](direct-test-worklog.md) with the headline percentages and the link.

Beside it, `<YYYY-MM-DD-HHMM>-<selection>.json` holds the same data for tools: `summary` (documents and checks passed,
decided, unverifiable, pass rates, and per group, category and format), `documents` (per app: opened, passed, seconds),
and one record per failed check in `failures` and per unverifiable check in `unverifiable`, each with:

| Field | Meaning |
|---|---|
| `check_id` | stable id of the kind of check, `<module>.<area>.<what>` (`ledger.cells.value`, `ledger.style.bold`, `ledger.print.area`); checks written without an id get one derived from their name (`deck.slides.with.a.transition`, `app.one.window.on.the.display…`) |
| `check`, `expected`, `actual` | the check's name and the two values as the results show them |
| `location` | where: `Sheet!B2`, a sheet, a row or column range, a slide or page when the checker knows it |
| `likely_area` | derived from the id and the outcome: `calculation engine` (a wrong formula value), `reader/format` (import of the feature), `layout`, `rendering` (blank screens), `agent reader` (the reader has no such data), `app start-up and window handling` |
| `document`, `manifest`, `group`, `category`, `format`, `seed` | the generated file, its manifest and the seed it was generated from |
| `regenerate` | the command that rewrites only this document (`./pulse-cmd.py direct generate … --index N`) |
| `rerun` | the command that runs only this document (`./pulse-cmd.py direct run --apps pulseoffice --document …`) |
| `screenshots`, `screenshot_folder`, `pulseoffice_log`, `app_output` | the captures of PulseOffice for this document, its copied log and its console output |

The `.md` keeps the summary with percentages and gives each failed or unverifiable check a block with the same fields
and a link to the `.json`. What the generated documents cover, feature by feature, is in
[direct-tests-coverage.md](direct-tests-coverage.md).

## Requirements

- Linux with `Xvfb`, `xdotool`, ImageMagick (`import`, `magick`) and `dbus-run-session`
  (Fedora: `dnf install xorg-x11-server-Xvfb xdotool ImageMagick dbus-daemon`).
- The reference suite's flatpak from Flathub (its id is in `tools/direct-tests/run.py`) and
  `org.onlyoffice.desktopeditors` (only for the apps selected).
- The .NET 10 SDK.
- Displays `:101`–`:103` free.

## Structure of the code

- `tools/direct-tests/run.py`: selection (flags or prompts), build, one xUnit run per group, results file and worklog.
- `tests/PulseOffice.DirectTests` (`<DirectTests>true</DirectTests>`, not in `PulseOffice.slnx`; `tools/run-tests.py`
  never selects a project with that property):
  - `Documents/`: the manifest model and `ManifestCatalog`.
  - `Displays/`: `ProcessRunner`, `XvfbDisplay` (xdotool and `import`), `MagickScreenAnalysis`.
  - `Apps/`: `PulseOfficeRunner` with the MCP `AgentConnection` (the client of `tools/mcp-client`) and one
    `IContentVerifier` per module; `ExternalAppRunner` for the two flatpaks.
  - `DocumentBattery` runs the selected apps on one document under the time limit and writes its JSON;
    `DirectDocumentTests` has one theory per group (`Group` trait; `Category` and `Format` traits per document).
