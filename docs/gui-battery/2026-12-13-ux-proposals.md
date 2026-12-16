# UX proposals (sub-area V2.1, 2026-12-13)

Proposals only: nothing here is implemented until the user approves it. They come from the modals and flows that the
visual passes V1.1 to V1.4 judged dated or clumsy on Windows with version 0.18.0. No user was observed and no task was
timed, so the benefits are judgements, not measurements. Effort is a first estimate made without a design:
S = days, M = one or two weeks, L = several weeks, for all the modules involved.

Ordered by expected impact. Proposals 1 and 2 are foundations for several of the others.

| # | Proposal | Modules | Effort | Decision |
|---|---|---|---|---|
| 1 | Contextual ribbon tabs for the selected object | all | M | Approved 2026-12-16 |
| 2 | One "Format" side panel with live preview | all | L | Approved 2026-12-16 |
| 3 | AutoFilter as a popup on the column header | Ledger | M | Approved 2026-12-16 |
| 4 | Chart editing in a side panel, on the real chart | all | L | Approved 2026-12-16 |
| 5 | Comments typed in the balloon | all | M | Approved 2026-12-16 |
| 6 | Animations in a side panel with a ribbon gallery | Deck | M | Approved 2026-12-16 |
| 7 | One Find panel, no separate Find and Replace modal | all | S | Approved 2026-12-16 |
| 8 | Picture tools on the picture | all | M | Approved 2026-12-16 |
| 9 | Pivot table panel beside the live table | Ledger | L | Approved 2026-12-16 |
| 10 | Conditional formatting gallery and rules panel | Ledger | M | Approved 2026-12-16 |
| 11 | Table editing in place | Folio, Deck | M | Approved 2026-12-16 |
| 12 | Styles edited in a panel with live preview | all | M | Approved 2026-12-16 |
| 13 | One print surface | all | M | Approved 2026-12-16 |
| 14 | Checks and lists as panels | all | M | Approved 2026-12-16 |
| 15 | Guided flows for data | Folio, Ledger | L | Approved 2026-12-16 |
| 16 | Small modals removed | all | S | Approved 2026-12-16 |

## 1. Contextual ribbon tabs for the selected object

- **Today:** Ledger and Deck have no tab for a selected picture, shape, chart or table, so their commands are spread over
  Insert and Layout, mostly disabled. Folio has an Object tab that is always visible, also when nothing is selected.
- **Proposed:** a tab that appears when an object is selected (Picture, Shape, Chart, Table, and Pivot in Ledger) and goes
  away with the selection. The current tab does not change by itself.
- **Benefit:** commands are where the user is looking, and the fixed tabs lose their disabled buttons.

## 2. One "Format" side panel with live preview

- **Today:** shape style, position and size, text format, media options and object properties are separate modals that
  cover the object being changed. Shape style stacks three tab strips; Object properties shows two pairs of fields with
  the same names and different meanings.
- **Proposed:** one panel whose sections follow the selection (fill, line, effects, size and position, text, media).
  Every change shows at once on the object, and one round of changes to a field is one undo step.
- **Benefit:** no guessing followed by OK and Undo; one thing to learn for the three modules.

## 3. AutoFilter as a popup on the column header

- **Today:** the filter button opens a modal in the middle of the window, far from the column.
- **Proposed:** a popup under the button: sort commands, search, value list with counts, and conditions, colours and
  top items in folded sections. Esc or a click outside closes it. Standard and Advanced filter share one condition
  builder.
- **Benefit:** the most frequent data command in a spreadsheet stays next to its data.

## 4. Chart editing in a side panel, on the real chart

- **Today:** a modal with tabs and a small preview, whose colours may differ from the document.
- **Proposed:** the chart in the document is the preview; a panel holds type, data, axes, series and labels, and a click on
  a part of the chart opens its section.
- **Benefit:** the result is visible at its real size and colours. Depends on 2 for the common sections.

## 5. Comments typed in the balloon

- **Today:** a modal with one field, in all three modules.
- **Proposed:** an empty balloon opens beside the text, cell or slide with the caret in it; click outside to save, Esc to
  give up. Replies work the same way.
