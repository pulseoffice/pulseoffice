# Direct tests, 2026-11-28 08:05

- Selection: groups ledger; categories conditional-formatting, data-tools, drawings, sheet-settings, validation; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-080527`

## Environment

- PulseOffice 0.12.0 (Debug build, commit c5c6a44a)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 5 of 10 (50.0%); failed: 5 (50.0%)
- Checks passed: 235 of 242 decided checks (97.1%); 4 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ledger | 10 | 5 | 5 | 50.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| conditional-formatting | 2 | 0 | 2 | 0.0% |
| data-tools | 2 | 2 | 0 | 100.0% |
| drawings | 2 | 0 | 2 | 0.0% |
| sheet-settings | 2 | 2 | 0 | 100.0% |
| validation | 2 | 1 | 1 | 50.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ods | 5 | 2 | 3 | 40.0% |
| xlsx | 5 | 3 | 2 | 60.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `ledger/conditional-formatting/ods/conditional-formatting-001.ods` | conditional format rule of kind formula at Data!D2:D32 | MOD(D2 | 419 |
| `ledger/conditional-formatting/xlsx/conditional-formatting-001.xlsx` | conditional format rule of kind formula at Data!E2:E35 | MOD(E2 | 497 \| 5 |
| `ledger/drawings/ods/drawings-001.ods` | shape rotation at Drawings | 30 | 30.000012857270406 |
| `ledger/drawings/ods/drawings-001.ods` | z-order: the first object drawn at Drawings | Back | null |
| `ledger/drawings/ods/drawings-001.ods` | embedded sound at Drawings | Media | Shape \| Shape \| Shape \| ShapeGroup \| Shape \| Shape |
| `ledger/drawings/xlsx/drawings-001.xlsx` | z-order: the first object drawn at Drawings | Back | null |
| `ledger/validation/ods/validation-001.ods` | validation rule of kind WholeNumber at Form!B4 | 35 | 35;218 |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-28-0805-ledger_conditional-formatting-data-tools-drawings-sheet-settings-validation.json](2026-11-28-0805-ledger_conditional-formatting-data-tools-drawings-sheet-settings-validation.json).

### 1. fail: `ledger.conditional.formula` in `tmp/dt-cov2/ledger/conditional-formatting/ods/conditional-formatting-001.ods`

- Check: conditional format rule of kind formula at Data!D2:D32
- Expected: MOD(D2
- Actual: 419
- Location: Data!D2:D32
- Likely area: reader/format
- Manifest: `tmp/dt-cov2/ledger/conditional-formatting/ods/conditional-formatting-001.ods.json`; seed 1333548707
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category conditional-formatting --format ods --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/conditional-formatting/ods/conditional-formatting-001.ods --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__conditional-formatting__ods__conditional-formatting-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__conditional-formatting__ods__conditional-formatting-001.ods/app-pulseoffice-20261128.log`

### 2. fail: `ledger.conditional.formula` in `tmp/dt-cov2/ledger/conditional-formatting/xlsx/conditional-formatting-001.xlsx`

