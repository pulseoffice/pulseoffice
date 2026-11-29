# Direct tests, 2026-11-29 07:25

- Selection: groups folio, cross; categories all; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-29-072559`

## Environment

- PulseOffice 0.12.0 (Debug build, commit f6198d67)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 5 of 5 (100.0%); failed: 0 (0.0%)
- Checks passed: 134 of 134 decided checks (100.0%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| cross | 1 | 1 | 0 | 100.0% |
| folio | 4 | 4 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| edge-cases | 1 | 1 | 0 | 100.0% |
| fields-toc | 1 | 1 | 0 | 100.0% |
| images-shapes | 1 | 1 | 0 | 100.0% |
| paragraph-formatting | 2 | 2 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| docx | 1 | 1 | 0 | 100.0% |
| odt | 4 | 4 | 0 | 100.0% |

## Other apps (informational)


## Failed PulseOffice checks

None.

## Failure details

Every failed or unverifiable check, with the same fields as [2026-11-29-0725-paragraph-formatting-001-and-4-more.json](2026-11-29-0725-paragraph-formatting-001-and-4-more.json).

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
| `cross/edge-cases/odt/edge-cases-001.odt` | pass (8.9 s) | `tmp/direct-test-runs/2026-11-29-072559/<app>/cross__edge-cases__odt__edge-cases-001.odt` |
| `folio/fields-toc/odt/fields-toc-001.odt` | pass (10.5 s) | `tmp/direct-test-runs/2026-11-29-072559/<app>/folio__fields-toc__odt__fields-toc-001.odt` |
| `folio/images-shapes/odt/images-shapes-002.odt` | pass (9.4 s) | `tmp/direct-test-runs/2026-11-29-072559/<app>/folio__images-shapes__odt__images-shapes-002.odt` |
| `folio/paragraph-formatting/docx/paragraph-formatting-001.docx` | pass (10.7 s) | `tmp/direct-test-runs/2026-11-29-072559/<app>/folio__paragraph-formatting__docx__paragraph-formatting-001.docx` |
| `folio/paragraph-formatting/odt/paragraph-formatting-019.odt` | pass (9.5 s) | `tmp/direct-test-runs/2026-11-29-072559/<app>/folio__paragraph-formatting__odt__paragraph-formatting-019.odt` |
