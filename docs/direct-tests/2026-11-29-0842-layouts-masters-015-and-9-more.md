# Direct tests, 2026-11-29 08:42

- Selection: groups ledger, deck; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-084228`

## Environment

- PulseOffice 0.12.0 (Debug build, commit cc210bb7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 9 of 10 (90.0%); failed: 1 (10.0%)
- Checks passed: 413 of 414 decided checks (99.8%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| deck | 6 | 5 | 1 | 83.3% |
| ledger | 4 | 4 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| layouts-masters | 6 | 5 | 1 | 83.3% |
| macros-scripts | 4 | 4 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| odp | 6 | 5 | 1 | 83.3% |
| ods | 4 | 4 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `deck/layouts-masters/odp/layouts-masters-019.odp` | app started with its agent server | agent answering within 90 s | app exited with code 1 |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0842-layouts-masters-015-and-9-more.json](2026-11-29-0842-layouts-masters-015-and-9-more.json).

### 1. fail: `app.app.started.with.its.agent.server` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-019.odp`

- Check: app started with its agent server
- Expected: agent answering within 90 s
- Actual: app exited with code 1
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-019.odp.json`; seed 1051092092
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group deck --category layouts-masters --format odp --count 19 --index 19 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document deck/layouts-masters/odp/layouts-masters-019.odp --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084228/pulseoffice/deck__layouts-masters__odp__layouts-masters-019.odp`
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084228/pulseoffice/deck__layouts-masters__odp__layouts-masters-019.odp/app-pulseoffice-20261129.log`


## Bugs found in PulseOffice

- app started with its agent server: 1 failure(s), for example in `deck/layouts-masters/odp/layouts-masters-019.odp`: expected agent answering within 90 s, PulseOffice gave app exited with code 1.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `deck/layouts-masters/odp/layouts-masters-015.odp` | pass (19.8 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/deck__layouts-masters__odp__layouts-masters-015.odp` |
| `deck/layouts-masters/odp/layouts-masters-016.odp` | pass (18.1 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/deck__layouts-masters__odp__layouts-masters-016.odp` |
| `deck/layouts-masters/odp/layouts-masters-017.odp` | pass (18.3 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/deck__layouts-masters__odp__layouts-masters-017.odp` |
| `deck/layouts-masters/odp/layouts-masters-018.odp` | pass (18.7 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/deck__layouts-masters__odp__layouts-masters-018.odp` |
| `deck/layouts-masters/odp/layouts-masters-019.odp` | FAIL (90 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/deck__layouts-masters__odp__layouts-masters-019.odp` |
| `deck/layouts-masters/odp/layouts-masters-020.odp` | pass (18.4 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/deck__layouts-masters__odp__layouts-masters-020.odp` |
| `ledger/macros-scripts/ods/macros-scripts-001.ods` | pass (9.9 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/ledger__macros-scripts__ods__macros-scripts-001.ods` |
| `ledger/macros-scripts/ods/macros-scripts-002.ods` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/ledger__macros-scripts__ods__macros-scripts-002.ods` |
| `ledger/macros-scripts/ods/macros-scripts-003.ods` | pass (9.8 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/ledger__macros-scripts__ods__macros-scripts-003.ods` |
| `ledger/macros-scripts/ods/macros-scripts-004.ods` | pass (9.6 s) | `tmp/direct-test-runs/2026-11-29-084228/<app>/ledger__macros-scripts__ods__macros-scripts-004.ods` |
