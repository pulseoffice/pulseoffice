# Visual battery: interface density

Requested by the user on 2026-12-21. Runs on **Windows 11 (VM) and Linux**, after all the work planned for 0.23.0 is
finished. After its fixes are pushed, work stops; the audit cycle starts only when the user says so. Never both systems at once. Results go to
`docs/gui-battery/<date>-<system>-density-<section>.md`: item, density, theme, PASS/FAIL/SKIP, one line. Every FAIL,
cosmetic ones included, is fixed and rechecked on both systems.

## Method
- Densities: **C** Compact, **M** Comfortable, **T** Touch. Unless an item says otherwise it is looked at in all three,
  in the light theme, then the marked items (*) again in dark and high contrast.
- Window sizes: 1920x1040, 1280x800 and 1000x700. Interface in Italian; section I covers the other languages.
- C is compared with the same screen of the last build before the density work: no difference is allowed.
- For M and T each screenshot is checked against this list:
  1. no text cut, wrapped badly or drawn over something else;
  2. no control out of its container, under a scroll bar or off the window;
  3. icons, text and check boxes centred in their rows; same height for controls on one line;
  4. sizes really grow from C to M to T, with no element left at the old size;
  5. popups inside the window, attached to the right element;
  6. click targets where they are drawn: in T at least 40 px high for main buttons and rows;
  7. focus ring and selection follow the new size.

## A. The setting
- A1 Settings > Appearance shows the choice with its three names and explanation; keyboard and mouse both choose.
- A2 The change applies at once, with the settings page open, without losing its scroll position or focus.
- A3 It is kept after a restart, and the splash and first frame already use it (no jump).
- A4 "Reset all" returns to C. An unknown value in the settings file falls back to C without an error.
- A5 The command palette finds the setting; theme and density changed one after the other do not disturb each other.
- A6 C > M > T > C, ten times quickly: no flicker left behind, no slowdown, memory back to its level.

## B. Shell (*)
- B1 Title bar: menus, search box, caption buttons (hover, click, double click, drag, Windows snap layouts), document
  name; heartbeat trace never behind a control.
- B2 Ribbon: every tab of the three modules at the three window sizes; reduction order, overflow menus, group labels,
  split buttons, galleries, font and size boxes, contextual tabs; the ribbon stays whole in short windows.
- B3 Menus and submenus: every menu of the menu bar, shortcuts column, check marks, long menus that scroll.
- B3b Touch menu drawer (Touch only; Windows and Linux): the title bar shows one menu button (at least 40 px, tooltip
  "Menu", key tip with Alt and F10) instead of the menu bar. Tapping it slides a drawer in from the left with the veil
  behind it: command search on top (same results as the command palette, as large rows), then every menu as a 48 px row
  that expands in place, sub-levels indented, with icons, shortcuts, check marks, disabled rows, separators and group
  titles, the recent files submenu and the other dynamic menus. Check: arrows, Enter, Right/Left expand and collapse,
  Tab stays inside, Esc, a tap on the veil and a swipe to the left close it and give focus back; a command that opens a
  dialog opens it after the drawer has gone; it does not open over a dialog or while the interface is locked; it works
  in a second and a torn-off window; at 1000 px it leaves part of the document visible and scrolls when long; light,
  dark and high contrast. Switching to Compact or Comfortable brings the menu bar back at once, and back again.
- B4 Context menus: cell, row, column, sheet tab, text, image, shape, table, chart, slide, document tab.
- B5 Document tabs: many tabs, close button, scroll arrows, tear-off, loading tab.
- B6 Status bar: every item of the three modules, zoom slider drag, its menus, progress bar with Cancel.
- B7 Start page: tiles, recents, templates, long names.
- B8 Notifications, their history, badge, tooltips, command palette, shortcut list.

## C. Side panels and popovers (*)
- C1 Every side panel of each module, at its narrowest and widest: navigator, styles, format, comments, review,
  pivot fields, animation, transition, find and replace.
- C2 Popovers: colour, borders, font, symbols, shapes, charts, AutoFilter, conditional formatting, paste options,
  fill options, undo and redo lists, spelling suggestions.

## D. Dialogs (*)
- D1 Every dialog reachable from the menus of the three modules (list them from the command registry, tick each one):
  buttons visible without scrolling at 1280x800, scroll at 1000x700, veil, Tab order, Enter and Esc.
- D2 The large ones at each tab: Settings, page setup, paragraph and character, format cells, print and preview, PDF
  export, chart editor, function wizard, solver, mail merge, macro editor, connection editor, signature, password.
- D3 Error, confirmation and progress dialogs with short and very long texts.

## E. Ledger
- E1 Formula bar (one line and expanded), name box, cell editor over cells at 50, 100 and 200 % zoom.
- E2 **Scroll bars** at the edges, corner, sheet tabs and their arrows, right-to-left sheet.
- E3 Row heights, column widths, zoom, page breaks and print output are identical in C, M and T.
- E4 Filter buttons, pivot drop-downs, slicers, comments, input messages and choice lists open at the right cell.

