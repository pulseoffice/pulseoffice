# GUI battery U recheck (UX redesign, wave 2) — Windows — 2026-12-16
Windows 11 VM, build 73bc2d07, Italian interface, light theme, mostly maximised window; German and dark theme rechecked at the end. Display scale changes: SKIP (not available on the VM).

## Earlier FAILs (Windows and Linux U1 passes)
| Item | Result | Note |
|---|---|---|
| Conditional formatting gallery with hover preview (Ledger Home) | PASS | Tile gallery in the drop-down; hovering a data bar previews it on the cells; Esc leaves nothing |
| Side panel when switching module | PASS | Ledger rules panel open, new Deck shows its own inspector; pivot field panel closes on another sheet |
| Zoom popover from the status bar | FAIL (major) | Still clipped: title, first preset ("50 %") and "Va bene" cut at the window's right and left edges (zoom-popover-clipped.png) |
| Column width and Insert rows from ribbon drop-downs | PASS | Open as popovers beside the button (title "Inserisci righe..." keeps the menu ellipsis, cosmetic) |
| Chart: double click on a part opens its section | FAIL (minor) | Double click on the chart title or a bar leaves "Tipo di grafico" open, Titles/Series closed (chart-dblclick-title.png) |
| Chart selection after clicking a cell | PASS | Handles and Grafico tab leave |
| Undo step names | PASS | "Annullato: Inserisci grafico Istogramma", no ellipsis |
| Protected sheet with an object selected | PASS | Panel shows the protected note, sections disabled |
| Pivot field settings clipped | FAIL (minor) | Combos and boxes still cut at the panel's right edge ("Nome (Righ", "Nessun raggruppam", "Etichette dalla A all") (pivot-settings-clipped.png) |
| Pivot panel on other sheets | PASS | Closes on Foglio1, Tabella pivot tab back on the pivot sheet |
| Rule editor / side panel tab strip | PASS | Icon tabs, generic glyph for pages without icon (three identical glyphs side by side are hard to tell apart, cosmetic) |
| Folio edge "+" over modals | PASS | Drawn under the palette veil |
| Folio Find format/style combos | PASS | Fit; "Una corrispondenza" reported correctly |
| Shortcut editor Esc with focus in search | PASS | |
| New window placement and status | PASS | Torn-off Deck window inside the work area, its own status bar |
| Mail merge preview | PASS (cosmetic) | Merged value and table text shown; table drawn without borders and a long word broken mid-word |
| Mail merge recipients and footer (German) | PASS | Rows wrap, footer buttons stacked and visible |
| AutoText "New from selection" | PASS | Enables after selecting with the panel open |
| Thesaurus annotations and wording | PASS | Notes as secondary text; only the word inserted ("dwelling", keeps English, not flagged); "Nessun sinonimo per questa parola" |
| Language panel banner | PASS | No stale banner |
| Spell check after hyphenation | SKIP | Hyphenation on, but no word was hyphenated in the sample text; no false flags |
| Deck theme panel slide jump | PASS | Previewing Ardesia keeps slide 1; Annulla restores |
| Deck ribbon theme hover preview | PASS | (deck-theme-hover.png) |
| Deck header/footer and background panels (German) | PASS / FAIL (cosmetic) | Footer note horizontal, "Anwenden" visible, fill type is a drop-down; "Hintergrund zurücksetz" button text cut (deck-background-de-reset-clipped.png) |
| Ledger fill type tabs (German) | PASS / FAIL (minor) | Drop-down "Farbe"; the swatch grid's last column is cut at the right edge (ledger-fill-swatches-clipped-de-dark.png) |
| Ledger anchoring combo (German) | FAIL (minor) | "Mit Zellen verschieben, Größe n" cut (ledger-anchoring-combo-clipped-de.png) |

## Items skipped last time
| Item | Result | Note |
|---|---|---|
| Dark theme | PASS | Start page, Deck, Ledger, Folio, protection dialog, unsaved-changes dialog |
| German labels on the new panels | PASS with FAILs above | |
| Format panel sections, picture tools | PASS / FAIL (minor) | Picture tab without taking the current tab; Picture section, greyscale live; crop mode handles. Replace colours: eyedropper replaces the colour, but "Colore da sostituire" still shows "Nessuno" (replace-colours-field-nessuno.png); add another row works; undo restores |
| Protected Ledger sheet | PASS | |
| Folio ribbon options | PASS | Hyphenation and title page groups with number boxes |
| Folio list panels | PASS | AutoText, bibliography database, accessibility check, styles open as list panels |
| Pivot panel | PASS (partial) | Starter table and field panel; drag between zones not tried |
| Ledger list panels | PASS | Names, scenarios, accessibility (with fix action) |
| Guided data flows | PASS | Remove duplicates and subtotals preview on the sheet, Annulla restores; Import data steps with preview inserted on the sheet, Annulla removes it |
| Issue #5 features | PASS (partial) | Hide outside used area survives ODS and XLSX reopen, Show all; data form with search and criteria; Insert rows with a count. Validation list search, Enter direction and Fill to: not tried |
| Deck tables | PASS / FAIL (minor) | Cell editing, edge "+" adds a column, Table section opens from "Margini e direzione". The Tabella/Oggetto tabs appear only after clicking the table, not right after inserting it (deck-table-inserted-no-tab.png); the edge "+" buttons stay at the old place when the slide is relaid out by a side panel opening, also over text in Folio (deck-table-plus-stale.png, deck-table-plus-stale-2.png, folio-table-plus-stale-mailmerge.png) |
| Design panels | PASS | Header and footer with live preview, background, theme, outline tab, custom shows as a tab of the show settings |
| Onion skin, narrow window | PASS | Previous slide ghosted; inspector steps aside at 720 px and returns when wide |
| Thesaurus in five languages | PASS | Folio: it, en, de, es, fr; Deck title text (it). Ledger not tried. Replacing "Veloce" gives "rapido" (case not kept, cosmetic) |
| U1.6 file round trips | PASS (note) | DOCX with a centred-header table reopens without sliver columns, but the equal widths become 161/89/89 by content (docx-reopen-table-widths.png) |

## Other observations
- Opening a file (ODS, DOCX) selects the View ribbon tab instead of Home (minor).
