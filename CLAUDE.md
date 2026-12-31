# PulseOffice

Cross-platform office suite in .NET 10 + Avalonia. Three modules: word processing, spreadsheets,
presentations. The established office suites serve as the **functional specification** of what to build,
never as a code base.

> This file is the project's living record. It must be updated **on every substantial change**:
> new projects, architectural decisions, verified APIs, package versions, milestone status.
> If the code and this file diverge, the file is a bug.

## Documents

| File | Contents |
|---|---|
| [docs/worklog.md](docs/worklog.md) | **Work log: history of every block, decisions, defects, verifications** (new entries go here) |
| [docs/plan.md](docs/plan.md) | **Development plan: phases, order and completion criteria** |
| [docs/architecture.md](docs/architecture.md) | Solution structure, critical subsystems, risks |
| [docs/ledger-functions.md](docs/ledger-functions.md) | The 432 spreadsheet functions |
| [docs/completion-plan.md](docs/completion-plan.md) | **The plan to have them all: twenty-two blocks in order** |
| [docs/deck-plan.md](docs/deck-plan.md) | **Deck's plan towards parity: eight blocks in order** |
| [docs/audit-plan.md](docs/audit-plan.md) | **Audit cycles over the whole app: areas, method, status** |
| [docs/folio-plan.md](docs/folio-plan.md) | **Folio's plan towards parity with the reference word processors and Word: thirteen blocks, risk first** |
| [docs/ux-plan.md](docs/ux-plan.md) | **UX plan: the 298 surveyed surfaces, the shared components to do first and seven parallel blocks** |
| [docs/agent-plan.md](docs/agent-plan.md) | **PulseOffice controllable by an AI agent: MCP server done; how to connect Claude Code and Claude Desktop** |
| [docs/direct-tests.md](docs/direct-tests.md) | **Manual direct tests: generated documents opened in PulseOffice and two other suites on virtual displays; results in `docs/direct-tests/`, one line per run in `docs/direct-test-worklog.md`** |
| [docs/realistic-scenarios.md](docs/realistic-scenarios.md) | **Hand-run usage scenarios on real Windows, Linux and macOS with the released packages; failures go to the audit queue** |
| [docs/direct-tests-coverage.md](docs/direct-tests-coverage.md) | Direct-test coverage per module: every file-based feature and command, its generator category, manifest field, checker and status |
| [docs/macro-api.md](docs/macro-api.md) | **Macro and agent API reference, generated from the catalog (diagnostic members apart); a test fails when it drifts** |
| [docs/open-limits.md](docs/open-limits.md) | **Every open limit collected after 0.24.0, in blocks, with what needs a Mac, Office or a native speaker** |
| [docs/languages.md](docs/languages.md) | **Interface languages: the language table, plurals, data files per language and the steps to add a language** |
| [docs/design-patterns.md](docs/design-patterns.md) | Design patterns used across the code base |
| [docs/refactoring-plan.md](docs/refactoring-plan.md) | Refactoring plan |
| [README.md](README.md) | **Public description of the app and of `pulse-cmd.py`: keep it current and short** |
| [pulseoffice.github.io](https://github.com/pulseoffice/pulseoffice.github.io) | **Website** (separate repository, published at https://pulseoffice.github.io/ by GitHub Actions); this repository is `pulseoffice/pulseoffice` since 2026-11-07 |
| [pulse-cmd.py](pulse-cmd.py) | Version and packages: notarized dmgs, Windows installer, Linux AppImage, update signing key, signed checksums, GitHub release |
| [tools/mcp-client](tools/mcp-client) | Test MCP client and stdio↔HTTP bridge for Claude Desktop (`pulse-mcp`) |
| [tools/corpus-audit](tools/corpus-audit) | Automatic ODF/OOXML round trip over the external test corpus: versioned list, results and summary |
| [tools/onlyoffice](tools/onlyoffice) | OnlyOffice's converter run headless from its flatpak, a second OOXML reader for cross-checks; `tools/reference-suite/run` starts the reference suite natively or from its flatpak |
| [tools/verify-signatures](tools/verify-signatures) | Headless verification, with the reference suite, of digital signatures in ODF and OOXML files |

Reference material (outside the repo, not versioned), used as a test corpus:
the external reference clone, a sparse clone of the reference suite kept next to the repository folder (77 MB).
Update: `git pull --depth 1`.

## Commands

```bash
dotnet build PulseOffice.slnx          # builds everything
dotnet test PulseOffice.slnx           # runs the tests
dotnet run --project src/PulseOffice.Desktop   # starts the app
```

### Building and testing with bounded memory (user decision, 2026-11-14)

The development machine (Fedora, 19 GB) had the session killed twice by running out of memory during full test runs.
The rules below apply to every build and test run, by hand or by agents:

- **Run the tests with `tools/run-tests.py`** (Python, so it can be adapted to Windows and macOS; replaced
  `run-tests.sh` on 2026-11-15), never with a bare `dotnet test PulseOffice.slnx`: the bare command runs
  every test project in parallel and builds the whole app several times at once. **After a fix, run only what it can
  break**: `tools/run-tests.py --changed [base]` (default `main`) selects the test projects that depend, through
  `ProjectReference` and linked source files, on the files changed since `base` plus the uncommitted ones, and builds
  only those; `--files <path …>` prints the test projects a file affects, `--list` prints the selection without
  running. `--classes <fragment …>` (2026-11-18) builds only the test projects whose sources contain one of the fragments
  and runs only the classes whose full name contains one (for example `--classes Round158`: seconds instead of whole
  projects); it never marks a project green in the cache. The coordinator uses it for quick reruns after the join. A change to `Directory.*.props`, `PulseOffice.slnx` or `global.json` selects everything. After merging an
  agent's branch, `--changed` against the commit before the merge; the full run is started only when the user asks (user rule, 2026-11-15), also before a push, which is verified with `--changed main`. `tools/run-tests.py [--no-build] [--no-cache] [fragment …]`
  builds the selection in **one** MSBuild invocation (a generated `selection.slnf`; the whole solution only for a full
  run), then runs each test assembly **directly with its own xUnit v3 runner** (`dotnet exec <Tests>.dll -class … -xml`,
  no `dotnet test`, no vstest, no MSBuild per chunk; listing the classes takes 0.2 s instead of 2.4 s). Each project is
  split into chunks of test classes **balanced by the per-class durations recorded in `artifacts/test-runs/cache.json`**
  (aiming at `TESTS_CHUNK_SECONDS`, default 60, and at most `TESTS_CLASSES_PER_CHUNK`, default 40), so a serial headless
  project such as `Desktop.Tests` is spread over several processes; up to `TESTS_JOBS` (default 5 since 2026-11-17,
  was 3) chunks run at once, longest first, each in its own `systemd-run --user --scope` with `MemorySwapMax=0` and a
  `MemoryMax` **sized from the project's recorded peak**: 1.5 times the highest `memory.peak` the cache holds for the
  project, rounded up to 256 MB, between 1 and 6 GB (a project with no recorded peak gets the old
  `TESTS_MEMORY_TOTAL_GB`/3, 4 GB; a killed chunk records its cap as its peak, so the next run gives it half as much again); a chunk
  starts only when its cap fits beside the caps of the running chunks within `TESTS_MEMORY_TOTAL_GB` (default 12), so
  the five small sweep or engine chunks (0.3–0.5 GB) run together while `Desktop.Tests` (3.4 GB peak) or
  `Documents.UI.Tests` (2.7 GB) take two or three slots' worth of budget. `TESTS_MEMORY_MAX` fixes one cap for every
  chunk. A runaway chunk is killed alone, never the session, and the running chunks together stay within the budget (on systems without
  `systemd-run`, macOS and Windows for now, chunks run uncapped with a warning; `MemoryCap` is the one place to add a
  cap there). **Result cache**: a project whose build output (size and time of every file in its `bin` folder) is
  unchanged since its last green run is skipped; projects that read the source tree (`Architecture`, `Localization`,
  `Robustness`) always run; `--no-cache` runs everything. Each chunk's result, counts, memory peak (`memory.peak` of
  its cgroup) and duration go to `summary.tsv` under `artifacts/test-runs/<timestamp>/`, and **every test slower than
  `TESTS_SLOW_SECONDS` (default 5) is printed and listed in `slow.tsv`**: a new test that shows up there is redesigned
  for speed (smallest input that proves the point, shared fixtures, no sleeps). **Hard limits** (user rule): a chunk running over `TESTS_CHUNK_TIMEOUT` (default 600 s) is killed with its scope
  and marked `timeout`; a chunk where one test runs over `TESTS_HANG_SECONDS` (default 60 s, read from xUnit's
  `-longRunning` reports, so it is caught within 60–80 s) is killed and marked `hang`; both count as failures and
  `summary.tsv` names the slowest test of every chunk. Other knobs: `TESTS_BUILD_NODES`
  (default 2), `TESTS_OUT`, `TESTS_CACHE`. The xUnit classes are the unit of a chunk: a theory that costs minutes is
  split into several classes over a shared abstract base (as `ExchangeCrossing*Tests`), so it can spread too. A project
  can cap its chunks with `<TestClassesPerChunk>` in its .csproj (the sweeps use 1). **Command sweeps under `--changed`
  and `--files`** follow `SweepRule` in the script: a sweep is selected only by changes to its module UI project
  (`Sheets.UI`, `Documents.UI`, `Presentations.UI`), to Shell, Desktop, UI, UI.Commands, UI.Controls and the other
  shared UI projects, to files named after commands, menus, ribbon, toolbar or shortcuts in any `src` project, to the
  sweep projects and their harness, or to global build files; pure codec or engine changes skip them and the script
  prints why. `--sweeps` forces them.
- **A commit does not rebuild everything**: Debug builds set `IncludeSourceRevisionInInformationalVersion` and
  `EnableSourceControlManagerQueries` to false (`Directory.Build.props`); with them on, every commit changed the
  generated assembly attributes and source-link data of every project and the next build took 4 minutes instead of
  11 seconds. Release packages keep the commit in their version.
