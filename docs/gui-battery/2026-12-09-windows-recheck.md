# GUI battery final recheck on Windows (build app7), Windows 11 VM, 2026-12-09

Recheck of fixes that had no live verification. Light theme, Italian interface.

| Item | Result | Note |
|---|---|---|
| Deck: slide-pane thumbnails are scaled copies | PASS | d32l.odp: fonts and objects proportional to the slide |
| Deck: in-show video talk.mp4 plays in real time | PASS | Progress about 10% at 2 s, 50% at 9 s, near the end at 16 s, ended by 23 s |
| Deck: show pen draws | PASS | Ctrl+P then drag leaves a red stroke |
| Deck: presenter view opens in front of the show | PASS | "Vista relatore" window above the show |
| Deck: Set Up Show "in a window" | PASS | Show opens in a normal window |
| Deck: first key after the show opens works | PASS | Right arrow advances to slide 2 at once |
| Deck: theme on d32l.odp (multi-master) changes every slide | PASS | Ardesia applied to all 12 slides |
| Deck: RTL text in d12.odp body box | PASS | Right-to-left applied while editing; typing does not freeze, squiggles shown |
| Deck: Slide title / Author / File name fields while editing | PASS | Inserted without freezing; real values (title text, Enrico, d12.odp) |
| Deck: freehand line is unfilled | PASS | "Linea a mano libera" draws an open stroke ("Forma a mano libera" is the filled one, as intended) |
| Deck: photo album keeps aspect | PASS | Only 32x32 square samples on the VM: drawn as circles, not stretched (non-square images not checked) |
| Deck: paragraph Move Up/Down from the palette while editing | PASS | Reachable and acting; the moved paragraph was not the one the caret seemed to be in (see report) |
| Deck: bold/italic at a collapsed caret applies to typed text | PASS | |
| Deck: comment reply | PASS | Reply shown nested under the comment |
| Deck: comment resolve | PASS (weak) | Resolve button stays pressed; the comment card shows no resolved marking |
| Deck: redact selected text masks only the selection | FAIL | With "85598" selected in a text box, "Oscura il testo selezionato" asks "Oscurare tutto il testo di questa casella?" and redacts the whole box |
| Deck: multi-selection Duplicate/Delete on 3 slides | PASS | 12 -> 15 -> 12 |
| Ledger: F9 / Recalculate redraws | PASS | RAND() changes on F9 and on Ricalcola |
| Ledger: Find scrolls to the match | PASS | C151 scrolled into view and selected |
| Ledger: Data Validation on l31v.ods B4 | PASS | Whole number between 35 and 218 |
| Ledger: Split view | PASS | |
| Ledger: Ctrl+PageDown/PageUp switch sheets | PASS | |
| Ledger: Ctrl+Enter fills a selection | PASS | D5:D7 |
| Ledger: Alt+Enter line break in a cell | PASS | |
| Ledger: inserting a row inside an array formula is refused | SKIP | Ctrl+Shift+Enter sent by SendKeys did not create a CSE array (gave a dynamic spill), so no array to test against |
| Ledger: Subtotals then undo leaves nothing | FAIL | Rows and outline go away, but the named range Amounts stays Main.$B$2:$B$22 (was $B$2:$B$12), so =SOMMA(Amounts) in B14 becomes circular: 293000, then 586000 after F9 (was 2930) |
| Ledger: sheet Right-To-Left mirrors grid and tabs | PASS | |
| Ledger: special character during in-cell editing is kept | PASS | Insert > Special characters > Symbol: "ab§" committed |
| Shell: palette runs only the highlighted enabled entry | PASS | Arrowed to "Commento", Enter opened the cell comment dialog |
| Shell: drag an object between two windows | PASS | Ctrl+Alt drag from torn-off Deck window into the Ledger main window: pasted into "Sheets" (placed at A1, not at the drop point) |
| Shell: Open Embedded Object on an embedded .ods | PASS | Opens as a tab in this app, status "saving updates the object" |
| Shell: side-panel tab strip not clipped | PASS | All tabs visible (long labels ellipsised) |
