# Plan: PulseOffice controllable by an AI agent

State: **done** (2026-10-24). The five steps of the work order are closed; the report with the evidence is in the
[log](worklog.md), entry «Agente AI: server MCP».
User decision of 2026-10-24: "Put it in the plan, but don't do it right away"; started on request the same day.

## Goal

An AI agent (Claude or others) must be able to use Folio, Ledger and Deck as a user does: open, read, edit,
save and export documents, and run any command of the app, in a safe, undoable and traced way.

## Choice: an integrated MCP server

MCP (Model Context Protocol) is the standard protocol through which agents use external tools. The server lives in two
new projects, outside the core:

| Project | Responsibility |
|---|---|
| `PulseOffice.Agent` | protocol (JSON-RPC 2.0, MCP methods), local HTTP transport, tools, permissions, access code, sessions, operations log. **No Avalonia**: everything is tested without an interface |
| `PulseOffice.Agent.UI` | the adapters towards the app: workspace, command registry, macro objects, page rendering, confirmation modal, status bar indicator, settings section |

The protocol is **written by us**: the official SDK (`ModelContextProtocol`) is not in the local NuGet cache and nothing
is downloaded. Three methods are needed (`initialize`, `tools/list`, `tools/call`) plus `ping` and notifications: a few hundred
lines behind interfaces (`IJsonRpcCodec`, `IMcpMethod`, `IMcpEndpoint`), each method a Strategy.

| Already exists | Use for the agent |
|---|---|
| Single command registry (ribbon, menus, palette are projections of it) | `list_commands` and `run_command` |
| `ScriptApiCatalog` (macro API as metadata) | generates the content tools, without writing them twice |
| Macro sandbox (`ScriptPermissions.Sandboxed`, time and memory caps, `ReadOnlyGuardedDispatcher`) | every content tool runs inside it, like a macro |
| Undoable command stack (`UndoStack.BeginTransaction`) | every agent action is one ⌘Z step, «Agente: …» |
| `IDocumentOperations`, `IPdfExporter`, `AvaloniaPageCanvas` | export and page images with our own engine |

Discarded: driving the interface with simulated clicks and keys (fragile, slow, breaks at every graphics change).

## Transport

**Local "streamable" HTTP**: `POST http://127.0.0.1:<port>/mcp` with `Authorization: Bearer <code>`, responses
`application/json` (never SSE streams: not needed), session in `Mcp-Session-Id` after `initialize`, `DELETE` closes the
session, `GET` answers 405. The server listens **only on 127.0.0.1**, rejects requests that do not come from loopback and
those with an `Origin` other than localhost (defence against DNS rebinding: a web page cannot talk to it). Default port
47820, changeable in the advanced settings. Sessions idle for ten minutes expire.

For clients that start MCP servers as stdio commands (Claude Desktop) there is a bridge: `tools/mcp-client`
(`pulse-mcp bridge`) reads JSON-RPC from stdin and forwards it to the HTTP server. Since round 139 the bridge never
stops on a bad exchange: a malformed line gets a parse error, a refused or unreachable request (401, 403, 413, 503,
timeout, connection refused) gets a JSON-RPC error with the request's id, and when the server answers 404 because the
session expired or PulseOffice restarted, the bridge replays the client's last `initialize`, opens a new session and
retries the request once. The same program acts as a test client
(`pulse-mcp tools`, `pulse-mcp call <tool> '<JSON arguments>' [--image file.png]`).

## The tools (298 with the three modules)

