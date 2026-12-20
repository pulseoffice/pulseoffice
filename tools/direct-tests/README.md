# Direct-test document generator

`generate.py` writes a large set of random, complex ODF and Office Open XML documents for the manual direct-test
battery, which opens them in PulseOffice, the reference suite and OnlyOffice. Nothing runs it automatically.

```bash
python3 tools/direct-tests/generate.py [--count N] [--seed S] [--group G] [--category C] [--format F] [--index I] [--out DIR] [--clear]
```

- `--count` files per category per format (default 20: about 1,280 files in two minutes); `--seed` base seed
  (default 1; the same seed gives the same documents); `--group`, `--category` and `--format` can be repeated to restrict
  the run; `--index I` writes only the I-th document (1-based) of each selected category and format, the same file a full
  run with that seed writes, so one failing document can be regenerated alone (its manifest's `regenerate` field holds the
  command);
  `--out` defaults to `<repo>/tmp/test-documents`.
- `--clear` deletes everything inside the output folder and refuses a folder outside `<repo>/tmp`. Alone it only
  clears; with other options it clears first and then generates. `--clean` is an alias.
- The first run creates `<repo>/tmp/.venv` and installs openpyxl, python-docx, python-pptx, odfpy, Pillow and lxml
  there; the system Python is never touched. The documents come from these independent libraries, never from
  PulseOffice's writers.
- Files the libraries cannot express in one format are written in the other one and converted headless by the
  reference suite (a native install or its flatpak); their manifest says `"producer": "converted"`. Converted today:
  ODS charts and conditional formats, XLSX pivot tables (from a generated ODS with a real pivot table), ODP layouts,
  tables, charts and images, ODS and ODP embedded objects. Without the reference suite those files are skipped.

## Layout

`<out>/<group>/<category>/<format>/<category>-NNN.<format>` with a manifest `<file>.json` beside each document, and
`<out>/index.json` listing every document present (`file`, `manifest`, `group`, `category`, `format`, `producer`).
`<out>/.staging` holds conversion sources.

| Group | Formats | Categories |
|---|---|---|
| folio | odt, docx | text-formatting, styles, lists, tables, images-shapes, notes-comments, tracked-changes, sections-columns, headers-footers, fields-toc, paragraph-formatting, links-bookmarks, page-setup, document-properties, content-controls |
| ledger | ods, xlsx | formulas (math, statistical, text, date, lookup, logical, financial, information, engineering, database), charts (column, bar, line, area, pie, doughnut, scatter, radar, stock, combo), conditional-formatting, validation, pivot, filters-sorting, multi-sheet-names, large-data, macros-scripts, functions (all 432 functions, one formula each, on thirteen family sheets), cell-formatting (font attributes, colours, alignment, rotation, indent, borders, number formats, named style, merges, sizes, hidden rows and columns, outline groups, frozen panes, zoom, grid lines, right-to-left sheet), comments-links, sheet-settings (array formula, table, defined name, hidden sheet, tab colour, sheet and structure protection, iterative calculation, print range, title rows, row break, orientation, header, document properties), objects (images; shapes with text in ODS), data-tools (scenarios, consolidation, advanced filter; ODS also label ranges, a sheet event binding and a tracked change), drawings (rotation, flip, fill, line, group, connector, z-order, right-to-left shape text; ODS also an embedded sound), view-settings (formulas shown, headers and sheet tabs hidden), the last three written by `ledger_tools.py` as package XML because the libraries cannot express them |
| deck | odp, pptx | layouts-masters, shapes-text, tables, charts, images, transitions-animations, speaker-notes, text-formatting, sections-hidden, backgrounds (slide fills, gradients, images, master background and objects), media-show (audio and video options, show settings, footer dates and slide numbers) |
| cross | all six | embedded-objects, edge-cases (empty, huge text, unicode/RTL/CJK, deep lists, many sheets or slides, long names, big strings, error values, many shapes) |

## Manifest

