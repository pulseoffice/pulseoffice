# Direct tests, 2026-11-28 07:24

- Selection: groups folio; categories paragraph-formatting, tables; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-072448`

## Environment

- PulseOffice 0.12.0 (Debug build, commit 6faf8446)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 4 of 4 (100.0%); failed: 0 (0.0%)
- Checks passed: 111 of 111 decided checks (100.0%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| folio | 4 | 4 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| paragraph-formatting | 2 | 2 | 0 | 100.0% |
| tables | 2 | 2 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| docx | 2 | 2 | 0 | 100.0% |
| odt | 2 | 2 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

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
| `folio/paragraph-formatting/docx/paragraph-formatting-001.docx` | pass (10.6 s) | `tmp/direct-test-runs/2026-11-28-072448/<app>/folio__paragraph-formatting__docx__paragraph-formatting-001.docx` |
| `folio/paragraph-formatting/odt/paragraph-formatting-001.odt` | pass (9 s) | `tmp/direct-test-runs/2026-11-28-072448/<app>/folio__paragraph-formatting__odt__paragraph-formatting-001.odt` |
| `folio/tables/docx/tables-001.docx` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-28-072448/<app>/folio__tables__docx__tables-001.docx` |
| `folio/tables/odt/tables-001.odt` | pass (9.1 s) | `tmp/direct-test-runs/2026-11-28-072448/<app>/folio__tables__odt__tables-001.odt` |