- **Tests are written for speed first** (user rule, 2026-11-17): every new or changed test is designed first of all for
  its run time: the smallest input that proves the point, shared fixtures (collection fixtures for app composition and the
  headless Avalonia session), no sleeps or fixed waits, no per-test rebuild of expensive state, performance tests with
  relative checks on modest sizes. A slow new test is a defect to fix before merging.
- **No long test runs** (user rule, 2026-11-17): no test or chunk may run for half an hour or an hour. A long-running
  one is stopped, investigated, fixed, optimized and rerun, never waited for. `tools/run-tests.py` enforces a hard
  per-chunk timeout (10 minutes) and a per-test hang timeout (60 seconds), and flags slow tests in `summary.tsv`; a
  timeout is a failure.
- **Keep RAM use low** (user rule, 2026-11-19): test runs by hand or by agents use `TESTS_MEMORY_TOTAL_GB=8 TESTS_JOBS=3`,
  and a large selection is split into consecutive runs (by project fragment or `--classes`) rather than run at once.
- **One build or test run at a time** (user rule, 2026-12-13): `tools/run-tests.py` itself takes an exclusive lock on
  `/tmp/pulse-build.lock` (`TESTS_LOCK`; the temporary folder on Windows), shared by every checkout and worktree, and
  waits while another run holds it; a killed run frees it. Any other `dotnet build` or `dotnet publish` goes through
  `flock /tmp/pulse-build.lock` with the options of the next rule: a compiler server left behind inherits the lock and holds it
  for everybody (2026-12-29). A run started inside that `flock` uses the lock it already holds. A new worktree gets a
  copy of `artifacts/test-runs/cache.json`, whose recorded peaks size the memory caps.
- **Build with few nodes and no resident servers**: `-m:2`, `-nodeReuse:false` and `MSBUILDDISABLENODEREUSE=1` (no
  MSBuild worker processes left behind), `-p:UseSharedCompilation=false` (no VBCSCompiler server holding 1–2 GB), and
  `dotnet build-server shutdown` after the build.
- **Test temporary files** (2026-12-23): tests create temporary files and folders only through `tests/Shared/TestTemp.cs`
  (`TestTemp.Root`, `TestTemp.CreateFolder`, `TempFolder`): one `pulse-test-<pid>-…` folder under `$TMPDIR` per test
  process, removed when the process ends or, after a kill, at the next start. `Round373TestTemporaryFolderRuleTests`
  forbids the raw temporary-folder calls elsewhere in `tests/`.
- **Startup assemblies are guarded** (round 397, 2026-12-23): `tests/PulseOffice.Startup.Tests` composes the app up to the first frame and fails when a deferred assembly (OpenXml SDK, database drivers, script engines, cloud, the agent listener) or another platform's assembly loads, or a PulseOffice assembly outside its allow-list (both format assemblies and both agent assemblies are deferred since 2026-12-30: `OpenDocumentCodecs`, `OpenXmlCodecs`, and `AgentModule`, which composes the agent in a container of its own when it is switched on or its settings are shown; `PULSEOFFICE_TRACE_ASSEMBLIES=<names>` with `--compose-probe` prints who loads one); on a cold Windows each assembly loaded before the first window costs about a second (Defender scan). Platform providers choose through `IPlatformChoice`; heavy services are deferred proxies. `ShellStartup` holds the startup wiring that App and `ComposeHeadless()` share.
- **Test processes use the workstation GC and give memory back**: `DOTNET_gcServer=0`, `DOTNET_GCConserveMemory=7`,
  `DOTNET_TieredPGO=0`.
- **Direct tests are manual only** (user rule, 2026-11-28): `./pulse-cmd.py direct generate` and `./pulse-cmd.py direct
  run` ([docs/direct-tests.md](docs/direct-tests.md)) are started only when the user asks, never by agents or the audit
  cycle on their own. `tests/PulseOffice.DirectTests` carries `<DirectTests>true</DirectTests>`, is not in
  `PulseOffice.slnx`, and `tools/run-tests.py` never selects it (not by `--changed`, `--files`, `--classes`, fragments
  nor a full run); CI does not build it.
- **At most two agents at a time**, never nested (except the audit cycle below, which uses four), and never two app builds or two full test runs in parallel; live
  tests with `tools/uiprobe-linux` use one virtual display per agent.

## Verified environment

| | Version | Notes |
|---|---|---|
| .NET SDK | 10.0.400 | already installed |
| Avalonia | 12.1.2 | stable; 12 requires .NET 10 |
| DocumentFormat.OpenXml | 3.5.1 | for docx/xlsx/pptx |
| CommunityToolkit.Mvvm | 8.4.2 | |
| Solution format | `.slnx` | XML, natively supported by the SDK |
| SkiaSharp / Svg.Skia | 3.119.4 / 5.1.1 | only in `PulseOffice.Formats.Rasterizing`, same SkiaSharp as Avalonia |
| HarfBuzzSharp | 8.3.1.3 | only in `PulseOffice.Typography.Shaping` (complex-script shaping for screen and PDF), same version as Avalonia's |
| AvaloniaUI.DiagnosticsSupport | 2.2.3 | Debug builds only |
| pythonnet | 3.1.0 | tested with Python 3.14 (Homebrew) and standalone 3.13; starts only 3.10–3.14 |

Central package management in `Directory.Packages.props`: **versions are never written in the
.csproj files**. Common settings in `Directory.Build.props` (net10.0, nullable, warnings as errors).

## Decisions taken

0. **The suite is named PulseOffice** (since 2026-10-07; formerly QuadOffice). Renamed projects,
   folders, namespaces, solution (`PulseOffice.slnx`), the `Pulse` prefix of theme tokens and
   maps (`PulseAccent`, `PulseTheme`, `PulseRibbonLayout`…), the URNs of our elements in files
   (`urn:pulseoffice:…`, `pulseoffice.*` types) and the configuration and log folders
   (`PulseOffice`). There is no migration: files written with the old URNs lose our extensions,
   and preferences, recents and keychain entries start from scratch. The repository and its folder are
   `pulseoffice` too (since 2026-11-04; formerly `quadoffice`).

1. **.NET 10 + Avalonia**, after evaluating Flutter, Java/JavaFX and Kotlin/Compose.
   Decisive: Microsoft's official Open XML SDK, runtime performance, Avalonia covers
   desktop + mobile + browser.
2. **ODF is the default format**, OpenXML optional per document or by preference —
   but the two are kept **aligned step by step**: see rule 7 among those set by the user.
3. **We write the ODF ourselves.** No usable open .NET library exists: Spire, GemBox and
   Independentsoft are all commercial. `PulseOffice.Formats.Odf` is therefore a first-class
   subproject, not a wrapper.
4. **Chosen product names**: **Folio** (documents, blue `#2563EB`), **Ledger** (sheets, green
   `#16A34A`), **Deck** (presentations, red `#DC2626`). Code names stay functional
   (`Documents`, `Sheets`, `Presentations`); the brand lives only in `ModuleIdentity`.
5. **The core does not reference Avalonia.** Constraint verified by `PulseOffice.Architecture.Tests`:
   `CoreDependencyTests` on loaded assemblies, `ProjectGraphTests` on the .csproj graph (all
   Foundation, Document*, Drawing*, Text*, Charts, Sheets*, Documents*, Presentations*,
   Formats* projects except the .UI ones, transitive closure: no Avalonia package, no UI or Shell project).
6. **Inverted development order**: sheets → presentations → documents. The word processor depends on
   rich text layout, the riskiest subsystem: it must be tackled with the suite already standing.
7. **Integrated modals with backdrop**, never new windows.
8. **Mixed interface**: common commands on the ribbon, complex commands in menus. Both are
   contextual projections of a single command registry.
9. **External data**: generic ODBC plus four native drivers (SQL Server, PostgreSQL, MySQL, SQLite), one per
   project; Oracle only via ODBC, because the Oracle driver has a GPL-incompatible license (2026-11-02). Credentials
   never enter the document nor any file of ours: they live in the operating system's store. The former option to keep
   a connection password in clear text in the connections file was removed (round 345, 2026-12-22); a password found
   in an older connections file is moved to the system store when the file is read.
   SQL Server uses the driver's managed network layer on Windows too, and the proprietary `Microsoft.Data.SqlClient.SNI.runtime`
   is left out of the packages (2026-12-29); both are set in `PulseOffice.Desktop.csproj`.
10. **Cross-app objects**: charts, images, shapes, tables and sheet ranges are
    `EmbeddedObject`, belong to no module, and are exchanged **only** via `PulseOffice.Exchange`
    (since 2026-10-16): a neutral `ExchangePackage` (objects or sheet range + native JSON, ODF, OOXML,
    HTML, RTF, text, PNG representations) goes through `IObjectExchange`; each module is an
    `IExchangeParticipant` (Strategy) that captures and receives according to `ExchangePasteMode`. Copy, cut,
    paste, paste special, macros and drag and drop (⌃⌥ + drag, drop on the window) use this
    channel; platform format names come from `IRichClipboardFormats`.
11. **Unified vector graphics**: stickers, icons and clipart are a single type (`VectorAsset`);
    icon fonts are converted to paths on insertion, so the document does not
    depend on installed fonts. Each collection's license is model data:
    we preinstall only non-share-alike licenses (Lucide ISC, Tabler/Phosphor MIT, Material
    Symbols Apache 2.0, Twemoji CC BY 4.0 with credit). OpenMoji is CC BY-SA: installable
    by the user, never preinstalled.
12. **Scripting in JavaScript and Python** with an integrated IDE. Jint (JS) and IronPython (Python)
    as defaults, fully managed, zero native binaries. **CPython via pythonnet** as an
    optional second Python engine, for numpy and pandas. CSnakes rejected despite its
    excellent provisioning: it cannot run arbitrary source, it is meant for importing typed
    modules generated at build time. Verified by reflection on the assemblies.
    The scriptable API is **explicit metadata** (`ScriptApiCatalog`), not reflection: completion
    and symbol colouring come from it without external language servers.