- **Benefit:** the commented content stays visible while writing.

## 6. Animations in a side panel with a ribbon gallery

- **Today:** a modal over the slide that is being animated, and a ribbon tab with two buttons. The Transition modal repeats
  what the panel and the ribbon already offer.
- **Proposed:** an effect gallery on the ribbon with preview on the slide; the panel holds the order, timing and options of
  the selected effect. The Transition modal goes away.
- **Benefit:** effects are seen on the slide while they are set.

## 7. One Find panel, no separate Find and Replace modal

- **Today:** a Find panel and, separately, a Find and Replace modal that covers the results.
- **Proposed:** the panel gains a folded Replace row with Replace and Replace all; Ctrl+H opens it unfolded on Windows and
  Linux, with another shortcut on macOS, where Cmd+H hides the app.
- **Benefit:** one place, with the document visible.

## 8. Picture tools on the picture

- **Today:** Crop asks for four percentages without a preview. Corrections and Colour are two overlapping modals. Replace
  colours shows four unlabelled rows.
- **Proposed:** crop with handles on the picture; corrections and colour as one section of the Format panel, with live
  preview; replace colours with one row, a picker that takes the colour from the picture, and "add another".
- **Benefit:** direct manipulation instead of numbers.

## 9. Pivot table panel beside the live table

- **Today:** a modal with a small preview.
- **Proposed:** a field panel next to the table on the sheet, updated after each move, with an "update later" switch for
  large data.
- **Benefit:** the table is built by looking at it.

## 10. Conditional formatting gallery and rules panel

- **Today:** small icons and a modal per rule.
- **Proposed:** a ribbon gallery with the usual rules, previewed on the cells, and a panel that lists, orders and edits the
  rules.
- **Benefit:** common rules take one click.

## 11. Table editing in place

- **Today:** Folio asks for row height, column width and the number of rows in modals. Deck edits content, styles, borders
  and margins in separate modals.
- **Proposed:** cells edited on the slide, buttons to add rows and columns at the table edge, and sizes, styles and borders
  in the Table tab of proposal 1.
- **Benefit:** tables work alike in Folio and Deck.

## 12. Styles edited in a panel with live preview

- **Today:** the Folio style editor is a modal with eight tabs; Format Cells is a large modal with empty areas.
- **Proposed:** the styles panel opens the chosen style in place, with sections instead of tabs and the document as the
  preview. Format Cells stays a modal, but sized to its content.
- **Benefit:** the effect on the whole document is visible before confirming.

## 13. One print surface

- **Today:** Print preview and Print are two modals; Printer setup is a third with two fields.
- **Proposed:** one full-window surface with options on the left and pages on the right.
- **Benefit:** what is printed is always in view.

## 14. Checks and lists as panels

- **Today:** accessibility issues, named ranges, scenarios, the bibliography database, AutoText and sections are modals.
- **Proposed:** panels with a list, "go to" and actions on each row. Deleting a bibliography entry becomes a command of
  its row instead of a checkbox.
- **Benefit:** the user can fix one item, look at the document and go on.

## 15. Guided flows for data

- **Today:** mail merge and external data go through several modals in sequence.
- **Proposed:** one panel with visible steps: source, fields, preview, result. In Ledger, text to columns, remove
  duplicates and subtotals preview their effect on the sheet.
- **Benefit:** the user sees which step comes next and can go back.

## 16. Small modals removed

- Zoom, column width, insert and delete cells, go to sheet: small popovers beside the control.
- Hyphenation, title page, abstract: ribbon options.
- Password protection: one dialog instead of two.
- Keyboard shortcuts: one dialog instead of two with the same title.
- Deck header and footer, background, theme and masters: panels with the slide as the preview; the outline view becomes a
  tab of the slide pane; custom shows move into the show settings.
- Resolution check: a message in the status bar.

## Suggested order

Start with 1, 3, 5 and 7: they change frequent tasks and do not depend on the Format panel. Then 2, which 4 and 8 build on.
The others can follow one at a time.
