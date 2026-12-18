# GUI battery, Windows 11 VM, sub-area W-verify (2026-12-18)

Build: main as of 0.19.1 (C:\Users\Enrico\pulsebattery). Interface Italian (German for item 4). Light theme, then dark re-check.

| Item | Result | Note |
|---|---|---|
| 1 Picture tools: crop overlay | FAIL | Overlay works (dimmed area, handles, Enter applies) in Ledger, Folio, Deck, but the kept part is stretched to fill the original frame instead of the frame shrinking; on a rotated Deck picture the overlay is drawn unrotated and the crop lands on the wrong side |
| 1 Picture tools: eyedropper, live preview | PASS | Eyedropper picks #BFF9E2 from the thumbnail, replacement previews live; brightness spinner previews live (typed digits apply only on commit) |
| 2 Chart side panel | PASS | Ledger, Deck: double click on title, legend, series opens Titoli, Legenda, Serie; sections fit; dark fine |
| 3 Styles in side panel | PASS | Folio style edit sections fit the narrow panel (one open at a time); Ledger Format Cells tabs not clipped; cosmetic: "Spazio prima 11,3386 pt" |
| 4 Conditional formatting | PASS (minor) | Hover preview, popover with prefilled value, Enter applies, rule editor in panel, German fine; arrow keys move the grid selection until Tab puts focus in the gallery; panel tab title clipped "Formattazione c..." |
| 5 Deck pages | PASS | Theme (live preview, slide kept, switching document reverts), background, change master in panel; header and footer and master elements are modals by design with live preview, Esc reverts; minor: slide behind any veil loses title and picture |
| 6 Popovers | PASS | Status-bar zoom flyout anchored and inside the window, Enter applies 150 %; right-click "Inserisci righe..." opens at the click point; ribbon zoom is a combo, no flyout |
| 7 Validation list search | PASS | Alt+Down, filter, Down, Enter, Esc returns focus to the grid |
| 8 AutoFilter near edges, dark | PASS | Popup stays on screen (extends past the small window), dark fine |
| 9 Comment balloon and mentions | FAIL | Balloon stays open when clicking the picker, but a mouse click on a suggestion does not insert it (keyboard does); Folio and Deck show no mention picker at all after "@" |
| 10 Modals | PASS | Mail merge, data import, text to columns, subtotals (live, Esc reverts), remove duplicates; Ctrl+Enter advances; cosmetic: import step 3 says "Fine" but the button is "Inserisci" |
| 11 Remote archive modal | PASS | Empty state and add form fine (cancelled); dates not checkable without an archive |
| 12 Contextual tabs, accordions, macro docs | PASS | Tabs highlighted in the three modules; one section open at a time; diagnostic members last after a separator in another colour |
| 13 Printing to Microsoft Print to PDF | PASS | Folio 1, Ledger 6, Deck 4 pages, not blank; GdiPrintSpooler log lines, no errors |
| 13 mp4 export | PASS | H.264 1600x900, 12 s, 360 frames |
| 13 Slide show media | PASS | Embedded audio and video play in the app's player, no errors in the log |