13. **Macros sandboxed by default**: no files, network or processes; only the
    host document; time and memory caps. Extensions only by explicit user choice.
    **File writing for a macro** (2026-11-03): granted only from the macro editor, after a modal with backdrop, to the
    single macro identified by the SHA-256 fingerprint of language + code (if the code changes, it lapses); the grant lives
    in local settings (`macro-file-permissions.json`), never in the document, and the MCP agent cannot grant it. It gives
    only `MacroFolderWrite`: text files in `Documents/PulseOffice/Macros` through the `files` root, no paths outside, links
    or executable extensions.
14. **Rotating file logging** active from the start, initialized before everything else
    in `Program.Main`.
15. **Cross-platform is a constraint, not a goal**: no feature may exist on a
    single system; no `#if`, everything behind interfaces in `PulseOffice.Platform`. Since round 86 (2026-11-06) the
    only `OperatingSystem.Is*`, `RuntimeInformation.IsOSPlatform` and `Environment.OSVersion` calls live in the
    `PulseOffice.Platform*` projects: everything else asks `IHostSystem` (kind, path case rules, executable names,
    version; `FixedHostSystem` for tests) and writes private files through `IPrivateFiles`. Guarded by
    `SourceRulesTests.Operating_system_checks_live_only_in_the_platform_projects`.

17. **Formula separators by language** (user decision, 2026-10-17): with the interface in
    English, or in a language that writes a decimal point, formulas follow English Excel — arguments separated by
    commas, array constants `{1,2;3,4}` (comma between columns, semicolon between rows), decimal point. Languages with a
    decimal comma (Italian, German, Spanish, French and, since 2026-12-24, every other one, by the culture of their
    region) use the semicolon, `|` between array rows and the decimal comma. It applies to
    entry, cell, formula bar, function wizard and macros (`FormulaLocal`,
    `SetFormulaLocal`); the canonical form in files and in the model (`;`, `|`, point) does not change. The table is
    `FormulaPunctuationConvention`. Since round 53 (2026-11-06) the spreadsheet locale (`ISpreadsheetLocale`: cell input,
    cell display, VALUE/NUMBERVALUE/DOLLAR/TEXT, conditional-format operands, pasted text) follows the interface
    language too (`InterfaceSpreadsheetLocale`; the system region is kept when its language matches).
    With the English convention CEILING and FLOOR take Excel's meaning (user decision, 2026-12-22): they map to the canonical
    CEILING.XCL/FLOOR.XCL, and the OpenFormula variants are shown as CEILING.ODF/FLOOR.ODF (`FunctionNameVocabulary`, English table).
    Every language shows the sheet separator as `!`, as in Excel (user decision, 2026-12-29; `FormulaPunctuation.Sheet`): formulas, names, dialogs, picked
    ranges, links, messages, the text ADDRESS returns. A dot is still read wherever a reference is typed, and stays the canonical form in the model and the files.

18. **AI agent via MCP** (2026-10-24): MCP server built into `PulseOffice.Agent` (our own protocol, no SDK;
    local HTTP on 127.0.0.1 with an access code in a 0600 file, never in the keychain) and `PulseOffice.Agent.UI`
    (adapters). Content tools are **generated** from `ScriptApiCatalog` and run the same API as macros
    in the same sandbox; every change is an «Agente: …» step of the history; off by default, levels
    read / edit / files, modal confirmation for what ⌘Z cannot undo. Details in
    [docs/agent-plan.md](docs/agent-plan.md).

19. **Command effect guards** (2026-10-25): `CommandExecutor` opens an `ICommandEffectCheck` for each
    registered `ICommandEffectGuard` before running a command and closes it afterwards; a guard that sees a forbidden effect
    (locked cells, objects, merges of a protected sheet: `LedgerProtectionGuard`; paragraphs of a protected section:
    `FolioProtectedContentGuard`) undoes back to the history's starting point and says so in the status bar. It is the net
    that also holds commands written without checking protection; checks at the source remain where needed
    (permissions to insert rows and columns, filter). The sweep of all commands in several contexts is split per module into
    `tests/PulseOffice.Desktop.Sweep.{Sheets,Documents,Presentations}.Tests`, which compile the shared
    `tests/PulseOffice.Desktop.Sweep.Shared/CommandSweepTests.cs` and run only the module of their `<SweepModule>`
    (watchdog with `TestProcessLifetimeMinutes`: 10 minutes). Since 2026-11-18 (round 222) each sweep is ten shard classes
    (`CommandSweepShard1..10`) over the abstract `CommandSweepTests`, each its own chunk; a test is one slice of one
    context, and the slice count of each module and context comes from its recorded run time (`RecordedSeconds`, the
    summed slice durations of the last join run) times a growth headroom of 1.25 divided by a 6 s slice target
    (contexts without a record get four slices), so a slice stays near 6 s of work and well under 15 s even in the
    first, JIT-warming test of a process. The table is refreshed from the summed `whole` times of the
    `*.timings.tsv` files (or the xUnit result times) when commands are added. A command starts from the prepared state reused while no command has run on it (disabled
    commands cost nothing) or restored by undoing back to the prepared history point and dropping the redo steps
    (`UndoStack.DiscardRedo`), accepted only if a fingerprint (documents, read-only, redo, dialog, panel, focus,
    Ledger selection, Folio selection, objects, pending shape-text formats, enabled and checked state of every command
    except Repeat, rendered frame) equals the prepared one and the command left no panel open (a dialog it opened is
    cancelled and the fingerprint decides); otherwise the document is rebuilt. Before the fingerprint, restore and
    rebuild alike dismiss notifications and clear the history badge, put the sweep text on the clipboard, give Folio
    back its prepared text selection, and the rebuild shows the current context on ribbon and menus (2026-11-17: without
    these, the clipboard, a toast, a collapsed selection or a ribbon still showing the context before the scenario made
    almost every restore fail). The frame is the SHA-256 of the raw pixels (alpha ignored when opaque); a restored
    frame within rendering noise (no channel off by more than 40 of 255: subpixel glyph and icon differences after
    ribbon relayout, measured at 1–32) is accepted, and the `screen` effect ignores the same noise, so it is no longer
    triggered by a stale ribbon refreshing during the command. A pending shape-text format (a format command with a
    collapsed caret in Ledger or Deck shape text, applied to the next typed text) is the `pending format` effect. The
    rebuild opens the new document before closing the old one (no welcome page and accent switch in between).
    Repeat always starts from a rebuild, since it depends on the last command run. `PULSEOFFICE_SWEEP_OUT=<folder>`
    writes per-slice results and per-command timings (`*.timings.tsv`: prepare, before, execution, total, prepare
    steps, then restore and rebuild counts, the reason of every restore miss and the set-up, undo-check and content
    times of the slice).
    The sweep also checks **undo and redo** (2026-11-17): after a command that added a history step (the history's
    `StatePoint` moved away from the prepared point, no `ChangedOutsideHistory` was raised, the command is not
    `OutsideHistory`, and the workspace still shows the same document), it undoes back to the prepared point and compares
    a content fingerprint with the one taken before the command, then redoes and compares with the one after it; a
    difference fails with command, context and the first differing text of each package part. The fingerprint is the
    module's native ODF writer into memory: every package part except `settings.xml` (view state) and `Thumbnails/` (and
    their lines in `META-INF/manifest.xml`, since 2026-12-23: the sheet cursor makes `settings.xml` come and go), with
    the volatile dates removed from `meta.xml`. Commands that do not go through the history (view, dialogs, files, print,
    export) are skipped by that same test, not by a list; there is no per-command exception.

20. **GPL-3.0-only license and packages** (2026-11-02): text in `LICENSE`, `PackageLicenseExpression` in
    `Directory.Build.props`, which also holds `<Version>`. Every package is published self-contained with **ReadyToRun** (2026-11-15:
    time to the main window 1.86 s → 1.0 s on Linux x64, published folder 171 → 264 MB; the JIT stays as fallback, which
    IronPython, pythonnet and the built-in COM interop need, so Native AOT was not chosen). `pulse-cmd.py` (all in English) bumps the version and produces
    signed and notarized dmgs (arm64 and x64; certificate chosen from the keychain, notarytool credentials only in the
    keychain), NSIS installers in every interface language NSIS knows, with a license page, Linux AppImages (x86_64 and aarch64, built in
    Docker with `appimagetool`; replaced the Flatpak bundle on 2026-11-08 because its sandbox hides `lp`, `ffmpeg` and
    `secret-tool` and cannot update itself; named `PulseOffice-<ver>-<arch>.AppImage` since 0.14.0, without "linux", and
    built with appimagetool `-u gh-releases-zsync|pulseoffice|pulseoffice|latest|PulseOffice-*-<arch>.AppImage.zsync`, so
    each image carries update information and ships with its `.zsync`, both listed in `SHA256SUMS`; the copy under the old
    `PulseOffice-<ver>-linux-<arch>.AppImage` name, published for 0.14.0–0.14.2 so that 0.13.0 and earlier could update,
    was dropped on 2026-12-03 (user decision): those installs must download a new image by hand once, and the updater
    still accepts both names), and publishes a GitHub release with the packages (`release`, via `gh`,
    confirmation before publishing). The document types the packages declare (NSIS ProgIDs and `OpenWithProgids`
    without taking over defaults, macOS `CFBundleDocumentTypes`, AppImage `MimeType`) come from one `DOCUMENT_TYPES`
    table in `pulse-cmd.py` (2026-12-07). A second launch hands its file arguments to the running instance over a local
    socket (`InstanceHandOff`, Platform) and exits. Icon in `packaging/` (`icon.svg` source, `icon.png`, `icon.ico`). The same packages are built by GitHub Actions
    (`.github/workflows/packages.yml`, 2026-11-13): a `v*` tag yields a **draft** release; credentials come from the
    `release` environment's secrets, and the dmg is laid out by `dmgbuild` rather than by scripting Finder. `bump <part> --push`
    commits every pending change with the new version, tags it and pushes both, which starts that workflow.

