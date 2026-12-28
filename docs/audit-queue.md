# Audit queue

Open items reported by audit rounds, waiting for the next cycle (user rule, 2026-11-18). An item leaves the queue when
the round that fixes it is joined and the join run is green.

Triage 2026-12-19 (sections from Deck to "S6.5 and F1.1"): every item still listed there needs a live run of the app,
a real Windows or macOS, Word, Excel or PowerPoint, another application opening our files, a user decision, or work
large enough for its own round (said in the item), unless the item says otherwise.

## Deck
- Round 405 leftovers: an ODS embedded in PPTX/DOCX/XLSX as an OLE Package object, the new ProgIDs and the embedded ODF
  sub-documents in ODP/ODT not yet opened in PowerPoint, Word and the reference suite (live check); the chart Design
  section is reached from the format panel only (no ribbon gallery). (405)
- Round 396 leftovers: dragging a section header to move the whole section (the commands move it up and down); the
  theme dialog offers no choice of theme effects (the scheme is in the model and crosses PPTX and ODP); layout master
  page names in ODP and layout names in PPTX are written with the standard English names, not localised (the format
  layer has no interface texts); in master view only shapes, the shape gallery and pictures reach the master or layout
  from the Insert tab (text box, chart, table, media, Fontwork, symbols stay disabled there); free text on a master or
  layout cannot be typed in master view. (396)
- Agent table description now counts the header row of Deck tables (rows, cells, merges, SetTableCell row 1 is the
  header); other agent clients that relied on the old data-only numbering were not reviewed.
- PPTX: a filled rectangle autoshape with text and a `p:style` (no `txBox`) is read as a shape; a filled rectangle
  with text and no style is read as a text box whose backdrop keeps the whole look (fill, line, effects, name) since
  round 409.
- Round 409 leftovers: a group's own effects cross PPTX and ODP but are not drawn on screen, in print or in PDF; inner
  shadow, reflection, picture frames and tile placement are drawn on screen only (the print and PDF path builder ignores
  them); `prstClr` colours inside effects still fall back to the default; pattern presets other than lines and grids are
  drawn as their nearest hatch; merged shapes and the new effects not yet opened in PowerPoint and the reference suite. (409)
- Find (336): a notes match is selected in the notes box, but the other notes matches have no background
  highlight; whole words, regular expressions, table cell selection and notes replacement not tried live. (331, 336)
- The iterated reveal, the pause countdown and the last-slide sound cut extension have not been seen live or opened in
  PowerPoint. (286)
- Done 2026-12-19 (queue block D1): an iterated zoom of a text placeholder or text box scales each unit about its own
  centre (`RevealUnitCentres` over the composed frame). Left: drawn shapes with iterated text still scale about the
  shape centre (their text is composed by the shape text painter). (292, 297)
- Deck table cell rich editing: shared editor, overlay, per-paragraph alignment, struck runs and turned or stacked cell
  editing not seen live. (311, 316)
- The PPTX "PulseOffice Grid" table style and the ODP grid template have not been opened in PowerPoint or the
  reference suite; an ODP grid table from another producer keeps the default accent (only our own template names
  carry it). (302, 306)
- Turned and stacked Deck table cell text and the new cell layout dialog have not been seen live. (298)
- Per-unit fly and zoom of iterated text have not been seen live. (292)
- Iterated text, the sound cut, the pause screen and the new dialog fields have not been seen live. (283)
- Looping repeats, effect sounds, kiosk keys and timings and the hidden start slide have not been seen live. (278)
- Transition sounds and sound actions in the show, the trigger-only advance, the show type and custom show settings
  have not been seen live or opened in PowerPoint or the reference suite. (274)
- The pipe audio players on Linux (paplay, pw-cat, aplay, ffplay) report no device position: the played time is
  estimated from the bytes written less the pipe capacity and the requested player latency, not measured. (194)
- Media starts, play across slides, hiding, rewinding and full screen are checked against PowerPoint's own markup in
  hand-written fragments; no PPTX of ours with them has been opened in PowerPoint. (194, MEDIA)
- Media start: the presenter view, the fallback to the system player, pause and stop effects and triggers in the show are covered by
  tests or by shared code but not seen live. Done 2026-12-21 (queue block PRINT): a play effect without a length holds back an "after
  previous" effect until the show has opened the medium and knows its length. (MEDIA)
- The built-in media player has not run live on any system (Windows and macOS cannot be tested here). (193)
- Done 2026-12-19 (queue block D1): Mongolian lines are mirrored per column and list labels and pictures follow the
  mirrored band (`TextLineMirror.Columns`, `TypesetLine.LabelY`). Left: None of the East Asian, stacked or Mongolian modes has been seen live. Upright cells are
  widened by enlarging the hidden cluster's font size, which also makes East Asian vertical lines (columns) about a
  fifth thicker than the line height of the font; only the full-width punctuation that stands upright gets a vertical
  form (the dash and ellipsis turn with the line). (225, 230, 234)
- Vertical, 270-degree and upright shape text is now drawn and edited on the composed frame; this has not been seen
  live, and the drawing of these flows changed from the renderer's own formatted text to the composed frame, so
  spacing may differ slightly from earlier versions. Folio has no shape text flows. Long shape text column lines are
  probed per line assuming constant highlight tops along a horizontal line. (218, 230, 234, 240)
- ODF has no form for upright text or text box rotation: they keep our `urn:pulseoffice:shape-text` extension; the
  270-degree flow is now written as the extension writing mode `bt-lr` beside `tb-rl`, not yet opened in another
  application. Shapes still also write `style:text-rotation-angle`, which ODF defines only for cells, beside the
  standard `draw:text-rotate-angle`; its sign has not been checked against another application. (214, 227)
- Connector glue output (`p:cxnSp`, `draw:connector`, the automatic-end extension) has not been opened in PowerPoint,
  Excel or the reference suite here. (213, 214)
- Deck's Connector Ends dialog (shared `ConnectorSitesDialog`) has not been seen live; it is now also in the slide
  object context menu. (225, 227, 231)
- The slide drag indicator and threshold in filmstrip and sorter, outline cut and paste identity, and the Rename/Remove
  Empty Section Here commands, have not been seen in the running app. (245, 249)
- The last-block outline cut widens the selection to the line break before it from `CuttingToClipboardEvent`; it
  relies on the text box copying the selection before raising the event and deleting it after. Not seen in the
  running app. (253)
- The leading unsectioned slides are written to PPTX in a "Default Section" with a fixed identifier that reads back
  as no section. ODP empty sections are `urn:pulseoffice:presentation-section` elements inside `draw:page`. None of
  this has been opened in PowerPoint or the reference suite here. (229, 231)
- "Number slides from" 0 is written to ODP as our extension attribute and as `text:page-adjust="-1"` on every slide
  number field (also read back alone); not opened in another application. (231, 234)
- Deck (329, 332): keyboard resizing, the master picker and name box, the Insert Slides from File formatting prompt,
  the slide clipboard (sorter and filmstrip, Ctrl and Shift clicks, the selected-slide highlight, Paste Special's
  "Keep source formatting") and the object nudge commands have not been seen in the running app. (329, 332)
- Done 2026-12-19 (queue block X3a): a shared floating paste-options button (`PasteOptionsOffer`, `PasteOptionsButton`,
  `OfferingPaste`) appears at the bottom right of the document area after a paste in Folio and Deck (every exchange form
  the clipboard offers) and Ledger (keep source, formulas, values, formatting, transpose, no formatting); Ctrl alone
  opens it, Esc or any other edit dismisses it; choosing undoes the paste step and pastes again. Left from (332, 336):
  it sits at the document corner, not beside the pasted content. Shift+Up/Down
  extension and group drag (336) not tried live. (332, 336)
- Deck (332): the slide selection is highlighted with the `Pressed` token; not checked in high contrast. (332)
- Deck (332): PPTX layout names written by other applications for standard layouts are now kept and shown instead of
  the localized standard name; a file whose standard layouts carry an English PowerPoint name shows that English name
  in another interface language, as PowerPoint does. Not verified against PowerPoint itself. (332)

- Done 2026-12-19 (block X1): the shortcut editor exports and imports customizations as a JSON file (`ShortcutFile`, Export… and Import… in the footer; imported bindings land in the draft and are kept with Apply).
- Done 2026-12-19 (block X1): stale: Replace is already Ctrl+H on Windows and Linux with a macOS variant (`CommandDefinition.MacGesture`, `IDefaultGestureChoice`).
- Shortcuts (337): Ledger binds Ctrl+Plus and Ctrl+Minus to zoom, where Excel and the reference suite insert and delete
  cells; Ctrl+Shift+A sorts ascending, which Excel uses for argument names. Minor, needs a user decision on defaults. (337)
- Done 2026-12-19 (block X1): Deck Ctrl+M new slide (Cmd+Shift+N on macOS); Folio Ctrl+Space clear character format (Control+Space on macOS), Ctrl+= subscript, Ctrl+Shift+= superscript (Folio zoom leaves Ctrl+Plus/Minus for Ctrl+wheel and the status bar, as the Ledger decision did), Ctrl+] and Ctrl+[ font size; Ledger Ctrl+5 strikethrough, Ctrl+9 hide rows, a new AutoSum command on Alt+= (Cmd+Shift+T on macOS; `SheetAutoSum`), Ctrl+Shift+4 and Ctrl+Shift+5 currency and percent (Control+Shift on macOS, where Cmd+Shift+4/5 are reserved). No view key map held them.
- Done 2026-12-19 (block X1): a command whose factory gesture is a plain key (the nudges) accepts plain keys by key capture.
- Shortcuts (337): the rebound object nudges and Ctrl+N have not been tried in the running app. (337)

## Charts
- Per-point formats (`c:dPt`, `chart:data-point`) have not been opened in Excel or the reference suite. (318)
- Best fit data labels avoid earlier labels and the plot marks with a greedy pass (no global search); ODS writes them
  as `chart:label-position="avoid-overlap"`, not opened in another application. (323, 327, 333)
- Pie of pie split settings (XLSX `c:splitType`/`c:splitPos`/`c:custSplit`/`c:secondPieSize`, ODS our extension
  attributes) and XLSX open-high-low-close tick markers have not been opened in Excel or the reference suite. (327)
- The native chartex part written for treemap, sunburst, histogram, Pareto, box plot, waterfall and funnel (behind
  `mc:AlternateContent Requires="cx1"`/`"cx2"`) has not been opened in Excel. (328, 330, 334)
- Done 2026-12-19 (queue block L4): the chart format panel has a Statistics section (`ChartStatisticalEditor`, shared)
  for binning, quartile method, mean and outlier visibility, subtotals and parent labels. (334)
- Done 2026-12-19 (queue block L4): style parts are read from a chartex part and written to it as well. (334)
- Done 2026-12-19 (queue block L4): the chartex category dimension written from inline data carries every level. (334)
- Done 2026-12-19 (queue block L4): treemap labels wrap inside their tile; the overlapping parent label sits at the top left. (334)
- Exclusive quartiles clamp for very small samples; Excel's drawing of such boxes not checked. (334)
- Pivot chart links (XLSX `c:pivotSource` with the `[]` name form and multi-area `multiLvlStrRef` formulas; ODS
  the vendor extension attribute `data-pilot-source`) have not been opened in other applications; ODS pivot charts carry only leaf category
  labels for other readers. (182, 190, 195)
- Pivot chart categories keep the one-column `c:multiLvlStrRef` with the full multi-level cache (round 209 research:
  applications rebuild a chart linked by `c:pivotSource` from the pivot table, not from the category formula, and no
  cell range of a compact pivot holds the outer labels beside the leaves). Not yet opened in Excel to confirm the cached
  levels are kept until the first refresh. (195, 199, 209)
- Inline chart category levels are now native ODF label columns before the leaf column; other applications have not
  opened such a chart here. (199)

## Folio
- DOCX still loses line number restarts that no body section can carry: inside tables, frames, notes and comments, on a
  paragraph that defers a page style change, and any restart when numbering restarts on every page (DOCX248). A restart
  on the first paragraph is now the first section's starting number (235). Not yet opened in Word. (204, 209, 212)
- Folio notes (232, 250): a page style run starts only at a top-level paragraph with a page style (not at a table); Word
  has one footnote separator per document, so a page style's own line is declared (DOCX273). Continuation notices are
  selectable read-only text taken in by drags, Shift+click and Select All (260); copying body text copies the body
  only, as in Word (265). None of this has been opened in Word or the reference suite. (250, 254, 260, 265)
- RTF has no Hiragana list numbering (the `\levelnfc` codes 12, 13, 20 and 21 are all Katakana): Hiragana lists are
  written with Katakana numbers (RTF007). (199, 209)
- Folio object positions (235): vertical inside/outside alignment (Word only) is laid out as top/bottom and written to
  ODT as top/bottom; the vertical top-margin relation is written to ODT as `page` plus our own `pt:vertical-rel`, so
  other applications measure a top-margin offset from the page edge correctly but align within the whole page; the
  alignment relative to a paragraph now settles on the wrapped height in up to four passes (246) and, for a paragraph
  broken across pages, on its last line on the anchor page (250). Not opened in Word.
- Folio objects (251, 254, 260): bottom-margin and vertical outside-margin offsets are written to ODT from the page top
  (`page` relation, offset plus page height less bottom margin, our offset kept in `pt:y`), using the initial page
  style, so an object in a section with another page size gets an approximate native offset in other applications;
  inside and outside relations are native only for odd pages (even pages mirror in Word but not in the ODT form);
  aligned (not offset) objects in the bottom, inside or outside margin still align within the whole page in other
  applications. Allow-overlap goes to ODT only as our attribute. Not opened in Word or the reference suite. (254, 260)

- Folio TOC (259): `\t` is written with commas; not checked in Word under a semicolon list separator. (259)
- Folio tables (271): border conflicts between two explicit sides follow the ECMA weight rule, not compared with Word;
  automatic width with nested percent tables and percent `tcW` not compared with Word. (271)
- Folio tables (271): the TOC "Add a style" field and the table style editor have not been seen live. (271)
- Folio tables (279): corner-cell formats go to ODT only as our `pt:table-region` (ODF 1.3 templates have no corner
  parts). (279)
- Folio tables (285): DOCX has no "no font" or "no size" in a conditional format, so a cleared region font or size in a
  derived style is not written to DOCX and Word shows the parent's value. (285)
- Folio tables (285): template part paragraph styles not yet opened in another ODF application. (285)
- Folio tables (279): the native table templates have not been opened in another ODF application; the new editor
  fields (italic, font, size, line) not seen live. (279)
- Folio tables (275): percent `tcW` without a grid is resolved against a nominal 6.5 in text width; the layout scales
  the result to the page, but the proportions are not compared with Word. (275)
- Folio tables (275): the new style editor tabs (total row, columns, corners) and "no colour" in derived styles have
  not been seen live. (275)

- Folio mail merge (291, 296): the DOCX `w:mailMerge` source (ODBC `DSN=` connect string, `w:query`, connection id
  and recipient selection in reserved document variables) has not been opened in Word; the wizard steps (records,
  recipients with and/or conditions and sorting, output) have not been seen live. (291, 296)
- Folio mail merge (305): the key column for excluded recipients is offered only when every record has a distinct,
  non-empty value; without one the record hash remains, with its limits (edited records forgotten, identical records
  excluded together). The new key chooser has not been seen live. (305)
- Folio fields (291, 296, 301): none of the round 289, 291, 296 and 301 field changes opened in Word or the reference
  suite. Word has no quarter or week-of-year date picture: since round 305 the DOCX picture quotes them (Word shows
  the letters) and `w:fldData` carries our picture; not opened in Word, and a MERGEFIELD date picture with `Q` or `W`
  still has no field data. The ODF page field rule (`style:num-format="1"`
  forces Arabic, absent follows the page style, as ODF 1.3 says) still needs a look at real producers' files. (289,
  291, 296, 301)
- Folio headers (305, 308): ODF has no section fields: `SECTIONPAGES` is written as `text:page-count` with our marker
  (other readers show the document page count) and `SECTION` as our own element (other readers show its stored text).
  Done 2026-12-19 (queue block F2): the insert commands exist (Insert > Field), every DOCX continuous section is now
  kept as a body section (so it counts and round-trips), and a page-number restart within one page style starts a new
  section for SECTION and SECTIONPAGES. Still open: a section starting mid-page counts from the next page. (305, 308)
- Folio styles (308): built-in Word style names are now written as built-in with Word's `w:uiPriority` and
  `w:qFormat`; not checked in Word's gallery. A model style whose name differs from Word's only in case (for example
  "Header") is treated as built-in while keeping its own spelling. (308)
- Folio lists (315): ODF has no native restart level for list levels (researched in ODF 1.3 list level styles and
  `text:list` attributes); our `pt:restart-after` stays, so other applications restart after any higher level. (313, 315)
- Folio columns (320, 325): the ODT next-column start writes `fo:break-before="column"` on the section's first paragraph,
  leading table or nested section's first paragraph; not opened in other applications. Page columns marked to balance
  before a section not opened in Word. (320, 325)
- Folio find and replace (331, 336): replacing a `^b` at a `SectionBlock` boundary now dissolves the section (336),
  not compared live with Word; a match inside a comment is marked in the comment
  balloon while the anchor is selected; since 2026-12-19 (queue block F4) a double click on a margin balloon edits its text in place. (326, 331)
- Find panel (326, 331): the panel, Folio, Ledger and Deck highlights, the comment balloon marks and the dialog's
  format expander have not been tried in the running app. (326, 331)
- Folio pages (320): the blank page before a right or left page style keeps the previous style (Word places it at the
  end of the previous section, the reference suite likewise); not compared live in Word. (315, 320)

- Images (282): a watermark tone with extra brightness or contrast is written to DrawingML as one combined `a:lum`
  and reads back as a standard tone with the same look. (282)
- Images (282): the picture corrections panel has not been seen live; Word and PowerPoint have not opened our
  `a:biLevel` and washout pictures. (282)
- Images (287): the aspect ratio lock flags (`picLocks`, `spLocks`, `graphicFrameLocks`) have not been opened in Word,
  PowerPoint or Excel. (287)
- Images (287): compressing all pictures and the Size dialog lock checkbox are tested at service and format level, not
  through a headless walk of the three modules' commands. (287)

- Folio rendering of the complex DOCX/ODT report (after the footnote citation and ODT header height fixes): the DOCX
  path draws the text of a vertically merged first-column cell outside the table's left edge (R1 at 55 pt with the
  table at 72 pt); ODT tables start at 72.25 pt and their rows sit about 1 pt lower than DOCX; a landscape ODT page
  reports two column areas though it is single-column; legal-article list labels are drawn glued to their text
  ("Art. 1Definizioni") in both formats (left 2026-12-19: the report file is not in the repository; both readers map the
  label suffix and the layout always advances a tab-followed label to the next stop, so the cause needs that file); dynamic-spacing ODT header split: done in block F3 (2026-12-19), `HeaderFooterContent.DynamicSpacing`; DOCX carries it in the `urn:pulseoffice:page-styles` custom XML part (`ps:dynamicSpacing`, block F5). (Folio render diff)

- Done 2026-12-20 (queue block X5): agent/macro API completion. Rechecked: macro smoke tests already cover every
  family in JavaScript and Python (Ledger's twelve, Folio's doc/app/files, Deck), the form control editors
  (`objects.AddControl`, `SetControl*`), pivot editing (calculated fields, layout, totals, sorting, filters), Deck masters,
  layouts and table structure, and Deck image, chart and media insertion were already in the catalog. Added the missing
  image insertion from a file for Ledger (`objects.InsertImage(path, anchor)`) and Folio (`doc.InsertImage(path)`),
  both behind the files level like Deck's, through the shared `IScriptInsertableFiles` (Scripting) that Deck now uses too.
  Ledger also embeds audio and video (`objects.InsertMedia(path, anchor)`), and Folio embeds media and charts built
  from csv files (`doc.InsertMedia(path)`, `doc.InsertChart(path, kind)`) through the shared `IDelimitedChartData` (Charts),
  which Deck's `InsertChart` now uses too.

## Shell and formats
- Round 341 (code): `SlideView` (1334 lines) and `RtfReadSession` (1088) are single types over the 800-line ceiling,
  declared exceptions "to split" since 2026-10: split `SlideView`'s object gestures into a component shared with Ledger and
  Folio, and `RtfReadSession` by control-word groups.
