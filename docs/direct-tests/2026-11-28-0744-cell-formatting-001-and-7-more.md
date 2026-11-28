# Direct tests, 2026-11-28 07:44

- Selection: groups ledger; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-074454`

## Environment

- PulseOffice 0.12.0 (Debug build, commit 80368c48)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 4 of 8 (50.0%); failed: 4 (50.0%)
- Checks passed: 192 of 203 decided checks (94.6%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ledger | 8 | 4 | 4 | 50.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| cell-formatting | 2 | 0 | 2 | 0.0% |
| charts | 1 | 1 | 0 | 100.0% |
| comments-links | 1 | 1 | 0 | 100.0% |
| filters-sorting | 1 | 0 | 1 | 0.0% |
| objects | 1 | 1 | 0 | 100.0% |
| pivot | 1 | 0 | 1 | 0.0% |
| sheet-settings | 1 | 1 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ods | 3 | 1 | 2 | 33.3% |
| xlsx | 5 | 3 | 2 | 60.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | cell style font at Format!B7 | Liberation Serif | Calibri |
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | sheet zoom at Format | 0.75 | 1 |
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | grid lines shown at Format | false | true |
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | number format $#,##0.00 at Numbers!A5 | $ | 0.00 |
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | number format 0.00E+00 at Numbers!A6 | E+ | 0.00 |
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | number format hh:mm:ss at Numbers!A7 | ss | 0.00 |
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | number format @ at Numbers!A8 | @ | 0.00 |
| `ledger/cell-formatting/xlsx/cell-formatting-001.xlsx` | sheet zoom at Format | 1.5 | 1 |
| `ledger/cell-formatting/xlsx/cell-formatting-001.xlsx` | grid lines shown at Format | false | true |
| `ledger/filters-sorting/xlsx/filters-sorting-001.xlsx` | run completed | no exception | ArgumentException: An item with the same key has already been added. Key: equilibrio |
| `ledger/pivot/ods/pivot-001.ods` | run completed | no exception | ArgumentException: An item with the same key has already been added. Key: Total Result |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-28-0744-cell-formatting-001-and-7-more.json](2026-11-28-0744-cell-formatting-001-and-7-more.json).

### 1. fail: `ledger.style.font` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: cell style font at Format!B7
- Expected: Liberation Serif
- Actual: Calibri
- Location: Format!B7
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 2. fail: `ledger.view.zoom` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: sheet zoom at Format
- Expected: 0.75
- Actual: 1
- Location: Format
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 3. fail: `ledger.view.gridlines` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: grid lines shown at Format
- Expected: false
- Actual: true
- Location: Format
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 4. fail: `ledger.numberformat.code` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: number format $#,##0.00 at Numbers!A5
- Expected: $
- Actual: 0.00
- Location: Numbers!A5
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 5. fail: `ledger.numberformat.code` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: number format 0.00E+00 at Numbers!A6
- Expected: E+
- Actual: 0.00
- Location: Numbers!A6
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 6. fail: `ledger.numberformat.code` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: number format hh:mm:ss at Numbers!A7
- Expected: ss
- Actual: 0.00
- Location: Numbers!A7
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 7. fail: `ledger.numberformat.code` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: number format @ at Numbers!A8
- Expected: @
- Actual: 0.00
- Location: Numbers!A8
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 8. fail: `ledger.view.zoom` in `tmp/dt-check/ledger/cell-formatting/xlsx/cell-formatting-001.xlsx`

- Check: sheet zoom at Format
- Expected: 1.5
- Actual: 1
- Location: Format
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/xlsx/cell-formatting-001.xlsx.json`; seed 2724617267
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format xlsx --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/xlsx/cell-formatting-001.xlsx --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__xlsx__cell-formatting-001.xlsx` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__xlsx__cell-formatting-001.xlsx/app-pulseoffice-20261128.log`

### 9. fail: `ledger.view.gridlines` in `tmp/dt-check/ledger/cell-formatting/xlsx/cell-formatting-001.xlsx`

