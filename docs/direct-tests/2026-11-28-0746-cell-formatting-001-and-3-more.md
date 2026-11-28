# Direct tests, 2026-11-28 07:46

- Selection: groups ledger; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-074643`

## Environment

- PulseOffice 0.12.0 (Debug build, commit 80368c48)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 2 of 4 (50.0%); failed: 2 (50.0%)
- Checks passed: 157 of 160 decided checks (98.1%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ledger | 4 | 2 | 2 | 50.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| cell-formatting | 1 | 0 | 1 | 0.0% |
| filters-sorting | 1 | 1 | 0 | 100.0% |
| pivot | 2 | 1 | 1 | 50.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ods | 2 | 1 | 1 | 50.0% |
| xlsx | 2 | 1 | 1 | 50.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | sheet zoom at Format | 0.75 | 1 |
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | grid lines shown at Format | false | true |
| `ledger/pivot/xlsx/pivot-001.xlsx` | cell Summary.B7 value | 356 | NaN |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-28-0746-cell-formatting-001-and-3-more.json](2026-11-28-0746-cell-formatting-001-and-3-more.json).

### 1. fail: `ledger.view.zoom` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: sheet zoom at Format
- Expected: 0.75
- Actual: 1
- Location: Format
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074643/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074643/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 2. fail: `ledger.view.gridlines` in `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods`

- Check: grid lines shown at Format
- Expected: false
- Actual: true
- Location: Format
- Likely area: reader/format
- Manifest: `tmp/dt-check/ledger/cell-formatting/ods/cell-formatting-001.ods.json`; seed 1640076334
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category cell-formatting --format ods --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/cell-formatting/ods/cell-formatting-001.ods --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074643/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074643/pulseoffice/ledger__cell-formatting__ods__cell-formatting-001.ods/app-pulseoffice-20261128.log`

### 3. fail: `ledger.cells.value` in `tmp/dt-check/ledger/pivot/xlsx/pivot-001.xlsx`

- Check: cell Summary.B7 value
- Expected: 356
- Actual: NaN
- Location: Summary!B7
- Likely area: calculation engine
- Manifest: `tmp/dt-check/ledger/pivot/xlsx/pivot-001.xlsx.json`; seed 212404947
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category pivot --format xlsx --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/pivot/xlsx/pivot-001.xlsx --documents tmp/dt-check`
- Screenshots: `tmp/direct-test-runs/2026-11-28-074643/pulseoffice/ledger__pivot__xlsx__pivot-001.xlsx` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-074643/pulseoffice/ledger__pivot__xlsx__pivot-001.xlsx/app-pulseoffice-20261128.log`


## Bugs found in PulseOffice

- cell … value: 1 failure(s), for example in `ledger/pivot/xlsx/pivot-001.xlsx`: expected 356, PulseOffice gave NaN.
- grid lines shown at Format: 1 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected false, PulseOffice gave true.
- sheet zoom at Format: 1 failure(s), for example in `ledger/cell-formatting/ods/cell-formatting-001.ods`: expected 0.75, PulseOffice gave 1.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | FAIL (12.3 s) | `tmp/direct-test-runs/2026-11-28-074643/<app>/ledger__cell-formatting__ods__cell-formatting-001.ods` |
| `ledger/filters-sorting/xlsx/filters-sorting-001.xlsx` | pass (9.6 s) | `tmp/direct-test-runs/2026-11-28-074643/<app>/ledger__filters-sorting__xlsx__filters-sorting-001.xlsx` |
| `ledger/pivot/ods/pivot-001.ods` | pass (12.3 s) | `tmp/direct-test-runs/2026-11-28-074643/<app>/ledger__pivot__ods__pivot-001.ods` |
| `ledger/pivot/xlsx/pivot-001.xlsx` | FAIL (12.4 s) | `tmp/direct-test-runs/2026-11-28-074643/<app>/ledger__pivot__xlsx__pivot-001.xlsx` |
