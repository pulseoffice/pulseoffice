# Direct tests, 2026-11-28 08:40

- Selection: groups ledger; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-084031`

## Environment

- PulseOffice 0.12.0 (Debug build, commit df0140f8)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 4 of 4 (100.0%); failed: 0 (0.0%)
- Checks passed: 978 of 978 decided checks (100.0%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ledger | 4 | 4 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| cell-formatting | 1 | 1 | 0 | 100.0% |
| functions | 1 | 1 | 0 | 100.0% |
| objects | 1 | 1 | 0 | 100.0% |
| pivot | 1 | 1 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ods | 3 | 3 | 0 | 100.0% |
| xlsx | 1 | 1 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

None.

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-28-0840-cell-formatting-001-and-3-more.json](2026-11-28-0840-cell-formatting-001-and-3-more.json).

None.

## Bugs found in PulseOffice

None in this run.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `ledger/cell-formatting/ods/cell-formatting-001.ods` | pass (12.8 s) | `tmp/direct-test-runs/2026-11-28-084031/<app>/ledger__cell-formatting__ods__cell-formatting-001.ods` |
| `ledger/functions/ods/functions-001.ods` | pass (18 s) | `tmp/direct-test-runs/2026-11-28-084031/<app>/ledger__functions__ods__functions-001.ods` |
| `ledger/objects/ods/objects-001.ods` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-28-084031/<app>/ledger__objects__ods__objects-001.ods` |
| `ledger/pivot/xlsx/pivot-001.xlsx` | pass (12.7 s) | `tmp/direct-test-runs/2026-11-28-084031/<app>/ledger__pivot__xlsx__pivot-001.xlsx` |
