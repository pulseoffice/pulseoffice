# Direct tests, 2026-11-29 08:47

- Selection: groups ledger; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-084758`

## Environment

- PulseOffice 0.12.0 (Debug build, commit cc210bb7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 2 of 6 (33.3%); failed: 4 (66.7%)
- Checks passed: 46 of 52 decided checks (88.5%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ledger | 6 | 2 | 4 | 33.3% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| macros-scripts | 6 | 2 | 4 | 33.3% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| ods | 6 | 2 | 4 | 33.3% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `ledger/macros-scripts/ods/macros-scripts-016.ods` | run completed | no exception | HttpRequestException: An error occurred while sending the request. |
| `ledger/macros-scripts/ods/macros-scripts-017.ods` | screenshot of sheet "Macros" | captured | capture failed |
| `ledger/macros-scripts/ods/macros-scripts-017.ods` | app still running after the checks | running | exited with code 1 |
| `ledger/macros-scripts/ods/macros-scripts-018.ods` | screenshot of sheet "Macros" | captured | capture failed |
| `ledger/macros-scripts/ods/macros-scripts-018.ods` | app still running after the checks | running | exited with code 1 |
| `ledger/macros-scripts/ods/macros-scripts-019.ods` | run completed | no exception | HttpRequestException: An error occurred while sending the request. |

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0847-macros-scripts-015-and-5-more.json](2026-11-29-0847-macros-scripts-015-and-5-more.json).

### 1. fail: `app.run.completed` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-016.ods`

- Check: run completed
- Expected: no exception
- Actual: HttpRequestException: An error occurred while sending the request.
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-016.ods.json`; seed 913538734
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 16 --index 16 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-016.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-016.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-016.ods/app-pulseoffice-20261129.log`

### 2. fail: `ledger.screenshot.of.sheet` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-017.ods`

- Check: screenshot of sheet "Macros"
- Expected: captured
- Actual: capture failed
- Location: document
- Likely area: rendering
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-017.ods.json`; seed 2944020244
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 17 --index 17 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-017.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-017.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-017.ods/app-pulseoffice-20261129.log`

### 3. fail: `app.app.still.running.after.the.checks` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-017.ods`

- Check: app still running after the checks
- Expected: running
- Actual: exited with code 1
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-017.ods.json`; seed 2944020244
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 17 --index 17 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-017.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-017.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-017.ods/app-pulseoffice-20261129.log`

### 4. fail: `ledger.screenshot.of.sheet` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-018.ods`

- Check: screenshot of sheet "Macros"
- Expected: captured
- Actual: capture failed
- Location: document
- Likely area: rendering
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-018.ods.json`; seed 3632078722
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 18 --index 18 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-018.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-018.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-018.ods/app-pulseoffice-20261129.log`

### 5. fail: `app.app.still.running.after.the.checks` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-018.ods`

- Check: app still running after the checks
- Expected: running
- Actual: exited with code 1
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-018.ods.json`; seed 3632078722
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 18 --index 18 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-018.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-018.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-018.ods/app-pulseoffice-20261129.log`

### 6. fail: `app.run.completed` in `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-019.ods`

- Check: run completed
- Expected: no exception
- Actual: HttpRequestException: An error occurred while sending the request.
- Location: document
- Likely area: app start-up and window handling
- Manifest: `/home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck/ledger/macros-scripts/ods/macros-scripts-019.ods.json`; seed 1220674067
- Regenerate: `./pulse-cmd.py direct generate --seed 1 --group ledger --category macros-scripts --format ods --count 19 --index 19 --out /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Rerun only this document: `./pulse-cmd.py direct run --apps pulseoffice --document ledger/macros-scripts/ods/macros-scripts-019.ods --documents /home/emessina/Sviluppo/pulseoffice/tmp/direct-regen-ledger-deck`
- Screenshots: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-019.ods` (`01-opened.png`)
- PulseOffice log: `tmp/direct-test-runs/2026-11-29-084758/pulseoffice/ledger__macros-scripts__ods__macros-scripts-019.ods/app-pulseoffice-20261129.log`


## Bugs found in PulseOffice

- app still running after the checks: 2 failure(s), for example in `ledger/macros-scripts/ods/macros-scripts-017.ods`: expected running, PulseOffice gave exited with code 1.
- run completed: 2 failure(s), for example in `ledger/macros-scripts/ods/macros-scripts-016.ods`: expected no exception, PulseOffice gave HttpRequestException: An error occurred while sending the request..
- screenshot of sheet …: 2 failure(s), for example in `ledger/macros-scripts/ods/macros-scripts-017.ods`: expected captured, PulseOffice gave capture failed.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `ledger/macros-scripts/ods/macros-scripts-015.ods` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-29-084758/<app>/ledger__macros-scripts__ods__macros-scripts-015.ods` |
| `ledger/macros-scripts/ods/macros-scripts-016.ods` | FAIL (7.9 s) | `tmp/direct-test-runs/2026-11-29-084758/<app>/ledger__macros-scripts__ods__macros-scripts-016.ods` |
| `ledger/macros-scripts/ods/macros-scripts-017.ods` | FAIL (9.8 s) | `tmp/direct-test-runs/2026-11-29-084758/<app>/ledger__macros-scripts__ods__macros-scripts-017.ods` |
| `ledger/macros-scripts/ods/macros-scripts-018.ods` | FAIL (9.9 s) | `tmp/direct-test-runs/2026-11-29-084758/<app>/ledger__macros-scripts__ods__macros-scripts-018.ods` |
| `ledger/macros-scripts/ods/macros-scripts-019.ods` | FAIL (9.5 s) | `tmp/direct-test-runs/2026-11-29-084758/<app>/ledger__macros-scripts__ods__macros-scripts-019.ods` |
| `ledger/macros-scripts/ods/macros-scripts-020.ods` | pass (11.9 s) | `tmp/direct-test-runs/2026-11-29-084758/<app>/ledger__macros-scripts__ods__macros-scripts-020.ods` |