- The Windows path of the private file spool has not run on a real Windows. (192)
- Shell (314): the notification history is application-wide by decision. (314)
- Shell (322): the per-window module contexts are covered by headless two-window tests; the switch between windows has
  not been tried in the running app on the three systems. (322)
- Shell (329): module context slots are now per tab (window and view); the tab switch was covered headless only, not
  tried in the running app. (329)
- Shell (321): activating a window re-claims the module context and keeps a torn-off window's maximized state, but the
  multi-window context switch has not been tried in the running app. (321)
- Shell (310): multi-window behaviour (tab drops on a scrolled strip, side panel, status, placement) not yet tried in
  the running app on the three systems, nor the native macOS menu with two windows. (310)
- Shell (303): the keyboard tab move (Ctrl+Shift+PageUp/PageDown) takes the gesture Ledger would use to select sheet
  groups; Ledger has no sheet group selection yet, revisit when it gets one. (303)
- Tagged PDF: no PDF/UA identifier is written; the output has not been run through a PDF/UA checker, which is the
  condition for writing it. (239, 243)
- Tagged PDF: Deck text boxes and shape text (columns and rotated shapes included since 268) are tagged by the painted
  line boxes; not checked with a PDF/UA checker. (243, 247, 260, 265, 268)

- Done 2026-12-19 (queue block F5): vertical text in a Folio shape is laid out turned (`TurnedBox`, line length from the shape height) and "resize shape" grows its width. Shape autofit (276): the stored size settles only when an editor lays the document out (a headless conversion keeps the saved
  size). (276)
- Shape autofit has not been opened in PowerPoint or the reference suite; ODP writes both `draw:fit-to-size` and
  `style:shrink-to-fit`. (268)
- Shape text keys (272): Tab, Shift+Tab, Enter and Backspace are walked through the live shared editor in a headless
  test; not yet tried in the running app. (268, 272, 276)
- PDF form fields: not yet opened in an external PDF viewer. (244)
- PDF form fields: a widget drawn with an embedded subset holds only the glyphs printed; a viewer that regenerates the
  appearance after the user types new characters may lack them. Not opened in an external viewer. (254)

## Ledger
- Round 358 (open): in the macro editor a long single line was reported to show its horizontal scroll bar in the middle
  of the editor area instead of at its bottom edge; not reproduced from the screenshot, to check live.
- Direct tests (2026-11-28): the XLSX pivot written by the converter stores `location ref="A3:F8"` for a table whose
  cells start at A1, so GETPIVOTDATA references above the stored location. Since 2026-12-19 the lookup also takes a
  reference in the filter rows above a pivot (as many rows as it has filter fields, plus one) on a sheet with several
  pivots, besides the sheet's only pivot. Left: a shift without filter fields on a sheet with several pivots; it needs
  the battery file to see what the converter wrote (correcting the location from the cells would be a guess).
- Closed 2026-12-19 (block L1, user decision): sheet zoom and grid lines stay view state, outside the undo history and
  without marking the document modified; the code already behaved so.
- Object names: Ledger objects take their name from `draw:name`/`cNvPr name` when it does not look generated, and the
  name is written as the visible name when unique on the sheet; the rename command, macros and the agent were not
  rechecked live with names read from foreign files.
- `ReaderCapsRound14Tests.Molte_tabelle_DOCX_larghe_...` runs out of memory under the runner's recorded-peak cap
  (1–1.2 GB) and passes with 3 GB: the recorded peak in the test cache is too low for it. Left (2026-12-19): the test
  must read past the 2,000,000-cell document cap, so its memory is inherent; the runner records a killed chunk's cap as
  its peak and gives it 1.5 times as much on the next run, so the cache corrects itself after one failure.
- Closed 2026-12-19 (block L1): find and replace substitutes in the displayed text and reads the result back in the
  spreadsheet locale (thousands separators and currency accepted); highlights honour the selection scope, are drawn in
  frozen panes, and their cache also follows row and column style changes and new styles. Left by choice: text in drawn
  shapes is not searched, as in Excel's Find (shapes are not part of the cell search scope).
- Sparklines (335): Edit Group rewrites a group as one block laid out from the bounding ranges of its data and cells. (335)
- Closed 2026-12-19 (block L5): a sparkline whose source rows or sheet are deleted stays with a broken source
  (`Sparkline.Broken`), draws nothing and crosses XLSX (`xm:f` `#REF!`) and ODS (`calcext:data-range` `#REF!`).
- Sparkline options (markers, axis, empty cells, hidden data, custom bounds, date axis, foreign sources) not yet opened
  in Excel or the reference suite; the ODS date range is our own attribute. (333)
- Conditional formatting paste with Transpose turns relative references by swapping their row and column offsets from
  the rule anchor; references with mixed absolute parts are only shifted. To compare with Excel and the reference
  suite (299, 304).
- XLSX validation lists on the very hidden helper sheet not yet opened in Excel or the reference suite (316).
- Validation alert modal and input message note box not yet seen in the running app (312).
- The shared input help note in Folio not yet seen live (316).
- Grouped icon gallery of the conditional rule editor and the invalid data circles not yet seen in the running app (309).
- Top/bottom percent count now rounds down with a minimum of one item; to confirm against real Excel (294).
- ODS conditional format extras (stop if true, reversed icons, deviations, bar borders and direction) live in the `urn:pulseoffice:spreadsheet` extension: other applications ignore them; the ODF020/040/102/086/087 notices remain (294).
- Sorted validation lists: XLSX has no sort setting; typed entries are written sorted, entries from cells keep cell
  order in Excel (declared XLSX244). Not opened in Excel or the reference suite. (253)
- Remove duplicates now compares shown text, so the text "1" and the number 1 shown as "1" are duplicates; Excel's
  behaviour for that mixed case has not been checked in Excel. (253)

- The relative-period list of the AutoFilter menu has not been seen in the running app nor walked with the keyboard.
  (216)
- The chart editor's table column picker and the missing-table placeholder and status warning (also announced when a
  workbook opens) have not been seen in the running app. (220, 245)
- XLSX table-reference rule forms with equal range and flat formula are matched by their rank in priority order (241);
  a reordering that changes their relative priority can still swap them. Not opened in Excel. (236, 241)
- Round 236 (Ledger tips and notes), open: the "edit objects and notes" permission rides on our own ODS attribute,
  which other ODF applications ignore (they keep objects locked); Folio's exact character hit skips rotated text frames; none of this was
  built, run or opened in Excel, Word, PowerPoint or the reference suite. (236)

- Rounds 261, 264 and 266 (Ledger pivots) closed 2026-12-21 (queue block PIVOT): slicers and timelines, groups of groups,
  several date levels, collapsed items, ungrouped dates with their number format, "Months" without years, hidden items of a
  grouped field (XLSX030 no longer covers them). Left: **nothing of this has been opened in Excel** (slicer and timeline
  parts, `fieldGroup` chains, `rowItems`/`colItems`, the x14 show-as extension, the `numFmtId` of data fields). (261, 264, 266)
- Closed 2026-12-19 (block L5): display, print, export and pivot grouping follow the epoch of the cell's own workbook
  (`NumberFormatCatalog.DateEpoch` kept by `Workbook.Calculation`, `CellPresenter` and `PivotEngine` enter it). Round 267
  remainder: nothing was opened in Excel or the reference suite.
- Round 270 (date epoch), open: 1904 date filters, dynamic filters and pivot date caches not yet opened in Excel. (270)
- Round 280 (Ledger formula entry), open: the AutoComplete list and tip popups were not seen live; their placement
  near the screen edge is unchecked. (280, 284)
- Round 284 (Ledger formula entry), open: localized German and French argument names not compared one by one with
  Excel's. (284)
- Round 267 (Ledger pivots), open: ODS hidden members and named base items carry item names, so a text item that reads
  as a number or boolean ("5", "TRUE") cannot be told from the number or boolean there (the reference suite conflates
  them too); hidden members named "TRUE" or "5" are read as hiding both. GETPIVOTDATA canonicalises filter-field items
  through the reduced table (checked in queue block L2); percentOfParentCol, next and named base items not opened in
  Excel. (267)

## Accessibility
- Accessible names were verified by source scan only; no screen reader (VoiceOver, Narrator, Orca) has been run over
  the ribbon, dialogs or panels, nor over the new polite live region of the status bar. (201, 203)
- Key tips: on Windows and Linux the in-window menu bar is closed when the tips open, because Avalonia's access-key
  handler opens it on the same Alt release; check live that the two never flicker together. Third-level tips cover the
  ribbon's own popovers (menus, galleries, split-button lists, collapsed and overflow groups) but not combo box
  drop-downs, the font family list, the submenus of the title-bar menus, or a popover opened outside the ribbon; badges
  outside the ribbon sit in the adorner layer, which was not checked live inside separate popup windows. (208, 211)
- Settings written by another running instance are reloaded through a file watcher; this was not run with two live
  instances, and whether an open settings dialog refreshes its editors on such a change was not checked. (225)
- The high-contrast theme has not been seen live. Colour literals in interface code are frozen at their round 225
  counts by `Round225HardCodedColourTests`; the remaining ones (document paper, previews of document content, shape
  shades) were not each reviewed for high contrast. Done 2026-12-19 (queue block X4): "Same as system" follows the
  system contrast preference (`PlatformColorValues.ContrastPreference`); not seen live. The cell edit is translated to the new formula separators on a language switch only for
  formulas; plain entries keep the text as typed. Not run live. (220)

## Direct-test coverage (2026-11-28)
- Done 2026-12-20 (queue block X5): Ledger XLSX writes and reads embedded packaged objects (sounds, files) as
  SpreadsheetML OLE objects (`oleObjects/oleObject` with `objectPr` anchor and replacement picture, a VML picture
  shape, data in an embedded object or package part), as DOCX and PPTX already do; XLSX246 now covers only linked ones.
- Ledger LEN counts code points (as the reference suite does in ODS); Excel counts UTF-16 units, so emoji give other
  values in XLSX files computed by Excel. Decide whether XLSX workbooks should follow Excel (2026-11-29).
- Done 2026-12-20 (queue block X5): XLSX shared-workbook revisions are read (`XlsxRevisionReader`: `revisionHeaders` and
  each header's revision log, cell changes `rcc` with old and new values and formulas, author and date from the header,
  `trackRevisions` as recording). Written since 2026-12-21 (queue block XLSXREV).
- Done 2026-12-20 (queue block X5): the Ledger generator writes freeform polygons, fontwork and numbered lists in shape
  text in both formats, a dimension line in ODS (XLSX has no dimension-line object; ours is a private extension no
  independent producer writes) and a pivot chart linked to the pivot table (ODS, and XLSX through its conversion).
  QR codes (stored as vector pictures), the field commands (they write cell values or formulas) and hyphenation (a
  dialog) are not file-based. Not run yet: direct tests are started only by the user.
- Closed 2026-12-20 (queue block L6): XLSX calculated pivot fields are mapped natively (a `cacheField` with `formula` and
  `databaseField="0"` after the source and grouping fields, its `pivotField`, and data fields pointing at it; read back
  into `PivotField.Formula`, unused ones too); XLSX247 is gone. ODF data pilots have no calculated fields (ODF 1.3 and the
  reference suite's own extensions have none), so ODS keeps them in our `pulsepivot:calculated-field` elements (name,
  formula, orientation, function, value position, caption, number format) that other applications ignore; ODF028 is now
  an Info. The generator patches one into the converted XLSX pivot (probe `ledger.pivot.calculated`, XLSX only).
- Closed 2026-12-20 (queue block L6): Ledger view options are model state (`Worksheet.ShowFormulas`, `ShowHeaders`,
  `Workbook.ShowSheetTabs`) saved in XLSX (`sheetView showFormulas`/`showRowColHeaders`, `workbookView showSheetTabs`) and
  ODS view settings (`HasSheetTabs`, `HasColumnRowHeaders` at view level as the reference suite stores them, plus
  per-sheet `HasColumnRowHeaders` and our `ShowFormulas`); generator category `view-settings` with probes. Zero values
  and outline symbols are not offered by Ledger, so there is nothing to save.
- Closed 2026-12-20 (queue block X5, stale): the Deck generator already writes slide and master backgrounds (category
  backgrounds), media trim, loop, fades and video, kiosk mode, pen colour and footer dates (category media-show), with
  their probes; Folio and Deck macros and Folio field and bookmark protection stay ODF only (declared losses).

## From the Windows 11 VM re-test (2026-12-03)