1. **Documents**: `list_documents`, `activate_document`, `create_document` (folio, ledger, deck), `open_document`,
   `save_document`, `save_document_as` (the extension chooses the format between native and Office; an unknown extension is rejected), `export_document` (`.pdf` or the module's formats).
   Documents are identified by a short id stable for the app session (`IAgentDocumentIds`).
2. **Content**, generated from `ScriptApiCatalog` (`ScriptCatalogToolSource`): for every macro object of a module,
   a method becomes `<module>_<object>_<Member>` (`ledger_sheet_Write`, `folio_doc_SetStyle`, `deck_deck_AddSlide`…) and
   properties are read together with `<module>_<object>_properties`. The tool builds the call
   `object.Member(arguments)` with the arguments as **JSON literals** (never concatenated text: an argument cannot
   become code) and runs it in the macro JavaScript engine, sandboxed, with the same global objects. It acts on the
   module's active document or on the one passed in `document`. Left out are `Undo`, `Redo` and `Log` (undo
   goes through `run_command shell.edit.undo`) and the `app` object, which the commands cover.
   A cell reference, paragraph or slide that does not exist gives an **error** with the actual size
   ("There is no paragraph 0: the document has 126 paragraphs…"), not empty text nor "Done."; a read that has no
   value returns `null`, "Done." remains only for `void` methods; an argument error reports the expected signature and the
   meaning of each argument. Every change is a labelled step (`UndoStack.BeginLabelledStep`) that does not merge
   with neighbouring ones, even when it contains a single operation.
   Ledger's facades respect sheet and structure protection like the interface does (`IScriptProtection`):
   a locked cell, a format or a row on a protected sheet give the agent an error.
   **Full Ledger readers and editors** (2026-11-28, 55 tools): every Ledger feature can be read, and most edited, through
   the generated tools. Readers return JSON (API type `json`: JSON text for macros, which `JSON.parse` it; the agent
   receives it parsed) produced by the shared `IScriptModelDescription` (`PulseOffice.Scripting`), a reflective walker
   over the model records with pluggable `IScriptValueFormatter`s (lengths in millimetres, cell addresses and ranges in
   A1, cell values as JSON values); it skips back references, delegates, streams and every property whose name carries
   a password, hash, salt, secret, credential, token, connection string or private key, gives binary content only as a
   byte count, and caps depth, collection size and total nodes. Families: `book` (`Describe` with sheets, protection,
   calculation settings and date epoch, properties, names, tables, pivots, external data, macro names, tracked changes,
   page and named styles; `Names`, `Tables`, `Connections`; `RemoveName`, `SetSheetHidden`, `SetTabColor`,
   `DefineTable`, `RemoveTable`), `cells` (`Sheet` with visibility, tab colour, zoom, grid lines, frozen panes,
   protection, merges, outline groups, scenarios, bindings and events; `Info` of a cell with value, formula, number
   format code, full style, merge, comment thread, hyperlink and validation; `Rows`/`Columns` with sizes and hidden
   state, 1-based, at most 1000 at once; `Sparklines`; `SetHyperlink` refusing script links, `HideColumns`,
   `ShowColumns`, `GroupRows`, `GroupColumns`, `Ungroup`, `AddSparkline`, `RemoveSparklines`), `objects` (`List` with
   chart type and series count, `Describe` with every property of a chart, shape, image or control plus the chart's
   resolved data; `Move`, `Resize`, `Rename`, `SetChartType`, `SetChartTitle`, `SetAxisTitles`, `SetLegend`,
   `SetDataLabels`, `SetGridLines`, `SetChartSource`, `SetShapeText`, `SetShapeFill`, `SetShapeLine`,
   `SetShapeRotation`, `Remove`), `comments` (`Count`, `List`, `Thread`, `Add`, `Reply`, `Resolve`, `Show`, `Remove`,
   `RemoveAll`), and `rules.List`/`rules.Remove`, `validation.List`/`validation.Remove` (1-based indexes),
   `pivot.Describe`, `filter.State` (autofilter, advanced filter, sort, table filters) and `page.Describe` (page style,
   print ranges, repeated titles, manual breaks). **Safety classification**: Ledger uses the same `ApiMemberSpec.Reads` and `Destructive` flags as Folio and Deck
   (below): every `json` reader is `Reads`, and the bulk operations are `Destructive`, so the user confirms them in the
   modal first (`RemoveSheet`, `Clear` of a range, `DeleteRows`, `DeleteColumns`, `Replace` across the sheet,
   `rules.Clear`, `validation.Clear`, `cells.RemoveSparklines`, `comments.RemoveAll`). Single removals and overwrites
   (a name, a table, a pivot, an object, a comment, one rule or validation, writing a cell) stay ordinary undoable edits,
   like Folio's single deletions. All of them are single undoable «Agente: …» steps (sheet edits through
   `IScriptSheetEdits` snapshots, workbook edits through paired undo actions) and respect sheet, object and structure
   protection.
   **Form controls, pivot and scenario editors** (2026-11-28, 24 tools more). `objects.AddControl` (any
   `FormControlKind`, named and sized like the Insert › Form controls commands), `SetControlLabel`, `SetControlLink`
   (linked cell and source range, optionally sheet-qualified), `SetControlItems` (list and combo boxes),
   `SetControlValue` (a number clamped to the control's range, a list item, or text), `SetControlChecked`,
   `SetControlEnabled` and `SetBounds` (anchor and size in one step); deletion is `objects.Remove`. Setting a value
   changes the control's stored value only; the linked cell is written when the user operates the control. Pivot
   editing reuses the edit dialog's model (`PivotLayoutModel` seeded from the definition, `PivotTableOptions`, then
   `IPivotCoordinator.Apply` inside one workbook checkpoint), so value-field retargeting of sorts and Top N filters
   behaves as in the dialog: `pivot.SetFieldArea` (add, move or remove a field among rows, columns, values and filters;
   `Unused` removes it, calculated fields included), `SetValueFunction`, `SetShowValuesAs` (with base field),
   `AddCalculatedField` (formula checked by `IPivotFormulas`), `SetLayout`, `SetGrandTotals`, `SetSubtotals`,
   `SortField` (labels or a value field), `FilterField` (hidden items), `SetTopFilter` and `RefreshPivot`; a protected
   destination sheet refuses them. Scenarios: `scenarios.Rename`, `SetComment`, `SetCell` (value or formula stored
   for one cell of the range), `Update` (recapture) and the reader `Cells`; `Apply` shows a scenario and `Remove`
   deletes it. Each is one undoable step, refused on read-only documents and protected sheets.
   Since 2026-12-21 `pivot.GroupItems`, `UngroupItems`, `GroupDates` (several levels at once) and `SetItemsExpanded` cover
   the levels, and the `slicers` object adds, connects, filters, styles and describes slicers and timelines.
   Not covered yet: creating pivots from external sources, number-range grouping and value number formats of pivot
   fields, editing per-series chart formats, axes scales and per-point formats, and image insertion (it needs a path,
   so the files level).
   **Folio and Deck read every feature and edit it** (2026-11-28, 49 tools more). Readers return compact JSON text,
   numbered from 1 like the rest of the API, lengths in centimetres, spacing in points and times in milliseconds;
   embedded objects (charts with type and series, images with crop and tone, shapes with text, tables with cells and
   merges) are described by the shared `IContentDescriber` (`PulseOffice.Exchange.Description`), so Folio and Deck
   describe the same object in the same way. Folio readers: `ParagraphInfo` (style, alignment, spacing, list level,
   breaks, runs with their formatting, fields and hyperlinks), `TableInfo` (column widths, header rows, every cell
   with text, spans, shading, borders, formula), `Objects` (anchor, wrap, position, size, content), `Comments` (author,
   date, replies, resolved, paragraph range), `Notes` (footnotes and endnotes with numbering settings), `Changes`
   (kind, author, text, the insertion a deletion lies in), `Fields`, `Hyperlinks`, `ContentControls`, `PageStyles`
   (orientation, margins, columns and separator, first, odd and even headers and footers), `Sections`, `StyleInfo`
   (every style of a family with its parent, or one style's inheritance chain), `DocumentInfo` (properties,
   protection, change tracking, macros); `CommentCount`, `NoteCount` and `ObjectCount` join the properties. Folio
   editors: `AddComment`, `ReplyComment`, `EditComment`, `ResolveComment`, `DeleteComment`, `InsertNote`,
   `DeleteNote`, `AcceptChange`, `RejectChange`, `DeleteObject`, `PlaceObject`, `SetObjectWrap`. Deck readers:
   `SlideInfo` (layout, master, hidden, section, counts), `Shapes` (every element in z-order with geometry, full text
   with paragraph and run formatting, and object content: chart type and series, table cells, image crop and tone,
   media trim, loop, autoplay and fades), `Transition`, `Animations` (shape, category, preset id, trigger, delay,
   duration, repeat, native format), `Comments`, `Masters` (layouts with their placeholders), `Sections`,
   `ShowSettings` (show kind, range, custom shows, slide size, first number, headers and footers). Deck editors:
   `MoveSlide`, `DuplicateSlide`, `SetLayout`, `RenameSlide`, `SetSection`, `SetShapeText`, `PlaceShape`,
   `DeleteShape`, `SetTableCell`, `SetTransition`, `SetAdvance`, `AddAnimation`, `SetAnimationTrigger`, `SetMediaStart`, `SetMediaPlayback`, `RemoveAnimation`,
   `ClearAnimations`, `AddComment`, `DeleteComment`. Each editor goes through the module's own history actions, so it
   is one undoable step and respects read-only documents and Folio's edit guard.
   **Classification** is declared in the API metadata, not inferred from names: `ApiMemberSpec.Reads` makes a member a
   read tool whatever its name, and `ApiMemberSpec.Destructive` marks bulk removals (`AcceptAll`, `RejectAll`,
   `ClearAnimations`): the tool still is one undoable step, but the user confirms it first in the modal
   (`AgentConfirmationKind.Destructive`, which says it can be undone as one step) and the MCP annotations flag it as
   destructive. Single deletions (a comment, a note, an object, a shape, a slide) are ordinary undoable edits.
   **Diagnostic members** (2026-11-28): `ApiMemberSpec.Diagnostic` / `ApiSymbol.IsDiagnostic` mark whole-structure
   inspection readers (Ledger `Describe` of book, page, rules, validation, pivots and objects; Folio `ParagraphInfo`,
   `TableInfo`, `StyleInfo`, `DocumentInfo`; Deck `SlideInfo`). They are always read tools (guarded by
   `ScriptApiCatalogTests.Every_diagnostic_member_is_read_only`); in the macro editor they carry a translated
   "Diagnostic" label, complete after the ordinary members in JavaScript and Python, and their help says they are for
   inspection and may return large output. Every member has a generated example (`ApiSymbol.Example`) shown in the
   editor's help. The full reference, one section per module and family with the diagnostic members apart, is
   [macro-api.md](macro-api.md), generated by `MacroApiReference` and kept in sync by
   `ScriptApiCatalogTests.The_macro_api_reference_matches_the_catalog`.
   **Gap pass** (2026-11-28, 3 tools more): `deck.Background` (fill kind, colour, opacity, gradient, image and its
   mode, master background and objects shown) and `deck.SetBackgroundColor` (solid colour or none, one undo step);
   `scenarios.List` (name, comment, range, stored cells and formulas). The shared describer now gives drawn shapes their
   `paragraphs` with alignment, list level and run formatting (bold, italic, underline, strike, size, colour, font,
   link), so Deck and Ledger shape text is readable run by run, and describes form controls (kind, name, label, linked
   cell, source range, items, value, selection, bounds). The direct-test Deck checker verifies `background_details`
   with `deck_deck_Background`; the generator does not write slide backgrounds yet.
   **Deck masters, tables and files** (2026-11-28, 28 tools more). Masters and layouts, named by id or name (an empty
   master means the first; a layout may also be named by its kind): `RenameMaster`, `RenameLayout`, `DuplicateLayout`
   (returns the copy's id), `DeleteLayout` and `DeleteMaster` (refused while slides use them; standard layouts and the
   first master always stay), `DeleteUnusedLayouts` and `DeleteUnusedMasters` (`Destructive`, one transaction),
   `ApplyLayout` (a layout of any master), `SetPlaceholderText` and `SetPlaceholderFormat` (the seed paragraph of a
   layout placeholder: bold, italic, size, colour, alignment), `SetMasterBackground` (solid colour or none) and
   `SetLayoutBackground` (theme colour role or the master's). Table structure and look, rows numbered as `Shapes`
   describes them (header row first): `InsertTableRows`, `DeleteTableRows`, `InsertTableColumns`, `DeleteTableColumns`
   (through the shared `ITableStructure`), `MergeTableCells` (replaces overlapped merges), `SplitTableCell`,
   `SetTableCellRuns` (a JSON array of runs with bold, italic, underline, strikethrough, colour, font and size; a line
   break starts a paragraph), `SetTableCellFill`, `SetTableCellBorders`, `SetTableCellMargins`,
   `SetTableCellDirection`, `SetTableStyle` (a preset key or name, through `IDeckTableLooks`) and `SetTableBanding`
   (through `IDeckTableStyleOptions`). Files, at the **files level** (the parameter is named `path`, so
   `ScriptMemberAccess` classifies them as file tools and the user confirms them): `InsertImage`, `InsertChart` (a
   csv, tsv or txt file: header line, categories in the first column, one numeric column per series, decimal point)
   and `InsertMedia`, each returning the new shape number. The file is read by the shared `IScriptFileReader`
   (`PulseOffice.Scripting`): it demands `FileSystemRead` (granted only to the agent's files level, never to sandboxed
   macros), accepts only absolute paths to existing regular files (no links) with the kind's extensions and a size
   cap; images are placed by `IDeckImagePlacement` (shared with the view's own insertion) and media by
   `IDeckFileInsertion.PlaceMedia`. Every editor is one undo step and refuses read-only presentations.
   Not covered yet: master and layout objects other than placeholders, gradient or image backgrounds of masters,
   linked (not embedded) images and media.
   **Two describers, two layers**: `IScriptModelDescription` (`PulseOffice.Scripting`) is a generic reflective walker
   with pluggable formatters, used by Ledger, whose readers expose whole model records (cells, styles, pivots, page
   setup) where a hand-written shape per record would not keep up with the model; `IContentDescriber`
   (`PulseOffice.Exchange.Description`) gives a curated, stable shape for the cross-app objects (`EmbeddedObject`: charts,
   images, shapes, tables) and rich text, so Folio and Deck describe the same object identically. Exchange does not
   reference Scripting and the outputs differ by design (filtered reflection versus a fixed contract), so they are kept
   separate.
3. **Commands**: `list_commands` (enabled in the context, with id, title, description, category, module, required
   permission and whether it will ask for confirmation; search by words) and `run_command` by id, executed by `CommandExecutor` as a
   user choice. Since the twenty-fifth round `CommandExecutor.ExecuteAsync` returns a `CommandOutcome`
   (`Ran`, `NotApplicable`, `Refused`, `Cancelled`, `Failed`, with reason and messages): every warning or error published
   during the command (for example «Il foglio protetto non consente di formattare le celle», «Nessun duplicato») is a
   refusal, and the agent receives "did not run: <reason>"; an exception is "failed: <reason>"; informational messages
   accompany "Ran …: <message>". A refused command no longer becomes the last one to repeat nor enters the recorded
   macro. `render_page` rejects a width outside 200–3000 instead of silently clamping it; `open_document`
   on a folder says it is a folder. The contract of the hand-written tools (documents, commands, view) is
   `AgentToolContractTests`, which fails if a tool appears without its case.
4. **View**: `render_page` (pages numbered from 1; in Deck **every** slide, hidden ones included, so the number is
   that of `deck_deck_Title`) returns a PNG of a Folio page, a Deck slide or a printed Ledger page, or
   (`range`) a range of the active sheet, drawn by `IPrintableDocument` on `AvaloniaPageCanvas`
   (the same engine as print preview and PDF), with fonts resolved by `IDisplayFonts`.

## Security

- **Off by default**: it is turned on from Settings › AI agent (`agent.enabled`); turning it off closes the
  server and the sessions.
- **Local only, with an access code**: 24 random bytes in `agent/access-code` inside the app's configuration
  folder (`UserDataPaths.ConfigurationDirectory`): `~/Library/Application Support/PulseOffice/agent/` on macOS,
  `$XDG_CONFIG_HOME/PulseOffice/agent/` (default `~/.config/PulseOffice/agent/`) on Linux,
  `%APPDATA%\PulseOffice\agent\` on Windows, and `$PULSEOFFICE_DATA_HOME/config/agent/` when that variable is set;
  owner-only permissions (0600, an owner-only ACL on Windows), constant-time comparison, regenerable from the section (regenerating it disconnects the clients). It
  does not go into the keychain: the choice can be revisited with the user.
- **Permissions by level** (`agent.level`): *Read only*, *Read and edit*, *Edit, files and network*. Every tool
  declares its level; `tools/list` shows only the permitted ones and `tools/call` rejects the others with a message that
  explains where to raise it. For commands `AgentCommandPolicy` decides: those of the File menu or that export, print, send,
  open or save require the file level; options, macros, security, passwords and signatures never
  belong to the agent (it cannot raise its own permissions). For macro members `ScriptMemberAccess` decides: properties and
  readers (members declared `Reads` in the metadata, plus the historical reader names) are read, members with a path
  are file, the rest edit; members declared `Destructive` are confirmed first. File members declared `ReadsFiles`
  (inserting an image, chart data or media from a file) are confirmed as reading a file, the others as writing to disk.
- **Visible confirmation** in a modal with backdrop (`ChoicePromptView` in the modal service) for what ⌘Z does not bring
  back: overwriting a file (save, save as, export onto an existing file), commands that delete, close,
  send, share or print, those that leave the undo history (`CommandDefinition.OutsideHistory`: protecting, recording
  changes) and macro members that write to disk. Refusal stops everything and the agent
  receives "The user declined".
- **Undoable and marked**: every tool that edits opens a transaction on the document history with the
  description «Agente: <tool>», hence a single ⌘Z step (verified live in Ledger, Folio and Deck).
- **Visible indicator**: in the status bar, shared by the three modules, «○ Agente: in attesa» with the server on and
  «● Agente collegato: <client>» with an open session; the settings section shows state, address and client.
- **Operations log**: every call (done, failed, not permitted, declined) goes into the app log in
  English and into `agent/operations.jsonl` in the same configuration folder; the last six are shown in the settings section.

## Connecting a client

Turn the agent on in Settings › AI agent, choose the level, press "Show" and copy the command.

**Claude Code** (direct HTTP transport):

```bash
claude mcp add --transport http pulseoffice http://127.0.0.1:47820/mcp --header "Authorization: Bearer <codice>"
```

or, in the project's `.mcp.json`:

```json
{
  "mcpServers": {
    "pulseoffice": {
      "type": "http",
      "url": "http://127.0.0.1:47820/mcp",
      "headers": { "Authorization": "Bearer <codice>" }
    }
  }
}
```

**Claude Desktop** (starts servers as stdio commands: the bridge is used, which reads the code from the file and does not copy it
into the configuration). With `tools/mcp-client` built (`dotnet build tools/mcp-client`), in
`~/Library/Application Support/Claude/claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "pulseoffice": {
      "command": "dotnet",
      "args": [
        "/percorso/del/repo/tools/mcp-client/bin/Debug/net10.0/pulse-mcp.dll",
        "bridge",
        "--url", "http://127.0.0.1:47820/mcp",
        "--token-file", "/Users/<utente>/Library/Application Support/PulseOffice/agent/access-code"
      ]
    }
  }
}
```

On Linux the folder is `~/.config/PulseOffice`, on Windows `%APPDATA%\PulseOffice`; with `PULSEOFFICE_DATA_HOME` it is
`<folder>/config`.

**Manual test** with the `tools/mcp-client` client:

```bash
pulse-mcp call --url http://127.0.0.1:47820/mcp --token-file <file> create_document '{"module":"ledger"}'
pulse-mcp call ... ledger_sheet_Write '{"reference":"A1","value":21}'
pulse-mcp call ... render_page '{"module":"ledger","range":"A1:C5"}' --image foglio.png
```

## Work order (done)

1. MCP server with documents and commands.
2. Content tools generated from `ScriptApiCatalog`.
3. Permissions, confirmations, indicator, settings section and log.
4. View tool (page images).
5. Tests (unit tests on protocol and tools, integration with a real HTTP client against the running server), live
   test with `pulse-mcp` in the three modules, documentation, log entry.

## Limits and follow-ups

- Responses are JSON only, without SSE streams or server notifications (`listChanged` is false): enough for synchronous
  tools. A call that opens a modal waits for the user's answer.
- Commands that open a dialog show it to the user: the agent does not fill it in.
- Content tool descriptions come from the macro texts, hence in the interface language.
- Tested only on macOS; the server is `HttpListener` on loopback, with no platform code, but Windows and Linux
  must be seen live.
