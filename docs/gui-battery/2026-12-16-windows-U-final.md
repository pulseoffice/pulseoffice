# GUI battery, area U, final recheck on Windows (2026-12-16)

Build a1249d7c on the Windows 11 VM, window maximised, Italian interface, light theme first, then dark, then German.
Screenshots in `.worktrees/battery-state/shots-U-win3/`.

## Earlier FAILs (Windows and Linux U rechecks)

| Item | Result | Note |
|---|---|---|
| Zoom popover from the status bar | PASS | Fully inside the window: title, presets, slider, Annulla and Va bene visible |
| Chart: double click on a part opens its section | PASS | Title opens Titoli, bar opens Serie |
| Pivot field settings clipped | PASS | Combos and boxes fit the panel |
| Anchoring combo text (Italian, German) | PASS | Ends with an ellipsis ("Sposta con le celle senza ridi…", "Mit Zellen verschieben, Größ…") |
| Protecting with the chart selected | PASS | Format panel turns read-only at once, with a note |
| Deck theme panel slide jump | PASS | Slide 3 selected, Ardesia from the panel and from the ribbon: view stays on slide 3 |
| Deck language panel banner | PASS | Language applied while editing a title: no "document changed" banner |
| Mail merge preview content | PASS | Merged value inside a table, and the table grid shows in the preview (the preview uses the interface font, without the document's bold or centring) |
| German: background panel button | PASS | "Hintergrund zurücksetzen" wraps onto two lines |
| German: transition option "Nur per Tastatur oder Fernbedienung" | PASS | Wraps, not cut |
| Deck tables: Tabella tab after inserting | PASS | Tabella and Oggetto tabs appear at once |
| Ledger fill swatches cut (German, dark) | SKIP | Did not insert a shape this time |

## Changes since the last recheck

| Item | Result | Note |
|---|---|---|
| Folio drop-down content control with search | PASS | Search box above the items, "mo" filters to Monza, Enter fills the control; dark theme fine |
| Deck transition preview on the slide | PASS | Hovering a tile plays the transition on the stage, and clicking applies it (panel and ribbon gallery) |
| Pivot create asks for the destination sheet name | PASS | Small modal "Foglio di destinazione" (Pivot2), then the field panel opens |
| Pivot editing opens the panel | PASS | "Modifica tabella pivot" opens Campi della tabella pivot |
| Text to columns, remove duplicates, subtotals in panels | PASS | All three in the side panel; subtotals preview live and Annulla restores |
| Comments only in balloons (Ledger, Folio) | PASS | Balloon editor with "click outside to save"; Folio shows the margin balloon |
| Charts edited only in the Format panel | PASS | "Modifica il grafico…" opens the Format panel |
| Mail merge in stepped panel | PASS | Origine, Campi, Anteprima, Destinatari, Risultato |
| Data import in stepped panel | PASS | Origine, Anteprima, Risultato |
| Table edge "+" buttons follow the layout | PASS | Deck and Folio: column and row added, buttons move to the new edges |
| DOCX fixed-column table round trip | PASS | Saved as DOCX: `tblLayout fixed`, four 2409-twip `gridCol` values; reopened with the same widths |
| Home tab after opening files | PASS | Ledger, Deck and Folio open on Home |
| Chart Series section combos clipped | FAIL (minor) | Marker "Automaticc" / "Automatisc" and line style "Durchgehe" cut with no ellipsis; label "Esplosione del punto (%" cut (chart-dblclick-bar-series.png, de-chart-series-combos-clipped.png) |
| Chart data labels in German | FAIL (cosmetic) | Check box "Kategoriename" wraps in the middle of the word ("Kategoriena / me") (de-chart-datalabels-wrap.png) |
| Deck text box under the command palette | FAIL (cosmetic) | While editing a title, opening the palette draws the title box empty behind the veil; the text comes back when the palette closes (deck-title-text-hidden-under-palette.png) |

## Items left untried last time

| Item | Result | Note |
|---|---|---|
| Ledger thesaurus | PASS | Text panel with synonyms of "casa"; Sostituisci writes "abitazione" |
| Dragging pivot fields between zones | PASS | Nome from Rows to Columns; the pivot rebuilds |
| Validation list search | PASS | Alt+Down opens the list with a search box; "al" leaves alfa and albero; Enter picks |
| Enter direction setting | PASS | Settings, Ledger, "A destra": Enter moves A15 to B15 |
| Fill to | PASS | "Riempi in basso" copies B16 to B17:B18 |

## Themes and language

| Item | Result | Note |
|---|---|---|
| Dark theme on the new surfaces | PASS | Subtotals, pivot panel, transition panel, drop-down list |
| German on panels | PASS with FAILs above | Background, transition, anchoring fine; chart Series and data labels as above |

Totals: 34 items; 30 PASS, 3 FAIL (1 minor, 2 cosmetic), 1 SKIP.
