# GUI battery, area U, final recheck on Linux (2026-12-16)

Build: `.worktrees/linux-test` at a1249d7c, Xvfb 1600x1000, offline network namespace, Italian light first, then German
dark, then German dark at 125 % (`AVALONIA_GLOBAL_SCALE_FACTOR=1.25`). Tester id u4.

## Earlier FAILs

| Item | Result | Notes |
|---|---|---|
| Deck theme panel slide jump (tables-001.odp, slide 3, "Ardesia", Annulla) | PASS | Preview stays on slide 3, Annulla stays on slide 3 and clears the modified mark; same in German dark at 125 % with "Schiefer" |
| Ledger status-bar zoom popover at 100 % | PASS | Fully inside the window: title, text, presets, field, slider, Annulla and Va bene |
| Ledger status-bar zoom popover at 125 % (German dark) | PASS | Fully visible, "OK" and "Abbrechen" inside |
| Chart double click on legend | PASS | Format panel opens with "Legenda" expanded (also German 125 %: "Legende") |
| Chart double click on title | PASS | Opens "Titoli" with the title field |
| Anchoring combo text | PASS | Ellipsis now: "Sposta con le celle senza ridi…", "Mit Zellen verschieben, Größ…" |
| Protecting the sheet with the chart selected | PASS | Panel rebuilds at once: notice "Il foglio è protetto…", anchoring combo disabled |
| Pivot field settings clipped | PASS | Combos fit in Italian 100 % and German 125 % |
| Language "of all text" banner while editing a title | PASS | Applying it while editing the title shows no stale-change banner; status bar "Lingua della presentazione: it-IT" |
| German labels: background panel reset button | PASS | "Hintergrund zurücksetzen" wraps on two lines |
| German labels: transition option | PASS | "Nur per Tastatur oder Fernbedienung" wraps |
| Deck table tabs right after insertion | PASS | "Tabelle" and "Objekt" tabs appear as soon as the table is inserted |
| Mail merge preview content (table grid, soft hyphens) | SKIP | Needs a data connection; none configured offline within the time box |
| Replace colours field (Windows only) | SKIP | Windows-specific item, not rechecked |

## Changes since

| Item | Result | Notes |
|---|---|---|
| Folio dropdown content control with search | PASS | content-controls-001.docx: clicking the control opens a list with "Cerca nell'elenco"; typing "pat" filters to "pattern1", Enter replaces the value |
| Deck transition preview on the slide | PASS | Choosing "Tendina" plays the wipe on the stage (from the previous slide), then the slide comes back |
| Pivot creation: sheet name and panel | PASS | Small modal with veil asking the target sheet ("Pivot1"), then the field panel opens beside the new sheet; "Aggiorna dopo" present |
| Text to columns only in a panel | PASS | Side panel with separators, preview, Annulla/Va bene |
| Remove duplicates only in a panel | PASS | Side panel with column list |
| Subtotals only in a panel | PASS | Side panel with live preview in the grid; Annulla restores the data exactly |
| Comments only in balloons | PASS | Ledger "Inserisci commento" opens an inline balloon; click outside saves, hover shows it, status "Commento salvato" |
| Charts edited only in the Format panel | PASS | Double click opens the Format panel sections; no chart editor dialog |
| Mail merge in a stepped panel | PASS | Folio "Origine dei dati": steps Origine, Campi, Anteprima, Destinatari, Risultato |
| Data import in a stepped panel | PASS | Ledger "Externe Daten importieren": steps Quelle, Vorschau, Ergebnis |
| Table edge "+" buttons follow layout | PASS | Folio: buttons move with the table when the Styles panel opens; Deck: same when the Design panel opens |
| DOCX fixed-column table round trip | PASS | A copy of tables-001.docx with `tblLayout fixed` and a 1500 twip first column saved with "Mantieni DOCX": `tblLayout fixed`, the grid widths and `tblW 8904 dxa` kept |
| Home tab after opening files | PASS | Ledger, Folio and Deck files open on Home/Start |
| Deck thesaurus from the caret | PASS | Caret inside "Casa" (no selection), Ctrl+F7 looks up "Casa" |
| Deck thesaurus capitalisation | PASS | "abitazione" replaces "Casa" as "Abitazione" |
| Deck thesaurus: keyboard focus after Sostituisci | FAIL (minor, new) | After Sostituisci the panel shows its idle text but typing goes nowhere: focus does not return to the text being edited (deck-thesaurus-after-replace.png) |

## Notes
- Deck's transition pane stays beside every side panel; at 125 % with the Design panel open the slide drops to 49 % (known, audit queue: Deck transition pane with a side panel).
- Logs: only the expected offline update failure (`Network is unreachable (api.github.com:443)`); no unhandled exceptions.

Totals: 30 items; 27 PASS, 1 FAIL (minor, new), 2 SKIP.