- Non-ReadyToRun first start on Windows takes about 2 minutes in JIT inside `ServiceConfiguration.Register` (the released ReadyToRun build is fine after Defender's first scan); consider lazy registration.

## From the Windows realistic run (2026-12-07, 0.15.1)

Totals: 19 pass, 13 fail (3 partial), 7 skipped (one monitor, no printer, UAC, Windows key). Scenario ids refer to
[realistic-scenarios.md](realistic-scenarios.md).

- F2: `ledger_sheet_AddChart` on a signed workbook returned an empty result with no chart; `AddChart` now fails with a clear error when no workbook is active, but the signed-workbook case was not reproduced: confirm it on the next run.

## From the Linux realistic run (2026-12-07, 0.15.1 AppImage)

Virtual display, throwaway home. Reproduced from the Windows run: table merge exception (on Linux the UI stops
repainting and needs a kill), table under a wrapped picture, bullets vanishing beside a picture, quick sort without
header detection, Ctrl+Home with a frozen row, stale file-name field (here the old name after "save as" DOCX). Not
reproduced: hidden Print button, missing dictionaries, dark-theme pasted table. Not run yet: A3, C6, C7, E1, D3, GL3.


## Requested features (user, 2026-12-07)

- "Work sessions": a new concept the user wants to introduce after the splash screen. Not designed yet: to be discussed with the user before any work starts.

## From the GUI battery, S1.2 on Windows (2026-12-08)

- Caption-button tooltips stay light yellow in dark theme. Our own `ToolTip` style already follows the palette
  (`PulseSurfaceOverlay`), so the yellow tip is most likely the system tooltip Windows shows for the non-client
  minimize/maximize/close hit areas the buttons declare (snap layouts). Confirm on Windows; if so, decide whether to
  drop our duplicate tip or accept the system one.
- Recheck on Windows: the dark-theme hover of the caption buttons (now the stronger pressed tint) and Esc leaving full
  screen with focus in each module's document (a view that marks Esc handled even with nothing to cancel keeps full screen).

## From the GUI battery, S1.3 and S2.1 on Windows (2026-12-08)
- After Ctrl+Alt+PageUp the File menu item stays highlighted as if the menu bar had been activated by Alt. Not fixed:
  the highlight comes from the framework's access-key handling of the Alt key around a handled shortcut, and it cannot
  be reproduced or checked without a live Windows run (no uiprobe in the fix round).
- Done 2026-12-19 (queue block X3a): `DialogOptions.Accent` scopes the accent brushes to the dialog frame
  (`IAccentService.SetModule` on the frame, released on close). The open-password and OpenPGP key prompts take the
  module of the document being opened (also on recovery); the template gallery takes the filtered module, or the
  neutral shell accent when it shows all modules.
- Ctrl+Tab cycling, the read-only and template title markers, the recents icons, the always-folded File > New and
  remote submenus, menu check marks and the template category field need a recheck on Windows.

## From the GUI battery, S2.2 and S2.3 on Windows (2026-12-08)
- Done 2026-12-21 (W22C, Windows recheck passed): Export Directly as PDF gives as many pages as the screen shows (checked with another
  document: the battery did not name its file).
- Windows recheck needed for code that cannot run here: MAPI mail (`MAPISendMail` entry point, the "no mail client"
  message for MAPI codes 2, 3 and 26), WIA scanning (device check before the scan, plain PowerShell errors), and the
  Ctrl+Q shortcut of Exit.

## From the GUI battery, S2.4 on Windows (2026-12-08)
- Macro signature after reopening: the dialog now says "The macros are signed by … on …", but the battery saw no
  signer after reopening. Not investigated further in the fix round: check, per format, that the macro signature is
  written and read back (ODF carries it; check DOCX and PPTX) with the battery's file.
- Done 2026-12-19 (queue block X3a): date custom properties have a calendar button beside the value
  (`CustomPropertiesField.DateKind`), which writes the picked date in the interface culture; typing still works.
- Closed 2026-12-19 (queue block X4): ODT, ODS and ODP keep the signature (ODT test added); DOCX, XLSX and PPTX do not store JavaScript or Python macros at all and declare it (DOCX004, XLSX011/012, PPTX016), so a signer cannot come back from them.
- Custom date properties: typed dates are parsed with the interface locale and refused when not a date; a date picker
  in the custom-properties grid is not there yet (shared `CustomPropertiesField` change).
- Done 2026-12-21 (W22C, Windows recheck passed): "Remove the protection" is offered only on a protected file, hides the password rows,
  confirms in a toast and saves the file unencrypted.
- Macros have no save API, so only agent saves skip the keep-format prompt; if a macro save is added, run it under the
  same unattended scope.
- Done 2026-12-21 (W22C, Windows recheck passed): Properties statistics per module, signature certificate details, password row only for
  file certificates, PDF signing notification with Open, version delete confirmation.


## From the GUI battery, S3.1 on Windows (2026-12-08)
- Done 2026-12-18 (build-b): tracked-change markup is a print option. Done 2026-12-19 (queue block X4): "Print hidden text" (offered when the body has hidden text) prints a copy with the hidden runs shown.
- Done 2026-12-19 (queue block D3): Deck outline printing: `DeckExportLayout.Outline` and `DeckOutlinePrintable` (numbered titles, body levels, flowing pages, PDF headings) in print and PDF export.
- Done 2026-12-21 (queue block PRINT): printer properties button and printer options (two-sided, colour, tray, quality) in the print
  surface, from the driver on Windows and from CUPS on Linux and macOS. Left: see "Leftovers of block PRINT".
- Done 2026-12-21 (W22C, Windows recheck passed): the new layout choice in the print dialog (Ledger all sheets / active sheet / selection; Deck
  slides / notes / handouts, include hidden slides).
- Done 2026-12-21 (W22C, Windows recheck passed): (S3.2) per-field mismatch messages in PDF export security, dimmed disabled fields in the
  dark theme; comment replies are written as threaded annotations (no viewer with a thread list was on the machine).

## From the GUI battery, S4.1 on Windows (2026-12-08)
- Done 2026-12-21: interface density (Compact / Comfortable / Touch) is back in Settings > Appearance and applies live
  (CLAUDE.md, decision 38; worklog "Queue block density").
- Done 2026-12-21 (W22C, Windows recheck passed): default format Office Open XML (new documents offered as docx/xlsx/pptx, no keep-format prompt for
  Office files), logging detail applied at start and live without restart.

## From the GUI battery, S4.2 on Windows (2026-12-08)
- Done 2026-12-21 (W22C, Windows recheck passed): ribbon collapse (Ctrl+F1, double-click on a tab, chevron, View menu, overlay closing after a
  command, state kept across restarts); status bar and sidebar check marks; sidebar tab accent after a module switch;
  "Same as system" following a live Windows light/dark switch.
- Done 2026-12-19 (block X1): `CompositionTests` now requires every module command that shares its name with a checked toggle in another module to carry a checked state (object alignment in Deck excepted: an action, not a toggle); it found and fixed Deck double underline, overline, shadow, outline, small caps, numbering and the Ledger drawing tools and point editing.

## From the GUI battery, S4.3 on Windows (2026-12-08)
- `SheetGridView`, `LedgerChartCommands` and `LedgerChartEditSources` keep `SystemSpreadsheetLocale` fallbacks for
  test construction only (about twenty tests build them bare); `LedgerView` no longer falls back (2026-12-19).
- Ledger error values stay canonical English (`#VALUE!`) in every language, by decision: there is no display
  localization of errors, and files keep the canonical form.
- Placeholders of an existing deck keep the language they were created in: they are document content (no change).
- Done 2026-12-21 (W22C, Windows recheck passed): formula bar and F2 show 1.5 under an English interface on an Italian system and Enter keeps a
  number; Deck transition pane after a language switch made while another document was shown; Print "Order on the
  sheet" on its own row; Animation dialog available on a slide without animations; French "Paramètres" in the menu.

## From the GUI battery, S5.1 on Windows (2026-12-08)

- Done 2026-12-19 (block X1): stale, Ctrl+H is Replace on Windows and Linux.
- Done 2026-12-21 (W22C, Windows recheck passed): Ledger Ctrl+A (region, then sheet), palette greyed entries with reason, Italian synonyms
  ("neretto"), Find panel buttons wrapping in German, key tips under the menu bar and document tabs no longer clipped,
  Deck Layout gallery key tip clear of the group label.

## From the GUI battery, S5.2 and S5.3 on Windows (2026-12-08)

- Done 2026-12-19 (queue block X3a): Undo and Redo sit in a new first Home group of the three modules as split
  buttons (`HistoryListSpec`, `HistoryListSlot`): the arrow lists the steps, most recent first, hovering marks the range
  and its count, a click undoes or redoes that many steps in one go.
- Done 2026-12-19 (queue block X3a): Folio track-changes indicator (click toggles), Ledger right-click choice of
  aggregates on the totals and mode items (average, count, numerical count, minimum, maximum, sum; kept in the
  `ledger.status.aggregates` setting), Deck Notes toggle, and the shared zoom slider with - / + beside the percentage
  in all three modules (100 % in the middle). The Folio language item is block X2's Language button. The Ledger mode indicator refreshes on key and pointer release in the view, not on
  every internal state change.
- Done 2026-12-19 (block X1): audited the Ledger grid and Deck stage key maps: no formatting shortcut bypasses the executor; they hold navigation, Enter/F2 editing, nudges and Delete, which go through guarded operations (`ClearContents` checks protection, Deck deletion checks read-only).
- Done 2026-12-19 (block X1): Deck Ctrl+M is New slide.
- Windows recheck: Ctrl+I then Repeat, Ctrl+O not repeated, Folio read-only message, Zoom Enter after a swatch,
  bookmark name after a restore, the new status items and the History panel.

## From the GUI battery, S6.1 to S6.4 on Windows (2026-12-08)

- Spelling context menu: Folio has Ignore once (that paragraph), Ignore all (the session, shared `ISpellingIgnores`),
  Add to dictionary and up to three AutoCorrect entries (2026-12-19). Done in block X2 (2026-12-19): one shared
  `ISpellingMenu` (UI.Controls) builds the entries for Folio, Ledger (cell under the pointer, in-cell editor, shape text
  editor) and Deck (text box and shape text editors); Ignore once now ignores only that occurrence
  (`ISpellingIgnores.IgnoreOnce`: scope, word and its occurrence index), and Ledger and Deck squiggles honour both
  ignores.
- Dictionaries dialog: Custom words page done in block X2 (2026-12-19): the "My words" page lists, searches, adds and
  removes. Left (minor): bundled dictionaries show their state but no direct licence link (the licences are credited
  in About).
- Macro recorder: Deck direct text edits are not recorded yet. Ledger dates are recorded as numbers.
  Add to dictionary and up to three AutoCorrect entries (2026-12-19). Left: Ledger cell and shape text and Deck text
  have no spelling context menu at all (their squiggles have no menu entry point); that needs a shared menu over the
  text editors, its own round.
- Dictionaries dialog: a Custom words page (list, search, add, remove) over the user dictionary is not built yet.
  Bundled dictionaries show their state but no direct licence link (the licences are credited in About).
- Done 2026-12-19 (queue block X4): Deck text edits are recorded as `deck.SetShapeText` when the edit ends; a Ledger entry that sets a number format (dates, percentages) records `sheet.NumberFormat` after the value.
- Done 2026-12-20 (queue block F6): the macro editor's two-step delete and themed syntax colours are tested (`MacroEditorUnsavedCodeTests`, Presentations.UI.Tests already references the editor).
- Windows recheck: sheet events, Deck Run a macro in the show, recorder (cell entry and the Stop label), the text-box
  menu in Italian, the About links and licence, the bundled dictionary state. The update modal and Skip need a
  throwaway build with `-p:Version=0.0.1`.

## From the GUI battery, S6.5 and F1.1 on Windows (2026-12-08)

- Done 2026-12-19 (queue block F4): Folio forms in run mode: combo boxes drop their item list and text-like fields take
  typing through the shared `IFormControlFieldEditor`, also wired into Ledger and Deck. Recheck on Windows, with Open in Design Mode and Automatic Control Focus on a reopened saved file.
- Paste Special in Folio now lists each formatted flavour the clipboard holds (OpenDocument text, Word text, RTF,
  HTML) beside the native, formatted, unformatted and image modes (2026-12-19). Done 2026-12-19 (queue block X3a): the
  shared choice field takes `Descriptions`, and every Paste Special entry in the three modules has its second line.
- Format > Character in Folio (block F1, 2026-12-19): a Hyperlink tab (address, screen tip; empty address removes the
  link) was added; highlighting and scaling were already there. Character border and rotation (0/90/270) were added to
  the model (`CharacterBorder`, `Rotation`), ODT (`fo:border`/`fo:padding`, `style:text-rotation-angle`) and DOCX
  (`w:bdr`, `w:eastAsianLayout w:vert`; 270 is written as 90, declared DOCX275), with a "Border and rotation" tab.
  Block F1b (2026-12-19): a rotated run keeps its natural advances for drawing, takes the font's height as advance and
  raises its line to the turned length. Left: the dialog preview is still small.
- Outline text is drawn as a ring of ink copies under a fill that now takes the page, paragraph or cell background
  (2026-12-19); a true glyph stroke on screen and a PDF text render mode would be exact.
- Windows recheck: sticky Clone Formatting (double-click on the ribbon brush, Esc), font box first open and
  "cour" + Enter, nested table and Columns Before widths, case command titles, Tools > Forms submenu in Ledger.

## Triage of the GUI battery and UX leftovers (queue-b, 2026-12-19)
Everything from here to the end was triaged. What remains open falls in three kinds: items that say "recheck on
Windows", "verify on Windows", "live check" or name Word, Excel or PowerPoint need a real machine; items marked
"decision" or "needs a decision" wait for the user; the rest are features or redesigns too large for a fix round
(new model state mapped in both formats, new dialogs or tabs, new renderers), each kept as written.

## GUI battery F1.2–F2.2 leftovers (2026-12-08)
- Done 2026-12-19 (queue block X3a): the symbol picker has a font choice that redraws the grid and inserts in that font
  in Folio and Deck. Left: Ledger inserts into cell text, which has no per-run font, so its picker has no font choice;
  recents are kept per session only.
- Done 2026-12-19 (queue block D2): Deck formula objects reopen in the shared formula editor (double click, Edit Formula, and Insert Formula on a selected formula).
- Done 2026-12-19 (queue block X3b): Folio Find and Replace has "Current selection only" (`SearchQuery.Within`, the selection seen before the first find, kept while Find Next moves through matches; starts checked for a multi-paragraph selection) and similarity search (`SearchQuery.Similar`: words or word runs within an edit distance of a quarter of the query length, one to three).
- Paragraph dialog (block F1, 2026-12-19): Outline and list tab done (outline level, list style, restart and start
  number). Done in block F1b: the paragraph area is the shared `ShapeFill` (solid, gradient, hatch, bitmap,
  transparency) edited with the shared fill editor; ODT `draw:fill*` on the paragraph properties, DOCX `w:shd` with
  stripe hatches mapped to shading patterns and the rest declared (DOCX276).
- Done 2026-12-19 (queue block F2): Load Styles check box label already got its room on 2026-12-08 (check glyph
  allowance in the form rows); Field Names (Ctrl+F9) labels of neighbouring short fields now stack in rows instead of
  overlapping.
- Done 2026-12-19 (queue-b): Edit Field date and time format lists drop a format whose sample equals an earlier one in
  the document's language (`ClockFieldOptions`); such a stored format shows as a custom code.
- Done 2026-12-19 (queue block F2): View > Show > Bars > Status bar starts checked (checked live on Linux); "Pages in
  section" counts a page-number restart as a new section.
- QR and barcode dialog: barcode types, colours, live preview, editing later.
- Done 2026-12-19 (queue block F5): Image insert as link in Folio (`folio.insert.imageLink`) and Ledger (`ledger.image.link`), as Deck already had; the codecs already wrote ODF external `xlink:href` and DOCX/XLSX/PPTX `r:link`.
- Done 2026-12-19 (queue block X3b): gallery collections with the same name show their version (or id); Esc in the gallery search clears it first.
- Windows recheck: block selection on wrapped paragraphs, click right of a short line, page number wizard tiles,
  dialogs no longer re-centring, find panel focus and light-theme button.
- Done 2026-12-19 (queue block F5): Folio connectors in DOCX are `wps:wsp` with `wps:cNvCnPr` and `a:stCxn`/`a:endCxn` naming the glued object's `wp:docPr` id (`DocxConnectorCodec`), routed path as `a:custGeom`; DOCX002 no longer names connectors.
- Done 2026-12-19 (queue block F5): glued connectors placed relative to paragraphs, columns or margins are rerouted too (`ConnectorGlue` moves their offset by the routed shift); only aligned and as-character ones are skipped.
- Done 2026-12-19 (queue block D2): Deck and Ledger hit-test connectors and straight lines by their stroke through the shared `IObjectStrokeHit` (Folio uses it too).
- Windows recheck of F2.3: fontwork editing in the three modules, connector glue and hit test, empty frame boundary.

## GUI battery F2.4 and F3.1 leftovers (2026-12-08)
- Done 2026-12-19 (queue block F2): Hyperlink dialog "New document" kind (Folio creates the empty document through
  the shared `LinkedDocumentCreator<TModel>` in Shell with a per-module `IBlankDocumentModel`; offered in Folio, Ledger cells and objects, and Deck) and an "Open in" frame (`TextRun.HyperlinkFrame`,
  ODF `office:target-frame-name` + `xlink:show`, DOCX `w:tgtFrame`). Visited links: default "Visited internet link"
  style, written as `text:visited-style-name`, and per-view visited state (`FolioVisitedLinks`) drawn in that style's
  colour; applying a theme now creates the link style when a document lacks it. In DOCX the link styles map to Word's
  built-in `Hyperlink` and `FollowedHyperlink`, both ways.
- Done 2026-12-19 (queue block F2): Caption dialog numbering format, separator and chapter number (a chapter field,
  a chapter separator and a sequence restarting per chapter: `FieldDetail.RestartLevel`, ODF `pt:restart-level`, DOCX
  `SEQ \s n`; Word's `STYLEREF n \s` reads as a chapter number).
- Page setup (block F1, 2026-12-19): Layout and the margins in the preview were already done; a Footnote tab edits the
  separator (length, thickness, space above and below; both formats already carry it); the preview draws the
  watermark's angle, colour and transparency. Done in block F1b: footnote area maximum height (`style:footnote-max-height`,
  DOCX277 declared) and a Text grid tab (`style:layout-grid-*`, DOCX `w:docGrid`, DOCX278 for what Word lacks; lines
  snap to the grid pitch).
- Page setup Columns tab: verify on Windows that widths, spacing and separator show (it uses the shared column layout
  editor of the section dialog; they appear with two or more columns).
- Borders and background swatch grid and the watermark colour popup: checked live on Linux in block F1b (2026-12-19);
  the page background swatch grid shows all twelve columns, the paragraph area now uses the full fill editor, and a
  swatch click in the watermark colour popup applies the colour and updates the preview. Closed.
- Sections dialog: the checkboxes line up in one column (checked live in block F1b, closed). Section indents done in block F1b (model, ODT `fo:margin-left/right` on the
  section style, DOCX in PulseOffice's block-properties part with DOCX279, narrower columns in layout, dialog fields).
- Hyphenation: done in block X2 (2026-12-19): patterns for the five languages ship in `dictionaries/hyphenation`
  with licences and NOTICE (CLAUDE.md decision 33).
- Insert Section with a collapsed caret once did nothing (page-setup-001): not reproduced from the code path, recheck.
- Navigator: Enter and double-click on a bookmark place the caret and scroll (single click only selects); recheck on
  Windows whether focus should move to the document.
- Windows recheck of F2.4/F3.1: bookmarks dialog and navigator menu, link context menu, Ctrl+click on text links, link
  style, column line numbers.

## GUI battery F3.2 leftovers (2026-12-08)
- Done in block F3 (2026-12-19): Insert page number goes into the header/footer variant (first, even, default) of the caret's page.
- Stale, closed in block F3 (2026-12-19): the DOCX reader already gives even pages a blank header (`DocxEvenHeaderAndFontTraitsTests`).
- Done 2026-12-20 (queue block F6): Title Page is now ribbon options, already covered by `FolioTitlePageUndoTests` and `FolioRibbonOptionTests`; the header/footer hover tag is tested (`FolioRegionTagTests`).

## GUI battery F4.1, F4.2, F5.1 leftovers (2026-12-08)
- TOC entries in a file whose Contents styles carry no tab stop show no right-aligned page numbers: the composer should
  give entries a right tab with dot leader at the text width when the resolved entry style has none.
- Done 2026-12-19 (queue block F2): Index Entry panel tab strip shows whole (checked live on Linux); Bibliography source
  fields split over four tabs (main, publication, more, custom) so the dialog fits its content; index Customize has
  Columns and Background tabs (section background: `SectionBlock.Background`, ODF `fo:background-color`, DOCX in
  PulseOffice's block-properties part with DOCX280, laid out as a fill behind the section; the Sections dialog edits it
  too).
- Done 2026-12-19 (queue block F2): internal link tips read "Go to: <name>"; tips under a modal were already closed by
  the dialog host since 2026-12-13.
- Done in block F3 (2026-12-19): index entries whose resolved style has no tab stop get a right dotted tab at the text width.
- Done 2026-12-19 (queue block X3b): side panel tab strip shows every tab as an icon (selected one underlined in the accent) when the selected name cannot fit whole, instead of eliding it. Still open: Bibliography source dialog twice as tall as its content; Customize
  dialog lacks Columns and Background tabs.
- Link tooltips stay over a modal that opened; show "Go to: heading text" instead of the internal reference id.
- The "accent" class: no usage left in the code base (Index Entry Insert and Find Next already use `dialogPrimary`);
  recheck the light theme on Windows with a current build.
- Done 2026-12-19 (queue block F4): Mail merge: Print output (merged document opened, then the shared print dialog); CSV, ODS, XLSX and every readable spreadsheet file as direct sources, reloaded from the stored path.
- Done 2026-12-19 (queue block F4): Web, draft and print view are per document view; a new HTML document opens in web view alone.
- Done 2026-12-19 (queue block F4): Table Properties: Text flow (page break, keep with next, allow split, allow row break,
  heading rows and repeat) and Columns tabs; the preview follows width, columns and heading rows. Keep-with-next and
  no-split are new table properties (ODT `fo:keep-with-next`, `style:may-break-between-rows`; DOCX in PulseOffice's own
  part, declared as DOCX281 since Word has no table-level equivalent).
- Done 2026-12-19 (queue block F4): form check boxes are sized from their label text (the Split Table label was measured before its template and clipped); right-click away from the caret's text (empty cell or line space) no longer offers spelling suggestions.
- Done 2026-12-20 (queue block F6): Delete Row caret and Merge Table from below (`FolioTableRowAndMergeTests`), the remove-connection second click (`ConnectionRemovalTests`) and the generated documents opening modified (`FolioGeneratedAndWindowStatusTests`) are tested.
- F5.2 battery: opening the command palette drops the Folio multi-object selection (Align Top/Middle/Bottom from the
  palette do nothing); the cause was not found in the editor or the canvas, needs a live repro. Done 2026-12-20 (queue block F6): the
  palette reason line was already tested (`CommandPaletteViewTests`), Text Attributes on a story-backed shape is tested (`FolioStoryShapeTextTests`), and the size check (now a status-bar report) asserts the image row (`ContextRefusalTests`).
- F5.2b/F6.1 battery: the selection frame and handles of a rotated Folio shape (330 degrees) are drawn offset
  down-left of the shape on Windows; the frame, the embedded drawing and the page renderer all turn around the same
  centre in code, so it needs a live repro (likely a drawn shape whose painter adds its own rotation or a box whose
  bounds differ from the painted area). Apply and Track Changes reported 0 paragraphs: find a document with
  autoformat candidates and check it. Typing inside another author's insertion now splits it; deletions nested in the
  tail part now name the tail part (done 2026-12-19, queue block F5). Review panel date filter and kept author filter: tested in queue block F6 (`ReviewPanelFilterTests`).
- F6.2 battery: the spelling panel's Language button is offered only by Folio (the word's runs get the chosen
  language and the word is checked again); Ledger and Deck spelling should offer it too (cell or shape text language).
  tail part still name the head part's id. Review panel filters: tested in queue block F6 (`ReviewPanelFilterTests`).
- F6.2 battery: the spelling panel's Language button: done in block X2 (2026-12-19) for Ledger (the cell's style
  language) and Deck (the word's runs get the language; Deck spelling and squiggles now follow run languages).
  No thesaurus is bundled: the missing-thesaurus notice now links to the dictionary manager, but the catalog has no
  thesaurus source configured, so one must be added there. The dark-theme margin comment cards have a pixel test since queue block F6 (`FolioDarkCommentCardTests`).
- F7.1–F7.3 battery (Windows), still open: the vertical ruler is drawn only beside the caret's page (left in block F3: Word also shows one vertical ruler for the caret's page; needs a decision before drawing one per page); the Navigator
  tab strip is clipped (shared side-panel tab strip, same as the F4.1 index panel); Draft View ribbon button: done in block F3;
  Formatting Marks: done in block F1, one global preference persisted in settings (`folio.view.formattingMarks`). The accessibility fix action and AutoText categories exist in the panels (closed in block X3b). Live checks still owed on Windows: the native picker lock, the zoom dialog Enter after
  a slider drag, Fit Page showing the caret's whole page, the Navigator drop indicator and the upper-third reveal.

## GUI battery L1.3 (Windows, 2026-12-08; docs/gui-battery/2026-12-08-windows-L1.3.md)
- FIXED (fix-l13): MAJOR: Sheet Right-To-Left sets the flag (check mark, undo step) but grid, headers and tabs are not mirrored: no grid or tab code reads Worksheet.RightToLeft.
- FIXED (fix-l13): Delete sheet asks no confirmation even when the sheet holds data.
- FIXED (fix-l13): Duplicate sheet names the copy "Prova12" (UniqueSheetName glues the sheet count); Move or Copy uses "X (2)": use one naming rule.
- Closed 2026-12-19 (block L3): Move or Copy Sheet cannot target another open document. Now a "To book" choice lists the other open, editable Ledger workbooks; `SheetBookTransfer` carries cells, styles, number formats, column widths, manual row heights, merges, tab colour and direction, with one undo step in each book. Since the second pass the transfer (`SheetBookTransfer`, Sheets.Engine, also used by Insert Sheet from File) duplicates the whole sheet (objects and charts, comments, conditional formats, validations, sparklines, sheet-scoped and sheet-referring names, pivots fed by the sheet itself), re-interns styles in the target book and turns references to sheets the target lacks into file references to the saved source book. (Still open: needs a cross-workbook copy of styles, names and formula references through the exchange channel; too large for the L1.3 fix round.)
- FIXED (fix-l13): Fill Sheets list: scrolled rows drawn over the filter box and the Select all/None row; names lose their first underscore (mnemonic handling).
- FIXED (fix-l13): Tab bar: no drag to reorder, no scroll buttons (tabs beyond the window edge unreachable).
- FIXED (fix-l13): Select data area does nothing from an empty cell next to data.
- FIXED (fix-l13): Rename error message drawn over the status bar text with no background.
- Closed 2026-12-19 (block L3: Insert Sheet from File asks which sheets to take, grouped sheet tabs are drawn as selected, and inserted formulas that refer to other files give a warning). Notes (fix-l13 fixed: Italian plurals, Reload tab position, status-bar sum with hidden rows; still open: Insert Sheet from File sheet choice, grouped-tab highlight, external-file formula warning): Insert Sheet from File offers no sheet choice; only the active tab highlighted with several sheets selected; Italian plurals "1 fogli selezionati"; Reload moves the tab to the end; status-bar sum counts hidden rows; a formula referencing another file evaluates empty with no warning.
## GUI battery L1.1 and L1.2 leftovers (2026-12-08)

- Closed 2026-12-19 (block L3: `CellStyle.HideWhenPrinting`, ODS `style:print-content`, XLSX our `urn:pulseoffice:spreadsheet:cell` xf extension; printing leaves such cells out). Format Cells Protection: "Hide when printing" (ODS `style:print-content="false"`; XLSX has no per-cell
  equivalent, so it needs an extension or a declared loss) and the print path that skips such cells.
