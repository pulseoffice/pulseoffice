# Density battery on Linux, second pass (2026-12-22)
Continues [the first pass](2026-12-22-linux-density.md) with the items it did not cover. Fedora, Xvfb display :94
through tools/uiprobe-linux (no window manager), Debug build of branch `work`, interface in Italian unless stated,
density set through `appearance.density` in the throwaway settings file and the app restarted. Densities C/M/T; themes
L (light), D (dark), HC (high contrast). Defects already in the first pass are not repeated. Screenshots in the tester's
scratch folder.

| Item | Density | Theme | Result | Note |
|---|---|---|---|---|
| B2 Folio, 7 tabs at 1920/1280/1000 | C | L | PASS | groups reduce in order, labels whole, no overlap |
| B2 Folio, 7 tabs at 1920/1280/1000 | M | L | PASS | groups reduce in order; only the already listed zoom box "100(" (Visualizza) and font box trimming |
| B2 Folio Layout 1920 | T | L | FAIL (cosmetic) | "Una colo…" and "Prima pagi…" combo boxes trimmed at 1920 px while half the ribbon row is empty |
| B2 Folio Visualizza 1000 | T | L | FAIL (minor) | every group reduced to unlabeled icons (Mostra toggles: navigator, rulers, marks, status bar…) while about 280 px at the right of the ribbon stay empty |
| B2 Folio Revisione 1280 | T | L | FAIL (cosmetic) | Protezione reduced to two bare icons and Modifiche to icons with about 250 px free at the right |
| B2 Folio other tabs 1920/1280/1000 | T | L | PASS | Home, Inserisci (groups become labelled drop-downs at 1000), Riferimenti, Strumenti fine |
| B2 Deck, 9 tabs at 1920/1280/1000 | T | L | PASS | groups reduce, galleries shrink and keep their scroll arrows, labels whole, zoom box "39" whole |
| B2 Deck Visualizza 1920 | T | L | FAIL (cosmetic) | Mostra and Griglia shown as bare icons although about 500 px of the ribbon row stay empty (same over-reduction as Folio Visualizza; also M at 1000) |
| B2 Deck Transizioni 1000 | T | L | FAIL (cosmetic) | the transition gallery shows three effects and leaves about 300 px empty at the right (M at 1000 shows five) |
| B2 Deck, 9 tabs at 1920/1000 | C, M | L | PASS | no overlap or cut labels; M zoom box "50%" whole |
| C1 Folio side panel, every tab | T | L | PASS (note) | the panel has one fixed width per density (280 x DialogScale, no splitter), so narrowest = widest; Navigatore, Formato, Testo, Cronologia, Stili fit, tabs shift as the selected label expands |
| C1 Folio Revisione panel 1280x800 | T | L | FAIL (minor) | under author, date and filter fields the change list is squeezed to about 30 px: "Nessuna modifica registrata" is clipped through its middle; at 1280x1040 the list is fine |
| D1 Folio dialogs from the menus, 1280x800 (opened through the command palette): Paragrafo, Carattere, Imposta pagina (Bordi e sfondo, Colonne, Filigrana), Segnalibro, Simbolo, Indice o sommario, Conteggio parole, Impostazioni delle note, Proteggi il documento, Scorciatoie da tastiera, Gestione macro, Altri campi, Rimando, Collegamento, Capolettera (Paragrafo tab), Fontwork | T | L | PASS | all fit 1280x800 with footer visible, bodies scroll, labels whole |
| D1 number boxes in every dialog | T | L | FAIL (minor) | the spin arrows of numeric fields (Rientro, Spessore, Caratteri, Inizia da, Angolo…) stay two arrows of about 8 x 12 px stacked in a 40 px field: not touch targets |
| D1 Imposta pagina > Bordi e sfondo | T | L | FAIL (minor) | border preset tiles and the four side buttons under the border schema stay about 22 px |
| D1 Fontwork | T | L | FAIL (cosmetic) | Bold and Italic toggles stay about 24 px beside the 40 px font box |
| D1 Gestione macro | T | L | FAIL (cosmetic) | language box reads "JavaScript (Jint…" trimmed |
| D1 Trova e sostituisci, Voce d'indice (side panel) 1280x800 | T | L | FAIL (minor) | in the side panel the last button ("Inserisci" of Voce d'indice) is cut by the status bar; the panel does not scroll to it |
| D1 Confronta documento | T | L | PASS (note) | opens the system file chooser (GTK); Escape on the main window does not reach it, it must be focused first |
| D1 Ledger dialogs, 1280x800: Formatta le celle, Convalida dei dati, Formattazione condizionale (panel), Inserisci funzione, Altezza della riga, Larghezza della colonna, Risolutore, Scenari (panel), Consolida, Testo in colonne, Imposta pagina, Filtro avanzato, unsaved-changes prompt | T | L | PASS | all fit with footer visible; long lists and option columns scroll |
| D1 Inserisci funzione | T | L | FAIL (minor) | the three argument fields ("vettore", "conteggio_a_capo", "riempi_con") stay about 24 px high under a 40 px search field |
| D1 Scenari panel | T | L | FAIL (cosmetic) | the panel tool bar wraps: the up and down arrows fall onto a second line alone under the other six buttons |
| D1 Ledger names, protection, freeze, goal seek | T | L | SKIP | "Gestione nomi", "Proteggi il foglio", "Righe e colonne bloccate", "Ricerca obiettivo" not found under those words in the palette; not opened within the time box |
| D1 Deck dialogs, 1280x800: Formato diapositiva, Transizione and Animazione (side panel), Imposta presentazione (both tabs), Inserisci diapositive da file (system chooser) | T | L | PASS | fit with footer visible, slide-size tiles and option cards readable |
| D1 Deck exports, QR code, object from file, background picture | T | L | SKIP | the system file chooser opened by "Inserisci diapositive da file" kept focus and swallowed the following palette queries; not retried within the time box |
| E3 Ledger PDF | C, M, T | L | PASS | same sheet (formulas over A1:H150, a three-line wrapped cell) reopened and exported in each density: 4 pages each, identical text, pages rendered pixel-identical (0 differing pixels at 40 dpi) |
| E3 Ledger grid on screen | C vs T | L | PASS | at 100 % rows are 16 px and columns 65 px in both; the wrapped row has the same height |
| E3 formula bar after opening | T, C | L | FAIL (minor, not density) | right after opening a saved ODS in the Italian interface the formula bar shows A1 as "=ROW()*COLUMN()" (canonical English names); moving to any cell and back shows "=RIF.RIGA()*RIF.COLONNA()" |
| F1 Folio PDF | C, M, T | L | PASS | same 85-paragraph document reopened and exported: 2 pages each, identical text, pages pixel-identical |
| G2 presenter view | C vs T | L | PASS | 1100x680 presenter window: timers, counter and the three buttons grow (36 to 46 px), current slide and next-slide areas keep the same size and position within 2 px; slide content unchanged |
| H3 long Folio document | T>C | L | PASS (note) | a 516-paragraph ODT (20 pages) opened in Touch, density switched to Compact from Settings: page count, word count and caret kept, nothing re-laid wrongly; the progressive layout finished in under a second, so the switch could not be made while it was still running |
| I4 accessibility tree | C vs T | - | SKIP | uiprobe-linux has no accessibility-tree dump and no AT-SPI bridge runs in the probe's private session; not doable within the time box |
| I1 French B2 Folio, 7 tabs 1280x800 | T | L, fr | PASS | labels whole ("Bordures et arrière-plan de la page…", "Entrée bibliographique…", "Gérer les modifications…"); only the trimmed combo boxes already noted ("Liber…", "Normal…", "Une colo…") |
| I1 French B3 menus | T | L, fr | FAIL (minor) | Fichier, Édition, Insertion and Outils are long menus lifted over the menu bar (first-pass B3 defect); because their first row then lies under the pointer that opened them, its submenu opens at once (Fichier > Nouveau, Outils > Langue) without being asked for |
| I1 French B6 zoom | T | L, fr | PASS | zoom popover: presets, "Page entière", "Largeur de page", percentage and "D'accord" whole |
| I1 French D2 Mise en page | T | L, fr | PASS | eight tabs on one line, margin presets and fields fit, footer visible |
| I1 French Settings | T | L, fr | PASS | Général and Apparence: "Densité de l'interface" explanation wraps in four lines beside the "Tactile" box, nothing cut |

Fixed 2026-12-22 by block "Density battery fixes, Linux" (worklog), every FAIL above; left: the scenarios panel tool
bar still wraps its last group in Touch at the default panel width (the panel can now be widened).