```json
{"file": "ledger/formulas/ods/formulas-001.ods", "group": "ledger", "category": "formulas", "format": "ods",
 "producer": "python", "seed": 123,
 "expect": {"pages": null, "sheets": ["Inputs", "Db", "Math"], "slides": null, "texts": ["..."],
            "cells": [{"sheet": "Math", "ref": "B2", "formula": "=SUM(Inputs!A3:A9)", "value": 1234.0, "tolerance": 1e-06}],
            "charts": [{"where": "Chart 1 pie", "type": "pie", "series": 1}],
            "shapes": null, "images": null, "tables": null, "comments": null, "notes": null, "tracked_changes": null,
            "conditional_formats": null, "validations": null, "named_ranges": null,
            "transitions": null, "animations": null, "scripts": null},
 "notes": "what the document exercises"}
```

- `cells` values are computed in Python; formulas are in English Excel syntax (ODS files store them as OpenFormula
  with cached values, XLSX files carry no cached values, so the reader must recalculate). Booleans are JSON booleans.
- `charts.where` is the sheet name for spreadsheets and the 1-based slide number for presentations.
- Counts mean: `shapes` drawn shapes excluding placeholders and pictures; `notes` footnotes and endnotes in text
  documents, slides with speaker notes in presentations; `conditional_formats` rules; `validations` validated cells;
  `scripts` embedded macro modules plus Python scripts (ODS only). `null` means not checked.
- `pages` is always `null`: page counts depend on fonts and layout.
- Top-level `base_seed`, `index` (1-based) and `regenerate` (the `pulse-cmd.py direct generate` command that writes this
  document alone) say how to rebuild the file.
- `expect.ledger` (optional, Ledger documents): `functions` lists the spreadsheet functions the document's formulas use
  (coverage metadata, not a check); `probes` lists detailed checks read through the agent's JSON readers. A probe is
  `{"id", "sheet", "tool", "args", "path", "expected", "compare", "tolerance", "location", "what"}`: the checker activates
  `sheet` (when given), calls the agent tool `tool` with `args`, walks `path` in its JSON reply and compares what it finds
  with `expected`. Path segments are property names (case-insensitive), `0`-based array indexes, `*` (any element),
  `#` (the count of an array) and `[Key=Value]` (the array elements whose `Key` equals `Value`). `compare` is `equals`
  (default; numbers within `tolerance`), `iequals` (case-insensitive, a leading `#` ignored), `contains`, `icontains`,
  `exists`, `absent`, `differs` or `atleast`. A path the reply does not have is reported as unverifiable, never as passed.
  `id` is the stable check id written to the results (`ledger.style.bold`, `ledger.print.area`…), `location` the place
  (`Sheet!B2`, a sheet name, a row or column).

### Detail fields (Folio and Deck)

Optional keys of `expect`, present only when the document has something to state (an absent key is not checked). The
C# manifest keeps them in `Expectations.Details`; [docs/direct-tests-coverage.md](../../docs/direct-tests-coverage.md)
says which feature each one covers. Every entry becomes its own check; an entry the agent cannot read is reported as
unverifiable, never as passed.