- Check: conditional format rule of kind formula at Data!E2:E35
- Expected: MOD(E2
- Actual: 497 \| 5
- Location: Data!E2:E35
- Likely area: reader/format
- Manifest: `tmp/dt-cov2/ledger/conditional-formatting/xlsx/conditional-formatting-001.xlsx.json`; seed 826351212
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category conditional-formatting --format xlsx --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/conditional-formatting/xlsx/conditional-formatting-001.xlsx --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__conditional-formatting__xlsx__conditional-formatting-001.xlsx` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__conditional-formatting__xlsx__conditional-formatting-001.xlsx/app-pulseoffice-20261128.log`

### 3. fail: `ledger.objects.rotation` in `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods`

- Check: shape rotation at Drawings
- Expected: 30
- Actual: 30.000012857270406
- Location: Drawings
- Likely area: reader/format (drawing objects)
- Manifest: `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods.json`; seed 3343409057
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format ods --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/ods/drawings-001.ods --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods/app-pulseoffice-20261128.log`

### 4. fail: `ledger.objects.order` in `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods`

- Check: z-order: the first object drawn at Drawings
- Expected: Back
- Actual: null
- Location: Drawings
- Likely area: reader/format (drawing objects)
- Manifest: `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods.json`; seed 3343409057
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format ods --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/ods/drawings-001.ods --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods/app-pulseoffice-20261128.log`

### 5. fail: `ledger.objects.media` in `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods`

- Check: embedded sound at Drawings
- Expected: Media
- Actual: Shape \| Shape \| Shape \| ShapeGroup \| Shape \| Shape
- Location: Drawings
- Likely area: reader/format (drawing objects)
- Manifest: `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods.json`; seed 3343409057
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format ods --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/ods/drawings-001.ods --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods/app-pulseoffice-20261128.log`

### 6. fail: `ledger.objects.order` in `tmp/dt-cov2/ledger/drawings/xlsx/drawings-001.xlsx`

- Check: z-order: the first object drawn at Drawings
- Expected: Back
- Actual: null
- Location: Drawings
- Likely area: reader/format (drawing objects)
- Manifest: `tmp/dt-cov2/ledger/drawings/xlsx/drawings-001.xlsx.json`; seed 3754380105
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format xlsx --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/xlsx/drawings-001.xlsx --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__xlsx__drawings-001.xlsx` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__xlsx__drawings-001.xlsx/app-pulseoffice-20261128.log`

### 7. fail: `ledger.validation.whole` in `tmp/dt-cov2/ledger/validation/ods/validation-001.ods`

- Check: validation rule of kind WholeNumber at Form!B4
- Expected: 35
- Actual: 35;218
- Location: Form!B4
- Likely area: reader/format
- Manifest: `tmp/dt-cov2/ledger/validation/ods/validation-001.ods.json`; seed 2111539901
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category validation --format ods --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/validation/ods/validation-001.ods --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__validation__ods__validation-001.ods` (`01-opened.png`, `sheet-01.png`, `sheet-02.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__validation__ods__validation-001.ods/app-pulseoffice-20261128.log`

### 8. unverifiable: `ledger.objects.group` in `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods`

- Check: shape group at Drawings
- Expected: Group
- Actual: ledger_objects_List gives no [Name=Group].Type
- Location: Drawings
- Likely area: agent reader
- Manifest: `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods.json`; seed 3343409057
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format ods --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/ods/drawings-001.ods --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods/app-pulseoffice-20261128.log`

### 9. unverifiable: `ledger.objects.connector` in `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods`

- Check: connector at Drawings
- Expected: Connector
- Actual: ledger_objects_List gives no [Name=Link].Type
- Location: Drawings
- Likely area: agent reader
- Manifest: `tmp/dt-cov2/ledger/drawings/ods/drawings-001.ods.json`; seed 3343409057
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format ods --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/ods/drawings-001.ods --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__ods__drawings-001.ods/app-pulseoffice-20261128.log`

### 10. unverifiable: `ledger.objects.group` in `tmp/dt-cov2/ledger/drawings/xlsx/drawings-001.xlsx`

- Check: shape group at Drawings
- Expected: Group
- Actual: ledger_objects_List gives no [Name=Group].Type
- Location: Drawings
- Likely area: agent reader
- Manifest: `tmp/dt-cov2/ledger/drawings/xlsx/drawings-001.xlsx.json`; seed 3754380105
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format xlsx --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/xlsx/drawings-001.xlsx --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__xlsx__drawings-001.xlsx` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__xlsx__drawings-001.xlsx/app-pulseoffice-20261128.log`

### 11. unverifiable: `ledger.objects.connector` in `tmp/dt-cov2/ledger/drawings/xlsx/drawings-001.xlsx`

- Check: connector at Drawings
- Expected: Connector
- Actual: ledger_objects_List gives no [Name=Link].Type
- Location: Drawings
- Likely area: agent reader
- Manifest: `tmp/dt-cov2/ledger/drawings/xlsx/drawings-001.xlsx.json`; seed 3754380105
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category drawings --format xlsx --count 1 --index 1 --out tmp/dt-cov2`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/drawings/xlsx/drawings-001.xlsx --documents tmp/dt-cov2`
- Screenshots: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__xlsx__drawings-001.xlsx` (`01-opened.png`, `sheet-01.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-28-080527/pulseoffice/ledger__drawings__xlsx__drawings-001.xlsx/app-pulseoffice-20261128.log`


## Bugs found in PulseOffice

- conditional format rule of kind formula at Data!D2:D32: 1 failure(s), for example in `ledger/conditional-formatting/ods/conditional-formatting-001.ods`: expected MOD(D2, PulseOffice gave 419.
- conditional format rule of kind formula at Data!E2:E35: 1 failure(s), for example in `ledger/conditional-formatting/xlsx/conditional-formatting-001.xlsx`: expected MOD(E2, PulseOffice gave 497 | 5.
- embedded sound at Drawings: 1 failure(s), for example in `ledger/drawings/ods/drawings-001.ods`: expected Media, PulseOffice gave Shape | Shape | Shape | ShapeGroup | Shape | Shape.
- shape rotation at Drawings: 1 failure(s), for example in `ledger/drawings/ods/drawings-001.ods`: expected 30, PulseOffice gave 30.000012857270406.
- validation rule of kind WholeNumber at Form!B4: 1 failure(s), for example in `ledger/validation/ods/validation-001.ods`: expected 35, PulseOffice gave 35;218.
- z-order: the first object drawn at Drawings: 2 failure(s), for example in `ledger/drawings/ods/drawings-001.ods`: expected Back, PulseOffice gave null.

## Checks that could not be verified

- connector at Drawings: ledger_objects_List gives no [Name=Link].Type (2 document(s))
- shape group at Drawings: ledger_objects_List gives no [Name=Group].Type (2 document(s))

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `ledger/conditional-formatting/ods/conditional-formatting-001.ods` | FAIL (11.1 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__conditional-formatting__ods__conditional-formatting-001.ods` |
| `ledger/conditional-formatting/xlsx/conditional-formatting-001.xlsx` | FAIL (11.2 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__conditional-formatting__xlsx__conditional-formatting-001.xlsx` |
| `ledger/data-tools/ods/data-tools-001.ods` | pass (15.2 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__data-tools__ods__data-tools-001.ods` |
| `ledger/data-tools/xlsx/data-tools-001.xlsx` | pass (15.2 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__data-tools__xlsx__data-tools-001.xlsx` |
| `ledger/drawings/ods/drawings-001.ods` | FAIL (9.6 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__drawings__ods__drawings-001.ods` |
| `ledger/drawings/xlsx/drawings-001.xlsx` | FAIL (9.6 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__drawings__xlsx__drawings-001.xlsx` |
| `ledger/sheet-settings/ods/sheet-settings-001.ods` | pass (12.2 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__sheet-settings__ods__sheet-settings-001.ods` |
| `ledger/sheet-settings/xlsx/sheet-settings-001.xlsx` | pass (12.4 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__sheet-settings__xlsx__sheet-settings-001.xlsx` |
| `ledger/validation/ods/validation-001.ods` | FAIL (10.8 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__validation__ods__validation-001.ods` |
| `ledger/validation/xlsx/validation-001.xlsx` | pass (10.8 s) | `tmp/direct-test-runs/2026-11-28-080527/<app>/ledger__validation__xlsx__validation-001.xlsx` |
