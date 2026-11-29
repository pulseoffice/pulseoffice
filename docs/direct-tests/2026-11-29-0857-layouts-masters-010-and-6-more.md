# Direct tests, 2026-11-29 08:57

- Selection: groups ledger, deck; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-085712`

## Environment

- PulseOffice 0.12.0 (Debug build, commit cc210bb7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 7 of 7 (100.0%); failed: 0 (0.0%)
- Checks passed: 270 of 270 decided checks (100.0%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| deck | 3 | 3 | 0 | 100.0% |
| ledger | 4 | 4 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| layouts-masters | 3 | 3 | 0 | 100.0% |
| macros-scripts | 4 | 4 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| odp | 3 | 3 | 0 | 100.0% |
| ods | 4 | 4 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

None.

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0857-layouts-masters-010-and-6-more.json](2026-11-29-0857-layouts-masters-010-and-6-more.json).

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
| `deck/layouts-masters/odp/layouts-masters-010.odp` | pass (19.2 s) | `tmp/direct-test-runs/2026-11-29-085712/<app>/deck__layouts-masters__odp__layouts-masters-010.odp` |
| `deck/layouts-masters/odp/layouts-masters-012.odp` | pass (19.1 s) | `tmp/direct-test-runs/2026-11-29-085712/<app>/deck__layouts-masters__odp__layouts-masters-012.odp` |
| `deck/layouts-masters/odp/layouts-masters-019.odp` | pass (19.3 s) | `tmp/direct-test-runs/2026-11-29-085712/<app>/deck__layouts-masters__odp__layouts-masters-019.odp` |
| `ledger/macros-scripts/ods/macros-scripts-016.ods` | pass (10.1 s) | `tmp/direct-test-runs/2026-11-29-085712/<app>/ledger__macros-scripts__ods__macros-scripts-016.ods` |
| `ledger/macros-scripts/ods/macros-scripts-017.ods` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-29-085712/<app>/ledger__macros-scripts__ods__macros-scripts-017.ods` |
| `ledger/macros-scripts/ods/macros-scripts-018.ods` | pass (9.8 s) | `tmp/direct-test-runs/2026-11-29-085712/<app>/ledger__macros-scripts__ods__macros-scripts-018.ods` |
| `ledger/macros-scripts/ods/macros-scripts-019.ods` | pass (9.8 s) | `tmp/direct-test-runs/2026-11-29-085712/<app>/ledger__macros-scripts__ods__macros-scripts-019.ods` |