21. **Protection leaves the undo history** (user decision, 2026-11-02; done 2026-11-03): protection of sheet, structure,
    changes and document, protection of fields and bookmarks, and change recording are not ⌘Z steps, and no undo or redo
    of other steps touches them (snapshots do not contain them). They go through `UndoStack.ApplyOutsideHistory`, which
    marks the document modified (`OpenDocument` listens to `ChangedOutsideHistory`); the command declares itself with
    `CommandDefinition.OutsideHistory`, and the agent treats it as irreversible (confirmation). Protection of Folio table
    cells and sections remains undoable content, as in other word processors.

22. **Signatures without a trusted timestamp are judged at today's date** (2026-11-03): the date declared in the signature
    does not count; with a verified RFC 3161 timestamp the certificate is judged at the timestamp's date; without one, at
    today's date, and a certificate expired today gives the distinct status "valid but not verifiable in time"
    (`SignatureStatus.UnverifiableInTime`, a warning, not an error).

23. **Folio "forms only" protection and wider auto-redaction** (user decisions, 2026-11-04; done 2026-11-05): under
    `DocumentRestriction.Forms` only the content of content controls that are not content-locked can be filled
    (`IFormFilling`), never the control itself nor the text outside it; `FolioProtectedContentGuard` nets commands with a
    `FormOutline`. Auto-redaction also clears document properties, renames visible bookmarks (references follow) and
    neutralises comment and change authors, in the same undo step (`IMetadataRedaction`).

24. **Deleting another reviewer's insertion is nested, as in Word** (user decision, 2026-11-05): with tracking on,
    deleting text inside one's own tracked insertion removes it for good; inside another author's insertion the text
    becomes a `Deletion` whose `WithinInsertion` names that insertion (kept alive, even when emptied, while referenced).
    Accepting the deletion drops the text, rejecting it gives the text back to the insertion's author, rejecting the
    insertion removes both, accepting the insertion leaves a plain pending deletion. DOCX writes and reads
    `<w:ins><w:del><w:delText/></w:del></w:ins>`; ODT, which has no nested regions, writes a normal deletion region with
    our `pt:within-insertion` attribute on `text:deletion` (other readers see a plain deletion). Drawn struck and
    underlined in the deleter's colour; the review panel says whose insertion it lies in. Log:
    [docs/deep-audit/folio-nested-revisions.md](docs/deep-audit/folio-nested-revisions.md).

25. **Per-series chart sources** (user decision, option A, 2026-11-05): a Ledger chart keeps the compact form (one
    `SourceSheet` + `SourceRange`) when one range describes it; otherwise `ChartDefinition.SeriesSources` gives each model
    series its own sheet-qualified name, values and categories references (bubble X/Y/size and scatter X are model series,
    as before), on any sheet. Readers settle to the compact form only when it reproduces the read references exactly
    (`IChartSourceLayout`); XLSX writes them as `c:ser` strRef/numRef with caches, ODS as per-series
    `chart:values-cell-range-address`/`chart:label-cell-address` with the list in `table:cell-range-address`. References
    follow row/column insertion and deletion, sheet renaming, and become `#REF!` when their rows or sheet disappear; each
    change is one undo step. The shared chart editor edits each series' range. Log: docs/deep-audit/chart-series-sources.md.
    Since round 168 the model also carries axis scales (`ChartAxisScale`: bounds, units, logarithmic, reversed, crossing,
    number format) for the category, value and secondary value axes, per-series formats (`ChartSeriesFormat`: line,
    marker, secondary axis, trendline, error bars) and data label options, mapped natively in XLSX and ODS (declared:
    XLSX241, XLSX242, ODF287). Log: docs/deep-audit/round-168-chart-model.md.

26. **Nothing changes under an open modal** (2026-11-06): the MCP agent's mutating calls are refused while a modal is
    open (`IAgentOperationGate.EditAsync`), and `DialogHost` admits a dialog's answer only if the state seen at opening
    still holds (`IDialogResultAdmission` → `WorkspaceDialogAdmission`: document still open, not newly read-only, every
    module `IDocumentStateWitness` unchanged); otherwise the answer becomes a cancel and the status bar says why. New
    module state that commands rely on after a dialog goes into that module's witness, not into per-command rechecks.
    Log: docs/deep-audit/round-57-after-dialog.md.

27. **Bidirectional text** (round 94, 2026-11-07): paragraphs carry a base direction (`TextParagraph.Direction`,
    `ParagraphProperties.Direction`; ODF `style:writing-mode` rl-tb/lr-tb, DOCX `w:bidi`, PPTX `a:pPr/@rtl`) and runs an
    optional right-to-left embedding (`TextRun.RightToLeft`; DOCX `w:rtl`, ODF our `pt:right-to-left`). Alignment and
    paragraph margins in the model are **logical** (Left = start, MarginLeft = start indent); the ODF and DrawingML
    codecs mirror them because those formats store margins physically. The Unicode Bidirectional Algorithm is our own
    injectable `IBidiAlgorithm` (UAX #9: explicit embeddings/overrides/isolates, weak and neutral rules, paired brackets,
    L1/L2) in `PulseOffice.Text.Rich.Bidi`; Folio's `LineComposer` splits runs at level changes and RTL atoms, places
    them visually per tab segment and mirrors RTL paragraphs (`ILineBidi`); glyph runs carry their `Level`, hit-testing
    and caret Left/Right are visual, selection stays logical. Deck and Ledger shape text use Avalonia's own bidi through
    `FlowDirection`; a drawn shape keeps one direction per paragraph in `ShapeObject.Directions` (aligned with the
    paragraphs like `Lists`; XLSX/PPTX `a:pPr/@rtl`, ODS/ODP `style:writing-mode`), since round 140. Log: docs/deep-audit/round-94-bidi.md.

28. **Ledger object anchoring** (2026-11-07): every placed object has `ObjectAnchoring` (MoveAndSize, Move, Fixed;
    Move is the default for objects created in the app). The model keeps one geometry (anchor cell, offset, size) and the
    mode decides how it follows the grid: `SheetLayout` raises `GeometryChanging/GeometryChanged` around every size or
    visibility change and `SheetObjectFollower` (owned by `Worksheet`) settles the objects through `ISheetObjectAnchoring`;
    structure edits suspend those notifications and `ObjectsPart` settles objects from markers captured before the edit.
    XLSX ↔ `editAs`, ODS ↔ `table:end-cell-address` (move and size) and `table:shapes` (fixed), as the reference suite does.

29. **Automatic updates** (user decisions, 2026-11-08): `PulseOffice.Updates` (no Avalonia) asks the GitHub API for the
    latest **stable** release (drafts and pre-releases ignored) at startup, at most once a day (`updates.automatic`, on by
    default; last check and skipped version in `update-state.json`), and on demand (`shell.help.checkUpdates`, Help menu and
    the macOS application menu). A newer version is offered in a notification and a modal (install and restart / later /
    skip this version). The package for the running system and architecture is downloaded only from GitHub hosts, with
    size caps, and installed only if `SHA256SUMS` is signed (ECDSA P-256, `SHA256SUMS.sig`) by the key whose public half is
    `src/PulseOffice.Updates/Trust/update-key.pem` and the package matches its SHA-256; without that file the app only
    points to the download page. `IUpdateInstaller` (Platform): macOS mounts the dmg, requires the same Developer ID team,
    stages the bundle and swaps it after exit, then reopens; Windows runs the NSIS installer with `/UPDATE` after exit (UAC
    prompt; since 2026-12-18 the installer shows only its progress, no questions, and closes itself; seen working in a
    real update by the user, 2026-12-21) and reopens the app unelevated; Linux replaces the running AppImage (`APPIMAGE`) after exit and reopens it;
    runs outside an installed app only point to the download page. The staged version is remembered (`stagedVersion`)
    and the next start reports whether it installed; a cancelled or failed install (unanswered UAC prompt) gives a
    warning with a retry action (2026-12-07). `pulse-cmd.py update-key` creates the signing key (private key outside the repository, passphrase asked
    by openssl); `release` writes and signs `SHA256SUMS` and uploads both files.

30. **No Linux desktop integration in the app** (user decision, 2026-12-03; it replaced the 2026-11-10 integration):
    the app no longer adds itself to the applications menu, moves itself to `~/Applications` or writes launchers,
    `.desktop` entries, icons or file types, because that conflicts with the tools users run to integrate AppImages
    (AppImageLauncher, Gear Lever and the like). The image still ships its own `.desktop` entry, icon and AppStream
    metainfo, which those tools read; `IAppImageLocation` stays for the updater.
    On Linux a one-time background cleanup after the main window opens (`ILegacyDesktopIntegrationCleanup`,
    `LinuxLegacyDesktopIntegrationCleanup`) removes only what older versions wrote (launcher recognised by its text,
    `appimage-path`, the `.desktop` entry whose `Exec` is that launcher and its icon, `desktop-integration.json`),
    never an AppImage or a foreign entry, and records `legacy-desktop-integration-cleaned` in the settings folder.

