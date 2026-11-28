# Direct tests, 2026-11-28 08:10

- Selection: groups ledger; categories conditional-formatting, drawings, validation; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-081002`

## Environment

- PulseOffice 0.12.0 (Debug build, commit c5c6a44a)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 5 of 6 (83.3%); failed: 1 (16.7%)
- Checks passed: 131 of 132 decided checks (99.2%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ledger | 6 | 5 | 1 | 83.3% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| conditional-formatting | 2 | 2 | 0 | 100.0% |
| drawings | 2 | 1 | 1 | 50.0% |
| validation | 2 | 2 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ods | 3 | 2 | 1 | 66.7% |
| xlsx | 3 | 3 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `ledger/drawings/ods/drawings-001.ods` | embedded sound at Drawings | Media | Shape \| Shape \| Shape \| ShapeGroup \| Shape \| Shape |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-28-0810-ledger_conditional-formatting-drawings-validation.json](2026-11-28-0810-ledger_conditional-formatting-drawings-validation.json).

### 1. fail: `ledger.objects.media` in `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods`

- Check: embedded sound at Drawings
- Expected: Media
- Actual: Shape \| Shape \| Shape \| ShapeGroup \| Shape \| Shape
- Location: Drawings
- Likely area: reader/format (drawing objects)
- Manifest: `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods.json`; seed 3343409057
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format ods --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/ods/drawings-001.ods --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-081002/pulseoffice/ledger__drawings__ods__drawings-001.ods` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-081002/pulseoffice/ledger__drawings__ods__drawings-001.ods/app-pulseoffice-20261128.log`


## Bugs found in PulseOffice

- embedded sound at Drawings: 1 failure(s), for example in `ledger/drawings/ods/drawings-001.ods`: expected Media, PulseOffice gave Shape | Shape | Shape | ShapeGroup | Shape | Shape.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `ledger/conditional-formatting/ods/conditional-formatting-001.ods` | pass (10.8 s) | `tmp/direct-test-runs/2026-11-28-081002/<app>/ledger__conditional-formatting__ods__conditional-formatting-001.ods` |
| `ledger/conditional-formatting/xlsx/conditional-formatting-001.xlsx` | pass (10.9 s) | `tmp/direct-test-runs/2026-11-28-081002/<app>/ledger__conditional-formatting__xlsx__conditional-formatting-001.xlsx` |
| `ledger/drawings/ods/drawings-001.ods` | FAIL (9.5 s) | `tmp/direct-test-runs/2026-11-28-081002/<app>/ledger__drawings__ods__drawings-001.ods` |
| `ledger/drawings/xlsx/drawings-001.xlsx` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-28-081002/<app>/ledger__drawings__xlsx__drawings-001.xlsx` |
| `ledger/validation/ods/validation-001.ods` | pass (10.7 s) | `tmp/direct-test-runs/2026-11-28-081002/<app>/ledger__validation__ods__validation-001.ods` |
| `ledger/validation/xlsx/validation-001.xlsx` | pass (10.8 s) | `tmp/direct-test-runs/2026-11-28-081002/<app>/ledger__validation__xlsx__validation-001.xlsx` |
