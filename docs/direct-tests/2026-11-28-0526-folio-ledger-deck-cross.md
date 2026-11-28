# Direct tests, 2026-11-28 05:26

- Selection: groups folio, ledger, deck, cross; categories all; formats all
- Apps: PulseOffice, the reference suite, OnlyOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-052620`

## Environment

- PulseOffice 0.12.0 (Debug build, commit 631efcd8)
- The reference suite: flatpak 26.8.3.1
- OnlyOffice: flatpak 10.0.0
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 8 of 8 (100.0%); failed: 0 (0.0%)
- Checks passed: 151 of 151 decided checks (100.0%); 30 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| cross | 2 | 2 | 0 | 100.0% |
| deck | 2 | 2 | 0 | 100.0% |
| folio | 2 | 2 | 0 | 100.0% |
| ledger | 2 | 2 | 0 | 100.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| charts | 4 | 4 | 0 | 100.0% |
| edge-cases | 2 | 2 | 0 | 100.0% |
| fields-toc | 2 | 2 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| docx | 4 | 4 | 0 | 100.0% |
| odp | 2 | 2 | 0 | 100.0% |
| ods | 2 | 2 | 0 | 100.0% |

## Other apps (informational)

- The reference suite: opened 8 of 8 (100.0%)
- OnlyOffice: opened 8 of 8 (100.0%)

## Failed PulseOffice checks

None.

## Bugs found in PulseOffice

None in this run.

## Checks that could not be verified

- animations: the agent API has no reader for it in Deck (2 document(s))
- chart types and series: the agent API has no reader for it in Ledger (only the object count per sheet is readable) (2 document(s))
- charts: the agent API has no reader for it in Deck (2 document(s))
- comments: the agent API has no reader for it in Folio (4 document(s))
- images: the agent API has no reader for it in Deck (2 document(s))
- images: the agent API has no reader for it in Folio (4 document(s))
- notes: the agent API has no reader for it in Folio (4 document(s))
- shapes: the agent API has no reader for it in Deck (2 document(s))
- shapes: the agent API has no reader for it in Folio (4 document(s))
- tables: the agent API has no reader for it in Deck (2 document(s))
- transitions: the agent API has no reader for it in Deck (2 document(s))

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice | the reference suite | OnlyOffice | Screenshots |
|---|---|---|---|---|
| `cross/edge-cases/docx/edge-cases-001.docx` | pass (9 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052620/<app>/cross__edge-cases__docx__edge-cases-001.docx` |
| `cross/edge-cases/docx/edge-cases-002.docx` | pass (15.2 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052620/<app>/cross__edge-cases__docx__edge-cases-002.docx` |
| `deck/charts/odp/charts-001.odp` | pass (17.7 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052620/<app>/deck__charts__odp__charts-001.odp` |
| `deck/charts/odp/charts-002.odp` | pass (13.7 s) | opened (9.5 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052620/<app>/deck__charts__odp__charts-002.odp` |
| `folio/fields-toc/docx/fields-toc-001.docx` | pass (12.5 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052620/<app>/folio__fields-toc__docx__fields-toc-001.docx` |
| `folio/fields-toc/docx/fields-toc-002.docx` | pass (12.3 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052620/<app>/folio__fields-toc__docx__fields-toc-002.docx` |
| `ledger/charts/ods/charts-001.ods` | pass (9.3 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052620/<app>/ledger__charts__ods__charts-001.ods` |
| `ledger/charts/ods/charts-002.ods` | pass (12.1 s) | opened (9.6 s) | opened (9.5 s) | `tmp/direct-test-runs/2026-11-28-052620/<app>/ledger__charts__ods__charts-002.ods` |
