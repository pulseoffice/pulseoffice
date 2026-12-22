# Density battery on Windows 11 (2026-12-22)
Windows 11 VM, build C:\Users\Enrico\pulse23 (W23), interface in Italian, density set through `appearance.density` in
settings.json and the app restarted, plus once live from Settings. Themes L (light), D (dark), HC (high contrast).
Partial pass: the Linux FAIL list rechecked first, then Windows-specific surfaces. Screenshots in the tester's scratch
folder (w23d).

| Item | Density | Theme | Result | Note |
|---|---|---|---|---|
| Exit | all | all | FAIL (major) | every exit (4 of 4) ends in `[FTL] Unhandled exception from AppDomain.UnhandledException`: InvalidOperationException "The calling thread cannot access this object" from `DensityService.Dispose()` (DensityService.cs:46, ResourceDictionary.OnRemoveOwner) during `ApplicationExit.Run()`; the process lingers 10-20 s and a launch in that time silently does nothing (hand-off to the dying instance) — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| A1 Settings > Aspetto | T, C | L | PASS | three names and explanation; "?" chip centred on the text block; spin boxes now have side-by-side arrows |
| A2 live change | C/M/T | L | PASS | mouse and keyboard (Down on the focused combo) change it at once; focus and page kept; settings.json updated |
| A3 restart | C, M, T | L, D, HC | PASS | first frame already in the chosen density |
| B1 caption buttons, snap layouts | T | L | PASS | hovering maximise shows the Windows 11 snap layouts; maximise and restore work; heartbeat never behind a control |
| B1 menu bar at 736 px | T | L | FAIL (minor) | in a 736x520 window (restored size) the menu bar runs under the caption buttons: "Strum" cut, "Aiuto" unreachable, no overflow |
| B2 Ledger tabs 1280x800 | T | L | PASS | all eight tabs whole |
| B2 Ledger Visualizza 1000x700 | M | HC | PASS | zoom box shows "100%" whole (Linux fix holds) |
| B2 Folio tabs 1920 | T | L | PASS | "Liberation Serif", "Una colonna", "Prima pagina" whole |
| B2 Folio tabs 1000x700 | T | L | PASS | Visualizza keeps the Mostra labels (Linux fix holds) |
| B2 Folio Home 1280 | T | L | PASS (note) | font box "Liberation…" trimmed, but the row is full |
| B2 Folio Revisione 1280 | T | L | FAIL (cosmetic) | Commenti and Protezione still bare icons with about 170 px free at the right — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| B2 Deck Visualizza 1920 | T | L | FAIL (cosmetic) | Mostra now labelled, but Griglia still six bare icons with about 500 px empty — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| B2 Deck Transizioni 1000 | T | L | FAIL (cosmetic) | gallery still three effects with about 230 px empty at the right — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| B2 Deck tab row 1000 | T | L | PASS (note) | "Strumenti" ends 2 px from the window edge |
| B3/B4 context menus: cell, row header, sheet tab | T | D | PASS | rows grown, inside the screen; the long cell menu shifts up and scrolls |
| B8 notification history | T | D | PASS (note) | text "Inviato alla stampante: 1 copie" (should be "1 copia"; not density) |
| B8 command palette | T | L | FAIL (cosmetic) | the "Modelli di Deck" row has no icon while every other row has one (not checked in C) — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| I3 key tips | T | D | FAIL (cosmetic) | the tab key tips (H, I, L…) overlap the bottom of the tab labels and the menu tip "E" covers the active tab's top line — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| C1 Scenari panel | T | L | FAIL (cosmetic) | tool bar still wraps: up/down arrows alone on a second line (known left on Linux) — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| C2 AutoFilter 1280x800 | T | L | PASS | hangs from the cell, sort buttons whole, footer on one line |
| C2 paste options | T | L | PASS (note) | glyph reacts and its menu is in Touch size; it stays drawn while another cell is being edited, and goes on Esc |
| D1 Inserisci funzione | T | L | PASS | argument fields 44 px |
| D1 Gestione macro | T | L | PASS | language box whole |
| D1 Tabella (Folio) | T | L | PASS | style grid and options fit at 1280x800 |
| D2 Formato celle | M | HC | PASS | tabs and footer visible at 1000x700 |
| D2 Risolutore | T | D | PASS | fits; "Valore preciso" wraps to a second row of the choice |
| D2 Stampa | T | D | PASS | layout, preview and footer fine |
| D3 unsaved changes | T | L, D | FAIL (cosmetic) | the multi-document version quotes the name with straight quotes ("Ledger1"), the single one with «Ledger1» — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| D printer driver Properties | T | D | FAIL (minor) | the driver dialog opens at the screen's top-left corner, not over the app; landscape picked there is not reflected (preview, Orientamento "Automatico" and the printed PDF stay portrait) — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| D print to file (Microsoft Print to PDF) | T | D | PASS (note) | the driver's save dialog also opens at the top-left corner; the PDF (A4, 1 page) is correct; log "Printed 1 pages" |
| E1 cell editor 100 % | T | L | PASS | one row high |
| F2 table edge buttons | T | L | FAIL (minor) | the "+" buttons are still about 22 x 22 px in Touch (Linux fix expected larger targets) — fixed 2026-12-22 (worklog "Windows density battery fixes (2026-12-22)") |
| F2 header bar | T | L | PASS | "+ Intestazione" is a large chip |
| F2 comment editor | T | L | PASS | opens below the commented line |
| G2 slide show tool bar | T | L | PASS | buttons grown, tooltip readable |
| C vs pre-density build | C | - | SKIP | no pre-density build on the VM |
| I2 display scale | - | - | SKIP | not available on the VM |
| H2, B5 tear-off, second window | - | - | SKIP | known W23 blocker |
| Not reached | | | SKIP | A4-A6, B6-B7, C1 other panels, D1 full list, E2-E4 rest, G1, H1/H3/H4, I1, I4, I5 (context) |