- Closed 2026-12-19 (block L3): Format Cells Asian Typography tab (`CellAsianLayout`: forbidden characters, hanging punctuation, Asian spacing), ODS `style:line-break`/`style:punctuation-wrap`/`style:text-autospace`, XLSX the same xf extension. The grid applies them (`CellAsianText`): forbidden characters are glued with word joiners, Asian and Latin text get a six-per-em space, hanging punctuation may exceed the wrap width by one character.
- Format Cells Borders: the battery saw a solid line in the preview for the dashed style; the shared border painter
  draws `[3, 2]` dashes, so check on Windows at 100% scale whether the thin pen or overlapping segments hide them.
- Closed 2026-12-19 (block L3): the number format box keeps its name even in the compact ribbon (`ChoiceSpec.KeepsTitle`) and shows "Custom" for formats outside the list.
- Done 2026-12-19 (queue block X3b): sidebar tab strip clipping, see the shared side panel tab strip above.
- Closed 2026-12-19 (block L3): right-to-left cells (explicit, or context with a first strong right-to-left letter) are right-aligned under General and overflow to the left.
- Closed 2026-12-19 (block L3): Ledger Clone Formatting double-click keeps the brush on until Esc or another click.
- Closed 2026-12-19 (block L3): the copy frame marches (dash phase every 120 ms) and is cleared also when a cell edit starts.

## GUI battery L3.1 (Windows, 2026-12-09; docs/gui-battery/2026-12-09-windows-L3.1.md)

- Closed 2026-12-19 (block L1): AutoFilter above/below average is a model criterion (`ColumnFilter.Average`), recomputed
  from the data; XLSX `dynamicFilter` aboveAverage/belowAverage with the current average, ODS a computed `>`/`<`
  condition on the average plus our `urn:pulseoffice:spreadsheet` `average` attribute, so other readers still filter by
  the saved value. The filter dropdown offers it next to top/bottom items.
- Closed 2026-12-19 (block L1): the number condition list has a single "between" entry (stored as `>=` and `<=` joined
  by And; a stored pair of that shape opens as between).
- Natural sort in XLSX is kept only by our extension; other spreadsheet applications sort plainly.
- Closed 2026-12-19 (block L1): the sort dialog starts from the active cell's column (or row) also with a range
  selected (`IActiveSheetContext.ActiveCell`).
- The run stopped at the blocking defect: warning and information alerts, Mark Invalid Data, Remove duplicates, Text
  to columns, Data Form, Random Numbers, Shuffle, Find and the dark theme re-check are to be run again.

## GUI battery L2.1 (Windows, 2026-12-09; docs/gui-battery/2026-12-09-windows-L2.1.md)

- Closed 2026-12-19 (block L5): every function of the catalogue has a description in the five languages (test over the registry).
- Closed 2026-12-19 (block L5): the expanded formula bar is a preference (`ledger.view.formulaBarExpanded`) and the View command
  `ledger.view.formulaBarExpanded`.
- Fill mode, recalculation refresh, error tooltip and formula bar band are to be rechecked live on Windows.

## GUI battery L3.1 rerun

- Done 2026-12-19 (block X1): stale, Ctrl+H is Find and replace (macOS variant per system).
- Closed 2026-12-19 (block L1): Text to columns has a fixed-width mode (break positions typed as character positions)
  and a per-column type (General, Text, Date, Skip) above each preview column; dates get the short date format.
  Left: breaks are typed, not dragged on a ruler in the preview.
- Closed 2026-12-19 (queue-b): the shared find panel has no Find all list any more; Find next and Replace scroll.
- Recheck live on Windows: Find scrolling, Replace button, Find panel query memory, dark error-alert preview.

## GUI battery L3.2 (Windows, 2026-12-09; docs/gui-battery/2026-12-09-windows-L3.2.md)

- Closed in queue block L2 (2026-12-19): source range field in the pivot field panel; page-field rows above the
  table (XLSX `rowPageCount`, ODS inside the target range); Group Rows on pivot items makes a pivot item group; the
  preview keeps the total row and column; values take the source number format.
- Closed (user decision, 2026-12-13): outline level changes stay undo steps, because they hide rows and are saved in
  the file.

## GUI battery L3.3-L4.2 (Windows, 2026-12-09; docs/gui-battery/2026-12-09-windows-L3.3.md, -L4.1.md, -L4.2.md)

- Solver engines, options, result reports and saved model: closed (block SOLVER, 2026-12-21).
- ODBC provider: list system and user DSNs behind a Platform interface (Windows registry, unixODBC `odbc.ini` on Linux
  and macOS) instead of only a free connection string.
- Done 2026-12-19 (queue block L4): the chart data range field shows and accepts the sheet-qualified range when the data
  lie on another sheet (`ChartEditSource.ShownRange` and `Settle`).
- Chart row insertion on another sheet: the engine shifts the compact range and keeps per-series sources
  (`BatteryL42ChartSourceTests`); the battery failure was not reproduced in the engine; recheck live, including the
  undo sequence that left a value-only totals row.
- Dark theme: Import data preview table and the scenario values panel value cell stay white; the dark navy swatch in
  sparkline and data-bar colour rows needs a contrast ring.
- Done 2026-12-19 (queue block L4): data bars without thresholds use the automatic minimum and maximum, as the codecs
  already wrote them, so the smallest positive value gets a proportional bar.
- Done 2026-12-19 (queue block L4): data labels move past the error-bar whiskers and caps (`ChartLabelLayout.Clear`).
- Done 2026-12-19 (queue block L4): Ledger's chart commands have their own Chart group in the object context menu
  (`sheetobject/chart`); `context.object.chart` was already Deck's chart group.
- Scenarios: values panel read-only without cell labels; Show on an unsaved new scenario does not keep it; help says
  "Apply" for the "Show" button (done 2026-12-19, queue-b: the hint names Show). External Links keeps HTML for a .csv path. Deleting a connection takes two clicks.
- Closed 2026-12-19 (block L5): `IOdbcDataSources` (Platform: registry on Windows, user and system `odbc.ini` elsewhere)
  fills a DSN list in the connection editor for ODBC. Not yet tried against a real Windows registry.
- Chart editor: the data range field shows the unqualified range for a chart placed on another sheet; it should show
  and accept the sheet-qualified range.
- Chart row insertion on another sheet: the engine shifts the compact range and keeps per-series sources
  (`BatteryL42ChartSourceTests`); the battery failure was not reproduced in the engine; recheck live, including the
  undo sequence that left a value-only totals row.
- Closed 2026-12-19 (block L5): the import preview already draws with theme inks; the scenario values panel no longer
  exists (scenarios are a list panel). Swatch tiles carry a TextSecondary ring, visible on dark fills in both themes.
- Data bars: the minimum value gets an empty bar; other suites draw a short bar.
- Chart data labels and error-bar caps overlap the bars.
- Chart context menu shows only the generic object group; `context.object.chart` is unused.
- Closed 2026-12-19 (block L5): Edit on a scenario shows and edits its values, labelled with the address and the text to
  the left; New stores the scenario at once, so Show always has a saved one. External Links and the data provider take the
  format from the extension when it names one. Removing a connection asks inline with explicit Remove and Cancel buttons.

## GUI battery L4.3-L5.2 (Windows, 2026-12-09; docs/gui-battery/2026-12-09-windows-L4.3.md, -L5.1.md, -L5.2.md)

- Done 2026-12-19 (block L5): manual page breaks drag in page break view (`PageBreakGesture`, one undo step; dragging to the
  top removes it). Left: automatic breaks are not drawn on the grid, so they cannot be dragged into manual ones.
- Print preview with several print areas: verify on Windows that every area is previewed now that Page setup keeps
  the list (the field showed the areas space-separated and refused them).
- Readable default object names ("Rectangle 1", "Image 1", localized) for Rename object and Save image instead of the
  hex id: needs a naming service shared by the three modules.
- Export as image and Insert media pickers open at the top-left of the screen on Windows: the file dialog service
  already passes the focused shell window; needs a check on the VM.
- Formula editor: the list and search now use the localized symbol names; headless test added in queue block F6 (`FormulaEditorListTests`).
- Closed 2026-12-19 (block L5): shown notes without a stored box stack below one another instead of overlapping;
  Delete all comments reports how many it removed. Left for the Windows VM: rows with redacted cells grow (single-line
  cells measure the font's own line height, not reproduced on Linux) and the auto-redact focus box clipping its label.
- Closed 2026-12-19 (block L5, not defects): objects-001.ods keeps its objects in `table:shapes`, page-anchored (Fixed), so
  they rightly do not follow rows; Italian "Data" names both the date number format and the date field, each shown
  with its place in the palette. Closed 2026-12-19 (block gaps1): Shift+click on an already selected object started a
  drag instead of removing it; Shift+click now toggles first. The C6 column break drew no line because breaks were drawn
  only in page break view; manual breaks are now drawn dashed in normal view too.

## GUI battery L5.3-D1.2 (Windows, 2026-12-09; docs/gui-battery/2026-12-09-windows-L5.3.md, -D1.1.md, -D1.2.md)
- Done 2026-12-19 (queue-b): undoing any sheet change (insert, duplicate, hide, move) shows the sheet active before it;
  redo shows the changed one.
- Closed 2026-12-19 (block L5): `LedgerSelectionShortcutTests` drives Ctrl/Alt+PageUp/PageDown, Ctrl+Enter and Alt+Enter
  headless. The macOS Cmd/Option equivalents remain for a Mac.
- Done 2026-12-19 (queue block D1): vertical layouts give their placeholders a vertical frame flow (the unused
  `TextParagraph.Vertical` is gone); `VerticalLayoutFlowTests` checks the PPTX `vert` and ODP round trip.
- Done 2026-12-19 (queue block D3): Deck sections fold in the slide pane and the sorter (chevron on the header, Collapse all / Expand all in its menu; view state in `SlideStripLayout`; the section of the current slide unfolds).
- Done 2026-12-19 (queue block D3): the ribbon shows a pending caret format in placeholders too (`DeckTarget.TextProbe`); headless test in `DeckEditorTests`.
- Done 2026-12-19 (queue block D1): Shadow and Outline were already drawn (`RunEffectsPainter`); small capitals now
  draw lowercase letters as capitals at 80 % size (`RunStyler.ReduceSmallCapitals`).
- Done 2026-12-19 (queue-b): Deck Increase/Decrease font size step along the standard sizes (`StepSize`). Done 2026-12-19 (queue block D1): the Character dialog shows the inherited theme font
  (`CharacterFormatRequest.InheritedFont`, `FontPicker.Inherited`). Left: Georgia bold looks regular (bold maps to
  SemiBold, which Georgia lacks; needs a check of the font weight fallback on Windows).

## GUI battery D1.2-D2.2

- Deck: after switching a paragraph to right-to-left, spelling squiggles stay at the left-to-right positions. Checked
  2026-12-19 (queue block D1): the squiggles are drawn from the same composed right-to-left segment as the text
  (`RightToLeftHighlightTests`); needs a live recheck on the VM while editing.
- Closed 2026-12-19 (queue block D2, live check): point-editing commands are enabled in the palette once a point is chosen; disabled before that by design.
- Done 2026-12-19 (queue block D2): Glue Points mode lets a click away from a glue point select objects.
- Done 2026-12-19 (queue block D2): Close/Open Path clears the fill when the last closed figure opens, fills a path whose first figure closes, and draws the closing edge straight.
- Closed 2026-12-19 (queue block D2, live check): an inserted Fontwork is selected.
- Done 2026-12-19 (queue block D2): Symbol, Flowchart (and the other family) shape commands of the three modules open the shared Shape gallery on their section.
- Done 2026-12-19 (queue block D2): Edit Field highlights the current field kind.
- Done 2026-12-19 (queue-b): "Banded rows" stays chosen with a table style that has no band fill (banded rows then use
  the body fill).
- Closed 2026-12-19 (queue block D1): empty placeholder prompts are drawn in z-order, so an image above them covers
  them, as in PowerPoint; the inserted image is selected (`DeckObjectInsertion`).
- Done 2026-12-19 (queue block D2): `deck.table.merge`, `deck.table.split` and `deck.table.valign{Top,Center,Bottom}` commands (palette, context menu, Table tab) over the shared `ITableCellMerging`.
- Done 2026-12-19 (queue block X4): Open Embedded Object opens documents PulseOffice reads in this instance (`IInAppFileOpener`).
- Deck: no headless test yet for the unfilled freehand line style (needs pointer-driven drawing in the harness) or the
  shape text editor's real fields. Text editing kept alive across commands is covered by the 2026-12-19 pending-format
  test.

## GUI battery D3.1-D4.2

- Done 2026-12-19 (queue block D2): Convert to curve / polygon / contour / metafile keeps flip and rotation; a shape with text traced to a curve, polygon or contour stays a shape with a literal custom geometry (ODF enhanced path, PPTX custGeom read back with its text), so the text survives.
- Done 2026-12-19 (queue block D2): the lathe (3D rotation) extrusion no longer draws the extra shaded band; Convert to bitmap renders at slide scale (text was drawn at the wrong size and unwrapped), checked live.
- Check: marquee selection on the Deck canvas selected nothing in the run (automation or real).
- Done 2026-12-19 (queue block D3): the slide master-display toggles are disabled in the master, notes master and handout master views.
- Done 2026-12-19 (queue block D3): theme masters take the localized theme name; the theme gallery highlights the current slide's theme;
  slide size preset tiles turn with the orientation and their labels shrink to fit (Banner); the style editor previews
  the shape that uses the style.
- Closed 2026-12-19 (queue block D3): stale. The Animation modal is gone (UX proposal 6) and the gallery opens as a desktop popup from the ribbon or the panel.
- Done 2026-12-19 (queue block D3): effect options: direction and word/letter came with UX proposal 6; "Group text: as one object / by
  paragraph" splits an effect into per-paragraph effects (`AnimationParagraphGrouping`, `AnimationEffect.Paragraph`, which
  both codecs already carry) and the show plays each paragraph on its own (`ElementVisual.Paragraphs`).
- Done 2026-12-19 (queue block D3): ribbon transition tiles carry names (single-row bands); "Reveal" has a palette command and icon; Morph
  is "Morphing" (it) and "Transformación" (es) in both places; the Animation modal is gone; "Add effect" in the panel
  targets the object selected when its gallery opened.
- Done 2026-12-19 (queue block D3): presenter view has a slide picker; a decoder that throws logs once instead of twice.
- Set Up Show combo clipping "Custom slide show" (2026-12-09): not found in the code (the label wraps, the combo stretches). Check again live.
- Verify on Windows: video pacing (`MediaFramePacer`), pen, presenter in front, windowed show, first input after the show
  opens, thumbnails.

## GUI battery X1.2

- Minor: Open Embedded Object writes saves back silently for foreign files too; an "update the object?" offer was not
  added. The in-app embedded document is an ordinary document on a temporary path (title shows the temp file name,
  Save As elsewhere stops the write-back); a dedicated "embedded document" mode (title naming the host, Save mapped to
  update, close without prompts) needs a workspace notion of a host-bound document. Done 2026-12-19 (queue block X4b): Edit opens the document
  host-bound (`OpenDocument.BindToHost`): the title names the object and the host, closing saves it back without a
  prompt (one host undo step per write-back, as before), Save As elsewhere unbinds it.
- Verify on Windows: write-back after saving an embedded ODT/DOCX opened in the app, and after saving a foreign file in
  its system application (watcher on atomic renames).

## GUI battery D5.1-X1.1

- Done 2026-12-20: linked paste: a Ledger range pasted into Folio or Deck as a linked table, with update, edit links and
  an ask on open; ODT as a DDE section, DOCX and PPTX/ODP through our extensions (declared DOCX282, PPTX243) (worklog,
  "Queue block LPASTE"). Linked picture and automatic refresh: done 2026-12-21 (queue block LINKS).
