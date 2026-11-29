# Direct tests, 2026-11-29 08:15

- Selection: groups deck; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-081539`

## Environment

- PulseOffice 0.12.0 (Debug build, commit cc210bb7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 10 of 10 (100.0%); failed: 0 (0.0%)
- Checks passed: 624 of 624 decided checks (100.0%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| deck | 10 | 10 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| sections-hidden | 7 | 7 | 0 | 100.0% |
| tables | 3 | 3 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| odp | 3 | 3 | 0 | 100.0% |
| pptx | 7 | 7 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

None.

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0815-sections-hidden-014-and-9-more.json](2026-11-29-0815-sections-hidden-014-and-9-more.json).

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
| `deck/sections-hidden/pptx/sections-hidden-014.pptx` | pass (18.3 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__sections-hidden__pptx__sections-hidden-014.pptx` |
| `deck/sections-hidden/pptx/sections-hidden-015.pptx` | pass (17.9 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__sections-hidden__pptx__sections-hidden-015.pptx` |
| `deck/sections-hidden/pptx/sections-hidden-016.pptx` | pass (13.7 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__sections-hidden__pptx__sections-hidden-016.pptx` |
| `deck/sections-hidden/pptx/sections-hidden-017.pptx` | pass (17.8 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__sections-hidden__pptx__sections-hidden-017.pptx` |
| `deck/sections-hidden/pptx/sections-hidden-018.pptx` | pass (17.8 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__sections-hidden__pptx__sections-hidden-018.pptx` |
| `deck/sections-hidden/pptx/sections-hidden-019.pptx` | pass (17.8 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__sections-hidden__pptx__sections-hidden-019.pptx` |
| `deck/sections-hidden/pptx/sections-hidden-020.pptx` | pass (18.6 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__sections-hidden__pptx__sections-hidden-020.pptx` |
| `deck/tables/odp/tables-001.odp` | pass (15.9 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__tables__odp__tables-001.odp` |
| `deck/tables/odp/tables-002.odp` | pass (17.5 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__tables__odp__tables-002.odp` |
| `deck/tables/odp/tables-003.odp` | pass (11.9 s) | `tmp/direct-test-runs/2026-11-29-081539/<app>/deck__tables__odp__tables-003.odp` |
