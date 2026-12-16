# Area U recheck on Linux (2026-12-16, tester u3)

Build `.worktrees/linux-test` at 73bc2d07, Xvfb :96, 1600x1000, offline network namespace (loopback only), Italian then
German interface, light then dark, then `AVALONIA_GLOBAL_SCALE_FACTOR=1.25`. Screenshots in
`.worktrees/battery-state/shots-linux/u3/`.

## Earlier FAILs (Linux U1 passes and Windows U1)

| Item | Result | Notes |
|---|---|---|
| Deck theme panel slide jump | FAIL (medium) | Reproduces live every time: tables-001.odp (5 slides), slide 1 (or 3) selected in the filmstrip, theme panel, click "Ardesia"/"Schiefer": the view jumps to slide 5 while previewing; Annulla goes to slide 1 even when slide 3 was selected, and the tab stays marked modified after Annulla. Same at 125 % and in dark German (deck-theme-jump-slide5.png, deck-theme-jump-125-dark.png) |
| Zoom popover beside its button (Ledger status bar) | FAIL (medium) | Still cut by the window's right edge: title, text, presets and the OK button cut; worse at 125 % (ledger-zoom-popover-clipped.png, ledger-zoom-popover-125-de-dark.png) |
| Double click on a chart part opens its section | FAIL (medium) | Double click on the legend and on the title (chart selected or not) still opens the Format panel on "Tipo di grafico" |
| Anchoring combo text clipped | FAIL (minor) | "Sposta con le celle senza ridime" cut, no ellipsis (ledger-anchoring-combo-clipped.png) |
| Protecting with the object selected leaves the panel live | FAIL (minor) | Sheet protected (objects not allowed) with an ellipse selected: the Fill section stays enabled, a red swatch puts #EF4444 in the field while the shape stays blue, no protection notice (ledger-protected-panel-live.png) |
| Pivot field settings clipped | FAIL (minor) | "Category (R", "Nessun raggruppan", "Etichette dalla A all", "Mostra solo ques…" cut at the panel edge; German alike (ledger-pivot-field-settings-clipped.png) |
| Thesaurus annotations | PASS | Notes ("generic term", "ugs., Oberbegriff") shown as secondary text; only the word is inserted (Folio "dwelling", Deck "home"), language kept, no flag |
| Thesaurus wording | PASS | Folio and Deck say "Nessun sinonimo per questa parola"; no "-" group header in es/de |
| Language panel banner | FAIL (minor) | Folio: PASS. Deck: applying "Lingua di tutto il testo" while editing a title immediately shows "Il documento è cambiato mentre aspettavo…" in the Testo panel, and the banner stays through a later Ctrl+F7 that ends in "no synonyms"; it goes away on a document switch or a successful lookup (deck-language-apply-cancel-banner.png, deck-thesaurus-stale-banner.png) |
| Spell check after hyphenation | PASS | 53 soft hyphens inserted, "trimestre" and the long words not flagged |
| AutoText "New from selection" | PASS | Enables as soon as text is selected with the panel open |
| Side pane tab strip | PASS | Icons, not ellipses, with Glossary, Bibliography, Find, Mail merge, Rules open; only the active tab label ends in "…" when long |
| Mail merge preview stale on entry | PASS | Step 3 showed the inserted field values at once ("Anna", "Dwelling 10") |
| Mail merge panel clipped | PASS | Back/Next stacked, Recipients step fits, also in German |
| Mail merge preview content | FAIL (minor) | Merged value inside the table now shows, but the table has no grid in the preview, and words broken at soft hyphens show no hyphen ("tri / mestre", "evi / denzia") (folio-mailmerge-preview.png) |
| Find panel in Folio: combos | PASS | Combos fit at 100 %; "2 corrispondenze" matches the highlights. At 125 % "(unverändert" is cut (minor, cosmetic) |
| New window state | PASS | Document moved to a new window shows no Find highlights of the other document |
| Shortcut editor Esc | PASS | Esc with focus in the search box closes it |
| Stale tooltip | PASS | Close button tooltip of the second window did not stay after closing it |
| Fill type tabs clipped | PASS | Replaced by a combo in Italian and German. New: the swatch grid's last column is cut at the panel edge (minor) |
| Chart selection after clicking a cell | PASS | Handles and "Grafico" tab go away |
| Undo step names | PASS | "Annullato: Modifica il grafico" without ellipsis |
| Edge "+" buttons over modals | PASS | Folio and Deck table "+" stay under the palette veil |
| Conditional formatting gallery with hover preview | PASS | Home ribbon opens the tile gallery; hovering a data bar previews it, Esc leaves nothing |
| Rule editor panel header | PASS | Icon tabs + "Regola" |
| Pivot field panel on other sheets | PASS | Dropped when switching to another sheet; reopens with "Pivot-Tabelle bearbeiten" |
| Text under the palette veil | PASS (known, not a defect) | Title lies behind the palette card, as the worklog says |
| Design panels clipped (Italian) | PASS (cosmetic) | Footer buttons and notes fit; only the active tab label is cut ("Riempimento del…") while the header shows the full title |
| German labels on the new panels | FAIL (minor) | Header/footer note is fine now; Background panel: "Hintergrund zurücksetz" button text cut (also dark and 125 %); transition panel option "Nur per Tastatur oder Fernbedien" cut (deck-panels-de.png) |
| One Find panel (Ledger "Pronto" twice) | PASS | Once |
| Popovers beside the button (column width) | PASS | Format > column width opens a popover under the button |
| Side panel when switching module | PASS | Ledger rule editor does not follow to the Deck document; status bar shows Deck text |

## Items not covered before

| Item | Result | Notes |
|---|---|---|
| Data form criteria filtering | PASS | Criteria Journey0 ">300": find next goes 4 (341) then 9 (382), skipping 300; German labels fit |
| Deck thesaurus en/de/es/fr | PASS (with defects) | en "House", fr "Maison", es "Casa", de "Haus" all list synonyms offline. Minor: German list still has "Haus…" and "Betriebs…" prefix entries; the replaced word loses the capital ("House" -> "home"); Ctrl+F7 needs a selection in Deck (caret inside a word says "Non disponibile qui"), unlike Folio (deck-thesaurus-de.png) |
| German labels on all new panels | PASS (with the minor cuts above) | Rules panel, rule editor, Find (Ledger and Folio), pivot, data form, mail merge (all steps), AutoText, design, master change, header/footer, theme panels translated |
| Dark pass on new panels | PASS | Mail merge, AutoText, Find, CF gallery, rules, rule editor, pivot, design, background, header/footer readable (deck-panels-de-dark.png) |
| 125 % scale | PASS (with defects) | Ribbon groups collapse into overflow; panels usable; zoom popover worse, "(unverändert" and "zurücksetz" cut, theme jump reproduces |
| Document recovery after kill | PASS | Recovery dialog lists the five documents; restore opened all (copy from the last autosave, a few minutes old) |

Totals: 36 rechecked or new items; 26 PASS (some with cosmetic notes), 9 FAIL (3 medium, 6 minor), 0 SKIP.