- Done 2026-12-13: Paste Special from a Ledger range into Folio offers Image and Formatted text (worklog, "Ledger range
  pasted as image and as formatted text").
- Minor: dropping a dragged Ledger range inside the app still renders its picture, because the drop reads every format;
  charts and shapes lying over the range, sparklines and grid lines are not in the picture.
- Minor: Ctrl+End in Folio did not move to the end of the document; the key map binds it (`CaretMotion.DocumentEnd`);
  reproduce on Windows to see what takes the key first.
- Minor: an external image pasted in Deck was not left selected; `DeckObjectInsertion.InsertImageBytes` selects it, so
  find what clears the selection afterwards on Windows.
- Done 2026-12-19 (queue block X4): while a copy frame is shown, every window activation asks whether the clipboard still holds the last package (`IObjectExchange.HoldsLastAsync`, `IAppActivations`); a copy made elsewhere clears it.
- Cosmetic: object context menu may reach the status bar (Deck).
- Done 2026-12-19 (queue block X4): Deck Export as images writes PNG or JPEG (chosen by the file type). mp4 export first asks frame size (1280, 1920 or 3840 wide) and rate (24, 25, 30, 60). Done 2026-12-19 (queue block X4b): Export to SVG writes one vector SVG per visible slide (`SvgPageCanvas` in Printing, text kept as `<text>`), and Export to HTML inlines the same SVG per slide instead of PNG pictures. Folio and Ledger HTML already write text.
- Verify on Windows: drag between windows and file drop target (focus on drag-over), Deck comment threads in
  PowerPoint (legacy comments with `p15:threadingInfo`), palette Enter right after typing.
- Join: run the Deck command sweep (colour-mode commands are now always enabled).

## GUI battery Windows recheck

- Recheck live on Windows: Deck redact selection from the palette, Subtotals undo with a named range, cross-window
  drop position, torn-off unsaved-changes dialog placement, resolved comment marking (the headless test passes, so the
  live report may come from a stale panel or a too-subtle marking).
- Done 2026-12-19 (queue block L4): sheet snapshots also restore the objects and print areas of the other sheets.
- Closed 2026-12-19 (queue block X4): stale, both views implement `IDropPointTarget`.
- Done 2026-12-20 (queue block F6): Paragraph Move Up with field runs keeps runs, caret and undo (`FolioMoveParagraphWithFieldsTests`).
- CSE array insert-row refusal not rechecked (SendKeys could not create a CSE array).

## GUI battery V1.1 (Windows, 2026-12-13; docs/gui-battery/2026-12-13-windows-V1.1.md)
- Deck at 1000x700 keeps the transition pane and the side panel open together, leaving little room for the slide: closing
  one changes what the user opened, so it needs a decision.
- Deck primary buttons stay in the module's red; only field focus became neutral. Changing the brand colour of OK is a
  user decision.
- Done 2026-12-19 (queue block D3): with no text the Deck font box shows the slide's theme body font; a narrow ribbon choice box with no current value shows its icon instead of a cut title (shared `ChoiceSlot`).
- With an index entry tab open (seven tabs), the German "Verzeichniseintrag" still does not fit in the 280-wide panel; the
  panel heading and the tooltip show it whole.
- The command sweeps were not run on this branch: run them at the join (shared controls and command classes changed).
- Closed 2026-12-19 (queue-b): remote storage was rebuilt on 2026-12-17 (worklog, "Remote archive modal redesign"): Open
  is enabled only with a file selected.
- Recheck on Windows: side panel tabs, switches, notification badge with two digits, language names with a system language
  different from the interface language, Print dialog at 1000x700.
- Surfaces listed as "Not captured" in the results were not judged in that theme.
- Done 2026-12-20 (queue block redesign): the dated dialogs. Crop, shape style, replace colours and position and size were
  already replaced by the Format panel and the picture tools (UX wave 2); choice cards no longer draw a letter monogram
  when a choice has no icon (`ChoiceOptionCard`, the D/P/R initials); Folio object properties name offsets and alignments
  differently (no two "Horizontal position" fields).

## GUI battery V1.2 (Windows, 2026-12-13; docs/gui-battery/2026-12-13-windows-V1.2.md)
- Folio's Object tab: closed, already contextual since 2026-12-16 (`PulseContextualTabs`, object = any object), as the
  user decided on 2026-12-19.
- Ledger declares only Paste and Table as main ribbon commands, so at 1000 px most of its groups become icons only. Choosing
  the main ones (page setup, sort, comment, record changes) also changes the full-width layout: it needs a decision.
- Done 2026-12-20 (queue block redesign): Bullets and numbering puts the position rows (alignment, label spacing, indents)
  in a second column beside the selected level's rows (`ListLevelsEditor`), so it no longer scrolls at 900 px.
- Fontwork thumbnails "Arch down" and "Wave" overlap their letters: it is the renderer's warp, not the dialog.
- Image context menu: 24 entries in one level; the text menu has two entries called "Paragraph".
- Special note: the mark field can be edited while the custom mark is off.
- Page setup: the watermark shows in the preview only after typing. Fixed in block F1 (the preview falls back to the style's watermark).
- New style opens tall and mostly empty. The page margin marker covers the ruler's last number. In the Styles panel the
  selected row moves by 3 px. The comment format preview uses very small text; Ruby draws three nested frames.
- Done 2026-12-20 (queue block redesign): on a crowded page the comment at the caret expands to its full length while
  the others stay folded at six lines (`IFolioCommentMargin.Place(..., current)`).
- The context sentence of the spelling panel is an excerpt of 30 characters on each side, by design.
- Not captured on Windows and not checked here: wrap, contour, frame linking, mail merge output steps, merge documents, content
  control properties, tab order.
- Recheck on Windows: focus ring, ribbon at 1000x700, comment balloons in dark.
- The command sweeps were not run on this branch: run them at the join.

## GUI battery V1.3 (Windows, 2026-12-13; docs/gui-battery/2026-12-13-windows-V1.3.md)
- Closed 2026-12-19 (block L3, verified): Ledger contextual tabs for object/shape, picture, chart, table and pivot exist since 2026-12-16 (`PulseContextualTabs`, `LedgerSelectionKinds`).
- Done 2026-12-19 (queue block L4): L27, `ChartRenderer` draws contour (isolines), surface (filled bands with isolines),
  network (nodes on a circle, edges weighted) and stem-and-leaf (stems, leaves and key) through `FieldPlot`, `NetworkPlot`
  and `StemAndLeafPlot` over the pure `ChartFields`.
- Closed 2026-12-19 (block L3, by design: a fixed-size Format Cells dialog, as in Excel; Protection now has three options and the Asian tab was added). L21: Format Cells keeps one height for all its tabs, so Protection looks empty; validation changes height with the type.
- Closed 2026-12-20 (stale): the AutoFilter popup on the header exists since 2026-12-16 (UX proposal 3).
- Closed 2026-12-19 (block L3): overflowing text picks its ink against every fill it crosses.
- Not looked at after the fix: Format Cells font and background tabs, currency symbols, header and footer icons, validation
  previews and the list over the input message, audio object, connections, solver constraint rows, the View tab at 1000 px.
- Closed (2026-12-13): the app did not start when the user's inotify instances were exhausted (Linux, limit 128). The
  settings store now logs a warning and goes on without watching; edits of embedded files in other programs are followed
  by polling, which needs no watcher and retries while the other program still locks the file.
- The command sweeps were not run on this branch: run them at the join (menus, ribbon and shared controls changed).
- Recheck on Windows: cell editor, comment tooltip, dark grid, ribbon at 1000x700.

## GUI battery V1.4 (Windows, 2026-12-13; docs/gui-battery/2026-12-13-windows-V1.4.md)
- Closed 2026-12-20 (stale): the ribbon animation gallery `deck.anim.gallery` exists since 2026-12-16 (UX proposal 6).
- Closed 2026-12-19 (block L5, not reproducible): Ledger has no embedded table object; tables pasted into a sheet become
  cells (`CellGridConversions`). The fitted-frame path exists in Deck (`SlideTableFrames`); recheck which surface was meant.
- Position and size: the width and height fields sit 1 px to the right of X and Y.
- Slide show tool bar, presenter view and table row growth were checked on Linux only; repeat on Windows.
- The command sweeps were not run on this branch: run them at the join (ribbon slots, commands and view choices changed).
- PDF export to a file was not opened: print preview, which uses the same page canvas, was checked.

## Windows recheck of area V, Ledger fixes (2026-12-13; docs/worklog.md)
- Closed 2026-12-19 (block L3: `CalculationEngine.ClearArrayFormula`, undo restores the array; clearing part of an array is refused). Clearing a whole legacy array formula leaves `ArrayFormulaRange` on its cells: row insertion and subtotals stay refused, and
  undoing the clear restores the first cell as a plain formula that shows `#SPILL!`.
- Closed 2026-12-19 (block L3: icons added, `IconNameTests` also checks `IconKey`). Four commands name an icon missing from the catalogues, so their entries show none: `ledger.image.externalEdit`,
  `ledger.image.imageMap`, `ledger.object.openPackaged`, `shell.tools.fonts`. `IconNameTests` covers only `icons.Find` calls.

## Windows recheck of area V, Folio, Deck and shell fixes (2026-12-13; docs/worklog.md)
- Done 2026-12-19 (queue block X4): an unfocused window no longer rebuilds its ribbon (it is rebuilt on activation). Left: Navigator, Review and Styles still follow the focused window (not checked on screen). Done 2026-12-19 (queue block X4b): the three panels refresh only while their own window is active and catch up on its activation (`OwnWindowRefresh`); not checked on screen.
- Deck's zoom label can lag after a window resize until the next refresh (seen once, not traced).
- Done 2026-12-19 (queue block X4): `PackagedObject.ShownAsIcon` crosses DOCX (`DrawAspect`), PPTX (`showAsIcon`) and ODT/ODP/ODS (our `shown-as-icon` attribute: ODF has no aspect); an edit keeps the icon picture.
- Done 2026-12-19 (queue block X4): style panel previews and comment balloons resolve fonts through `IDisplayFonts`.

## Linux GUI battery S2.3-S3.2, fixes (2026-12-13; docs/worklog.md)
- OOXML encryption is not implemented: a password on DOCX, XLSX or PPTX can only lead to an OpenDocument file. Done 2026-12-20 (queue block ENC): password-protected DOCX, XLSX and PPTX open (Agile and Standard Encryption) and save (Agile, AES-256/SHA-512 with data integrity HMAC) through the same password gate and prompt as ODF; recipient (OpenPGP) protection stays OpenDocument-only.
- Done 2026-12-19 (queue block X4): DOCX reads `w16du:dateUtc` on every dated element (changes, moves, paragraph marks, row changes) and the comments' `w16cex:dateUtc` (through `commentsIds`), and writes both as Word does: `w:date` in local time with a `Z`, the true UTC time beside it (`DocxUtcDates`).
- Done 2026-12-19 (queue block X4): links, About, the update page, Open after an export or a PDF signature, embedded files, pictures sent to an external editor and linked show media wait for the system opener's exit code (`IShellOpener.OpenUrlAsync`, `IReportedOpening`) and say when it failed, with localized OPEN00x reasons.
- Done 2026-12-19 (queue block X4): `ICredentialStore.SetSecretAsync` and `IConnectionDirectory.SaveAsync` report a refused password and the connection manager says so; a refused cloud token gives the CLOUD020 warning and the remote browser says the sign-in lasts only for the session.
- Done 2026-12-19 (queue block X4): Deck image, HTML and video export, the Ledger picture export, picture saving and mail merge outputs report a denied folder or other write failure through `IFileErrorTexts` instead of throwing.
- Macro Signature was not opened on screen after the change, and no signature was tried with a certificate from the system store.
- PKCS #12 loading on Windows and macOS with the raised limits is covered only by the unit test.

## Linux GUI battery fixes, saving, opening and window (2026-12-13; docs/worklog.md)
- The portal chooser's "open read-only" tick is ignored: the portal answers with `writable`, but Avalonia 12.1.2 reads only
  `uris` and `current_filter` from the answer and exposes nothing else. Needs a change in Avalonia or our own portal call.
  Done 2026-12-19 (queue block X4b): Open goes through our own `FileChooser.OpenFile` call on Linux (`XdgPortalFileChooser`, Tmds.DBus.Protocol, MIT,
  already shipped with Avalonia) and a `writable: false` answer opens the document read-only; falls back to the toolkit
  dialog when the call fails. Message naming and answer parsing are unit-tested; not verified live with a portal.
- On Windows a save replaces the file by rename, so explicit access rules of the old file are lost (the Unix mode is kept).
- Done 2026-12-19 (queue block X4): saving a picture goes through `IAtomicFileWriter` and reports failures.
- Done 2026-12-19 (queue block X4b): `_GTK_EDGE_CONSTRAINTS` is read on resize and move (`X11WindowTiledEdges`) and the drawn shadow drops on tiled sides through the decorations' `DefaultShadowThickness` (`TiledEdgeShadow`); `_GTK_FRAME_EXTENTS` follows. Not verified live: needs a mutter session with tiling (the virtual displays run no such window manager).
- `_GTK_FRAME_EXTENTS` was checked only under mutter; check KWin and a window moved between monitors of different scale.
- Check on Windows and macOS: save with a changed filter, the title bar, and the extension the native dialogs append.

## From the GUI battery, Linux, S4.1 to S4.3 (2026-12-13)
- Done 2026-12-19 (queue block X4): "Same as system" follows the reported contrast preference on every system; whether the Linux portal reports it on a given desktop was not checked live.
- Linux without a compositor: menus show an opaque white band where the shadow should be; check on a real desktop first.

## Linux GUI battery S5.1 to S6.2, fixes (2026-12-13; docs/worklog.md)
- Done 2026-12-18 (build-b): renaming a macro rebinds sheet events, form controls and Deck run-macro interactions in one undo step. Left: Folio and Deck document-level events, if added later, need their own `IMacroReferences` entries.
- Done 2026-12-18 (build-b): window close and quit resolve unsaved macro editor code first (`IUnsavedWorkRegistry`). Done 2026-12-19 (queue block X4): closing one window resolves only the editors shown in it (`IUnsavedWorkRegistry.PendingIn`).
- CPython with no Python installed: the list of standalone builds is read from its host before the download question is asked.
- The Dictionaries window reads the online dictionary lists when it opens (kept in a local cache).
- Done 2026-12-18 (build-b): sheet event and form control macro failures (Ledger and Folio) show a warning notification (`IBoundMacroNotices`).
- Done 2026-12-19 (queue block X4): recording places the Folio caret or selection (`doc.Select`, `FolioRecordedPlace`) and the Deck slide and selected shape (new `deck.SelectShape`, `DeckRecordedPlace`) before commands and before typing elsewhere.
- Done 2026-12-19 (queue block D3): remote control, presenter buttons and the show tool bar no longer move the show while a question is open over it.

## Large-file opening (2026-12-15)
- Done 2026-12-18 (build-b): long Folio documents (400+ top-level blocks) show the layout of their first 120 blocks while the whole document is paginated in the background on a frozen copy; read-only until adopted, page status counts pages. Pages after the head are no longer left blank: since 2026-12-19 a localized "laying out the rest of the document… n pages so far" notice is drawn after the last laid-out page while the run is pending. Left: print, PDF and statistics block until it does; not measured live on the 1,177-page file.
- Folio: word completion learning (`FolioEditingServices.Assist.Learn`) over the whole document (0.2 s for 20,000 paragraphs) can move into preparation.
- Deck: 1.4–1.8 s freeze on a 300-slide deck; the filmstrip builds and renders every tile eagerly. Build tiles lazily as
  they scroll into view.
- A per-document loading surface (tab created at once with name, bar and Cancel) was not built; the shared status-bar
  activity carries the bar and Cancel instead.
- Recalculation cannot be interrupted midway: cancelling during preparation takes effect when it ends.
- The whole file is still buffered in memory once before decoding (bounded by `IncomingDocumentLimits`).

## From Linux battery F1.1 fixes (2026-12-15)

- Done 2026-12-18 (build-b): caret stop before inline objects (Left, Right, Home), typing and Enter there go before the object; Home/End leave a selected inline picture; typing replaces it in one step. Left: a click on the left half of an inline object does not yet place the caret before it (left in block F3: Word selects the inline picture on any click; needs a decision on what the caret should do with the selection).
- Done 2026-12-18 (build-b): an inline object starting a copied range is carried; object-only selections are offered as objects to the other modules.
- Done 2026-12-18 (build-b): PRIMARY in the Ledger cell editor and in Ledger and Deck shape text (`TextBoxPrimarySelection`). Seen live 2026-12-19; Deck text boxes and middle-click in inline editors fixed then. Done 2026-12-19 (queue-b): a selection is offered as PRIMARY only if it still holds after the dispatch, so the
  transient selection while the cell editor places its caret is no longer offered.
- Not seen live: file-list paste and the `STRING` Latin-1 target (no X clipboard tool on the test machine); ruby base edit and font no-match message have no automated test.

- Round 2 (2026-12-15) closed Folio's first pagination, word learning and counting (now in preparation), lazy Deck tile
  pictures and mid-recalculation cancellation. Still open:
  - Per-document loading surface (tab with name, bar and Cancel at once, its commands disabled): needs a placeholder
    `OpenDocument` kind the workspace, recovery, agent and save paths all understand; the status-bar bar remains.
  - Folio still freezes 0.76–1.0 s on activation of a 1,177-page document: context listeners and `FolioView.Announce`
    recompute command states (about 0.2 s each), then the first draw (0.4–0.55 s).
  - Deck still freezes about 0.94 s on 300 slides: the 300 tile controls are still built eagerly (0.2 s) and activation
    takes the rest; build tile controls lazily too, or virtualize the strip.
  - Progressive Folio pagination (show the first pages while the rest is laid out) was not built: the whole first pass
    runs in preparation, behind the status-bar bar.
## From Linux battery F1.1 recheck to F2.4 fixes (2026-12-15)

- Done 2026-12-18 (build-b): CLIPBOARD owned by our X11 owner for copies with text (Latin-1 STRING, UTF-8 targets, HTML, RTF, PNG, packages). Verified live 2026-12-19 on Xvfb with an external Xlib client (Ledger, Folio, Deck; UTF-8 and Latin-1). Left: deferred PNG representations are not served by our owner; Wayland-only sessions keep Avalonia's clipboard.
- Folio: a line of a right-aligned paragraph not drawn while a modal veil is shown (seen twice, not reproduced here).
- Done in block F3 (2026-12-19): DOCX page-style breaks inside a multi-column region close a section and start a next-page section with the new style and the region's columns.
- Folio: typing over a selected inline picture (Word replaces it) and End with an object selected are not handled; only paste no longer selects.

- Round 3 (2026-12-15) closed the per-document loading surface and Folio's activation freeze (now 0.17–0.19 s). Still
  open:
  - Done 2026-12-18 (build-a): filmstrip and sorter tiles are built only when their slot nears the viewport
    (`ViewportLazySlot`); 300 light slots remain (no container recycling). Leftover: measure the 300-slide open again.
  - Progressive Folio display: needs a read-only partial-layout view and a pass that does not race edits; the page-count
    convergence can still move early pages.
  - Done 2026-12-19 (queue block X4): the ribbon does not keep a tab chosen while loading (`RibbonView.Update(keepTab)`), so the ready document opens on Home; the placeholder carries `LoadingPath`, which the status bar format and the router use (a second open of a loading file activates its loading tab).
  - Closed 2026-12-19 (queue block X4): the measurement files were made by throwaway scripts that are not in the repository; nothing to extend.

## User-proposed features accepted from issue #5 (2026-12-15)
- Built on 2026-12-16 (worklog "Accepted user proposals from issue #5"); left over:
  - Done before 2026-12-18 (commit ee25bbed): Folio dropdown content controls already use the shared `ChoiceListPopup` with its search box.
  - Search box focus and keys in a live session (desktop popups are separate windows): verify Up/Down/Enter/Esc from the
    box and that focus returns to the grid on Esc.
  - Done 2026-12-19 (queue block X4): ODS row writing jumps over runs of identical layout past the last indexed row (`SheetLayout.RowShapeEdges`); a hidden tail is a handful of repeated rows.
  - Done 2026-12-19 (queue block D3): onion skin opacity is a View ribbon box (5–90 %); the onion slide is the previous one in the
    chosen custom show, skipping hidden slides.
- On hold, user to decide on a design first: a temporary view-only sort with "restore original order" (no format stores a view-only sort), and a "+" row under tables (check first whether typing below a table already extends it).
## From Linux battery F6.1–F7.3 (2026-12-15)
- Auto-Redact reported "segnalibri 0" with a bookmark "segno" present. The model-level redaction of the same file renames
  it and reports 1; recheck in the app whether a second run (bookmark already neutral) or another path gave 0.
## From Linux battery F3.1 to F5.2 fixes (2026-12-15)

- Folio: Convert Text to Table and the editor's plain Insert Table use the default table style, which draws no
  borders; decide whether they should take a bordered preset as the Insert Table dialog does.
- Folio: the modified mark cleared after undoing Title Page (F3.2) was not reproduced at model level; recheck live.
- Done in block F3 (2026-12-19): caret, overlays and hit testing compose every turn from the group down to the member (`PageBox.TurnsOf`).
- DOCX: the F3.1 case (a 2-column section inserted in sections-columns-001.odt, saved as DOCX, reopened as one
  column) was not reproduced with model round trips of before, after and adjacent sections; recheck live with the saved file.
## From Linux battery Deck D fixes (2026-12-15)
- Recheck live: field insertion in an edited Deck text box, fontwork arch preview, Media Options volume box, palette
  rows for same-titled commands, GTK chooser start folder.
- Done 2026-12-19 (queue block X4b): status segment writes are recorded per window (`IStatusBarService.WritingFor`, `StateIn`, `IsShownIn`); Ledger
  segments write for their view's window, Folio and Deck segments for the window of the focused context's owner, the shell's
  format and module for its own window. Background writes in an unfocused Folio or Deck window are not watched (those
  writers follow only the focused editor); not checked on screen.
- Done 2026-12-19 (queue block X4): an image-only drop in Deck is centred on the drop point.
- Dark theme: character preview, AutoText, table-style, sparkline, number-format and transition previews keep a white
  paper (`Brushes.White` in TableGridPreview, TablePlacementPreview, TransitionThumbnail, MasterElementsView,
  FolioObjectDialogs, FontworkPreview); decide per preview whether it shows paper (keep) or should follow
  `Palette.Keys.Page` like `ChartPreview` (Linux battery V1.1).
- Contextual tabs (UX proposal 1): Deck text being edited inside a
  shape keeps the Object tab; no separate Shape tab exists (shapes use Object in all three modules). Verify the tabs
  live on Linux and check the command sweeps after the join, since several commands changed ribbon paths.
- UX proposal 16 leftovers (branch `ux-c16`): verify live the Folio ribbon groups (Layout: Title Page, Hyphenation;
  References: AutoAbstract) fit and reduce well, and that their number boxes read clearly without labels (tooltips
  only). Deck: verify live the side panel pages (header and footer, background, theme, change master, master elements)
  at the 280 px panel width, the live preview on the stage, Esc and Enter in the panel, and that switching document
  while a panel page is open cancels cleanly; the panel's preview history steps flash in the history panel while
  editing. Done 2026-12-19 (queue block D3): the theme panel no longer renders its hidden sample previews; background
  "Apply to all" is a footer action, so the live preview is of the current slide by design. The outline tab in the slide pane: check width, focus order (F6
  regions) and that typing in it is never interrupted by a rebuild. New master and delete master are side panel pages
  since 2026-12-19 (queue block D3).
- Popovers: verify live that ribbon and status-bar zoom clicks anchor the flyout (the anchor is the clicked `Button`; a
  control that is not a `Button`, such as a slider or a menu item, falls back to the dialog), and that Enter runs the
  primary footer action inside the flyout.
- Done 2026-12-18 (build-a): advanced filter conditions offer copy-to output and the live count respects unique rows.
- AutoFilter popup (UX proposal 3): verify the popup
  live on Linux (placement near the window's bottom and right edges, dark theme, Expander styling).
- UX proposal 5 (comment balloon, branch `ux-b5`): verify live in the three modules; clicking inside the mention
  picker list may light-dismiss (and so save) the balloon, check and keep the balloon open there; Deck comments go
  where the user last pressed on the slide, else beside the selected object, else 1 cm (done 2026-12-18); the review panel's own reply row still sends with a button, and
  `IReviewPanelRequests` is no longer requested by Folio's reply and edit commands when a view is visible; decide
  whether to drop the fallback modals once headless callers pass a place.


## User decisions (2026-12-16)
- Dark theme: previews that show paper (table style, transition thumbnails, number and character previews, master elements, fontwork) stay white; no change.
- Done 2026-12-16 (q-misc): bundled thesauri, palette exact match, Deck neutral focus ring and narrow-window panel.
  Leftovers: check live that the Deck field focus ring reads well in light and dark and that 1100 px is the right
  threshold; the first thesaurus lookup in German still takes a moment (no progress shown: done in block X2, shared
  `IThesaurusLoading` status activity); Ledger's thesaurus command rechecks the cell after the load (done in block X2).
- Thesaurus: bundle MyThes thesauri for the five interface languages, like the spelling dictionaries, with each licence
  file and a NOTICE. Licences checked 2026-12-16 from the distribution packages' own files: English (WordNet 3.0 data,
  WordNet licence, permissive; index tool BSD-3-Clause), Italian GPL-3.0-only, German OpenThesaurus dual
  CC-BY-SA-4.0 OR LGPL-2.1-or-later (we take LGPL-2.1-or-later), Spanish LGPL-2.1-or-later, French LGPL-2.1-or-later:
  all GPL-3.0 compatible. Size: about 92 MB uncompressed (German 60 MB, English 22 MB, others 3–5 MB); compress them in
  the package or load from a compressed copy. User decision: bundle all five, compressed.
- Command palette: an exact title match ranks first even when that command is disabled; Enter on it shows the reason
  (option B).
- Deck: neutral (not red) focus border on fields; keep the red OK button; close the right panel automatically when the window is narrow.
- Picture tools (UX proposal 8), leftovers: the crop overlay, the
  eyedropper and the live colour preview have not been seen live: check them in the three modules, light and dark, at
  several zoom levels and on a rotated picture (the overlay ignores rotation). The eyedropper (block X3b) picks the rendered colour anywhere in the
  window, the picture on the canvas included, through the shared `IScreenColourPicker` (the panel thumbnail still gives
  the exact source pixel; Esc or a second click on the eyedropper cancels). Colour balance (red, green, blue, gamma) and replace colours bake from
  the pixels the section saw when it opened; reopening the section starts from the baked pixels.
- Format panel (UX proposal 2): the Folio object properties modal was already moved into the panel and removed (commit 1f9aba4b, ids kept). Remaining:
  Ledger alt text on a protected sheet: closed in block X3b (the properties section opens under protection, and the
  accessibility panel fixes it; test in `GuiBatteryL21Tests`).
  Fill and colour editors were built for a 720 px dialog: verify them live in the 280 px panel (light and dark), and
  check that the command sweeps accept commands that open a panel. Picture tab entry points belong to proposal 8.
- Proposal 4 (chart panel, 2026-12-16): once the
  Ledger and Folio tests that drive `IChartEditor` are rewritten against the panel, remove the modal fallback in
  `LedgerChartCommands.EditChartAsync` and `FolioChartCommands.EditAsync` and `ChartEditor` itself. Part hit testing (block X3b) uses the chart data:
  wrapped top and bottom legends are hit row by row, a legend entry or a plot click chooses that series in the series
  section (`ChartRenderer.HitAt`, the series under the pointer found by its rendered colour), and the axes section jumps
  to the clicked axis. Deck's double click uses the on-screen element
  bounds, while the slide renders charts at slide scale: verify the part mapping live. The type section is the family box and the picker's thumbnail tiles (shared `IChartTypeTiles`, block X3b). The panel shows nothing for charts on protected sheets (as for other
  objects). Verify the sections live at panel width in light and dark.
- Styles in the panel (UX proposal 12), leftovers: the Folio paragraph style sections are the dialog tabs as they were
  (two-pane form rows): check them live in the narrow side panel, light and dark, and that their per-tab sample previews
  are not wanted there. Conditional paragraph styles are not in the model, so there is no Conditions section. Ledger has
  a cell style editor in the side panel since 2026-12-18 (Edit in the styles panel: the Format Cells pages, one undo
  step that restyles the cells of the style and its children; verify the pages live at panel width). `FormatCellsView` content width comes from a measure at load; verify on the three systems that no
  tab is clipped. The command sweeps must accept commands that open a side panel page.
- Deck animations (UX proposal 6, 2026-12-16): the chosen or pointed transition already plays on the slide
  (`StageTransitionPreview`; checked 2026-12-19). Triggers by bookmark and "after previous" text delays between
  paragraphs are not in the model. The ribbon hover preview runs on the selected object or the first text object: verify
  live that pointer and keyboard focus start and stop it cleanly, and that the sweeps accept `deck.animation.dialog` and
  `deck.transition.dialog` now that they reveal the panel instead of opening a modal. Direction names exist only for the
  subtypes the table offers; native subtypes outside it show their token.

## From UX wave 2, proposal 11: table editing in place (2026-12-16)
- Done 2026-12-18 (build-a): size handles in `TableEdgeChrome` (Deck rows and inner column edges, Folio rows; Folio
  keeps its own column-edge drag), Deck ribbon border gallery (the border modal stays for per-side custom strokes from
  menus and the palette), hover preview of the Folio and Deck table style galleries. Leftovers: verify the handles live
  (cursor, drag feel at several zooms, keyboard arrows) and that the gallery hover reverts on pointer exit.
- Deck's data editor modal remains as the fallback of `deck.table.edit` (merges and column kinds are only edited there).
- Done 2026-12-19 (queue block D3): `DeckTableFormatTargetTests` and the table edge test in `DeckEditorTests`.
- Ledger conditional formatting (UX proposal 10, 2026-12-16): verify live the gallery hover preview (pointer and keyboard)
  on large selections (the default values scan at most 20000 cells), the value popover placement beside the gallery, and
  the narrow rule editor in the side panel (kind gallery in three columns, two-pane layout stacking) in light and dark and
  in Italian and German. The command sweeps must accept `ledger.conditional.condition` and `ledger.conditional.manage`
  opening side panel pages.

## From UX wave 2, proposal 13: one print surface (2026-12-16)

- Done 2026-12-18 (build-a): the print surface has a Scaling section for Ledger (percent or pages wide by tall), starting
  from the active sheet's page setup and applied to the job only; the sheet's own page setup is not changed by printing.
- Done 2026-12-18 (build-b): Folio markup is a print option beside comments (`PrintContent.Markup`).
- Done 2026-12-19 (queue block X4b): printer setup without an open document opens the print surface in setup mode (blank page preview, Save as defaults as the primary action); the form modal and its texts are gone.
- The surface has no live test of `DialogOptions.FillsWindow` sizing in `DialogHost`; check it in the closing GUI battery.
## From UX wave 2, proposal 9: pivot field panel (2026-12-16)
- Closed (L2, user decision 2026-12-19): "Update later" starts on above 100,000 source cells.
- Creation names the destination sheet `PivotN`; the panel has no destination field (rename the sheet). Decide whether to
  drop `PivotPromptView` entirely and rewrite its tests on the panel.
- No live GUI check of the panel width with the stacked settings; check it in the closing GUI battery.
- Checks and lists as panels (UX proposal 14, 2026-12-16): verify live
  the six panels in light and dark, Italian and German, with screen reader names; the command sweeps must accept the
  six commands opening side panel pages. List panels reload once per burst of history changes, on the next idle
  dispatcher turn or when rows are read (block X3b). Scenario rows are keyed by name, so the selection stays after undo;
  Deck slide titles are fixed from the panel through the undoable slide rename (block X3b). AutoText library changes are files, not undo steps, as before. Ledger accessibility source has a test
  (block X3b), and so have the `ListPanel` view and the Deck accessibility source.

### UX proposal 15 leftovers (2026-12-16)
- Done 2026-12-18 (build-a): Fields step (`QueryFieldList`); the SQL is wrapped as `SELECT <quoted columns> FROM (...)
  pulse_fields` so refreshes keep the columns, and the preview filters the fetched rows in memory; the query runs once
  per chosen source. Leftover: columns with missing or repeated names cannot be chosen one by one (ODBC). The SQL Server
  ORDER BY case is closed (2026-12-19, block L5: `OFFSET 0 ROWS`, and `TOP (2147483647)` before 2012).
- Mail merge panel: no live GUI check of the stacked letter preview and recipients list in the narrow side panel.
- Done 2026-12-18 (build-a): Deck form fields use the shared source and fields steps in a flow modal.
- Drop the fallback modals (`FolioMergeWizard`, `DataImportFlow.ChooseAsync`, `ChooseSourceAsync`) once the headless
  command tests compose a side panel host.

### GUI battery U1 fixes leftovers (2026-12-16)
- Tooltip closing on window deactivation has no automated test (headless windows do not deactivate on demand); side
  panel change and window closing are covered by `ToolTipDismissalTests`.
- Live check of the new placements on Windows and Linux: popovers flipping towards the window's inside, popovers
  anchored to the ribbon or menu bar item that opened a menu, conditional formatting band on the Home ribbon, wrapped
  footers and icon tabs in narrow side panels.
### Area U second pass leftovers (2026-12-16)
- Deck theme panel: clicking a theme to preview moved the current slide from 1 to 5 on Linux (Xvfb, Italian). Not
  reproduced headlessly (`DeckRound9AuditTests.Previewing_a_theme_in_the_panel_keeps_the_current_slide`); recheck live,
  in particular with the filmstrip focused before opening the panel, and find what selects the slide. Rechecked live
  on 2026-12-16 (five slides, thumbnail 1 clicked, theme previewed, then applied): stayed on slide 1; the original
  steps are needed to go further.


## User decisions (2026-12-16, later)
- New Folio tables already get bordered cells (decision of 2026-12-16); no separate change to the default table style.
- The two issue #5 ideas on hold: the view-only sort is rejected (user decision, 2026-12-17); the "+" row under tables is rejected too (2026-12-17): the table edge "+" buttons already cover it.
- Done 2026-12-16 (worklog, "Fallback modals removed"; Deck's table data editor kept for merges and column kinds): remove the fallback modals kept only for headless tests and no-view paths (mail merge wizard, data import chooser,
  text to columns, remove duplicates, subtotals, `PivotPromptView`, comment modal, chart editor `IChartEditor` fallback,
  Deck data editor fallback where the panel covers it), rewriting their tests on the panels; the agent lists the files
  and the coordinator deletes them with `git rm` (user authorization 2026-12-16).

## Remote open modal redesign (user approved, 2026-12-17)
- "Open from remote archive" modal: empty state with icon, explanation and a prominent "Add archive" button; archive list
  with service-type icon and status, edit/delete on hover; right side with clickable breadcrumb path and search, file
  list with type icon, name, date and size, double click opens; primary button "Open", enabled only with a selected
  file; loading indicator while the archive is read. Done 2026-12-17 (worklog, "Remote archive modal redesign").

## Windows live verification W-verify fixes (2026-12-18)
Done 2026-12-18: picture crop shrinks and moves the frame to the kept part (`PictureCropFrame`, one undo step through the
shared "crop" round, rotated overlay drawn and hit-tested in the picture's frame); mention picker keeps its list open when
clicked and Folio and Deck balloons offer the module's reviewers; ribbon choice grids take arrow keys without Tab
(`TileKeyboard`); side panel dialog pages take focus so Esc closes them; the selected side panel tab keeps up to 70 % of
the strip; whole-step lengths show at most two decimals and an untouched field no longer rewrites its value; import
result text names the actual button; ribbon menu tooltips name the button once; typed digits in format panel numbers
preview at once.
- Leftover (minor): Deck slide behind a veil losing its title and picture was not reproduced from the code. The
  screenshots show the canvas zoomed to 118 % and 137 % and scrolled, which hides the title; the missing picture is
  unexplained. Recheck on Windows at 100 % zoom with the picture unselected.
- Leftover (cosmetic): the "Crop {}" report in Ledger could not be traced; the crop is stored in the model
  (`RasterImageObject.Crop`) and described by `ContentDescription`. Recheck after the frame fix.

## Build-b leftovers (2026-12-18)
- Done 2026-12-19 (live checks): external data fields step run against live PostgreSQL 16, MySQL 8.0 and 5.7, MariaDB 11 and SQL Server 2022; MySQL before 8.0 falls back to names, MariaDB ordered queries get an order-keeping LIMIT. Left: ODBC keeps name-based selection (SQL Server before 2012 closed in block L5).

## User decisions (2026-12-19)
- Done 2026-12-19 (block L1): Ledger Ctrl+Plus / Ctrl+Minus insert and delete cells, as in Excel; zoom stays on Ctrl+wheel and the status bar.
- Done 2026-12-19 (block L1): Ledger Ctrl+Shift+A inside a formula inserts the function's argument names, as in Excel; sorting stays in menus, ribbon and palette.
- Done 2026-12-19 (block L1, already so): Ledger zoom and grid-line changes are view state: they neither mark the document modified nor add an undo step (still saved when the file is saved).
- Done 2026-12-19 (block L1): Ledger LEN counts UTF-16 units, as in Excel (an emoji counts 2); LEFT, MID, RIGHT, FIND and REPLACE count the same way.
- Folio "Formatting Marks" is one global preference, persisted across documents and restarts.
- The Folio Object ribbon tab is contextual: shown only with an object selected.
- Done (verified in block L3, already since 2026-12-16): Ledger gets contextual ribbon tabs for chart, shape, picture, table and pivot, as in Excel.
- The pivot panel turns "Update later" on by itself above 100,000 source cells; the user can turn it off.
- The comment balloon fallback modals are removed once every caller passes a place.
- All pending V2.1 redesign proposals are approved: dated dialogs, AutoFilter popup, Deck animation gallery, bullets, comment balloon scrolling.
- Done 2026-12-20 (queue block redesign): work sessions (see worklog). Not checked live.
- (2026-12-19, later) Folio keeps one vertical ruler beside the caret's page, as Word does; the per-page ruler item is closed.
- (2026-12-19, later) A click anywhere on a Folio inline picture selects it, as Word does; the caret goes before or after it with the arrows or a click outside. The left-half caret item is closed.
- Done 2026-12-20 (queue block gaps2): (2026-12-19, gaps1 leftovers) Ledger automatic page-break cache is cleared only by SheetGridView.Refresh; invalidate it from model change events instead. Folio and Deck in-place comment double-click paths need headless UI tests.
- Done 2026-12-20 (queue block gaps2): (2026-12-19, X3a leftovers) Folio status bar language item (click opens the language choice for the selection); floating paste-options button placed next to the pasted content instead of the document corner; Ledger symbol picker font choice (needs per-run font in cell text or applies to the cell); symbol picker recents persisted across sessions.

## Queue block X4b (2026-12-19)
- Done 2026-12-19 (queue block X4b): drag picture overlay: an exchange drag (Ctrl+Alt + drag) in any module shows the package picture (or its text) translucent at the pointer in every app window (`DragPictureOverlay`). Not checked on screen.
- X4 tests: FolioRecordedPlace, DeckRecordedPlace, JPEG encoding of the image export and per-window macro editor close (`UnsavedWorkRegistry.PendingIn`) are now tested. The video options prompt, image-only drop centring, ribbon keepTab after load and high-contrast detection are tested since queue block gaps2; the hidden-text print path is tested since queue block F6.
- Pre-existing at the base, not from X4b: `Round201IconButtonNameTests` (HistoryListSlot `_main`), `DesignRulesTests` line cap (ShellWindow, FolioEditor) and `SourceRulesTests` (`LedgerStatusSegments._aggregates`) fail; the duplicate `diagnostic.open00x` keys were fixed here (the later, used texts kept).
- Join: `Directory.Packages.props` changed (Tmds.DBus.Protocol pinned), so `--changed` selects everything; run it in parts.
- Done 2026-12-20 (queue block gaps2): (2026-12-20, user decision) Deck's right inspector column (transition/animation) is hidden until needed: it opens with the Transition and Animation commands and remembers being left open.
- Done 2026-12-20 (queue block gaps2): (2026-12-20) Ribbon regression from the new Home undo group: at 1280 px Ledger (and likely Folio) Bold drops into the font group's overflow while grow/shrink stay visible. Fix the reduction order (shrink the undo group first, keep bold/italic/underline before grow/shrink); restore the 1280 px width in LedgerEditorTests.
- (2026-12-20) Folio Ctrl+Plus / Ctrl+Minus no longer zoom (Ctrl+= is subscript, as in Word); zoom stays on Ctrl+wheel and the status bar, consistent with the Ledger decision.
- Done 2026-12-20 (queue block gaps2), except the live checks of _GTK_EDGE_CONSTRAINTS and the read-only portal: (2026-12-20, X4b leftovers) ShellWindow back over the line cap (867); Folio/Deck status writers only watched the focused editor; live checks of _GTK_EDGE_CONSTRAINTS (needs a tiling WM) and the read-only portal.
- Done 2026-12-20 (queue block F6): hidden runs set through `FolioEditor.Change` printed because `Change` did not mark the editor's layout stale (the print path reused the old layout); it now does. Normal print and PDF (same printable and renderer) leave hidden runs out, the screen renderer never draws them (`FolioPrintMarkupTests`).
- Done 2026-12-21 (queue block PRINT): per-window status writes are tested for Folio (`FolioGeneratedAndWindowStatusTests`) and Deck
  (`DeckSlideStatusTests`).


## Planned for 0.23.0 (user, 2026-12-21)
- Interface density setting (in progress), Ledger solver options/engines/report (done, block SOLVER), pivot slicers and several grouping
  levels (done, block PIVOT), printer properties, linked paste as a picture and periodic refresh.
  levels, printer properties; linked paste as a picture and periodic refresh (done, block LINKS).
- Done 2026-12-21 (queue block MEDIA): Deck audio and video can start by themselves, with the slide or after the previous
  effect, besides on click (model, PPTX and ODP timing, media panel, slide show, generator probe).
- Done 2026-12-21 (queue block XLSXREV): Ledger writes recorded changes to XLSX as shared workbook revisions; XLSX023 only
  for workbooks with tables.
- Defects from the Windows runs of 2026-12-21 (battery-state, W22 and W22C).
- Visual battery of the interface density on Windows and Linux ([gui-battery-density.md](gui-battery-density.md)): after
  everything above is finished and pushed; its defects are fixed, `work` is squashed onto `main` and pushed, and then
  work **stops**: the audit cycle waits for the user's word (user, 2026-12-21).
- Release 0.23.0, by the agent this once (user, 2026-12-21; the general rule that only the user releases stands): when
  everything above, density battery included, is finished, squashed and pushed, run `pulse-cmd.py bump minor --push`,
  follow the packages workflow until it succeeds (on a failure fix the cause and start it again with the same tag),
  publish the draft release 0.23.0 and stop. Audits wait for the user.
- Defects from the second Windows run of 2026-12-21 (battery-state, W22C); the first list, W22, is fixed (worklog, "Queue
  block W22").

## Leftovers of block W22 (2026-12-21)
- To see again on Windows: AutoSum and other `=` shortcuts on a layout where `=` is a shifted digit (the layout is asked
  through a system call that Linux does not use), row height after redaction, header trace, connection test with a
  missing ODBC driver.
- Done 2026-12-21 (queue block PRINT): Folio lines with the redaction mask glyph keep the height of their own font; tabbed and
  justified right-to-left shape paragraphs run from the right; removing the fill of a default shape gives its text the
  automatic colour.

## Leftovers of block PRINT (2026-12-21)
- To see on Windows: the driver's own dialog from the Properties button (it opens over the window, its choices reach the
  job), duplex, colour, tray and quality on a real or virtual printer, `DeviceCapabilities` values of real drivers.
- macOS: the printer options come from `lpoptions`, as on Linux; not run on a Mac.
- Not seen on screen, covered by tests only: an "after previous" effect waiting for a medium of unknown length in the show,
  tabbed and justified right-to-left shape text, the line height with the redaction glyph.

## Leftovers of blocks LINKS and XLSXREV (2026-12-21)
- Ledger records only cell content changes. Recording row and column insertion and deletion, moves, sheet insertion and
  renaming (and formats), with review, acceptance and rejection, ODS (`table:insertion`, `table:deletion`, `table:movement`) and
  XLSX (`rrc`, `rm`, `ris`, `rsnm`, `rfmt`), is a feature of its own. Read from an Excel file, structural revisions only move
  the cell changes that precede them.
- To see in Microsoft Office: a workbook of ours with recorded changes in Excel, linked pictures of ours in Word and PowerPoint.
- A linked picture inside a Folio group neither refreshes nor stores its link.
- ~~Touch menu drawer~~ (user, 2026-12-22, for 0.23.0): done 2026-12-22, decision 45; log "Touch menu drawer (2026-12-22)".

## For 0.23.1 (2026-12-22)
- Windows: dragging a tab of an inactive window activates it but does not tear it off; a second drag is needed.
- Windows: Ctrl+Shift+0 (the "=" key on the Italian keyboard) does nothing in Folio; release builds do not write the
  dispatcher's debug line, so log it at information level once when a shifted digit maps to a character.
- The command palette's first result for "densita" is "Impostazioni" (opens at Generale); the setting entry should rank first.
- Release 0.23.1, by the agent this once (user, 2026-12-22): when the three items above are fixed and their tests are
  green, squash onto main, run `pulse-cmd.py bump patch --push`, follow the packages workflow until it succeeds, publish
  the release 0.23.1, then start the audit cycle (four areas, one test pass at the join).

## Leftovers of round 338 (2026-12-22)
- 338-4: FIXED (Excel meaning with the English convention; Round338CeilingFloorTests).
- 338b-7 / 338b-13: date cache fields, ISO date filters and refreshOnLoad when rowItems cannot be written are not yet seen
  in Excel; refreshOnLoad turns "refresh on open" on after a reopen.
- 338b-8: the cursor position per sheet is not saved in either format.
- 338b-10: a held scroll-bar arrow repeats at a fixed rate (no acceleration).
- 338b-15: the Ledger text box is placed at once (no drawing step); check live that typing starts in the box after the
  command palette.
- 338b-16, 338b-17: fill options glyph and page-break preview to be checked live.

## Leftovers of round 342 (2026-12-22)
- 342-15: Ctrl+click on headers or cells adding a second range needs a multi-area selection model (Ledger keeps one
  range): `SheetSelection`, the active context's `Selection`, every command reading it, the painters, copy and the
  macro API would have to take a list of ranges; not done in round 346 (too wide for a fixing round).
- 342-2: a list editor inside the sort dialog (AutoFill from the user sort lists done in round 346).
- 342-14: paste options "values and number formats", "keep source column widths", "picture" and "linked picture" need
  new paste parts.
- 342-7: two text columns at the left of a chart selection should become two-level categories as in Excel; now the
  second is dropped.
## Leftovers of round 344 (2026-12-22)
- 344-25: placeholder size and weight are still written as direct formatting because the model copies the layout seed
  into each placeholder paragraph. Since round 348 a master text style change rewrites every slide paragraph that still
  follows the seed, so edits reach the slides; files still carry direct formatting. Needs placeholder text that
  inherits from its layout (model change: paragraph properties optional, resolved through the layout at layout and
  write time).
- 344-5: a group is animated through one effect per member (With previous); a group as an animation target (PPTX spTgt
  on the grpSp, ODP draw:g id) is not in the model.
- 344-12: motion path direction options in the effect options; curve paths become lines when their end is dragged.
- 344-21: the presenter preview shows the medium's state and time, not its frames.
- 344-7: ink is not offered to be kept on the slides at the end of the show.
## Leftovers of round 348 (2026-12-22)
- 348-1: objects cannot be inserted or edited on the master or a layout; the master canvas shows a throwaway slide.
  Needs editable master and layout objects (the master canvas editing `SlideLayoutTemplate.Objects` and
  `SlideMaster.Objects` through their own history steps) and a contextual Master ribbon tab.
- 348-11: Summary Zoom and Slide Zoom (needs a zoom object; PPTX p:sldZoom/p:sumZoom in extension lists, no ODF
  equivalent, so our own extension); drawing a custom motion path.
- 348-15: the animation panel opens scrolled to the middle and beside the Format panel; "File" stays highlighted after
  Alt then Esc.
## Leftovers of round 352 (2026-12-22)
- 352-3: caps and tinted colours from a layout list style reach the slide runs, but the layout's own list style still
  does not store caps (seeds have no case).
- 352-9: the Home tab's font, colour and alignment commands do not act on the master placeholder in master view (the
  master toolbar has its own tools).
- 352-14: photo album captions under pictures, all pictures in black and white, rotation, frame shapes, fit to slide and
  album as a new presentation.
- Leftovers 344-25, 344-5 and 348-1 stay as above: the placeholder identity work of round 352 did not need the
  inheriting placeholder text, group targets or editable master objects.
## Leftovers of round 345 (2026-12-22)
- Markdown import and export for Folio (345-8): no reader or writer exists; a missing feature, not a defect.
- Macro editor language combo (345-4): recheck live with a real keyboard whether Return in the open list closes it.
- Ledger range pasted into Deck (345-17): ids of the first column seen left aligned; not reproduced from the code,
  recheck live after the column-width fix.
- JavaScript macros: a timeout or memory stop reports position 1:1, since Jint gives no location without debug mode.
## Leftovers of round 353 (2026-12-22)
- 353-8: the Ledger cell context menu has about 35 rows; group it into submenus (a UX change, it now scrolls within the
  screen).
- 353-11: the new automation peers of the sheet grid, Folio and Deck have not been heard with Orca, NVDA or VoiceOver.
- 353-9: the system proxy path has not been tried behind a real proxy.

## Leftovers of round 350 (2026-12-22)
- 350-10: Alt+= with Spanish and Italian layouts (`setxkbmap es`/`it`, `uiprobe key alt+equal`) works on the fix-350
  build in every state tried (fresh sheet, generated XLSX, frozen panes, after session reopen, command palette, Save As
  dialog): the editor gets the typed digit and Escape. The finder's stuck editor was not reproduced; a headless test now
  drives the real Shift+0 key of those layouts. Recheck live with a real keyboard and a window manager.
- 350-13 (user decision needed): with a non-English interface the sheet separator is `.` (the continental punctuation of
  decision 17, as the formula bar shows), while localized Excel always uses `!`. Switching `FormulaPunctuationConvention`
  continental `Sheet` to `!` would change formula bar, dialogs and messages at once.
- 350-7: a document theme recolours named cell styles only, not charts that use theme accents; the XLSX theme part now
  carries the accents of the applied theme, but in-app charts keep their colours.
- 350-17: the value axis of a pivot chart does not show the value field's number format (no source-linked axis format).
- 350-8: formulas typed into a workbook read from XLSX no longer take an inferred format; Excel assigns one at entry,
  which would need entry-time format assignment.
- 350-6: built-in named styles (Good, Bad, Accent...) are defined with the model default font size (10 pt) even when
  the workbook's Normal font is 11 pt.
## Leftovers of round 351 (2026-12-22)
- Folio ODT round trip of a nested table: after a save by Folio the reference suite draws the inner table overflowing
  its cell and the outer table taller, although table widths, column widths, cell padding and borders written match
  the source file; compare paragraph and cell paragraph styles next.
- Word built-in styles without a counterpart of ours (List Paragraph, No Spacing, macro, Body Text 2/3) keep their
  English names in the styles panel; a localized display-name table for Word built-ins is needed.

## Leftovers of round 354 (2026-12-22)
- 354-16 (user decision needed): Italian interface mixes `.` and `!` as sheet separator (same question as 350-13).
- 354-19: a call to a LAMBDA defined name is upper-cased (`=DOPPIO(21)`): the parser upper-cases every function name
  and knows no list of built-in functions, so it cannot keep the spelling of names that are not functions. Fix by
  giving the canonical printing the workbook's defined names (print a defined name's own spelling) or the parser the
  function registry.
