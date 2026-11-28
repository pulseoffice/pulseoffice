# Direct tests, 2026-11-28 05:21

- Selection: groups folio, ledger, deck; categories all; formats all
- Apps: PulseOffice, the reference suite, OnlyOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-052144`

## Environment

- PulseOffice 0.12.0 (Debug build, commit e65fe474)
- The reference suite: flatpak 26.8.3.1
- OnlyOffice: flatpak 10.0.0
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 6 of 6 (100.0%); failed: 0 (0.0%)
- Checks passed: 70 of 70 decided checks (100.0%); 4 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| deck | 2 | 2 | 0 | 100.0% |
| folio | 2 | 2 | 0 | 100.0% |
| ledger | 2 | 2 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| formulas | 2 | 2 | 0 | 100.0% |
| shapes-text | 2 | 2 | 0 | 100.0% |
| text-formatting | 2 | 2 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| docx | 1 | 1 | 0 | 100.0% |
| odp | 1 | 1 | 0 | 100.0% |
| ods | 1 | 1 | 0 | 100.0% |
| odt | 1 | 1 | 0 | 100.0% |
| pptx | 1 | 1 | 0 | 100.0% |
| xlsx | 1 | 1 | 0 | 100.0% |

## Other apps (informational)

- The reference suite: opened 5 of 6 (83.3%)
- OnlyOffice: opened 6 of 6 (100.0%)

## Failed PulseOffice checks

None.

## Bugs found in PulseOffice

None in this run.

## Checks that could not be verified

- text in other shapes: not in any title, body or notes; text in other shapes has no agent reader (2 document(s))

## Comparison notes

- `ledger/formulas/ods/sample-formulas.ods`: PulseOffice opened it, the reference suite did not (window with the document: app exited with code 0; screen not blank: grey deviation 0.0000, 1 colours).

## Documents

| Document | PulseOffice | the reference suite | OnlyOffice | Screenshots |
|---|---|---|---|---|
| `deck/shapes-text/odp/sample-slides.odp` | pass (11.5 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052144/<app>/deck__shapes-text__odp__sample-slides.odp` |
| `deck/shapes-text/pptx/sample-slides.pptx` | pass (11.5 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052144/<app>/deck__shapes-text__pptx__sample-slides.pptx` |
| `folio/text-formatting/docx/sample-paragraphs.docx` | pass (9.2 s) | opened (9.3 s) | opened (9.3 s) | `tmp/direct-test-runs/2026-11-28-052144/<app>/folio__text-formatting__docx__sample-paragraphs.docx` |
| `folio/text-formatting/odt/sample-paragraphs.odt` | pass (8.8 s) | opened (9.3 s) | opened (9.3 s) | `tmp/direct-test-runs/2026-11-28-052144/<app>/folio__text-formatting__odt__sample-paragraphs.odt` |
| `ledger/formulas/ods/sample-formulas.ods` | pass (10.7 s) | not opened (18.1 s) | opened (9.3 s) | `tmp/direct-test-runs/2026-11-28-052144/<app>/ledger__formulas__ods__sample-formulas.ods` |
| `ledger/formulas/xlsx/sample-formulas.xlsx` | pass (10.7 s) | opened (9.6 s) | opened (9.3 s) | `tmp/direct-test-runs/2026-11-28-052144/<app>/ledger__formulas__xlsx__sample-formulas.xlsx` |