31. **In-app media player for the slide show** (round 193, 2026-11-18): `IMediaPlayback` in `PulseOffice.Platform.Media`
    (open, play, pause, seek, live volume, position events, BGRA frames, platform audio). Trim, loop, mute and fades are
    core logic (`MediaVolumeCurve`, `MediaSession`) over any backend; one `DecodedMediaPlayback` combines an
    `IMediaDecoder` (ffmpeg pipes on Linux, Media Foundation source readers on Windows, AVFoundation asset readers on
    macOS) with an `IAudioOutputFactory` (paplay/pw-cat/aplay/ffplay, winmm waveOut, AudioQueue), chosen by
    `MediaPlaybackProvider`. The shared `MediaView` draws it; Deck's show falls back to the system player when no
    backend can open the medium. Log: docs/deep-audit/round-193-media-player.md.
    **Media start** (2026-12-21): how a medium starts is no property of the medium but a play effect
    (`AnimationCategory.Media`, preset `play`) in the slide's animations, the only source for the panel, the commands, the
    show and both formats; without one the medium starts when clicked. `IMediaStarts` reads and writes the choice, and
    play, pause and stop are ordinary effects. An effect lasts as long as its medium (measured when it is created), which delays what follows it but
    never keeps a click step open; `IAnimationScheduler.ForPictures()` leaves that time out for the video export and the
    editor's preview. `ShowMediaStage` owns every player of a show and drops them when the slide, the slide count or the
    show ends. A medium handed to the system player cannot be stopped by the app.

32. **Module contexts are per window** (round 322, 2026-11-20): `IActiveSheetContext`, `IActiveFolioContext` and
    `IActiveDeckContext` are facades (`Focused*Context`) over `WindowScopedSlots` (Shell), one plain context per
    `ShellWindowScope`; views attach with their own control as owner, and everything else reads the focused window's
    slot. Log: docs/deep-audit/round-322-window-module-contexts.md.

33. **Bundled spelling dictionaries** (2026-12-07): Hunspell dictionaries for the five interface languages (en_US,
    it_IT, de_DE, es_ES, fr_FR) ship with the app in `PulseOffice.Text.Spelling.Hunspell/Data/dictionaries` (copied to
    `dictionaries/` in the output), each with its licence file and a `NOTICE`; all are GPL-3.0 compatible (SCOWL, GPL-3.0,
    GPL-2.0-or-3.0, GPL/LGPL/MPL tri-licence, MPL-2.0). They are searched after the user and system folders, so system
    dictionaries win. Windows and macOS have no system Hunspell folders, which left them without spelling.
    Since 2026-12-16 MyThes thesauri for the same five languages ship too, gzip-compressed (about 20 MB instead of 92 MB),
    in `Data/thesauri` (copied to `dictionaries/thesauri/`) with their licence files and `NOTICE`: English from WordNet 3.0
    (WordNet licence; index tool BSD), Italian GPL-3.0-only, German OpenThesaurus (dual CC-BY-SA-4.0 or
    LGPL-2.1-or-later, distributed under LGPL-2.1-or-later), Spanish and French LGPL-2.1-or-later. `ResourceFiles` finds
    `th_*.dat` and `th_*.dat.gz` in the same folder order (user, system, bundled: system wins), `DeclaredEncodingText`
    decompresses on read, and the thesaurus commands load through `IThesaurusProvider.ForAsync` off the interface thread
    (since 2026-12-19 through the shared `IThesaurusLoading`, which shows a cancellable status-bar activity when the load
    takes longer than 200 ms). Since 2026-12-19 hyphenation patterns for the same five languages ship too, uncompressed
    (about 200 KB), in `Data/hyphenation` (copied to `dictionaries/hyphenation/`) with their licence files, the authors'
    README notes and a `NOTICE`, taken from the Fedora hyphen-* packages: English (GPL-2.0-only, LGPL-2.1-or-later or
    MPL-1.1; distributed under LGPL-2.1-or-later), Italian LGPL-2.1-only, German and French LGPL-2.1-or-later, Spanish
    (LGPL-3.0-or-later, GPL-3.0-or-later or MPL-1.1; distributed under GPL-3.0-or-later). System patterns still win.

34. **Startup splash** (2026-12-07): after the single-instance hand-off (a second launch that forwards its files never
    shows it) and Avalonia's setup, `SplashStartupLaunch` reads only theme and language from `settings.json`, applies the
    palette and shows `SplashWindow` (borderless, centred, no taskbar entry: mark, name, version, status line, determinate
    bar). Composition then runs in `StartupStep` stages (services built off the UI thread, settings, shared/Folio/Deck/
    Ledger commands, main window, first frame), waiting for a splash frame between stages; `WeightedStartupProgress`
    places each stage on the bar by the durations recorded in `MeasuredStartupStepWeights.Measured` (refresh them from
    the `Startup step … took` log lines) and logs every stage. The splash closes after the main window's second frame,
    and closes on a fatal error, which still reaches `WriteCrash`. Its text catalog becomes the app's `ITextCatalog`.
    `PULSEOFFICE_SPLASH=0` composes synchronously as before (`ImmediateStartupLaunch`); uiprobe sets it unless
    `UIPROBE_SPLASH=1`; headless tests never build `App`. Log: docs/worklog.md, "Startup splash".

35. **One loading pipeline for every open** (2026-12-15): `ModuleDocumentService` buffers and decodes through
    `ProgressReportingStream` (Foundation.Loading: bytes consumed → progress, cancellation inside any reader), runs the
    module's `Prepare` strategy on a worker thread (Ledger recalculates there) and only builds the view on the interface
    thread; `IDocumentLoadIndicator` (Shell) shows the stages as one determinate status-bar bar with Cancel. Cancelling
    before the view opens nothing. Since round 2 the strategy gets the stage's progress: Folio paginates the whole document,
    learns words and counts them there on its own layout engine (`FolioPreparation` seeds the editor; no partial layouts
    exist, so print, PDF and page counts never wait), Ledger's recalculation observes the token between cells, and Deck's
    slide tiles defer their pictures through the shared `ViewportDeferredHost` until they near the viewport. Since round 3
    every open shows at once a loading tab: a placeholder `OpenDocument` (`IsLoading`, no model) with the shared
    `DocumentLoadingView` (name, stage, bar, Cancel) that publishes a `DocumentState.Loading` context (module commands
    disabled), cancels the load when closed and is replaced in place by the ready document
    (`IDocumentWorkspace.Replace`); the status-bar bar remains only for reads that open no tab. The pipeline preloads the
    module language's spelling dictionary on the worker, the shell coalesces context refreshes and fills menus on
    opening, and slide tiles build their slide view only when realized. Since 2026-12-18 long Folio documents (400+
    top-level blocks) show the layout of their first 120 blocks while the whole document is paginated in the background
    on a frozen copy (`IFolioProgressiveLayout`); they stay read-only until the whole layout is adopted, the canvas draws a localized "layout in progress" notice after the last laid-out page meanwhile (`IFolioPendingLayoutNotice`), and print, PDF and
    statistics wait for it. Log: docs/worklog.md, "Large-file opening pipeline",
    "Large-file opening, round 2" and "Large-file opening, round 3".

36. **OOXML encryption is our own** (2026-12-20): password-protected DOCX/XLSX/PPTX follow MS-OFFCRYPTO in
    `PulseOffice.Formats.Package/Encryption/Ooxml`: our compound-file reader/writer (`ICompoundFile`, version 3,
    512-byte sectors, mini stream, DIFAT), Agile Encryption read and written (written as AES-256-CBC, SHA-512,
    100000 spins, HMAC data integrity, with the `\u0006DataSpaces` storage Office expects) and Standard Encryption
    (AES, CryptoAPI) read only; RC4 and extensible encryption are reported as unsupported. Only
    System.Security.Cryptography, no package. `DocumentPasswordGate` routes by content (`IOoxmlPackageEncryption`
    beside `IOdfPackageEncryption`), so the same prompt, retry message and save path serve all three modules; recipient
    (OpenPGP) protection remains OpenDocument-only. A failed integrity check is `OdfDecryptionStatus.Corrupted`.
    Known samples from msoffcrypto-tool's tests (MIT, `NOTICE` beside them) are in the OpenXml test fixtures.

37. **Module-coloured header** (user decision, 2026-12-21): title bar and ribbon share one static backdrop,
    `PulseHeaderBackdrop` (UI.Controls), placed by `ShellWindow` behind both rows; the ribbon itself is transparent. Its
    colours are the `PulseHeader*` resources that `AccentService` publishes per window from `IHeaderPalette`
    (`ReadableHeaderPalette`): a soft wash from the module accent to a neighbouring hue (green to teal, red to coral,
    violet for the start page), fading downwards so commands sit on a calm surface, plus a still heartbeat trace in the
    free band between the command search or the last ribbon tab and the caption buttons (hidden when it does not fit there and when only the title bar shows).
    Opacities live in `DesignTokens`; a tint is weakened until text reaches 4.5:1. Folio's blue disappears among the
    blue-grey neutrals, so it gets a stronger wash towards sky blue and the header's secondary text (`PulseHeaderInk`)
    is darkened instead. High contrast keeps a plain header. No animation.

38. **Interface density** (user decision, 2026-12-21): Settings > Appearance offers Compact (default), Comfortable and
    Touch (`appearance.density`), applied live in every window. `IDensityService` (`PulseOffice.UI/Theming`, beside
    `IThemeService`) publishes one `MetricResources` dictionary in the application resources and raises `DensityChanged`.
    `PulseTheme` reads its sizes from those resources and sets the inherited attached property
    `InterfaceMetrics.Current` on every `TopLevel`, so windows, popups and menus receive it without registration and
    nothing holds a closed window. Views never store metrics nor take them as parameters: a size is bound with
    `.Sized(Property, m => m.ControlHeight)` (`SizedElement`, the counterpart of `.Themed` for colours); custom drawing
    and measuring read `InterfaceMetrics.GetCurrent(this)`; a change invalidates measure and drawing by itself. The
    value inherits as the font size does. The ribbon is the one view that rebuilds its groups. `DialogHost` multiplies preferred dialog sizes by `DialogScale` (1, 1.1, 1.25). Document
    content (sheet rows, page, slides) never depends on the density. Compact is the former look, except where the density
    sweep found a defect already there (standard buttons are as high as fields, 26 px instead of 28; content no longer
    runs under scroll bars). Fixed lengths are written in compact pixels and bound with `m.Scaled(n)` (times
    `DialogScale`), icons with `m.IconOf(n)`, pixel grid columns with `.SizedColumns("200,*")`; Touch makes buttons, list
    rows and fields 40 px (`ControlHeight` 40, `TargetHeight` and the `PulseTargetHeight` resource; 0 in Compact, so the
    compact look keeps its natural heights). Every `ScrollViewer` keeps its content beside its scroll bar, tabbed and
    two-pane dialogs scroll when they do not fit, a fixed dialog height is a `PreferredHeight` that yields to the window,
    and a list that should fill a side panel sits in a `FlexibleStack`. The density sweep (`DensitySweepShard1..8` in the
    command-sweep projects; docs/gui-battery-density.md, "Automatic help") guards all of this. Since 2026-12-22 side panel pages sit in a scroll viewer (`ViewportFill`), the side panel has a
    grip (220–560 compact px, remembered per module), long menus are held to the room below their anchor (`MenuRoom`),
    the ribbon gives back reductions it did not need; in short windows the ribbon stays whole (decision 44).

