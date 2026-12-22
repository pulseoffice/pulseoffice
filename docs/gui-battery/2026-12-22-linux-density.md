# Density battery on Linux (2026-12-22)
Fedora, Xvfb display through tools/uiprobe-linux (no window manager), Debug build of branch `work`, interface in Italian
unless stated. Densities C/M/T; themes L (light), D (dark), HC (high contrast). Screenshots in the tester's scratch folder.

## Visual battery
| Item | Density | Theme | Result | Note |
|---|---|---|---|---|
| A1 | C,M,T | L | PASS | Aspetto shows Compatta/Comoda/Tocco with explanation; chosen by keyboard (Down+Enter) and by mouse |
| A1 | T | L | FIXED (was FAIL (cosmetic)) | the "?" help chip (about 24 px) and the reset glyph sit at the top of the row instead of centred on the 40 px field |
| A2 | C>M>T | L | PASS | applied at once with Settings open; focus stays on the combo box, page and section kept |
| A3 | T | L | PASS | restart with `touch`: splash then first frame already in Touch, no jump |
| A4 | T>C | L | PASS | "Ripristina tutte" (two clicks) returns to Compatta; `"bogus"` in settings.json starts in Compact, no log error |
| E2 | T | L | PASS | Ledger 1280x800: vertical and horizontal scroll bars shown at the sheet edges, corner and four sheet-tab arrows present |
| B4 cell, column, sheet tab, document tab | T | L | PASS | rows about 39 px, shortcuts column aligned, submenus attached; long cell menu fills the height and scrolls |
| B6 zoom popover | T | L | PASS | percentage in the status bar opens the zoom popover inside the window, sized for Touch |
| E4 AutoFilter | T | L | FIXED (was FAIL (minor)) | at 1280x800 the popover is lifted over A1 and the document tab instead of hanging from the cell; second sort button reads "Dalla Z all" (cut at the popover edge); footer wraps into three rows with "Annulla" on neither line of the other two buttons. C is fine |
| E4 paste options | C,T | L | FIXED (was FAIL (medium, not density)) | after Ctrl+V the clipboard glyph under the pasted cell does not react: hovering shows nothing and a click selects the cell beneath (D3); the glyph stays drawn over the new selection |
| B2 Folio Home 1280 | T | L | FIXED (was FAIL (cosmetic)) | font name box shows "Liber…" (Liberation Serif trimmed); the box could take the room left free at the right end of the tab |
| C2 spelling suggestions | T | L | PASS | right click on a misspelt word: suggestions, ignore, autocorrect rows at Touch height, menu inside the window |
| B8 command palette | T | L | PASS | rows, badges and search field at Touch size; list scrolls |
| D1 Tabella | T | L | PASS | fits 1280x800, style gallery and options scroll; size grid cells stay about 16 px (minor, not a target) |
| F2 table edge buttons | T | L | FIXED (was FAIL (minor)) | the "+" buttons are about 22 x 40 px with a tiny glyph; the add-row one sits at the left of the table's bottom edge over the page margin line instead of under the table |
| F2 header bar | T | L | FIXED (was FAIL (minor)) | double click on the page top shows "+ Intestazione" as a 22 px chip with 11 px text: it does not grow in Touch |
| F2 comment editor | T | L | FIXED (was FAIL (cosmetic)) | Ctrl+Alt+M opens the editor over the commented line itself (it covers "con un errore…" on the same line) instead of below it |
| F2 comment balloon | T | L | KEPT (decision 38: FAIL (minor); the balloons are page content and follow the zoom) | balloon in the margin keeps 9 px text in Touch (author, date, body) |
| D1 Nuovo da modello (Deck) | T | L | FIXED (was FAIL (minor)) | with no templates the preview's page arrows "‹ ›" stay tiny glyphs of about 6 px without a frame under the empty preview |
| B4 slide thumbnail, slide background | T | L | PASS | menus at Touch height inside the window |
| G2 slide show tool bar | T | L | PASS | tool bar buttons about 44 px; slide not resized (show window not full screen only because Xvfb has no window manager) |
| B4, B6 Ledger | T | D | PASS | cell menu and zoom popover readable and sized in dark |
| B7 start page | M | HC | PASS | 1000x700: tiles, buttons and recents fit, borders visible |
| B2 Ledger tabs 1000x700 | M | HC | FIXED (was FAIL (minor)) | Visualizza: the zoom combo box shows "100%" cut to "10(" although the box has room (text area narrower than the box) |
| B2 Ledger tabs 1000x700 | M | HC | PASS | other six tabs: groups reduce in order, labels whole, no overlap |
| E2 sheet tab arrows | M | HC | FIXED (was FAIL (cosmetic)) | the four arrow buttons are separate outlined boxes; "‹" and "›" only about 16 px wide |
| B7 start page 1000x700 | T | L | FIXED (was FAIL (cosmetic)) | "Apri un file" draws a white plate over the decorative circles behind it (C shows no plate) |
| B2 Ledger Home 1000x700 | T | L | PASS | every group collapsed to one button, labels whole; ribbon about 150 px leaves 11 rows |
| B2 Ledger Visualizza | T | L | FIXED (was FAIL (minor)) | same zoom combo cut as in M: "100%" shows as "10(" (also 1280x800) |
| I1 Ledger ribbon, menus | T | L, de | PASS | German labels whole on Start at 1280x800, menu rows at Touch height |
| I1 Ansicht menu | T | L, de | FIXED (was FAIL (minor, translation)) | Ledger "Ansicht" menu has two different submenus both named "Bereiche" (first and fourth rows from the bottom group) |
| I1 Settings | T | L, de | FIXED (was FAIL (cosmetic)) | the magnifier in the settings search box touches the placeholder ("QEinstellungen durchsuchen"); same in Italian T; C keeps a gap |
| I2 scale 125/150/200 % | T | L | PASS | AVALONIA_GLOBAL_SCALE_FACTOR honoured; start page crisp and scrolls at 200 % |
| I2 scale 200 % Ledger | T | L | FIXED (was FAIL (minor)) | 1920x1040 at 200 % (960x520 logical): ribbon, tabs and formula bar leave one visible row; the cell context menu opens over the formula bar showing only Taglia/Copia/Incolla with no visible way to scroll to the rest |
| A6 | C>M>T>C x10 | L | PASS | 40 changes in 9 s from the keyboard on the open Settings, no flicker left, ends in Compatta; RSS 398 MB before, 451 MB ten seconds after (not back to its level; minor, may be the GC) Measured again: 160 changes, resident size steady at 340–343 MB, no leak |
| H4 | C,M,T | L | PASS | changing density on an untouched Ledger1 leaves no modified mark on the tab |
| D2 Imposta pagina (Folio) | T | L | PASS | 1280x800 Italian: tabs, margin presets, fields and preview fit; body scrolls; footer visible |
| I3 key tips | T | L | FIXED (was FAIL (cosmetic)) | Alt shows key-tip badges of about 14 px that do not grow and sit over the lower half of menu and tab labels ("Inserisci", "Layout") |
| B2 collapsed ribbon overlay | T | L | PASS | collapsed ribbon, tab click opens the overlay over the document at Touch size, Esc closes |
| B8 tooltip | T | L | PASS | caption button tooltip "Ingrandisci" inside the window |
| B5 many tabs | C,T | L | FIXED (was FAIL (medium, not density)) | with more documents than fit (T: 15, C: 20 at 1280x800) the strip shows the first ones only: the active tab is off screen, no scroll arrows appear and the mouse wheel does not scroll it |
| D1 Formatta le celle 1000x700 | T | L | PASS | fits; category list's last entry "Personalizzato" is reached by scrolling the page |
| H1 Deck text being typed | M>T | L | PASS | Settings opened during title editing, density changed, closed: typing continues in the title, slide fit zoom recomputed (64 % to 53 %), modified mark unchanged |
| B4 shape (Ledger) | T | L | PASS | shape menu at Touch height, scrolls to its last section |
| B8 notification history | T | L | PASS | bell opens "Messaggi" above the status bar inside the window, "Cancella" button at Touch height |
| B2 font box with a shape selected | T | L | FIXED (was FAIL (cosmetic)) | Ledger font box shows "Helv…" (same trimming as Folio's "Liber…") |
| B2 Folio Home 1920x1040 | T | HC | FIXED (was FAIL (cosmetic)) | even at 1920 px the font box reads "Liberation S…" with a third of the ribbon empty; otherwise borders, selection and labels clear |
| F2 header bar | T | HC | PASS (apart from the size noted in light) | "+ Intestazione" white on blue, readable |
| H1 Ledger shape selected | T | L | PASS (note) | selecting the shape keeps the previous cell range E4:H11 highlighted on the grid (not density related) |
| Inline go to page (Folio status bar) | T | L | PASS | click on "Pagina 1 di 1" turns it into a field that fits the status bar |
| C2 font colour popover | T | L | PASS | swatches about 20 px, "Altri colori…" row at Touch height |
| Sub-dialog Colore del carattere (from "Altri colori…") | T | L | FIXED (was FAIL (minor)) | Tavolozza: the swatch grid is wider than its column, the tenth column is cut in half at the column edge while the dialog has 70 px free to the right; "Nessuno" keeps small text (about 11 px) beside the 15 px hex field. Spettro tab fine |
| Picture crop, image map drawing | T | L | SKIP | no picture available without the system file chooser on the virtual display within the time box |
| Stepped flow Stampa unione, step 1 | T | L | FIXED (was FAIL (minor)) | at 1280x800 the step opens scrolled to the bottom with focus in "Interrogazione SQL", hiding the source buttons ("Da un file (CSV, ODS, XLSX)…", "Connessioni ai dati") that are the first thing to choose |
| B1 title bar | T | L | PASS | menus, search box (opens the palette with the typed text), caption buttons 46 px wide, close turns red on hover; heartbeat not behind controls. Double click, drag and snap not testable without a window manager (SKIP) |
| B3 Folio Inserisci menu | T | L | FIXED (was FAIL (minor)) | the long menu is lifted to the top of the window and covers the menu bar and its own header instead of hanging from "Inserisci" and scrolling (bottom scroll arrow shown) |
| A5 command palette | T | L | FIXED (was FAIL (minor)) | "densit" in the palette (and in the title-bar search) finds nothing; the palette lists commands only. Settings' own search finds "Densità dell'interfaccia" at once |
| H2 two windows | T>C | L | PASS | document torn off into a second window ("Sposta in una nuova finestra"), density changed from the second window's Settings: both windows switch to Compact |
| F2 header bar | C vs T | L | FIXED (was FAIL (minor, confirms above)) | the "+ Intestazione" chip is the same 22 px in Compact and Touch |
| I3 Settings Tab order | T | L | PASS (note) | focus ring visible; from the search box two Tabs reach the "Impostazioni avanzate" switch, the page's own fields come after |
| E1 expanded formula bar | T | L | PASS | expand button grows the bar to three lines; name box and fx aligned |
| E1 cell editor at 100 % | T vs C | L | FIXED (was FAIL (minor)) | in Touch the in-cell editor over A2 is about one and a half rows high with larger text, covering half of A3; in Compact it matches the row. The cell editor sits over document content and should follow the zoom, not the density |

Not covered in this run (time box): B2 every tab of Folio and Deck at all sizes, C1 side panels at narrow and wide widths,
D1 the full dialog list, D3, E3, F1, G2 presenter view, H3, I4, I5 (no touch device under Xvfb), French visual pass
(covered by the sweep only). The window manager items (double click, drag, snap) need a real desktop.

## Automatic sweep variants (step 1)
DensitySweepShard1..8 of the three sweep projects, run one shard at a time with `dotnet exec … -class` in report mode
(PULSEOFFICE_DENSITY_OUT); every shard passed, the longest took 51 s. Findings, grouped by cause:

German (`PULSEOFFICE_DENSITY_LANGUAGE=de`, 1280 x 800):
- Folio page dialog, "Seite" tab (`PageMarginsEditor`, shared by page setup, margins, columns, borders, watermark, header
  and footer format, columns dialog): in M and T the labels "Links" and "Oben" are cut by 10 px and the margin preset
  "Normal" sits 10 px outside the `ThumbnailGallery`. Fixed.
- Deck Start tab at 1280 and 1920: the "Neue Folie" split button is 36 px high in T (Touch target under 40). Fixed.
- Function wizard: the category "Nachschlagen und Verweisen" is trimmed without a tooltip in C and M (already in Compact). Fixed.

French (`PULSEOFFICE_DENSITY_LANGUAGE=fr`, 1280 x 800):
- Picture format panel, colour replacer section (`ReplaceColoursSection`, all three modules): "Prélever la couleur dans
  l'image" spills 3.9 px in M. Fixed.
- Ledger data form (`ledger.data.form`): toggle "Critères" 3 px outside its row in T. Fixed.
- File versions dialog: "Enregistrer la version" button 30 px beside the 32 px comment field (C and M, already in Compact). Fixed.

Italian at 1000 x 700 (`PULSEOFFICE_DENSITY_WINDOW=1000,700`), all in T unless noted:
- Table look options (`TableLookOptions` in `TableStyleGalleryView`; Ledger table styles, Folio and Deck table style):
  the six check boxes run 13–53 px outside their container and their labels are cut (width or 5.9 px of height). Fixed.
- Review panel action bar (`PanelActionBar` in `ReviewPanel`: Folio review/manage changes, Deck review panel): the four
  accept/reject buttons are 22 px outside the bar. Fixed.
- Folio page dialog `PageMarginsEditor` (eight dialogs): "Superiore" and "Sinistro" cut by 28 px, preset "Normali" 28 px
  outside the gallery and its caption cut by 10.8 px (same component as the German finding, worse at this width). Fixed.
- Shape picker (`ShapePickerView`, every shape gallery of the three modules): search field "Cerca forme" 2 px outside. Fixed.
- Deck slide size: presets "A4" and "Personalizzato" overlap the "Altezza" and "Orientamento" labels; option card
  "Adatta" 27 px outside its row. Fixed.
- Folio index entry side panel: "Chiave (facoltativa)" cut by 3.5 px of height, the "Inserisci" button cut by 292 px of
  width. Fixed.
- Macro editor (three modules): the engine line "JavaScript (Jint) 4.16.3.0 · sandbox attiva" spills 28 px. Fixed.
- Folio field dialog: the date preview "22/12/2026" cut by 19 px of height; Ledger scenarios: help line cut by 6 px of
  height; PDF export: "Diapositive (una per pagina)" cut by 19 px of width. Fixed.
- Ledger sheet protection (M): the two password fields 6 px outside their rows. Fixed.


All FAIL rows and sweep findings above were fixed on 2026-12-22 (docs/worklog.md, "Density battery fixes, Linux (2026-12-22)").