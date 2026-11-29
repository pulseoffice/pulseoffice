# Direct tests, 2026-11-29 08:09

- Selection: groups deck; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-080952`

## Environment

- PulseOffice 0.12.0 (Debug build, commit cc210bb7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 10 of 10 (100.0%); failed: 0 (0.0%)
- Checks passed: 689 of 689 decided checks (100.0%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| deck | 10 | 10 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| sections-hidden | 10 | 10 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| odp | 7 | 7 | 0 | 100.0% |
| pptx | 3 | 3 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

None.

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0809-sections-hidden-014-and-9-more.json](2026-11-29-0809-sections-hidden-014-and-9-more.json).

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
| `deck/sections-hidden/odp/sections-hidden-014.odp` | pass (17.3 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__odp__sections-hidden-014.odp` |
| `deck/sections-hidden/odp/sections-hidden-015.odp` | pass (17.1 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__odp__sections-hidden-015.odp` |
| `deck/sections-hidden/odp/sections-hidden-016.odp` | pass (17.1 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__odp__sections-hidden-016.odp` |
| `deck/sections-hidden/odp/sections-hidden-017.odp` | pass (17.4 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__odp__sections-hidden-017.odp` |
| `deck/sections-hidden/odp/sections-hidden-018.odp` | pass (17.5 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__odp__sections-hidden-018.odp` |
| `deck/sections-hidden/odp/sections-hidden-019.odp` | pass (17.4 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__odp__sections-hidden-019.odp` |
| `deck/sections-hidden/odp/sections-hidden-020.odp` | pass (17.5 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__odp__sections-hidden-020.odp` |
| `deck/sections-hidden/pptx/sections-hidden-001.pptx` | pass (15.9 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__pptx__sections-hidden-001.pptx` |
| `deck/sections-hidden/pptx/sections-hidden-002.pptx` | pass (16 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__pptx__sections-hidden-002.pptx` |
| `deck/sections-hidden/pptx/sections-hidden-003.pptx` | pass (17.5 s) | `tmp/direct-test-runs/2026-11-29-080952/<app>/deck__sections-hidden__pptx__sections-hidden-003.pptx` |