39. **Ledger solver** (2026-12-21): `ISolver` picks an `ISolverEngine` (Strategy) by `SolverMethod`: linear (two-phase
    simplex over a model read by probing the sheet, which names the first cell that is not linear), smooth nonlinear
    (augmented Lagrangian with projected BFGS and numeric derivatives, optional multistart) and evolutionary
    (differential evolution, then a local polish). Integer, binary and all-different constraints share one
    `IBranchAndBound` over an `ISolverRelaxation` of either gradient engine. A run works on a copy of the workbook
    (`ISolverSandbox`) off the interface thread; the live cells change only when the user keeps the values, in one undo
    step with the model and the report sheets (`ISolverChanges`). The model is `Worksheet.Solver` (structured areas that
    follow row, column and sheet edits); both formats store it as the hidden sheet-scoped `solver_*` names through one
    codec (`ISolverNames`), which carries settings it does not know unchanged. Log: docs/worklog.md, "Queue block SOLVER".
40. **Printer settings** (2026-12-21): `IPrintService.Settings` (`IPrinterSettings`) describes the chosen printer and the
    choices travel as a `PrinterTicket`. Windows opens the driver's own dialog (`IPrinterDriver`; the `DEVMODE` is kept for
    the session, `IDeviceModeTicket` holds the logic); Linux and macOS read `lpoptions` and use our modal. Two-sided, colour,
    tray and quality are also plain controls of the shared print surface. Choices are remembered per printer in
    `printers.json`, never in the document; paper, orientation, copies and collation always belong to the app. Log:
    docs/worklog.md, "Queue block PRINT".
41. **Pivot levels and slicers** (2026-12-21): a grouping level is an ordinary `PivotField`; several fields may share one
    source column (`IPivotLevels`), and groups of groups are stored flattened to the base items, the nesting being derived
    when a file is written. A slicer or timeline (`DataFilterObject`, a placed object of Ledger) holds no filter of its own:
    the truth is in the pivot fields (`ExcludedValues`, `DateRanges`) or the table's filter, and `ISlicerFollower` refreshes
    what it shows. `SnapshotPivotSources` and `IPivotKeyColumns` keep the source read, so a click reads no source cell again.
    XLSX is native (slicer, timeline and cache parts; pivots joined by a slicer share one cache), with our extension lists
    for what it cannot say; ODS uses `table:data-pilot-groups` and our `pulsepivot:` elements inside a drawing frame with a
    text fallback. Copied to Folio or Deck, a slicer is a picture. Log: docs/worklog.md, "Queue block PIVOT".

42. **Links to spreadsheet ranges** (2026-12-21): `EmbeddedObject.RangeLink` (pictures and Deck tables) and `TableBlock.RangeLink`
    carry source, sheet, range, refresh (manual, on opening, every N minutes) and the digest of the content last applied. One
    `IRangeLinkHost` per module lists and applies them; `RangeLinkRefresher` (Shell) is the only thing that refreshes by
    itself: approved links only (`IRangeLinkConsents`, per document path and range, given by the update command or by
    choosing a refresh), never under a dialog, in a slide show, while typing, read-only or with steps left to redo; it reads
    on a worker, only when the source's stamp changed, and applies only a new digest. Log: docs/worklog.md, "Queue block LINKS".
43. **Recorded changes in XLSX** (2026-12-21): written as Excel's shared workbook parts (`XlsxRevisionWriter`) plus our
    own part (`XlsxChangeHistoryPart`) with everything the schema cannot hold. Our part counts only while the headers'
    `lastGuid` is the one we wrote; after a save in Excel the native parts win. A workbook with tables, which Excel does not
    share, gets only our part (declared XLSX023). Log: docs/worklog.md, "Queue block XLSXREV".
44. **Ribbon, status bar and document tabs are never hidden** (user decision, 2026-12-22): they are vital to the
    interface, so no setting, command, shortcut (the former Ctrl+F1), double click on a ribbon tab, chevron, macro or
    agent call hides or collapses them, and no window size does (the automatic collapse under 560 px is gone: a short
    window keeps the whole ribbon and the document area shrinks). The settings `interface.ribbonVisible`,
    `interface.ribbonCollapsed`, `interface.statusBarVisible` and `interface.documentTabsVisible`, the commands
    `shell.view.statusBar`, `shell.view.collapseRibbon` and `shell.view.toolbars`, and the ribbon's collapsed overlay
    were removed; an old settings file carrying those keys is read without error and the keys are ignored. The
    side panel, the rulers, full screen (which only changes the window state) and the slide show are not affected.
45. **Touch menu drawer** (user request, 2026-12-22): in Touch density (`Metrics.PrefersMenuDrawer`) on Windows and Linux
    the title bar holds one menu button instead of the menu bar; macOS keeps the system menu bar, Compact and Comfortable
    keep the menu bar. `TitleBarMenus` (Shell/Surfaces, one per `ShellWindow`) fills `TitleBar.MenuHost` and swaps the
    two when the window's inherited `InterfaceMetrics` changes, so a live density change needs no restart and holds no
    window. The button opens `MenuDrawerView` through the window's `DialogHost` with `DialogOptions.DocksAtStart` (full
    height at the left edge, `Metrics.DrawerWidth`, a short slide in): veil, focus trap, Esc, tap outside, the interface
    lock and "never over a modal" come from the dialog layer. Its content is one tree, `CommandSurfaceFactory.MenuTree`
    (`MenuEntry`/`MenuBlock`), from which the menu bar, the macOS native menu, the context menus and the drawer are all
    built, so they cannot drift. Rows are 48 px buttons that expand in place (accordion, indented levels, Right/Left,
    item status for screen readers); a query shows the command palette's results (`ICommandPaletteSource`). The chosen
    command is returned as the dialog result and run by `CommandSurfaceFactory.Invoke` after the drawer has closed, so
    commands that open dialogs work. A swipe or drag to the left closes it. Alt and F10 reach the button through
    `MenuKeyTipRegion`. The density sweep opens the drawer and every menu in Touch. There is no radio-item concept in
    the command model, so the drawer, like the menu bar, shows check marks only.
46. **Document locks** (user decision, 2026-12-24): a lock lives as long as the document is open for editing.
    `DocumentLocks` (Shell/Locking) takes it when a document opens (not read-only, untitled, loading, embedded or under
    our temporary folder), moves it on Save As, gives it back on read-only, on closing the last window and at exit, and
    applies `IReadOnlyOnOpen` when somebody else holds the file. `FileDocumentSharing` joins two files: our
    `.~lock.<name>#` (`SharingLockFile`, with our process, so a lock left by a dead process is recovered) and Office's
    owner file `~$name` (`OfficeOwnerFile`). A foreign file means busy and is never changed; an owner file left by a crash
    is recognised by our stale lock written together with it. Word shortens names, so two documents can share one owner
    file: it is counted per document, and a foreign one is reported as a possible holder. No deny-write handle on the
    document. A folder that cannot be written opens the document read-only. `SaveConflictGuard` asks before saving over a
    file held by others or changed on disk since it was read (`OpenDocument.Stamp`: time, length, SHA-256; the digest
    decides when only the time differs); agents get a refusal. Anything of ours that rewrites the open file must renew
    the stamp.

47. **Languages come from data** (user request, 2026-12-24): `languages.json` in Foundation (`ILanguageTable`: tag, names, region,
    script, direction, CLDR plural rule, aliases, fallback) is the only list of languages; a language is offered when its
    catalog exists (`IInterfaceLanguages`), so adding one needs only `Resources/<tag>.json`. `UiLanguage` is a tag, not an
    enum. Catalogs are gzip-compressed by the build and only the chosen one is read (English on the first missing key).
    `ITextCatalog.Format` picks the plural form (`key.few`, `key.few1` for the second argument; the base key is
    `other`): code never chooses a singular itself and passes counts as numbers. Units of number fields are catalog texts
    (`unit.*`, `IMeasureUnits`), read in the local and the Latin form. Function names, descriptions, argument
    names and cell words (TRUE, errors, colours, date letters) are optional files per language that fall back to English.
    `IPlainCultures` gives every culture Latin digits, plain signs and the Gregorian calendar; the five first languages are
    untouched. `InterfaceFontFallbacks` supplies the system's fonts for the script of the interface language.
    `tools/translations` exports, imports and validates catalogs; a test validates every catalog present. Headings in
    capitals go through `HeadingCase` (Turkish, Greek, Georgian); localized words are compared with `IWordMatching`, searches fold with
    `ISearchFolding`, capitals in document text follow the language of the text (`IDocumentCapitals`), as do smart quotes (`IQuotationMarks`), dates in words
    (`ILanguageDatePatterns`) and the line breaks of scripts without spaces (`IUnspacedWords`, ICU word lists in Foundation). Steps and
    rules: [docs/languages.md](docs/languages.md).