- Check: grid lines shown at Format
- Expected: false
- Actual: true
- Location: Format
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/xlsx/cell-formatting-001.xlsx.json`; seed 2724617267
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format xlsx --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/xlsx/cell-formatting-001.xlsx --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__xlsx__cell-formatting-001.xlsx` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__cell-formatting__xlsx__cell-formatting-001.xlsx/app-pulseoffice-20261128.log`

### 10. fail: `app.run.completed` in `tmp/dt-check/ledger/filters-sorting/xlsx/filters-sorting-001.xlsx`

- Check: run completed
- Expected: no exception
- Actual: ArgumentException: An item with the same key has already been added. Key: equilibrio
- Location: document
- Likely area: app start-up and window handling
- Manifest: `tmp/dt-check/ledger/filters-sorting/xlsx/filters-sorting-001.xlsx.json`; seed 778365482
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category filters-sorting --format xlsx --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/filters-sorting/xlsx/filters-sorting-001.xlsx --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__filters-sorting__xlsx__filters-sorting-001.xlsx` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__filters-sorting__xlsx__filters-sorting-001.xlsx/app-pulseoffice-20261128.log`

### 11. fail: `app.run.completed` in `tmp/dt-check/ledger/pivot/ods/pivot-001.ods`

- Check: run completed
- Expected: no exception
- Actual: ArgumentException: An item with the same key has already been added. Key: Total Result
- Location: document
- Likely area: app start-up and window handling
- Manifest: `tmp/dt-check/ledger/pivot/ods/pivot-001.ods.json`; seed 2147303110
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category pivot --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/pivot/ods/pivot-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__pivot__ods__pivot-001.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074454/pulseoffice/ledger__pivot__ods__pivot-001.ods/app-pulseoffice-20261128.log`


## Bugs found in PulseOffice

- cell style font at Format!B7: 1 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected Liberation Serif, PulseOffice gave Calibri.
- grid lines shown at Format: 2 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected false, PulseOffice gave true.
- number format $#,##0.00 at Numbers!A5: 1 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected $, PulseOffice gave 0.00.
- number format 0.00E+00 at Numbers!A6: 1 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected E+, PulseOffice gave 0.00.
- number format @ at Numbers!A8: 1 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected @, PulseOffice gave 0.00.
- number format hh:mm:ss at Numbers!A7: 1 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected ss, PulseOffice gave 0.00.
- run completed: 2 failure(s), for example in `ledger/filters-sorting/xlsx/filters-sorting-001.xlsx`: expected no exception, PulseOffice gave ArgumentException: An item with the same key has already been added. Key: equilibrio.
- sheet zoom at Format: 2 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected 0.75, PulseOffice gave 1.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | FAIL (12.2 s) | `tmp/direct-test-runs/2026-11-28-074454/<app>/ledger__cell-formatting__ods__cell-formatting-001.ods` |
| `ledger/cell-formatting/xlsx/cell-formatting-001.xlsx` | FAIL (12.5 s) | `tmp/direct-test-runs/2026-11-28-074454/<app>/ledger__cell-formatting__xlsx__cell-formatting-001.xlsx` |
| `ledger/charts/xlsx/charts-001.xlsx` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-28-074454/<app>/ledger__charts__xlsx__charts-001.xlsx` |
| `ledger/comments-links/ods/comments-links-001.ods` | pass (10.7 s) | `tmp/direct-test-runs/2026-11-28-074454/<app>/ledger__comments-links__ods__comments-links-001.ods` |
| `ledger/filters-sorting/xlsx/filters-sorting-001.xlsx` | FAIL (8.1 s) | `tmp/direct-test-runs/2026-11-28-074454/<app>/ledger__filters-sorting__xlsx__filters-sorting-001.xlsx` |
| `ledger/objects/xlsx/objects-001.xlsx` | pass (9.4 s) | `tmp/direct-test-runs/2026-11-28-074454/<app>/ledger__objects__xlsx__objects-001.xlsx` |
| `ledger/pivot/ods/pivot-001.ods` | FAIL (7.9 s) | `tmp/direct-test-runs/2026-11-28-074454/<app>/ledger__pivot__ods__pivot-001.ods` |
| `ledger/sheet-settings/xlsx/sheet-settings-001.xlsx` | pass (12.3 s) | `tmp/direct-test-runs/2026-11-28-074454/<app>/ledger__sheet-settings__xlsx__sheet-settings-001.xlsx` |