- 354-1 (follow-up): ODS files keep the model default style; check that a workbook's ODS default cell style also
  becomes the catalog default style.
## Leftovers of round 356 (2026-12-22)
- Round 360: Relayout now re-seeds placeholder text from the old layout to the new one (360-8), as master edits already did; the file-level part below stays open.
- 356-9 (suspected, needs PowerPoint): slide runs carry resolved size, bold, italic and theme font because paragraph
  formatting in the model is not nullable (`TextParagraph.FontSize` and friends), so the writer cannot tell inherited
  from direct formatting; `TextRun.Explicit` exists but is not filled consistently. Needs run and paragraph formatting
  that knows its source before the PPTX writer can leave inherited `rPr` empty.
- 356-12: the reference suite shows the time with a header/footer date written as `presentation:date-time-decl` with a
  `number:date-style` (tried: no automatic order, long day and month, the style in styles.xml; all still show date and
  time), so it ignores declaration data styles; writing the date as a text:date field on each page is the next thing to
  try. OnlyOffice showing the footer on the title slide and no slide numbers comes from its ODP import ignoring
  `presentation:display-*`; not reproducible as our defect.
- 356-2: a picture that fills a picture placeholder does not keep the placeholder's `pic idx` (an `ObjectElement` has no
  slot); the layout's picture placeholder is still inherited by PowerPoint, but the picture is a free picture there.