| Key | Module | Shape |
|---|---|---|
| `runs` | Folio, Deck | `[{"text", "slide"?, "bold"?, "italic"?, "underline"?, "strike"?, "color"? (RRGGBB), "size"? (pt), "font"?, "highlight"?, "baseline"? (Superscript, Subscript), "language"?, "hidden"?}]`: a run containing the text must carry every listed attribute |
| `paragraphs` | Folio | `[{"text", "align"?, "style"?, "outline_level"?, "list"? (bullet, numbered), "list_level"?, "space_before_pt"?, "space_after_pt"?, "margin_start_pt"?, "indent_pt"?, "keep_with_next"?, "page_break_before"?, "direction"?, "line_spacing"? (factor)}]` |
| `table_details` | Folio, Deck | `[{"marker" (text of the first cell), "slide"?, "rows", "columns", "header_rows"?, "header_background"?, "merges"?: [{"row", "column", "row_span", "column_span"}]}]` |
| `object_details` | Folio | `[{"type": "image", "pixel_width", "pixel_height"} or {"type": "shape", "text", "wrap"?, "rotation"?}]` |
| `comment_details` | Folio, Deck | `[{"author", "text", "slide"?, "resolved"? (Folio), "reply_to"? (Folio: text of the parent comment)}]` |
| `note_details` | Folio | `[{"kind": "Footnote" or "Endnote", "text"}]` |
| `change_details` | Folio | `[{"kind": "Insertion" or "Deletion", "author"}]`, compared as counts per kind and author |
| `fields` | Folio | list of field kinds (`PageNumber`, `PageCount`, `Date`, `Title`); the body must hold at least that many of each |
| `hyperlinks` | Folio | `[{"text", "target"}]` |
| `bookmarks` | Folio | list of bookmark names |
| `content_controls` | Folio | `[{"kind", "title", "tag", "items"?}]` |
| `text_sections` | Folio | `[{"columns"}]`, found among the sections or the page styles |
| `page_setup` | Folio | `{"orientation"?, "width_cm"?, "height_cm"?, "margins_cm"?: {"top", "bottom", "start", "end"}, "columns"?, "header"?, "footer"?, "even_header"?, "first_header"?}` |
| `styles` | Folio | list of paragraph style names |
| `properties` | Folio | `{"title", "subject", "author", "keywords"}` |
| `slide_details` | Deck | `[{"slide", "hidden", "layout"? (PPTX only)}]` |
| `shape_details` | Deck | `[{"slide", "text", "rotation"}]`, `[{"slide", "type": "group", "children"}]` or `[{"slide", "type": "media"}]` |
| `transition_details` | Deck | `[{"slide", "kind"}]`, `kind` null when the transition has no model kind (any transition passes) |
| `animation_details` | Deck | `[{"slide", "category", "trigger"?, "delay_ms"?}]`, compared as the multiset of category/trigger/delay per slide |
| `paragraph_details` | Deck | `[{"slide", "text", "align"}]`: the text-box paragraph containing the text has that alignment |
| `slide_sections` | Deck | `[{"name", "slides"}]` (PPTX only) |
| `show` | Deck | `{"slide_width_cm", "slide_height_cm"}` |
| `probes` | Folio, Deck | reader probes as in Ledger (`id`, `tool`, `args`, `path`, `expected`, `compare`), checked by `ReaderProbeVerifier` |

Detail lists are capped at 60 entries per key; Folio reads at most the first 800 paragraphs and reports the rest as
unverifiable. Detail checks carry ids `folio.<field>.<aspect>` and `deck.<field>.<aspect>` (`folio.paragraphs.formatting`,
`folio.page_setup.geometry`, `deck.shape_details.geometry`, `deck.transition_details.kind`), and a location when the
checker knows it (paragraph number, table marker, content-control tag, bookmark or style name, `slide N`); the summary
checks of the two modules use `folio.<what>.count|find` and `deck.<what>.count|find`.

## Coverage tables

`python3 tools/direct-tests/coverage.py` prints the coverage totals of the three modules; `--write` regenerates the
generated parts of [docs/direct-tests-coverage.md](../../docs/direct-tests-coverage.md): the Summary table, the whole
Ledger section and the Folio and Deck command tables (the feature tables of Folio, Deck and Cross-module are written by
hand). The command inventory is every module command id in its UI project with an interface title; classifications are
the `FOLIO`, `FOLIO_IDS`, `DECK`, `DECK_IDS`, `LEDGER_RULES` and `LEDGER_MODEL` tables in the script. Refresh it after
adding a generator category, a manifest field or a command, and update the tables when a status changes.

## Limits

- XLSX macros: VBA projects cannot be generated, so `macros-scripts` XLSX files only check that content survives.
- XLSX shapes, overline and visible comments cannot be written by the library: those probes exist only in the ODS files.
- Functions whose result depends on the clock, randomness, the environment or the exponential smoothing algorithm are
  checked through a property that must be TRUE; the exact list is in [docs/direct-tests-coverage.md](../../docs/direct-tests-coverage.md).
- The function names stored in each format follow the standard and vendor prefixes of each format (`_xlfn.`, `_xlpm.` for
  LAMBDA parameters in XLSX; the namespaced names of OpenFormula in ODS), tabulated in `ledger_names.py`.
- Charts and embedded spreadsheets inside text documents cannot be produced by the libraries; `embedded-objects`
  text documents carry tables, images and shapes.
- New slide masters cannot be created with the libraries: `layouts-masters` uses every layout of the default master.
- ODF has no slide sections and the ODP writer does not write layouts, so `slide_sections` and `slide_details.layout`
  appear only in PPTX manifests.
- Run formatting of text inside drawn Deck shapes is written but the agent describes only the shape's text, so those
  `runs` entries are reported as unverifiable.
- Counts in converted files follow the conversion; the reference suite may split or merge rules and validations.
