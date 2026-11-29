# Direct tests, 2026-11-29 08:35

- Selection: groups ledger; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-083518`

## Environment

- PulseOffice 0.12.0 (Debug build, commit cc210bb7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 8 of 8 (100.0%); failed: 0 (0.0%)
- Checks passed: 656 of 656 decided checks (100.0%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ledger | 8 | 8 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| multi-sheet-names | 8 | 8 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ods | 8 | 8 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

None.

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0835-multi-sheet-names-008-and-7-more.json](2026-11-29-0835-multi-sheet-names-008-and-7-more.json).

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
| `ledger/multi-sheet-names/ods/multi-sheet-names-008.ods` | pass (16.7 s) | `tmp/direct-test-runs/2026-11-29-083518/<app>/ledger__multi-sheet-names__ods__multi-sheet-names-008.ods` |
| `ledger/multi-sheet-names/ods/multi-sheet-names-010.ods` | pass (17 s) | `tmp/direct-test-runs/2026-11-29-083518/<app>/ledger__multi-sheet-names__ods__multi-sheet-names-010.ods` |
| `ledger/multi-sheet-names/ods/multi-sheet-names-011.ods` | pass (16.7 s) | `tmp/direct-test-runs/2026-11-29-083518/<app>/ledger__multi-sheet-names__ods__multi-sheet-names-011.ods` |
| `ledger/multi-sheet-names/ods/multi-sheet-names-012.ods` | pass (16.6 s) | `tmp/direct-test-runs/2026-11-29-083518/<app>/ledger__multi-sheet-names__ods__multi-sheet-names-012.ods` |
| `ledger/multi-sheet-names/ods/multi-sheet-names-015.ods` | pass (16.6 s) | `tmp/direct-test-runs/2026-11-29-083518/<app>/ledger__multi-sheet-names__ods__multi-sheet-names-015.ods` |
| `ledger/multi-sheet-names/ods/multi-sheet-names-016.ods` | pass (16.4 s) | `tmp/direct-test-runs/2026-11-29-083518/<app>/ledger__multi-sheet-names__ods__multi-sheet-names-016.ods` |
| `ledger/multi-sheet-names/ods/multi-sheet-names-018.ods` | pass (16.5 s) | `tmp/direct-test-runs/2026-11-29-083518/<app>/ledger__multi-sheet-names__ods__multi-sheet-names-018.ods` |
| `ledger/multi-sheet-names/ods/multi-sheet-names-020.ods` | pass (16.6 s) | `tmp/direct-test-runs/2026-11-29-083518/<app>/ledger__multi-sheet-names__ods__multi-sheet-names-020.ods` |