- 356-14: wrapped outline lines wrap back under the bullet instead of hanging (the outline editor is a plain text box).

## Audit count
Audits completed since the last automatic patch release (user rule, 2026-12-22: release every 20, see CLAUDE.md
rule 2-quater): 0 since release 0.23.5 (2026-12-24, after rounds 399-418). Audits are paused by the user until they say so;
the interface languages come first.
- ~~Windows: dragging a tab of an inactive window activates it but does not tear it off~~: done 2026-12-22, log "0.23.1
  fixes (2026-12-22)".
- ~~Windows: Ctrl+Shift+0 (the "=" key on the Italian keyboard) does nothing in Folio~~: done 2026-12-22, same log.
- ~~The command palette's first result for "densita" is "Impostazioni"~~: done 2026-12-22, same log.

## Found at the join of rounds 350-353 (visual check, 2026-12-22)
- Fixed in round 355: Folio formula dialog: on opening, the keyboard focus is in the symbol search box instead of the linear formula field, so typed text goes to the search (expected: the formula field, as the dialog's purpose).
- Fixed in round 355: Folio formula inserted inline: the leading "x" of x = ... touches the left edge of its frame; check the frame's left inset at natural size.

## Found at the join of rounds 354-357 (2026-12-22)
- Deck outline level margins disagree between the model and PPTX: `OutlineLevelFormats.AtLevel` uses n x 36 pt, the PPTX master text styles write n x 36 + 18 pt, and the Deck rulers treat an unset margin as level x 18 pt. Make one source of truth.
- Fixed in round 360: Deck, inserted table: typing after Insert > Table starts in the header row; a look without a header fill rules the header off. Left as designed: a free table is placed by the shared free-area placement below the subtitle without overlap.
- ~~Deck outline level margins disagree between the model and PPTX: `OutlineLevelFormats.AtLevel` uses n x 36 pt, the PPTX master text styles write n x 36 + 18 pt, and the Deck rulers treat an unset margin as level x 18 pt. Make one source of truth.~~ Done in round 361: `TextParagraph.EffectiveMarginLeft` (level x 18 pt when unset) is the one rule; `OutlineLevelFormats` and the PPTX master text styles follow it and promoting or demoting leaves the margin unset.
- Deck, inserted table (visual check at the join of rounds 354-357): typing right after Insert > Table goes to the first cell of the SECOND row, not the header row's first cell; the "Predefinito" style with a header row shows no visible header styling in the editor; the table sits close under the subtitle placeholder.

## Left open by round 361 (2026-12-22)
- Accessibility tree on Linux: about 590 unnamed layout panels per window stay in the AT-SPI tree. Avalonia 12.1.2 gives
  plain panels a `NoneAutomationPeer` and its peers list every visible child; `AccessibilityView.Raw` changes
  `IsControlElement` but the AT-SPI bridge does not filter on it (checked: a raw panel is still a child of its parent's
  peer). Needs a flattening peer on our own containers or an upstream change. Since round 389 the code no longer relies on `AccessibilityView.Raw` anywhere: content is hidden with `ExposedChildrenAutomationPeer` (tabbed dialog pages); the same peer is the tool for flattening other containers.
- Accessibility names "LayerWrapper" (x2), "WindowChrome" and "TitleBar" come from Avalonia's own decoration and overlay
  elements (string literals in Avalonia.Controls), not from our controls; the `ClassNameOverride` style does not reach them.
- Document tab close buttons are no longer in the automation tree since the tabs are a tab list (closing stays on
  Ctrl+W and the tab context menu).

## Found at the join of rounds 358-361 (visual check, 2026-12-23)
- Template gallery: built-in templates show "Modificato il <build date>"; show "Predefinito" (or nothing) instead of a file date.
- Built-in letter template: sender block, date and recipient block run together without the usual spacing; the subject heading sits tight on the salutation. Lay the letter out like a standard business letter in all five languages.

## Not covered by rounds 362 and 364 (/tmp quota ran out, 2026-12-23): give to the next Ledger and Deck rounds
- Ledger: re-checks of round 358 fixes; solver linear and nonlinear; scenario manager; goal seek; validation lists with error alerts; conditional formats with formulas; charts with secondary axes and trendlines through XLSX and ODS; the budget template live in de, en, es, fr.
- Deck: re-checks of round 360 fixes (Morph in the show, outline bullets, layout restyling, prompt text, handout lines, media picture fades, custom show editor, agent calls, table header typing); reopening our PPTX; SmartArt import; text effects; image editing; numbering and footers per section; notes formatting and print; building a slide with the keyboard only.
- ~~Built-in letter template: sender block, date and recipient block run together without the usual spacing; the subject heading sits tight on the salutation~~: done in round 363 (2026-12-23): tight address lines, 0.9 cm after each block and the date, subject 0.5 cm above the salutation, closing with signature space, in all five languages.

## Round 363 (Folio) open points
- Editing exceptions: only regions for everyone grant editing under read-only or comments protection; regions for a
  named user or a group are kept in both formats but give no right in the app (it has no user identity). A
  `w:permStart` placed between paragraphs (body level) is not read; Word places them inside paragraphs. Not yet
  opened in Word.
- The Word protection hash written for a typed password follows the scheme verified for XLSX in round 358; not yet
  opened in Word.

## Not covered by rounds 366-369 (2026-12-23): give to the next cycle
- Ledger: XLSX save of a chart with secondary axis and trendline (live); budget template live in de, en, es, fr; en-GB spelling live; round 365 macro allow-list inside Ledger.
- Folio: TOC in a roman-numbered section; cross-checks of our DOCX in the reference suite and OnlyOffice and reopened in our app; DOCX protection password asked by other readers; editing exceptions through DOCX and ODT; style export/load by category; header cue; list of figures; bibliography; mail-merge preview conditions; chapter numbering preset; table styles in depth.
- Deck: talk template in de, en, es, fr; round 360 re-checks (Morph in the show, outline bullets, layout restyling, prompt text, handout lines, media picture fades, custom show editor, table header typing); SmartArt import; text effects; image editing; numbering and footers per section; notes formatting and print.
- Cross-cutting: macro recording records only allowed commands; allow-list live checks (nextDocument, checkUpdates, openPackaged, externalEdit, settings, other-module commands, refusal while a dialog is open); agent confirmations withdrawn after 2 minutes or on a repeated call; DOCX/PPTX salvage warnings; palette hint; unavailable reasons; About licences; ribbon tab list name; review of MCP paths that open URLs or start processes; ODS with an unusual file name; the PPTX keep-format prompt that seemed to return after "Keep PPTX".
- Tab cycling between drawing objects in Ledger and Folio, as Deck got in round 368 (2026-12-23).

## Not covered by rounds 370-373 (2026-12-23): give to the next cycle
- Ledger: budget template live in en, es, fr; nonlinear solver exact constraints live; scenarios hint and double click; cursor while a validation alert waits; localized conditional-format formulas; allowed ranges in ODS; reopening the secondary-axis chart XLSX in Ledger.
- Folio: TOC inside a roman-numbered section followed by an arabic one; style export to a file.
- Deck: Morph in the show; media picture fades; SmartArt import (needs a PPTX with SmartArt); table header typing; talk template live in de, en, es, fr; format round trips.
- Cross-cutting: agent confirmations live with the MCP client (withdrawal after 2 minutes, repeated call).

## Left open by round 370 (2026-12-23)
- 370-9 remainder: ODS cached values use our own element rather than the reference suite's hidden `table:table-source`
  tables (files from that suite still show those as sheets); defined names that refer to other workbooks are not indexed
  in XLSX; whole-column external ranges (`D:D`) are not parsed; there is no automatic update on opening (only the
  explicit Update in Edit links). The display keeps the full path (`'[/path/file.xlsx]Sheet'!A1`), not Excel's
  `'/path/[file.xlsx]Sheet'!A1`.
- 370-2 remainder: ODS trendline dash needs a chart-object styles part; drawn solid by other readers.
## Round 371 (Folio) open points
- 371-9 follow-up: re-check the bibliography DOCX with the second OOXML reader after the field-shape fix (end in its own paragraph); that reader also dropped the chapter number of a heading numbered through chapter numbering, which is a separate check of how outline numbering is written to DOCX.
- 371-1 follow-up: a DOCX protected by Word 2007/2010 (legacy `w:hash`) has not been opened here; the verifier was checked against the specification's example password only.

## Not covered by rounds 374-377 (2026-12-23): give to the next cycle
- Ledger: secondary-axis chart and trendline style re-checks (370-1/2); "Change source" on a workbook link; ODS side of external references; our files opened in the reference suite's window.
- Folio: re-checks of 371 (editing exceptions by offset and shading, outline presets, caption next style, clock fields from templates, Find Special labels, Ledger protect dialogs); legacy Word 2007/2010 protection with a real file; table handles under forms-only, comments-only and change tracking; master documents live; style export to a file.
- Deck: notes bullets and levels from the keyboard; notes print and handouts live; ODP round trip of rich notes.
- Cross-cutting: multi-window behaviour (needs a window manager on the virtual display); agent confirmations with the MCP client; macro file-chooser refusal from nested dialogs; recorded undo/redo; JS booleans; About list; palette reasons; second-launch hand-off; Keep PPTX; DOCX salvage naming; keyboard navigation of dialogs.
- Done 2026-12-23 (round 379-3): the replay also reads weight and style from the platform typeface, which reports the variable font's bold. Was: printed and PDF bold lost with variable system fonts (Noto Sans): DrawingReplay.PaintGlyphs reads the weight from the glyph typeface, which reports 400 for bold faces of a variable font; take the weight from the run's requested font instead (found at the join of 374-377, 2026-12-23).
- Flash fill refuses when another filled column sits right of the example column inside the current region (Excel ignores columns that do not help); seen live 2026-12-23.

## Not covered by rounds 378-381 (2026-12-23): give to the next cycle
- Ledger: `!` under German, Spanish and French (restart per language) and in conditional-format formulas; password field labels live; Break link re-check; secondary-axis chart and trendline style (370-1/2); our files in the reference suite's window.
- Folio: print preview of chart bold; live copy/paste of sections and linked frames (375-1/5/6); captions in OnlyOffice (375-7); grammar beyond repeated words (scope decision).
- Deck: presenter view (second display); notes bullets and levels from the keyboard; handout printing; corpus SmartArt files.
- Cross-cutting: multi-window (no X11 window manager installed); keyboard navigation of dialogs; macro file-chooser refusal from nested dialogs; recorded undo/redo; JS booleans; second-launch hand-off; Folio in high contrast; the grey close button square in Ledger Format Cells under high contrast (cause not found).

## Left open by round 378 (2026-12-23)
- [x] 378-8 follow-up: closed by round 382 (cause found: unstyled formula cells are recomputed on load by the reference
  suite; they now name the default cell style).
- [x] 378-6 follow-up: closed by round 382 (switching sheets restores each sheet's own cursor).
- [x] `ledger.name.fromLabels` without engine notification: not reproduced in round 382 (formulas recalculate).

## Not covered by rounds 382-385 (2026-12-23): give to the next cycle
- Ledger: `!` under German, Spanish and French; password field labels live; Break link re-check; trendline styles; stock charts with real four-column data; our files in the reference suite's window.
- Folio: translucent strokes and chart bold in PDF (379-2/3) live; drop-cap squiggle (379-9); text moved by drag; our tracked ODT in the reference suite's window; the stale review author filter seen once after Save as DOCX.
- Deck: presenter view (second display); notes bullets and levels; handout printing; corpus SmartArt; org chart connectors live; spin, teeter, wave and wipe in the show.
- Cross-cutting: multi-window; the portal's "Open read-only" checkbox live; settings.json nested objects ignored without warning (decide: warn or accept).
- Closed 2026-12-23 (round 387-1): Folio Merge documents does not carry formatting differences (Compare does since round 383).
- Embedded chart series colours follow series position: adding a series in the middle shifts colours (seen at round 384).
- Rich text draws bold as SemiBold on screen while the PDF embeds Bold: the PDF font request carries only bold or not (round 384).

## Not covered by rounds 386-389 (2026-12-23): give to the next cycle
- Ledger: round 382 fixes live (conditional operands with formulas, chart number formats in Italian, workbook theme in charts, label overlap, Err:540, names-from-labels dialog, stock-chart notice); `!` in German, Spanish, French; trendline styles; print preview margins.
- Folio: Compare with inserted paragraphs live; paste a real table into the chart grid (isolated clipboard); style organizer and update-style-from-selection live; lists restarting or continuing across sections; the reference suite exporting our ODT chapter field as empty.
- Deck: presenter view; handout printing; corpus SmartArt; org chart connectors; show animations beyond spin; Paste table in the chart data editor; subtitle relayout (384-6).
- Cross-cutting: multi-window; a real input method (IBus); recent-list focus after pinning.
- Windows: very slow first start of a new build (measured 2026-12-23 on the VM with a ReadyToRun Release build of rounds 390-393, freshly unpacked): Avalonia set-up 24.6 s, then the "Services" step 56 s, all of it in the service registrations (2124 registrations, 53 assemblies loaded meanwhile, about 1 s per assembly); the provider build itself now takes 6.5 ms; the watchdog showed the interface thread responsive throughout. Total 87 s to the first frame; the next start takes about 11 s. The cost is the first load of each assembly (Windows Defender scans it). Options to study: fewer, larger assemblies on the startup path; registrations that do not load module assemblies until needed; letting the installer pre-load the assemblies once after an install or update so the scan happens before the user starts the app.

## Open after round 388 (2026-12-23)
- Ledger and Folio OOXML connector writers still map Top/Left/Bottom/Right to sites 0-3 for every shape (`SheetShapes.SiteIndex`, `DocxConnectorCodec`); use `OoxmlConnectionSites.Index(target, site, end)` as Deck does.
- Folio insert chart: the picker preview should use the document theme accents, as Deck now does.
- Folio table resize bars: pass border segments for merged cells, as `DeckTableEdges.Grid` does.
- Deck: why re-selecting the current slide while a table is selected hid the table text (trigger removed in round 388); check live.
- PPTX slide-level Text placeholders (Comparison, ContentWithCaption, PictureWithCaption) still read back as Body; layouts were fixed at the join of 386-389.

## Not covered by rounds 390-393 (2026-12-23): give to the next cycle
- Ledger: interface in German, Spanish, French live; solver reports through XLSX/ODS; scatter margins and the ODS file-name field in the reference suite.
- Folio: ODS/XLSX and semicolon CSV as merge sources; one file per record outputs; forms and merge outputs in the reference suite and OnlyOffice.
- Deck: photo album file types; chart preview palette; slide size scaling of tables and groups; resize bars on merged cells; empty title format from a reference-suite ODP; gallery effect on a group; presenter view; black/white screen and go-to-slide live.
- Cross-cutting: a real printer; Folio .dotx templates and Folio print preview; a PDF/A validator.
- The PPTX, XLSX and DOCX writers build OpenXmlCharacterGuard in their constructors instead of receiving it by injection (join of 390-393).
- Ribbon refresh on module context changes is wired only in App.axaml.cs, so headless shell tests must call RefreshSurfaces by hand; move that wiring into the shell composition (join of 390-393).

## Not covered by rounds 394-397 (2026-12-23): give to the next cycle
- Startup (round 397-1 follow-up): still loaded before the first frame without being needed: PulseOffice.Agent (its registrations name its types; move them behind a factory when `agent.enabled` is off), System.Net.Http/Security (Google Fonts and Fontsource sources take an HttpClient when the font catalog is built), Formats.OpenXml (format descriptors; move them to PulseOffice.Formats), Data.UI and Scripting.Editor (command constructors), System.Text.Encoding.CodePages (CSV reader constructor), System.Runtime.Numerics (engineering functions); measure the first start on the Windows VM with the new "Assemblies loaded at the first frame" log line.
- Ledger: round 390 re-checks of scenarios, lone surrogate saves, XLSX outline attributes, &Z/&F print fields, goal seek and solver with thousands; names in charts; name manager scopes; conditional formatting on large sheets.
- Folio: master documents; OnlyOffice cross-checks; labels and envelopes in the reference suite beyond the page count.
- Deck: items left from rounds 390-393; the round 388 table-text check; theme font changes through the theme dialog; applying a theme from a file (no command).
- Cross-cutting: a real printer; a PDF/A validator; Folio .dotx templates; shortcut import/export live (duplicate keys may throw inside ImportAsync; conflicting imported bindings accepted); palette live in English, Spanish, French.

## Round 395 (Folio) open points
- 395-2/395-4/395-9 follow-up: section note properties, note reference runs in note bodies and file merge sources (`textFile`/`spreadsheet`, `mailingLabels`) not yet opened in Word; check with the second OOXML reader too.
- 395-3 remainder: ODT note citations restarting per page are written as a running count (pages are known only to the layout).
- Deck: entering text editing in a placeholder on the first key is slow (Debug), so the first typed character can be lost to the X11 keymap race with xdotool; measure in Release and make the first key cheap (2026-12-23).

## Not covered by rounds 399-402 (2026-12-23): give to the next cycle
- Ledger: XLSX without page setup and ODS diagnostics texts (round 394 re-checks); pivot report filters, number grouping, filter by colour and Top 10 live.
- Folio: labels page count, merge preview, merge file sources, forms-only paragraph commands (round 395 re-checks); vertical text directions other than bottom-to-top.
- Deck: master view and new layout re-checks; theme shadow from PPTX; PPTX slides following later master edits in other suites; with-previous and until-end-of-slide timing in the show; keyboard on section headers; audio; macro call cost in Release (70 ms per call in Debug made a 77-slide macro hit the 30 s cap).
- Cross-cutting: Folio .dotx templates; CPython; the agent's files level; the palette in French.

## Left open by round 399 (2026-12-24)
- Ledger pivots: the values axis is in the model and crosses both formats (round 399-4), but our renderer still lays
  value fields out in columns when `ValuesAxis` is `Row`; drawing them as an innermost row level (geometry, item
  lookups, chart links, XLSX row items) is still to do.
- Ledger sort dialog: colour and icon levels list the marks found with the header guess at opening; a level whose mark
  list changes after toggling "Data has headers" keeps its index.
## Open after round 401 (2026-12-24)
- 401-4 rest: a motion path cannot yet be resized, rotated or moved as an object (frame handles on the path), nor its start moved apart from the object; the custom path is drawn only with the polygon pen (no curve or scribble pen for paths).
- 401-5/401-2: macro-api.md was edited by hand in the generated format; if `The_macro_api_reference_matches_the_catalog` fails, regenerate it with the write variable of that test.
## Round 402 open points (2026-12-24)
- Per-macro entries in the shortcut editor (a key for one document macro): today the key goes to "Run macro…"
  (`*.macro.run`, Alt+F8) and the palette finds each macro by name; per-macro bindings need dynamic shortcut targets.
- Startup (402-14): move the OOXML format descriptors (extensions, names, filters) from Formats.OpenXml to
  PulseOffice.Formats so the composition no longer loads Formats.OpenXml before the first frame; give the Data.UI and
  Scripting.Editor command dependencies `Lazy`/factory form; split the agent service registrations so neither Agent
  assembly loads before the first frame. Count the first-frame assemblies live after the round 402 deferrals.
- 402-7: check in real Excel, Word and PowerPoint that the `urn:pulseoffice:macros` custom XML part is kept on save.
- [closed, round 410] Startup assembly check: the xUnit runner preloads System.Runtime.Numerics and others, so the in-process check ignores them; run the composition in a child process to catch early loads of those too (2026-12-24).

## Not covered by rounds 403-406 (2026-12-24): give to the next cycle
- Ledger: round 399 pivot re-checks, sort by colour/icon through both formats, sort dialog colour level after toggling headers, Group submenu, pivot commands outside a pivot.
- Folio: section protection and hidden sections; line numbering dialog live; page number restart per section; round 395 re-checks (labels, merge preview, merge file sources, forms-only commands).
- Deck: motion path editing live, embedded sound round trip, transition fallbacks, outgoing slide state during transitions; cell borders and fill on the ribbon; split cells through a round trip; linked-table paste from a saved Ledger file.
- Cross-cutting: Python macros on sheet events and sandbox texts live; macros in DOCX and PPTX live; files locked by another process (Windows).

## Left open by round 403 (2026-12-24)
- 403-8: the name box cannot select a multi-area reference or a name defined as a union until Ledger has multi-area
  selection (342-15).
- 403-10 (rest): pie, radar, stock or 3-D groups beside other groups are still not read, now declared (XLSX255, ODF290,
  round 415); DOCX and PPTX read such charts through the same code without declaring them. A scatter on its own value
  axes is placed over the categories (1 = first category), as Excel does when it shares the column axes. Stacked or
  horizontal groups inside a combination are drawn as clustered columns (the files keep them).
- 403-5 / 415-9 (minor, a block of its own): a table's look is baked into cell formats. Drawing it from
  `DatabaseRange.StyleName` and `Banding` below explicit formats also needs: custom table styles with differential formats
  in XLSX (our look names mean nothing to Excel), a baked copy in ODS that our reader can tell from explicit formats
  (ODF spreadsheets have no table look), the capture for clipboard, Folio and Deck, and baking on "convert to range".
  Doing only the painting would lose the look in every other application.
- [closed, round 410] EmbeddedObjectUpdateTests has a test over 5 s since round 405 (ODT embedded sub-document repacking): make it fast (2026-12-24).
- [closed, round 410] ScrollBarAutomationNames.Attach registers global Avalonia class handlers that stay for the whole test process; tests that attach must use the same catalog as the others in the process (the round 389 test now uses Italian). Give tests a way to detach, or attach once per process in a fixture (2026-12-24).

## Not covered by rounds 407-410 (2026-12-24): give to the next cycle
- Ledger: labels from cells, Update all, link refresh on source save and the on-open notice live; error bars in the reference suite.
- Folio: loading styles from an unreadable or encrypted template live; OnlyOffice cross-check; merging documents.
- Deck: motion paths, embedded sound, transition fallbacks (incl. the ODP fallback fidelity item); live re-checks of 405-2/3/4/6/7; Ledger range paste; chart Design section; embedded spreadsheet in the reference suite; OnlyOffice; z-order.
- Cross-cutting: drag and drop between windows; round 406 Save a Copy, too-long path, read-only volume, untitled HTML/EPUB title, Alt+F8 wording live; Ledger .txt filter live; Python macros on sheet events; macros in DOCX/PPTX.

## Left open by round 407 (2026-12-24)
- ShapeStylePropertyAuditTests PPTX runs 6.1 s since round 409: make it fast (2026-12-24).
- Ledger manual calculation: opening a manual workbook still recalculates once during preparation (the engine builds its
  graph by computing); and "calculate before save" (XLSX `calcOnSave`) is read and written but saving does not recalculate
  a manual workbook first (the save path has no access to the document's engine).
- Implicit intersection display marks only operator operands and the cell result; a range passed to a function's scalar
  parameter (for example `ABS(B1:B4)`) is not marked, because scalar positions are known only at evaluation. Unchanged
  text keeps the cell; an edited formula of that kind becomes dynamic.
- Workbook links: `ExternalBookLinks.Localize` (engine, no access to `IHostSystem`) still compares folders ordinally.

## Not covered by rounds 411-414 (2026-12-24): give to the next cycle
- Ledger: Ctrl+Shift+Enter live, false #REF! on new external references, automatic series colour, X error bars (407 re-checks); printing with comments; workbook structure protection live; OnlyOffice; labels from cells, Update all, link refresh.
- Folio: 408 re-checks (thread resolve, UnknownChange, compare anchoring, filtered-empty text); OnlyOffice; wrap types other than square; image compression live.
- Deck: Merge Shapes in Folio and Ledger live; text box formatting panel; smart guides; presenter view on two monitors; OnlyOffice; sorter multi-selection hide/duplicate.
- Cross-cutting: encoding-loss prompt and localized encoding names through the save flow; Ledger formatted-text paste; formatted text with tables into Deck/Ledger; dialog sweep in Spanish and English; Orca itself.
- File locking (user decision, 2026-12-24): read and write Office's owner file (~$name beside the document, Office's format: owner name, as Excel and Word write it) in addition to our .~lock.<name># file, so a document open in Office shows as busy in PulseOffice and the other way round. No OS-level deny-write handle on the document (option 2 declined). Next cycle, cross-cutting fixer.
- Folio, medium (found while fixing round 412, confirmed with a throwaway layout test): a picture inline in a header or footer paragraph gets no `ObjectBox`, so it is not drawn on screen, in print or in PDF. `PageFrames.Stories` emits the lines and nobody places their inline objects (only `ObjectFlow.Inline` does, for body lines, table cells and frames); `FootnoteFlow.Area` looks the same for notes (read in code, not tested). Placing them also has to settle hit testing and selection, which read `PageBox.Objects`.

## Left open by round 413 (2026-12-24)
- Presenter console placement on two real monitors (round 413 decides the screens; not seen live).

## Open from round 414 (2026-12-24)
- 414-1 [platform] Caret offset, character, word and line review of document text for screen readers: Avalonia 12.1.2 has no text provider and its Linux bridge reports caret offset 0 for every field; look again when Avalonia gains one.

## Not covered by rounds 415-418 (2026-12-24): for the next cycle, when audits resume
- Ledger: printing with comments; labels from cells, Update all and link refresh on source save live; X error bars; automatic series colour; filter on an unprotected sheet; reopening a smoke XLSX in Excel.
- Folio: updating linked pictures; endnotes at section end; OnlyOffice comparison.
- Deck: Merge Shapes in Folio live; text box formatting panel; smart guides; duplicate of several slides in the sorter; master editing; media; layout picker; presenter console on two monitors.
- Cross-cutting: real Office for the owner file; a second live instance; a really killed process; formatted text with tables into Deck and Ledger live; Spanish and English dialog sweep; Orca.

## Open from round 416 (2026-12-24)
- Folio: body text does not wrap around a floating header or footer object that reaches into the body, as Word does; the object is drawn behind the text.
- Folio, minor (seen live, already so before the round): clicking the header text of a later page opens the header for editing but the view jumps to its copy on the first page, because `ILayoutQueries.Caret` returns the first instance of a repeated paragraph; it should prefer `FolioEditor.RegionPage`.
- Folio: a picture with a wrap polygon in ODT is cut to that polygon by the reference suite, which treats the ODF contour as a clip; nothing is lost when the polygon follows the visible outline (Word's own polygons), and the text wraps exactly. To check in Word: turned text boxes, wrap polygons and through wrapping written by Folio.
## Left open by round 417 (2026-12-24)
- 417-22 (401-4 rest): motion paths as objects (resize, rotate and move the path with frame handles, move its start apart
  from the object, curve and scribble pens for paths). The path is a string of an effect, not a placed object: it needs
  its own selection, handles and undo steps in the canvas, too much for a fix before a release.
- Theme-linked colours cover fill, gradient stops and line of drawn shapes. The text colour of a drawn shape, the shapes
  of masters and layouts when the theme changes, and Folio and Ledger shapes (no theme change there) keep fixed colours.
- A flipped picture cropped to a shape is written with the outline mirrored but the picture fill as it is, because a
  bitmap fill has no mirror in OpenDocument; other suites show the picture unflipped, ours reads the flip back.
- Cross-cutting: a second live instance (two accounts or two machines on one shared folder); formatted text with tables into Deck and Ledger live; Spanish and English dialog sweep; Orca.

## Left open by round 418 (2026-12-24)
- Office owner file against real Office: whether Excel and PowerPoint respect a `~$` file alone (Word documents it, for
  the other two no source was found), whether Office needs the hidden attribute, the names Word gives to macro and
  template files, and the first byte with double-byte code pages.
- CSV: a plain Save of an opened file keeps its line endings, but the separator, number language and encoding come from
  the export defaults of the interface language, not from the file (`SpreadsheetDocumentService.ConfigureWriterAsync`).
  Keeping them needs a choice: the language detected for a file without decimals is not the user's own, and a kept
  legacy encoding needs the character-loss question before saving, as TXT has.
- Slow tests still over 5 s: ShapeStylePropertyAuditTests PPTX (7.3 s on a busy machine even with a one-layout master: one
  package round trip per property), the first architecture test of a process (it parses the sources), LanguageSwitchTests
  and the first test of each class that starts the app; the density sweep shards are not sized from recorded times.
## Left open by block RTL (2026-12-24)
- New sheets stay left to right with a right-to-left interface; the sheet's own property is one command away. Other suites differ
  by language and version: a choice for the user.
- Done 2026-12-24 (block RTL-FIX): Deck masters added or re-themed later and text typed into new shapes follow the interface
  direction.
- Not seen: Windows and macOS (native menu bar, system file dialogs, caption side), a real translation, a screen reader.
## Left open by block RTL-FIX (2026-12-24)
- Deck: a date, footer or slide number moved on a single slide (its own position in the slide, not in master or layout) goes back to
  the place of the layout; there is also no command to move them in the master view.
## Found while translating (2026-12-24), to fix after the visual battery of the languages
- Ledger, right-to-left sheets: `CellValuePainter.Paint` works out left and right before `GridViewport` mirrors the drawing, so numbers
  and right-to-left text under General sit at the left edge of the cell, and explicit left and right look swapped too (seen in
  the Persian budget template; same code for Arabic and Hebrew). To check together: overflow into the neighbours, wrapped
  and rotated text, hashes, in-cell editor, links under the pointer (`GridCellLinkTarget`).
- Ledger, printing and PDF: `PulseOffice.Sheets.Printing` never reads `Worksheet.RightToLeft`: a right-to-left sheet seems to be printed
  from left to right. To verify on paper and in the preview.
- Ribbon titles in Korean break inside a word when they wrap in a narrow window; the density sweep does not report it.
- Thai (and Lao, Khmer, Burmese) line breaking: interface texts wrap only at spaces and are otherwise cut at any letter (no word
  dictionary in the text layout); in Folio `IdeographicBreaks` knows only East Asian ranges and `LineBreaker.Choose` cuts at the
  overflowing character, so a leading vowel can lose its consonant and ะ า ำ can start a line. At the least never cut inside a
  syllable cluster; word breaks need a dictionary with a compatible licence.
- Number fields always show Latin unit names ("mm", "cm") because the catalog has no texts for them; translated texts of the same
  dialog use the local ones (Cyrillic "мм" in the labels dialog, seen in Bulgarian).
- Turkish: the percent button gives `0.00%` (shown "50,00%") while a typed `%50` gets `%0`; NUMBERVALUE reads the sign only at the end;
  clipart, font and agent command searches do not fold letters.
- Smart quotes always type “ and ” whatever the language of the text (`AutoCorrect.cs`): German, Polish, Czech „ “ or „ ”, Finnish and
  Swedish ” ”, French « » with spaces, Russian and Greek « »... The pair must follow the language of the text, as word processors do;
  the description of the option in every catalog says what the app does today and must follow.
- Language tags with a script (read in the code while translating Serbian, not reproduced): `OdtLanguageTag` (OdtFoundation.cs) splits the tag
  in two, so "sr-Latn-RS" would be written with `fo:country="Latn-RS"`, and ignores `fo:script` on reading; `LanguageProperty` (cell styles)
  would write `fo:country="LATN"`; `OdfLanguageCodec` drops the script; `LanguageTag.Parse("sr-Latn-RS").Canonical` gives "sr-RS", so Latin
  text may get the Cyrillic dictionary. Check DOCX, XLSX and PPTX too, and uz, az, bs, zh.
- View menu: the submenu `menu.view.layout` (normal view, page breaks, full screen) is called "View" inside the View menu, in English and most
  languages; it needs its own name in every catalog (Estonian already has "view modes").
- Ribbon large labels (`RibbonLargeLabel`) can leave a lone "…" on the second line in languages that write a space before the ellipsis; the
  sweep does not report it (Slovenian uses a no-break space).
- Folio, Protect document: a long password label narrows the choice field beside it, so a long option is cut once chosen; the sweep measures only the
  option shown at first (found in Macedonian).
- Deck, Header and Footer: the "Notes and handouts" tab still shows the hint about the bottom of the slides (to verify).
- Fixed date patterns ("d MMMM yyyy" in `HeaderFooterDateFormats`, `FolioFieldOptions`) ignore the word order and the particles of the language: Catalan
  "1 de gener de 2027", also Spanish and Portuguese "1 de enero de 2027", Hungarian, Lithuanian, Latvian, Basque, Chinese, Japanese and Korean
  year first, Czech and others with a dot after the day. Read in the code; check also genitive month names in cells (`GetMonthName`).
- View ribbon: the zoom box always writes "100%", while the status bar follows the order of the language (Basque "% 100", Turkish "%100").
- Ledger: the descriptions of "Distribute horizontally" and "Distribute vertically" (`command.ledger.object.spread*.description`) say "Aligns the selected
  objects", in English and, translated, in the other languages.
