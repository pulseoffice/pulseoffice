# GUI battery, Windows, final recheck after area V (2026-12-13, build app9)

Italian and German, light and dark, 1920x1010 and 1000x700, 100% scale. Screenshot names refer to the local folder
`shots-RC2` of the battery state. Items left open on purpose in `docs/audit-queue.md` are not repeated.

## Function

| Check | Result | Note |
|---|---|---|
| Deck: redact selected text | PASS | Only the selected word is masked, the rest of the title stays |
| Ledger: Subtotals then undo (l52s.ods) | FAIL | Totalling Amount: Ctrl+Z fails with `KeyNotFoundException '#0!B15'`; the name Amounts stays B2:B22 and the outline stays. Totalling Double only: undo is correct |
| Ledger: object dragged from another window lands under the pointer | PASS | Deck group dropped at D17, the cell under the pointer; one step |
| Torn-off window: close prompt on screen | PASS | Also with the window partly outside the screen |
| Deck: resolved comment marked in the review panel | PASS | "· risolto" after the slide number, text dimmed |
| Ledger: row inserted inside a legacy array refused | PASS | Message shown; sheet unchanged |
| Paste Special, Formatted text and Image into Folio | PASS | One undo step each; the image is selected |
| Range as a picture on the clipboard | PASS | 364x218 bitmap for 3 columns by 7 rows; Paint and WordPad are not installed, so the paste itself was not tried |
| Copy of a large range | PASS | A1:Z3000 (30,000 filled cells) copied in under a second |
| Folio: Ctrl+End | PASS | Caret at the end of the last page |
| Deck: pasted external image left selected | PASS | |
| Embedded sheet: open in the app, change, save, twice | FAIL | Each save adds one step in the host and the embedded file is updated, but the picture in the host (and in the saved ODT) keeps the old values |
| Ledger: AutoFilter sorts numbers as numbers | PASS | List and "Dal più piccolo" both numeric |
| Ledger: in-cell editor grows and wraps | PASS | |
| Ledger: right-click on a chart | PASS | Object menu; the cell cursor stays |
| Deck: long words and long table cells, editor and show | PASS | Whole text, rows grow |
| Deck: show tool bar and context menu | PASS | |
| Deck: Right key in the presenter view | PASS | Advances at the first press |
| Deck: pane grip, width kept after restart | PASS | |
| Deck: sorter size slider | PASS | |
| Deck: hidden slides marked | PASS | Struck number and faded slide in the pane and in the sorter |
| Deck: glue point mode | PASS | Ends with Esc and when another document is opened; selection works afterwards |
| Ledger: chart on another sheet follows an inserted row | PASS | Compact range and per-series ranges both shift |

## Appearance

| Surface | Result | Note |
|---|---|---|
| Side panel tabs (Navigator, Review, Spelling, History, Styles) | PASS | Icons plus the name of the open tab, nothing cut; light and dark |
| Settings: switches, sections, selected row | PASS | Light and dark |
| Focus ring on check boxes; spinners | PASS | Ring around box and label; arrows readable |
| Print, Print preview, Page setup | PASS | Print: light, German and 1000x700; not captured in dark |
| Character dialog | FAIL | With a font that is not installed (Liberation Serif, the default) the preview is drawn in a sans face while the page uses a serif one |
| Folio comment margin, dark | PASS | Names of open comments readable; resolved ones are dim |
| Ledger dark grid, light fills, conditional colours | PASS | |
| Ledger selected row and column headers | FAIL | Number and letter about 3:1 on the selected header, light and dark |
| Ledger shown comments, comment tooltip | PASS | Shown comments of near rows cover each other |
| Ledger formula bar expand button | FAIL | Empty box, no icon |
| Sparkline dialog | PASS | Previews with the real data |
| Pivot table dialog with fields | FAIL | Grows below the window: the footer with Annulla and Crea cannot be seen; two scroll bars, one over the fields |
| Format Cells, Font tab | FAIL | Preview text still tiny inside three nested frames (L18) |
| Format Cells, Background tab | FAIL | One preview now, but a number is drawn at the left of the cell |
| Header and footer icons | PASS | |
| Validation: list, input message, error previews | PASS | |
| Ribbons, three modules, Italian and German, full width | PASS | Dark: five Ledger and four Deck tabs looked at, Folio not |
| Home ribbons at 1000x700 | PASS | German and Italian, light |
| Deck thumbnails: pane, sorter, Transitions panel, Go to slide | PASS | Same content as the slides |
| Media player with five media | PASS | |
| Animation and Interaction dialogs | PASS | Only without effects and without an action |
| Transition dialog | FAIL | 1000x700: "Solo da tastiera o telecon", sound name cut, sliders over the number boxes; fine at full width |
| Notes pane and notes view, comment markers | PASS | |
| Show settings | PASS | |
| Custom shows with a show in the list | FAIL | Slide titles reduced to "1…" and "…", heading "DIAPOSITIVE DELLA P" cut, German too |

## Other defects met

| Where | Result | Note |
|---|---|---|
| Ledger chart editor | FAIL | Reopened, it shows the default series ranges instead of the stored ones; Applica without changes overwrites them |
| Ledger typing after a sheet switch | FAIL | With an object selected on the sheet left, text typed in a cell of the new sheet is dropped |
| Ledger Subtotals over a legacy array | FAIL | Not refused: the array is split, Double totals 1316 instead of 1712 |
| Sheet pasted in Folio as an embedded object | FAIL | Last row cut at the bottom of the frame |
| Two windows | FAIL | The unfocused window takes the accent, zoom label and History list of the focused one |
| Deck at 960 px with the slide pane widened | FAIL | The slide shrinks to 2% and disappears; the pane does not give way |
| Deck focus colour | FAIL | Text fields have a neutral ring, combo boxes a red one (Interaction, Show settings) |
