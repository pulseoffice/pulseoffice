# Direct-test analysis: Ledger, Deck and their cross documents (2026-11-29)

Input: the first full run of 2026-11-28 (`2026-11-28-1204-folio-ledger-deck-cross`). Scope: groups `ledger` and
`deck` (all categories) and the ODS, XLSX, ODP and PPTX documents of group `cross`. The scope held 352 failed checks.
Every failure kind was traced to the document XML, the manifest, the PulseOffice log and the screenshots of the three
suites.

Classification: **product** = PulseOffice bug, fixed in `src` with a regression test; **checker** = wrong comparison in
the direct-test verifier; **generator** = wrong document or expectation from the generator; **other suite** = only
recorded.

## Failures by kind

| Check | Where | Count | Cause | Class | Fix |
|---|---|---|---|---|---|
| `deck.texts.find` | deck/layouts-masters odp | 88 | The generator put the body text of the "Picture with Caption" layout into the picture placeholder; the conversion to ODP drops text there, so the expected texts were never in the file (verified in content.xml; the other suites do not show them either) | generator | a514ea73 |
| `deck.customShows` | deck/sections-hidden pptx 30, odp 29 | 59 | Expected JSON list compared as text with the compact list read from the agent | checker | b1cafc01 (structural JSON comparison) |
| `deck.images.count` | deck/tables odp 20, cross/embedded-objects odp 12 | 32 | ODP table frames carry a preview picture (`draw:image` after `table:table`) that the reader also turned into a picture object | product | 3ee94c89 |
| `deck.slides.count` | cross/edge-cases odp 4, pptx 4 | 8 | An empty deck opens on one blank slide, as in the reference suite (OnlyOffice shows zero slides) | checker | 3ee94c89 (one blank, empty slide is accepted) |
| `ledger.cells.formula` | ledger/functions xlsx | 40 | `_xlfn.CEILING.MATH` and `_xlfn.FLOOR.MATH` were imported as `CEILING` and `FLOOR`: the name table mapped both internal names to the same external one and the first row won | product | b1cafc01 |
| `ledger.cells.formula` | ledger/multi-sheet-names ods | 30 | PulseOffice omits the quotes around sheet names that need none; the formulas are equivalent | checker | b1cafc01 (quotes of plain names ignored) |
| `ledger.objects.order` | ledger/drawings ods | 20 | Cell-anchored images without `draw:z-index` were given order 0 and listed before the ordered shapes; `objects.List` also listed in storage order, not drawing order | product | 1566e998, 97ccdc35 |
| `ledger.objects.media` | ledger/drawings ods | 20 | A sound in a sheet (`draw:frame/draw:plugin`) was dropped on reading and could not be written | product | 1566e998 (ODS read and write; XLSX loss declared as XLSX246) |
| `ledger.scripts.count` | ledger/macros-scripts ods | 20 | Python scripts stored under `Scripts/python/` were not read; Basic modules are discarded by design (declared ODF041) yet were counted | product + generator | 4fb54530 |
| `ledger.cells.value` | cross/edge-cases ods 9, xlsx 9 | 18 | `LEN` of emoji text: the generator expected UTF-16 units; PulseOffice and the reference suite count characters (13 for seven emoji and six spaces, the reference suite shows the same) | generator | 072e2f26 |
| `ledger.charts.type` | ledger/charts and cross/embedded-objects, ods and xlsx | 17 | An open-high-low-close stock chart is reported as `Candlestick`, a stock type | checker | b1cafc01 |

## Screenshots and logs

- PulseOffice logs of the whole scope hold no error; the only warning is the untranslated title of the dynamic
  recent-file command, in every run.
- Deck tables (ODP): the cells' fills and the white header text were lost, so the header row looked empty. The cells
  took their style only from `table:style-name`, never from the row's `table:default-cell-style-name`. Fixed in
  8b59f0e0. The rows are also drawn at their fixed 0.8 cm height and clip 18 pt text, while the other suites grow the
  row; queued in `docs/audit-queue.md`.
- Ledger drawings: the rendering matches the reference suite apart from the order and the sound above.

## Notes on the other suites

- OnlyOffice shows an empty ODP and PPTX deck with zero slides; the reference suite and PulseOffice show one blank slide.
- OnlyOffice shows the cached `LEN` values of XLSX files (UTF-16 units). The reference suite computes characters in ODS.
- Both suites opened every document in scope without an error dialog.

## Open items queued

- XLSX does not write sheet sounds and files yet (XLSX246).
- Deck table rows do not grow to fit their text.
- Whether XLSX workbooks should count `LEN` in UTF-16 units like Excel.

## Rerun after the fixes

- Before: 352 failed checks in scope, on 194 documents (148 in the main document set, 46 whose manifests had wrong
  expectations).
- After: the 148 documents of the main set rerun in PulseOffice: 148 of 148 passed. The 46 others (ledger
  macros-scripts ODS, deck layouts-masters ODP, cross edge-cases ODS and XLSX) were regenerated with the fixed
  generator into a separate folder, `tmp/direct-regen-ledger-deck`, so the main set stays as it is, and rerun: 46 of 46
  passed. In total 0 failed checks in scope.
- During the rerun another session on the same machine stopped every virtual display, and seven documents failed
  with a broken X connection. They passed when rerun alone. This was not a product failure.
- The main document set still holds the old manifests for those 46 documents. The next full generation picks up the
  fixed generator.
