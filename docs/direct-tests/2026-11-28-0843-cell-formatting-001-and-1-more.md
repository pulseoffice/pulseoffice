# Direct tests, 2026-11-28 08:43

- Selection: groups ledger; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-084327`

## Environment

- PulseOffice 0.12.0 (Debug build, commit df0140f8)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 1 of 2 (50.0%); failed: 1 (50.0%)
- Checks passed: 918 of 920 decided checks (99.8%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ledger | 2 | 1 | 1 | 50.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| cell-formatting | 1 | 1 | 0 | 100.0% |
| functions | 1 | 0 | 1 | 0.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| xlsx | 2 | 1 | 1 | 50.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `ledger/functions/xlsx/functions-001.xlsx` | cell FnMath.B55 formula | =CEILING.MATH(4.3) | =CEILING(4.3) |
| `ledger/functions/xlsx/functions-001.xlsx` | cell FnMath.B60 formula | =FLOOR.MATH(4.7) | =FLOOR(4.7) |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-28-0843-cell-formatting-001-and-1-more.json](2026-11-28-0843-cell-formatting-001-and-1-more.json).

### 1. fail: `ledger.cells.formula` in `tmp/test-documents/ledger/functions/xlsx/functions-001.xlsx`

- Check: cell FnMath.B55 formula
- Expected: =CEILING.MATH(4.3)
- Actual: =CEILING(4.3)
- Location: FnMath!B55
- Likely area: reader/format (formula import)
- Manifest: `tmp/test-documents/ledger/functions/xlsx/functions-001.xlsx.json`; seed 3724504858
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category functions --format xlsx --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/functions/xlsx/functions-001.xlsx`
- Screenshots: `tmp/direct-test-runs/2026-11-28-084327/pulseoffice/ledger__functions__xlsx__functions-001.xlsx` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`, `sheet-04.png`, `sheet-05.png`, `sheet-06.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-084327/pulseoffice/ledger__functions__xlsx__functions-001.xlsx/app-pulseoffice-20261128.log`

### 2. fail: `ledger.cells.formula` in `tmp/test-documents/ledger/functions/xlsx/functions-001.xlsx`

- Check: cell FnMath.B60 formula
- Expected: =FLOOR.MATH(4.7)
- Actual: =FLOOR(4.7)
- Location: FnMath!B60
- Likely area: reader/format (formula import)
- Manifest: `tmp/test-documents/ledger/functions/xlsx/functions-001.xlsx.json`; seed 3724504858
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category functions --format xlsx --count 1 --index 1`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/functions/xlsx/functions-001.xlsx`
- Screenshots: `tmp/direct-test-runs/2026-11-28-084327/pulseoffice/ledger__functions__xlsx__functions-001.xlsx` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`, `sheet-03.png`, `sheet-04.png`, `sheet-05.png`, `sheet-06.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-084327/pulseoffice/ledger__functions__xlsx__functions-001.xlsx/app-pulseoffice-20261128.log`


## Bugs found in PulseOffice

- cell … formula: 2 failure(s), for example in `ledger/functions/xlsx/functions-001.xlsx`: expected =CEILING.MATH(4.3), PulseOffice gave =CEILING(4.3).

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `ledger/cell-formatting/xlsx/cell-formatting-001.xlsx` | pass (12.9 s) | `tmp/direct-test-runs/2026-11-28-084327/<app>/ledger__cell-formatting__xlsx__cell-formatting-001.xlsx` |
| `ledger/functions/xlsx/functions-001.xlsx` | FAIL (18.4 s) | `tmp/direct-test-runs/2026-11-28-084327/<app>/ledger__functions__xlsx__functions-001.xlsx` |