48. **Right-to-left interface** (user request, 2026-12-24): `IInterfaceDirection` publishes the direction of the language as one
    resource that the theme sets on every `TopLevel`; everything inherits it and changes live. Pages, slides, grids, rulers,
    previews and charts stay as they are (`PictureSurface`, `KeepsLeftToRight`), code-like text too (`HoldsCode`); only the icons in
    `MirroredIcons` turn round; `ITextCatalog.Format` isolates string arguments (`FormatPlain` for text that enters documents);
    `IInterfaceArrowKeys` swaps Left and Right in mirrored controls. New documents, workbooks, sheets, masters and shape texts start right to left. `DirectedTextFormatter`
    corrects two faults of Avalonia's bidirectional layout for every control. Guarded by `LeftToRightRuleTests`; rules in [docs/languages.md](docs/languages.md).

49. **Date, footer and slide number have places** (2026-12-24): `SlideMaster.Chrome` and the chrome placeholders of a layout hold
    position, alignment, size and direction; `ISlideChromePlaces` resolves layout, then master, then the standard place, for the
    slide, print, PDF, the dialogs' frames and both writers. Since 2026-12-30 a single slide can have its own (`Slide.Chrome`, resolved first): only what
    was changed there is kept, so an inherited place stays inherited, and it can be reset. PPTX writes an inherited one without position (it follows
    layout and master), ODP writes an own one as a frame of the page and turns the master's off with the `display-*` flags. In the editor they are chosen
    beside the elements (`SlideView.SelectedChrome`), in the master view too, where they change layout or master (`ChosenChrome`).

50. **Several selected areas in Ledger** (2026-12-30): `IActiveSheetContext.Areas` lists the selected areas, `Selection` is the current one. A command that uses the
    selection handles every area, or is listed in `LedgerAreaUses` as run once per area or as needing a single one (refused in the status bar): a new command must
    choose. `IRangeAreas` holds the arithmetic of areas, `ReferenceUnionText` the lists in brackets that stand for the union operator `~`.
    A table's look is laid under the formats of its cells by `ITableLookLayer` and laid again whenever rows move.

51. **Python environments and macro shortcuts** (2026-12-30): `IPythonEnvironments` and `IPythonPackages` (Scripting.CPython) run `venv` and `pip` of the base interpreter in a
    separate process; ours live in the settings folder (`python-environments`), a foreign one is used but never deleted. pip gets package names and versions only,
    ready-made packages only (`--only-binary :all:`: no setup code runs), after a consent each time; no macro, command or agent tool reaches them, only the field of the
    setting `macro.pythonEnvironment`. A key for one macro is a command (`IsDocumentMacro`, `<module>.macro.run.<name>`) created by an `IShortcutTargetSource` when a
    key is bound to it: the key stays in `shortcuts.json`, works in every document that has a macro of that name and passes the same consent as the menu; agents and
    macros do not see these commands.

52. **Spoken interface** (2026-12-30): a button whose state is a choice is a `ChoiceButton` marked with `MarkChosen`, never a style class alone; fields are named by the text beside them
    (`IFieldLabels`) unless they carry a name; a `UserControl` is a group, and one with a peer of its own resets that default in its static constructor (`OwnAutomationPeerRuleTests`).
    `IAutomationNameChanges` reports changed names, which Avalonia does not, and `ILiveAnnouncements` stands in for live regions on Linux.

16. **Folio content controls**: a pair of inline markers with the properties on the start marker,
    not anchored objects. In DOCX form controls are distinguished by the `pulseoffice.form:` prefix in `w:tag`.

## Verified platform APIs

Avalonia 12 changed the window decoration API compared with 11. Verified by
reflection on the assembly, not from the documentation:

| What | Status in 12.1.2 |
|---|---|
| `SystemDecorations` | **renamed** `WindowDecorations` — values `None`, `BorderOnly`, `Full` |
| `ExtendClientAreaChromeHints` | **removed** |
| `HasTitleBar` | **does not exist** on `Window` |
| `ExtendClientAreaToDecorationsHint` | exists |
| `ExtendClientAreaTitleBarHeightHint` | exists |
| `WindowDecorationsTheme` | **new**, it is a `ControlTheme`: decorations are themeable |
| `WindowDecorationMargin` | **new** |
| `Avalonia.Controls.Chrome.WindowDrawnDecorations` | **new**, client-drawn decorations |

Current configuration, on all three systems: `ExtendClientAreaToDecorationsHint=True` + `WindowDecorations=Full`
(2026-11-02). On macOS the native traffic lights remain. On Windows and Linux (`IWindowChrome.DrawsCaptionButtons`,
2026-11-04) the window keeps Avalonia's drawn border, shadow and resize handles, but `ShellWindow` replaces the drawn
decorations theme with `BorderOnlyDecorationsTemplate` (a Decorator over the standard template that keeps only the
underlay): Avalonia's title text, its full-screen button and its caption buttons are gone, and our `TitleBar` draws
three Windows 11 style `CaptionButtons` (46 px, close in red on hover, restore glyph when maximized) carrying the
`MinimizeButton`/`MaximizeButton`/`CloseButton` roles (snap layouts) and running the actions on click themselves.
`TitleBar` starts a window drag only outside buttons, menus and role-carrying elements. Our
`TitleBar` carries `WindowDecorationsElementRole.TitleBar`, except on Linux (`MoveDragTakesPointer`), where the X11 backend
would take every press on that role for a move and swallow double clicks; menus and search `User`, so they stay clickable.
`IWindowChrome` says where the menus are, the insets, whether we draw the caption buttons and whether the app draws the
window shadow.

On Linux (X11, and GNOME Wayland through XWayland) Avalonia draws the frame itself only with
`X11PlatformOptions.EnableDrawnDecorations = true` (set in `Program`; marked experimental, diagnostic `AVALONIA_X11_CSD`
suppressed in `PulseOffice.Desktop.csproj`): without it the window manager adds its own title bar (2026-11-13). In that
mode the shadow is a margin of the drawn frame below the client area, and an app that extends into the decorations must
inset its content by `Window.WindowDecorationMargin` (frame + shadow + title bar height; verified in Avalonia's
`Window.UpdateDrawnDecorationMargins`). `LinuxWindowChrome.DrawsWindowShadow` makes `ShellWindow` transparent
(`TransparencyLevelHint = Transparent`), paint the canvas on its root panel and inset that panel by the margin minus our
own title bar height; Windows and macOS keep the system shadow and an opaque window. Avalonia does not
publish that shadow, so `X11WindowShadowExtents` sets `_GTK_FRAME_EXTENTS` (before mapping) for tiling and snapping.

## Status

The history of the work done — section by section, with decisions, defects found and verifications — is in
[docs/worklog.md](docs/worklog.md). **New log entries are appended there**; here
remains only what applies to every session: decisions, rules, open points and queued work.

### Queued (requested, not yet started)
This entry lists **only what has not been done yet**. The already closed items that used to
appear here — ODF signing, light/dark/system themes, multilingual formulas,
formats and interface — are in the «Status» section, where the log describes them in full;
keeping them here as «queued» too was the file lying about itself.

No module is queued: **Ledger, Deck and Folio are complete** with respect to the command surveys of the
reference spreadsheet, presentation program (367 of 367) and word processor (471 of 471), and
the final cross-cutting audit is closed (log, «Audit finale: chiusura», 2026-10-13). What remains are the defects and
limits declared in «Open points», above all the verifications on real Windows and Linux and in Word, Excel and
PowerPoint, which cannot be done on this machine (a Mac).

The two residual technical points — `CPythonScriptEngine` and DevTools in
Avalonia 12 — stay in the **«Open points»** section below, so as not to list them twice.

### Note on the ODF milestone
The ODF layer (`PulseOffice.Formats.Odf`) is written from the OASIS ODF 1.3 specification: the
spreadsheet, text and presentation content models, the common serialization layer (styles, automatic
styles, master pages) and the ZIP package with its manifest. Files produced by other office suites are
the reference for the *how* in practice, never code to copy. Then the shell: `IWindowChrome` for the three systems,
native macOS menu, modal service, settings schema.