## F. Folio
- F1 Rulers, page position, margins and page count identical in C, M and T; text caret and selection exact.
- F2 Table edge buttons, floating paste button, comment balloons, form fields, header and footer bars.

## G. Deck
- G1 Slide panel, notes, sorter, inspector, rulers; slide zoom "fit" recomputed after the change.
- G2 Slide show, its tool bar and the presenter view: slides never change, controls follow the density.

## H. Changing it live
- H1 With each of these open: a cell being edited, text being typed in Folio and Deck, an open side panel, an open
  dialog, a selected object, an active filter, find with results, a running slide show in a second window. Content,
  caret, selection, undo list and the unsaved mark stay as they were.
- H2 Two and three windows, one minimised, one on another module: all change; a closed one is not kept in memory.
- H3 A document that is loading or a long Folio layout in progress: it goes on and ends well.
- H3b With the menu drawer open, switching density from Settings is not possible (the drawer is modal); after closing it the
  title bar shows the right control for the new density in every window.
- H4 The change itself adds no undo step and does not mark documents as modified.

## I. Languages, scale and accessibility
- I1 T in German and French (longest texts): B2, B3, B6, D2 and the settings page.
- I2 Display scale 125, 150 and 200 % (Linux through the scale variable; Windows if the VM allows it), and a window
  moved between sizes.
- I3 Keyboard only in T: ribbon, menus, dialogs and panels; the focused element is always visible.
- I4 Accessible names and roles unchanged between densities (accessibility tree compared).
- I5 T driven by touch events where the system has them: tap, long press for context menus, drag to scroll.

## Automatic help
`DensitySweepShard1..8` in the three command-sweep projects (`tests/PulseOffice.Desktop.Sweep.Shared/DensitySweepTests.cs`,
checker in `LayoutScene.cs` and `LayoutRules.cs`) opens on the headless app, in Compact, Comfortable and Touch: every
ribbon tab at 1000, 1280 and 1920 px with title and status bar, the contextual tabs of a shape, picture, chart, table,
media, pivot table and slicer, every menu of the menu bar with its submenus, every ribbon drop-down, every side panel
page, Settings on every page with the advanced settings on, the start page at the three widths, and every command
whose title ends with an ellipsis or that is listed in `SurfaceCommands`, at each tab of tabbed dialogs. The command
sweep fails when a command opens a dialog or a panel without being announced that way, so new ones are covered by
themselves. It reports text cut or trimmed without a tooltip, a word broken at the end of a line, a mark alone on the last line, a choice field too narrow for its
longest option, controls out of their container, siblings that overlap,
content under a scroll bar, controls of one row with different heights or centres, controls, text and icons that do
not grow from Compact, Touch targets under 40 px, and buttons whose centre another drawn element takes when
hit-tested (`unreachable`); with the ribbon it also inspects the key tip badges of every width; findings already present in Compact are marked apart. It finds
candidates before the visual pass; it does not replace it. Exhaustive mode: `PULSEOFFICE_DENSITY_OUT=<folder>` writes
one TSV per slice instead of failing, `PULSEOFFICE_DENSITY_ALL=1` runs every enabled command,
`PULSEOFFICE_DENSITY_LANGUAGE=<tag>`, `PULSEOFFICE_DENSITY_DIRECTION=rtl` (mirrored interface, whatever the language), `PULSEOFFICE_DENSITY_WINDOW=1000,700`, `PULSEOFFICE_DENSITY_ONLY=<ids>` and
`PULSEOFFICE_DENSITY_PICTURES=<folder>` (one picture per surface and density, in a folder per module).
Since 2026-12-29 it uses the fonts of the script of the language, as the app does.
Since 2026-12-25 the pictures are the composed frame with the app's own palette and the number formats of the language, as on screen.

### Look at these first: what the sweep cannot reach
- Context menus (cell, row, column, sheet tab, text, image, shape, table, chart, slide, document tab) and the status-bar
  menus.
- Popups anchored to the document: AutoFilter, pivot drop-downs, slicers and choice lists on the sheet, paste and fill
  options, spelling suggestions, comment balloons, Folio table edge buttons, header and footer bars, form fields.
- Inline modes that open nothing: picture crop, go to page in the status bar, image map drawing.
- Dialogs opened from inside other dialogs (colour "more", connection editor from data import, sub-dialogs of Settings
  rows), steps after the first of stepped dialogs and flows (mail merge, data import, PDF signing), and dialogs that
  appear only with content: spelling with misspelt words, thesaurus with synonyms, bookmarks, data areas, tracked
  changes on a cell, graphic styles, conversion tables, signatures and sharing of a saved document.
- Everything behind the operating system: file choosers, mail, Bluetooth, scanner, the printer driver's dialog, update
  offers.
- Slide show, its tool bar and menus, presenter view, Deck animation and transition panes (looked at only as the whole
  document view), the media player while playing.
- Notifications and their history, tooltips, key tips, the command search popup in the
  title bar, torn-off windows, dark and high-contrast themes, display scales above 100 %.
