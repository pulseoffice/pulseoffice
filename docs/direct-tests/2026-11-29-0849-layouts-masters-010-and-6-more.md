# Direct tests, 2026-11-29 08:49

- Selection: groups ledger, deck; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-084912`

## Environment

- PulseOffice 0.12.0 (Debug build, commit cc210bb7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 1 of 7 (14.3%); failed: 6 (85.7%)
- Checks passed: 171 of 179 decided checks (95.5%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| deck | 3 | 1 | 2 | 33.3% |
| ledger | 4 | 0 | 4 | 0.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| layouts-masters | 3 | 1 | 2 | 33.3% |
| macros-scripts | 4 | 0 | 4 | 0.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| odp | 3 | 1 | 2 | 33.3% |
| ods | 4 | 0 | 4 | 0.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `deck/layouts-masters/odp/layouts-masters-010.odp` | run completed | no exception | HttpRequestException: An error occurred while sending the request. |
| `deck/layouts-masters/odp/layouts-masters-012.odp` | run completed | no exception | HttpRequestException: Connection refused (127.0.0.1:43857) |
| `ledger/macros-scripts/ods/macros-scripts-016.ods` | app started with its agent server | agent answering within 90 s | app exited with code 1 |
| `ledger/macros-scripts/ods/macros-scripts-017.ods` | screenshot of opened view | captured | capture failed |
| `ledger/macros-scripts/ods/macros-scripts-017.ods` | run completed | no exception | HttpRequestException: Connection refused (127.0.0.1:39845) |
| `ledger/macros-scripts/ods/macros-scripts-018.ods` | screenshot of sheet "Macros" | captured | capture failed |
| `ledger/macros-scripts/ods/macros-scripts-018.ods` | app still running after the checks | running | exited with code 1 |
| `ledger/macros-scripts/ods/macros-scripts-019.ods` | screenshot of sheet "Macros" | captured | capture failed |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0849-layouts-masters-010-and-6-more.json](2026-11-29-0849-layouts-masters-010-and-6-more.json).

### 1. fail: `app.run.completed` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-010.odp`

- Check: run completed
- Expected: no exception
- Actual: HttpRequestException: An error occurred while sending the request.
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-010.odp.json`; seed 3382861771
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group deck --category layouts-masters --format odp --count 10 --index 10 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document deck/layouts-masters/odp/layouts-masters-010.odp --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/deck__layouts-masters__odp__layouts-masters-010.odp`
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/deck__layouts-masters__odp__layouts-masters-010.odp/app-pulseoffice-20261129.log`

### 2. fail: `app.run.completed` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-012.odp`

