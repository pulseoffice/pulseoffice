# GUI battery, area U, last recheck on Windows (2026-12-16)

Build 6da9d82b on the Windows 11 VM, Italian interface (100%), then German for the chart panel. Display scale 125% is not available on the VM.
Screenshots in `.worktrees/battery-state/shots-U-win4/`.

| Item | Result | Note |
|---|---|---|
| Deck thesaurus while editing a title, then typing | PASS | Ctrl+F7 on "casa", "dimora", Sostituisci; typed text lands in the title ("Dimora zzq") |
| Folio thesaurus, then typing | PASS | "La dimora zzq" |
| Ledger thesaurus, then typing | PASS | Typing after Sostituisci edits A1 |
| Pivot from the command palette | PASS | "Foglio di destinazione" asked in a popover under the title-bar search, no veil |
| Pivot from the ribbon | PASS | Popover under Inserisci, Tabella pivot; Va bene creates Pivot1 and opens the field panel |
| Chart Series combos (Italian, German) | PASS | "Automati…", "Durchge…" end with an ellipsis; tooltip shows the full text |
| "Esplosione del punto (%)" label | PASS | Wraps between words |
| German data labels "Kategoriename" | PASS | Shown as "Kategorien…" with tooltip "Kategoriename", no split inside the word |
| Deck narrow window with background panel | PASS | Transition pane folds, slide about half the window width; pane returns when the panel closes |
| Deck title text under the command palette | PASS | Title text stays visible outside the palette card and after closing it |
| German at 125% display scale | SKIP | Display scale changes not available on the VM |

Note (cosmetic): the disabled "Valore di divisione" / "Teilungswert" box placeholder is cut at the panel edge without an ellipsis.

Totals: 11 items; 10 PASS, 1 SKIP.
