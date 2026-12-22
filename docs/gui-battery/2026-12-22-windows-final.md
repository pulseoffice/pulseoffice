# Windows final pass before 0.23.0 (2026-12-22)

Build C:\Users\Enrico\pulse23b (first start 146 s, later 1.7 s). Windows 11 VM, 1920x1080, Compact unless stated.
Screenshots in the tester's scratch folder w23f.

## 1. Second window and tab tear-off
- New window ("Sposta in una nuova finestra") with Ledger, Folio, Deck open, three cycles: PASS. Text typed in both windows, unsaved prompts per window, windows close, no ERR/FTL during the cycles (c1, e0, f0, g0, i1, l0, m1).
- Tab tear-off by drag: PASS (f0, l0). FAIL (minor): dragging a tab of a window that is not the active one does nothing; the first press only activates the window, a second drag is needed. The torn window opens large (960x981 or 1908x981) and not under the pointer. **Fixed** (Windows final pass fixes).
- Exit: PASS for speed (process gone within 1 s) and relaunch (1.7 s). FAIL (minor): exit logs `[ERR] InterfaceFaultGuard ... InvalidOperationException: Application is already shutting down` from `ApplicationQuitTarget.Quit` (ShellWindowCloseGate.cs:71) after Alt+F4 on the last window; no FTL. **Fixed**.

## 2. Issue #4 (Folio, English interface)
- Size typed + Tab, then typing: PASS (18 applied, focus back in the page) (v0).
- Size typed, no Enter, click in the page, typing: PASS (30 applied) (v1).
- Font typed in the box + Enter, then typing: PASS (Arial, Courier New) (w1, y1).
- Character spacing with only the caret (Character dialog, Position and spacing, 6 pt): PASS, the following text is spaced (C0c).
- Boxes reverting by themselves: PASS, font and size boxes stay with the caret after waiting.
- Enter keeps the font: PASS when the new line starts with a digit or a capital ("1234 more" stays Courier New) (y1).
  FAIL (major): when the new paragraph starts with a lowercase word, the automatic capital at sentence start drops the
  direct format: "arialtext" (Arial 30) + Enter + "next line" gives "Next line" in Liberation Serif 12; same with
  Courier New + Enter + "hello world" -> "Hello world" in Liberation Serif. The font box then shows Liberation Serif 12. A user
  who picks a font and writes sentences sees it revert on every new paragraph (w1, z0c). **Fixed**.

## 3. Touch menu drawer (B3b, H3b), English
- Live switch Compact -> Touch from Settings > Appearance: PASS, the menu bar becomes one menu button at once (G0); Touch -> Comfortable with two windows open: PASS, both windows follow (V0).
- Button opens a left drawer with search and the top-level menus: PASS (H0). F10 shows key tip M on the button, M opens the drawer: PASS (M3c, N0).
- Search "word count" + Enter runs the command and opens its dialog: PASS (Iall). Accordion: Format > Text > Font expands in place, nested: PASS (Jall, K0). File > Print... opens the print dialog: PASS (Pall).
- Esc closes the drawer: PASS; tap outside: PASS; drag to the left: PASS (Nall).
- Second window (Ledger moved to a new window): its own button and drawer with Ledger's menus (Sheet, Data): PASS (Rall).
- FAIL (cosmetic): at the third nesting level the drawer is too narrow: "Superscri pt" breaks inside the word and "Clear formatting" wraps beside its shortcut (L0). **Fixed**.
- FAIL (cosmetic): English mixes spellings in the same menu: section header "COLOR" above "Font colour" (Jall). **Fixed** (British spelling throughout).
- FAIL (minor): after "Move to a New Window" the source window keeps the moved document's ribbon (Ledger tabs and groups over a Folio document) and draws no page until clicked (Rall, Sall frame 1). **Fixed**.
- Accordion state is not kept between openings (reopens collapsed); acceptable.

## 4. Earlier FAILs marked fixed (Italian, Touch unless stated)
- Driver dialog (Proprietà della stampante, Microsoft Print to PDF): PASS, centred over the app (a10h); Orizzontale chosen there turns the preview landscape and the printed PDF is 841.92 x 595.32 pt (a81h). The driver's own "Salva output di stampa con nome" dialog still opens at the screen's top-left (a60h): it belongs to the driver, note only.
- "Inviato alla stampante: 1 copia": PASS (a70h).
- Ribbon groups labelled: Folio Revisione at 1280 PASS (c60c); Deck Visualizza at 1920, Griglia labelled PASS (c80c). Deck Transizioni at 1000: FAIL (cosmetic) still three effects with about 230 px empty at the right of the "Transizione..." button (c90c). **Fixed**: the gallery takes the leftover width.
- Folio table "+" buttons: PASS, about 30 x 30 px in Touch (c40c, c40d).
- Unsaved changes with several documents: PASS, «Ledger1» with the same quotes as the single version (d60h).
- Key tips: PASS, under the tab labels, M on the menu button (b21c, M3c).
- Scenari panel tool bar on one line: PASS (b30h).
- Menus not cut: Compact at 736 x 520 the menu bar fits (search becomes an icon) PASS (d20c); Formato > Testo > Carattere opens full height PASS (d50h).
- Decimal point in English: FAIL (minor), still "1,0" in Folio's line-spacing box with the English interface on an Italian-region Windows (v1c). **Fixed** (reproduced on Linux with the splash).
- Ledger text box: PASS, no placeholder text left in the content, typing replaces it, a click outside deselects (b1all).
- AutoSum (Alt+=): PASS, =SOMMA(D2:D4) left in edit mode, Down commits, total 6 (b2all).
- Ctrl+Shift+0 ("=" on the Italian keyboard) on selected Folio text: FAIL (minor), nothing happens, sent both with SendKeys and with keybd_event (c10c, c20c). Caveat: synthetic input. **Partly fixed**: layout path made testable and logged; still to verify on Windows (see worklog).

## 5. Density battery parts not reached before
- A4 unknown value "huge" falls back to Compact without error: PASS (e10h). Reset all (two clicks) returns to Compact and system theme: PASS (e7h, e8h).
- A5 theme then density one after the other: PASS (e60h). FAIL (minor): the command palette does not find the setting: "densita" lists only "Impostazioni", which opens at Generale, not at Aspetto (e2all). **Fixed**.
- B6 status bar zoom popover in Touch: PASS, opens whole above the status bar (f2all). Other items: SKIP (time).
- B7 start page in Touch: PASS, tiles larger, recents scroll (f10h).
- G1 Deck slide zoom "fit" recomputed after Touch -> Compact (86 % -> 103 %): PASS (f2all, f40h).
- H4 density change adds no undo step and no modified mark (Deck1 stays clean): PASS (f40h).
- SKIP (time): A6, C1, D1, E2-E4, H1, H3, I1, I4, slicers, timeline, date groups, linked and SVG pictures, recorded changes in XLSX.

## Housekeeping
Settings folder backed up and restored. Test PDFs w23fland.pdf and w23fland2.pdf left in C:\Users\Enrico\pt.
During the run the tester corrupted settings.json while switching the language by hand; the app reported it once
(WRN "Unreadable settings ... falling back to defaults") and rewrote it, as designed.