- Check: run completed
- Expected: no exception
- Actual: HttpRequestException: Connection refused (127.0.0.1:43857)
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/deck/layouts-masters/odp/layouts-masters-012.odp.json`; seed 1199234264
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group deck --category layouts-masters --format odp --count 12 --index 12 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document deck/layouts-masters/odp/layouts-masters-012.odp --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/deck__layouts-masters__odp__layouts-masters-012.odp` (`01-opened.png`, `slide-01.png`, `slide-02.png`, `slide-03.png`, `slide-04.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/deck__layouts-masters__odp__layouts-masters-012.odp/app-pulseoffice-20261129.log`

### 3. fail: `app.app.started.with.its.agent.server` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-016.ods`

- Check: app started with its agent server
- Expected: agent answering within 90 s
- Actual: app exited with code 1
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-016.ods.json`; seed 913538734
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 16 --index 16 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-016.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-016.ods`
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-016.ods/app-pulseoffice-20261129.log`

### 4. fail: `ledger.screenshot.of.opened.view` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-017.ods`

- Check: screenshot of opened view
- Expected: captured
- Actual: capture failed
- Location: document
- Likely area: rendering
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-017.ods.json`; seed 2944020244
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 17 --index 17 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-017.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-017.ods`
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-017.ods/app-pulseoffice-20261129.log`

### 5. fail: `app.run.completed` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-017.ods`

- Check: run completed
- Expected: no exception
- Actual: HttpRequestException: Connection refused (127.0.0.1:39845)
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-017.ods.json`; seed 2944020244
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 17 --index 17 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-017.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-017.ods`
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-017.ods/app-pulseoffice-20261129.log`

### 6. fail: `ledger.screenshot.of.sheet` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-018.ods`

- Check: screenshot of sheet "Macros"
- Expected: captured
- Actual: capture failed
- Location: document
- Likely area: rendering
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-018.ods.json`; seed 3632078722
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 18 --index 18 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-018.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-018.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-018.ods/app-pulseoffice-20261129.log`

### 7. fail: `app.app.still.running.after.the.checks` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-018.ods`

- Check: app still running after the checks
- Expected: running
- Actual: exited with code 1
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-018.ods.json`; seed 3632078722
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 18 --index 18 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-018.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-018.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-018.ods/app-pulseoffice-20261129.log`

### 8. fail: `ledger.screenshot.of.sheet` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-019.ods`

- Check: screenshot of sheet "Macros"
- Expected: captured
- Actual: capture failed
- Location: document
- Likely area: rendering
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-019.ods.json`; seed 1220674067
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 19 --index 19 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-019.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-019.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084912/pulseoffice/ledger__macros-scripts__ods__macros-scripts-019.ods/app-pulseoffice-20261129.log`


## Bugs found in PulseOffice

- app started with its agent server: 1 failure(s), for example in `ledger/macros-scripts/ods/macros-scripts-016.ods`: expected agent answering within 90 s, PulseOffice gave app exited with code 1.
- app still running after the checks: 1 failure(s), for example in `ledger/macros-scripts/ods/macros-scripts-018.ods`: expected running, PulseOffice gave exited with code 1.
- run completed: 3 failure(s), for example in `deck/layouts-masters/odp/layouts-masters-010.odp`: expected no exception, PulseOffice gave HttpRequestException: An error occurred while sending the request..
- screenshot of opened view: 1 failure(s), for example in `ledger/macros-scripts/ods/macros-scripts-017.ods`: expected captured, PulseOffice gave capture failed.
- screenshot of sheet …: 2 failure(s), for example in `ledger/macros-scripts/ods/macros-scripts-018.ods`: expected captured, PulseOffice gave capture failed.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `deck/layouts-masters/odp/layouts-masters-010.odp` | FAIL (5 s) | `tmp/direct-test-runs/2026-11-29-084912/<app>/deck__layouts-masters__odp__layouts-masters-010.odp` |
| `deck/layouts-masters/odp/layouts-masters-012.odp` | FAIL (20 s) | `tmp/direct-test-runs/2026-11-29-084912/<app>/deck__layouts-masters__odp__layouts-masters-012.odp` |
| `deck/layouts-masters/odp/layouts-masters-019.odp` | pass (19.2 s) | `tmp/direct-test-runs/2026-11-29-084912/<app>/deck__layouts-masters__odp__layouts-masters-019.odp` |
| `ledger/macros-scripts/ods/macros-scripts-016.ods` | FAIL (90.1 s) | `tmp/direct-test-runs/2026-11-29-084912/<app>/ledger__macros-scripts__ods__macros-scripts-016.ods` |
| `ledger/macros-scripts/ods/macros-scripts-017.ods` | FAIL (7.2 s) | `tmp/direct-test-runs/2026-11-29-084912/<app>/ledger__macros-scripts__ods__macros-scripts-017.ods` |
| `ledger/macros-scripts/ods/macros-scripts-018.ods` | FAIL (10.6 s) | `tmp/direct-test-runs/2026-11-29-084912/<app>/ledger__macros-scripts__ods__macros-scripts-018.ods` |
| `ledger/macros-scripts/ods/macros-scripts-019.ods` | FAIL (11.7 s) | `tmp/direct-test-runs/2026-11-29-084912/<app>/ledger__macros-scripts__ods__macros-scripts-019.ods` |