### Open points
- **Layouts in PPTX exported by other office suites**: some suites write only a few OOXML layout types (`tx`, `obj`, `objAndTx`, `txAndTwoObj`, `blank`), so from such a PPTX some layouts come back approximated. It is their exporter; in ODP the round trip is exact.
- **Printing on Windows** (2026-12-03): the shell `printto` verb on the PDF failed on a stock Windows 11 (Edge, the
  default PDF app, has no print verb). `WindowsPrintService` now sends the imposed pages through `IPrintSpooler`
  (`GdiPrintSpooler`, Platform: `CreateDC` on the chosen or default printer, `DEVMODE` paper and orientation per page,
  `StartDoc`/`StartPage`/`StretchDIBits`/`EndPage`/`EndDoc`, failures logged as PRN006–PRN016); pages are rendered by
  `PrintPageRasterizer` (UI.Controls, the preview's Avalonia page canvas) at the printer's DPI capped at 300. Copies,
  collation and page range stay in the portable imposition (no native copies; two-sided comes from the driver since 2026-12-21); the shell verb remains
  only when no page source is given. Printers are listed natively (`WinspoolPrinterDirectory`: `EnumPrintersW` level 4 +
  `GetDefaultPrinterW`, failures logged as PRN017), no PowerShell. Seen working on the PDF printer of Windows 11 (2026-12-30); **not yet tried** on a paper printer.
- **OOXML signature in Word**: verified by our tests, by `SignedXml` and by a headless
  check of the reference suite with `tools/verify-signatures` (ODT, ODS, DOCX, XLSX, PPTX, two signatures, broken signature: see log); not yet seen in Word.
- **Signature line in Word and Excel**: the VML now shows a PNG (rasterized by `SkiaVectorRasterizer`),
  but it has not yet been seen open in real Word and Excel; other office suites show it.
- **CPython** (`CPythonScriptEngine`, pythonnet): done, with the declared limits — it does not run in the sandbox (like
  IronPython), the memory cap does not apply, the time cap does not interrupt code stuck in a
  native call, the runtime starts once per process (changing it, or the chosen environment, requires a restart). Environments and
  packages (decision 51) are managed only in the settings; environments were tried on Linux only.
- **Slide show media player on Windows and macOS** (round 193): the Media Foundation/waveOut and AVFoundation/AudioQueue
  backends are written; on a real Windows 11 (2026-12-03) Media Foundation failed on the duration attribute (a wrapped
  PROPVARIANT, now unwrapped by `MediaDurationValue`) and the failure was an unobserved task, so neither the player nor
  the system-player fallback ran. Every decoder exception is now a failed open that falls back, and embedded media are
  copied once per show (`ShowMediaCopies`). On Windows 11 a clip starts by itself and plays in the show (2026-12-30; sound not heard); the macOS backends are **not yet verified** on a
  real machine. Media can start by themselves since 2026-12-21 (decision 31); a file of ours with such media has not been opened
  in PowerPoint, and the system player used as fallback cannot be paused or stopped by the app.
- **Screen readers on Linux** (2026-12-30): a stock Orca ignores Avalonia 12.1.2 applications (no parent in the accessibility tree, Avalonia issue 22697); look again at every Avalonia update.
- **Screen reader text review in documents** (round 414): Avalonia 12.1.2 exposes no text provider, only
  `IValueProvider`, and its AT-SPI bridge reports caret offset 0 for every text field; the document surfaces
  (`IAccessibleSurface`) therefore announce the caret paragraph or selection as their value, and character, word and
  line review are not available until the platform offers a text pattern.
- **Avalonia 12 developer tools**: `AvaloniaUI.DiagnosticsSupport` hooked into Debug builds (F12);
  the tools window is an external program (`avdt`, AvaloniaUI Developer Tools) that requires an Avalonia
  account: not installed here, so F12 has not been tried live.

## Working rules set by the user

1. **No gratuitous static methods.** Composition through interfaces, dependency injection,
   design patterns where needed. `static` only for truly pure, stateless functions
   (mathematical computation), stating why in the documentation.
   **Prefer well-known, appropriate design patterns** (Factory, Strategy, Prototype, Command,
   …) to a class of static methods: a class that builds, clones or transforms must be an
   injectable service behind its interface, not a container of `static`. The only allowed
   `static`s remain pure computations and private helpers of a service.
2. **Never commit or push unless the user asks** (2026-11-04): the user says when and how; commits may carry the
   `Co-Authored-By` line (allowed since 2026-11-04).
2-ter. **Work on the local branch `work`**: all work happens on a local branch named `work`, with a commit after each
   piece of work (these local commits need no request). Only when the user says so, the branch is squashed into a
   single commit and merged into `main`; pushing still follows rule 2 and needs `tools/run-tests.py --changed main` green first (the full suite only when the user asks).
2-quater. **Releases are made only by the user** (2026-11-17): versions, tags and GitHub releases are created only by the user with `pulse-cmd.py`; agents never bump, tag or release.
   Exception (user rule, 2026-12-22): **every 20 audits** (five complete audit cycles of four, each with its fixes, join
   and test run done), the coordinator squashes `work` onto `main`, runs `pulse-cmd.py bump patch --push`, follows the
   packages workflow until it succeeds (fixing and restarting with the same tag on a failure), publishes the release,
   and then starts the audit cycles again. The count of audits since the last such release is kept in
   [docs/audit-queue.md](docs/audit-queue.md), "Audit count".
2-quinquies. **Audit cycle in two phases** (2026-11-17; restructured by the user on 2026-12-22): first **four audit
   agents in parallel only look for errors, problems and other defects**, one area each, and write them down (severity,
   steps, cause where found, file and line); they change no code, run no tests and no builds. When all four have
   reported, **four fixing agents in parallel** fix everything found (minor and cosmetic included), each on its own
   worktree; before reporting, each re-reads its whole diff, checks the callers and verifies unfamiliar APIs, and runs
   with `--classes` the existing tests of what it touched plus its new ones (user rule, 2026-12-24, after a round broke
   every ODF save with a fill). Only then the coordinator joins the branches and does all the rest
   once: visual checks, one test run of what changed across all areas (`tools/run-tests.py --changed <commit before the
   merges>`), fixes of what fails, squash onto `main`. Finding first and fixing together finds more and lets one test
   run cover the changes of every area instead of one run per small batch. The cycle repeats while the audits still
   report medium or serious defects. Every open item, minor ones included, is queued in
   [docs/audit-queue.md](docs/audit-queue.md) and assigned to the next cycle (user rule, 2026-11-18).
   **Cleanup after each cycle** (user rule, 2026-12-23): as soon as the GitHub workflow started by the cycle's push to
   `main` is running, the agents' build and temporary folders of that cycle (their worktrees once merged, with `bin` and
   `obj`, and their folders under `/var/tmp`) are deleted: the published build comes from the workflow, not from them.
   **Study the code first** (user rule, 2026-12-23): every agent brief says so explicitly. Fixing agents read the code
   around a defect thoroughly (callers, related types, shared components, earlier rounds that touched it) before changing
   anything; audit agents search the code in depth before calling something a problem, so that what they report is a
   real defect with its verified cause, not a guess.
2-bis. **Restructure instead of patching**: if a change requires redoing the
   structure, it is redone. A sequence of minimal patches on a structure that no longer holds
   produces unmaintainable code precisely while the project grows.
3. **Cross-platform is a constraint**, not a goal: Windows, Linux and macOS on equal footing.
4. **Complete coverage of Ledger's functions**: all of them, not a subset.
5. **No comments in the code.** Neither line comments nor documentation comments: the
   code explains itself through names and structure. The rule also applies to XAML. The
   *why* of a choice goes in this file or in [docs/plan.md](docs/plan.md), where
   it stays readable without opening the source.
6. **Modals always have a veil behind them.** A window that appears without dimming
   what lies underneath does not read as modal: it is not clear that the rest is suspended, nor
   where it ends. The veil is also what intercepts clicks aimed at what lies
   behind.
7. **ODF remains the default format, but OOXML is always kept aligned.** No
   new feature is finished until it crosses **both** formats: either it is written and
   read back in XLSX as in ODS, or the loss is declared in `CheckFidelity` with its own
   code. A format that loses data silently is the worst defect this project can
   have, and silence is exactly what happens when something is added to one format only.
   Guarded by `XlsxOdsParityTests`. **Declaring is the last resort** (user, 2026-11-10): before declaring a loss, study
   both specifications (ODF 1.3, ECMA-376 with its extension lists and newer namespaces), how the reference suite and
   Microsoft Office store the same thing, and the web; prefer a native mapping, then a standard extension other
   applications read, then our own `urn:pulseoffice:` extension that round-trips and degrades gracefully. The round log
   records what was researched when a loss is still declared.
8. **Log messages are in English.** The log is read by developers and ends up
   in bug reports: Italian would make it unusable outside here. **Interface**
   texts stay translated into the five languages — they are two different audiences.
9. **Deck covers all the layouts and all the animations of the other office suites and Microsoft Office.**
   As rule 4 applies to Ledger, this one applies to Deck: the goal is parity, not a
   subset. In practice: all standard PowerPoint layouts exist, and
   animations (entrance, emphasis, exit, motion paths) cross the two formats **without being lost**.
   The way not to lose them without enumerating hundreds of presets is to **carry the native
   identifier** of the preset in the model, so even a preset the editor does not know survives the
   round trip; the table of known presets is **shared data** between the two mappers, and extending it means
   adding rows, not touching the logic.
10. **Components shared among the three modules.** While developing Folio, Deck or Ledger, if a component
    can be reused it goes into a shared project (e.g. `PulseOffice.UI.Controls`) and is **wired
    into all three modules**, not only the one being worked on. Maximize reusable code
    and user-friendliness; duplicating a component across modules is a defect. Example:
    `SymbolPickerView` (grid symbol picker) in `PulseOffice.UI.Controls`.
11. **Git in English** (2026-11-03): branch names and commit messages are in English; the author is
    `balthier82` with the GitHub noreply email (already in the repository's git configuration); the
    `Co-Authored-By` line is allowed (since 2026-11-04).
12. **Documentation and memories in English** (2026-11-03): every `.md` file in the repository and every
    agent memory is written in English. Interface texts stay in the five languages.
    Restated 2026-11-07: `.md` files and commit messages are **always** in English, and `.md` files never carry
    images as references (no screenshots or image links): what an image would show is described in words. The
    README's app icon is the only image.
13. **The reference suite is never named nor identifiable** (2026-11-03; tightened 2026-11-08): no `.md` file, commit or
    memory names the open-source office suite used as functional reference or points to it — no product or module
    names, source paths or file names, binaries, APIs, macro languages, lineage or legacy brand names. It is "the
    reference suite", and the most generic wording is used. Only code may carry what formats or test tools need
    (vendor-prefixed function names, media types, the test tools that drive it, the MPL 2.0 notice of the bundled
    autocorrect lists in their `NOTICE` file).
14. **Periodic branch cleanup** (2026-11-03): branches and worktrees no longer in use are removed
    periodically, once merged.
15. **No secrets in `.md` files** (2026-12-08): no `.md` file in the repository carries secrets, nor the names of CI
    secrets, credential environment variables, key files or passphrases; they are described generically ("a protected
    environment holds the signing credentials"). Workflow files and code keep only the names they need to work.

## Conventions

- **No comments in the code** (rule 5). Documentation lives in this file and in the
  documents under `docs/`; the names of variables, methods and classes must suffice to read the
  code. Public identifiers in English, because they mirror format concepts
  (ODF/OOXML) that are in English.
- **Log messages in English**, interface texts translated into the five languages.
- One project = one responsibility. If a project starts doing two things, it is split.
- No Avalonia dependencies under `src/PulseOffice.{Foundation,Document*,Drawing,Text,Charts,
  Sheets*,Documents,Presentations,Formats*}`.
- Tests prioritized on what is deterministic and UI-free: calculation engine, ODF, text layout,
  command stack.
