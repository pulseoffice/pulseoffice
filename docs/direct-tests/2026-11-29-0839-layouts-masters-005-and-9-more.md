# Direct tests, 2026-11-29 08:39

- Selection: groups deck; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-083946`

## Environment

- PulseOffice 0.12.0 (Debug build, commit cc210bb7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 8 of 10 (80.0%); failed: 2 (20.0%)
- Checks passed: 610 of 613 decided checks (99.5%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| deck | 10 | 8 | 2 | 80.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| layouts-masters | 10 | 8 | 2 | 80.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| odp | 10 | 8 | 2 | 80.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `deck/layouts-masters/odp/layouts-masters-010.odp` | run completed | no exception | HttpRequestException: Connection refused (127.0.0.1:42563) |
| `deck/layouts-masters/odp/layouts-masters-012.odp` | screenshot of opened view | captured | capture failed |
| `deck/layouts-masters/odp/layouts-masters-012.odp` | run completed | no exception | HttpRequestException: Connection refused (127.0.0.1:35357) |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0839-layouts-masters-005-and-9-more.json](2026-11-29-0839-layouts-masters-005-and-9-more.json).

### 1. fail: `app.run.completed` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-010.odp`

- Check: run completed
- Expected: no exception
- Actual: HttpRequestException: Connection refused (127.0.0.1:42563)
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-010.odp.json`; seed 3382861771
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group deck --category layouts-masters --format odp --count 10 --index 10 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document deck/layouts-masters/odp/layouts-masters-010.odp --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-083946/pulseoffice/deck__layouts-masters__odp__layouts-masters-010.odp`
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-083946/pulseoffice/deck__layouts-masters__odp__layouts-masters-010.odp/app-pulseoffice-20261129.log`

### 2. fail: `deck.screenshot.of.opened.view` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-012.odp`

- Check: screenshot of opened view
- Expected: captured
- Actual: capture failed
- Location: document
- Likely area: rendering
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-012.odp.json`; seed 1199234264
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group deck --category layouts-masters --format odp --count 12 --index 12 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document deck/layouts-masters/odp/layouts-masters-012.odp --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-083946/pulseoffice/deck__layouts-masters__odp__layouts-masters-012.odp`
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-083946/pulseoffice/deck__layouts-masters__odp__layouts-masters-012.odp/app-pulseoffice-20261129.log`

### 3. fail: `app.run.completed` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-012.odp`

- Check: run completed
- Expected: no exception
- Actual: HttpRequestException: Connection refused (127.0.0.1:35357)
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-012.odp.json`; seed 1199234264
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group deck --category layouts-masters --format odp --count 12 --index 12 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document deck/layouts-masters/odp/layouts-masters-012.odp --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-083946/pulseoffice/deck__layouts-masters__odp__layouts-masters-012.odp`
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-083946/pulseoffice/deck__layouts-masters__odp__layouts-masters-012.odp/app-pulseoffice-20261129.log`


## Bugs found in PulseOffice

- run completed: 2 failure(s), for example in `deck/layouts-masters/odp/layouts-masters-010.odp`: expected no exception, PulseOffice gave HttpRequestException: Connection refused (127.0.0.1:42563).
- screenshot of opened view: 1 failure(s), for example in `deck/layouts-masters/odp/layouts-masters-012.odp`: expected captured, PulseOffice gave capture failed.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `deck/layouts-masters/odp/layouts-masters-005.odp` | pass (18.1 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-005.odp` |
| `deck/layouts-masters/odp/layouts-masters-006.odp` | pass (18.8 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-006.odp` |
| `deck/layouts-masters/odp/layouts-masters-007.odp` | pass (18.9 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-007.odp` |
| `deck/layouts-masters/odp/layouts-masters-008.odp` | pass (17.9 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-008.odp` |
| `deck/layouts-masters/odp/layouts-masters-009.odp` | pass (19.6 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-009.odp` |
| `deck/layouts-masters/odp/layouts-masters-010.odp` | FAIL (3.1 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-010.odp` |
| `deck/layouts-masters/odp/layouts-masters-011.odp` | pass (19 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-011.odp` |
| `deck/layouts-masters/odp/layouts-masters-012.odp` | FAIL (6.9 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-012.odp` |
| `deck/layouts-masters/odp/layouts-masters-013.odp` | pass (19.3 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-013.odp` |
| `deck/layouts-masters/odp/layouts-masters-014.odp` | pass (19.5 s) | `tmp/direct-test-runs/2026-11-29-083946/<app>/deck__layouts-masters__odp__layouts-masters-014.odp` |
