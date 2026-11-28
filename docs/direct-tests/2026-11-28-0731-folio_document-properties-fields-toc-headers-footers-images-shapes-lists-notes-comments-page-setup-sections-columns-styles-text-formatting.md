# Direct tests, 2026-11-28 07:31

- Selection: groups folio; categories document-properties, fields-toc, headers-footers, images-shapes, lists, notes-comments, page-setup, sections-columns, styles, text-formatting; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-073130`

## Environment

- PulseOffice 0.12.0 (Debug build, commit 73b6902a)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 16 of 20 (80.0%); failed: 4 (20.0%)
- Checks passed: 859 of 872 decided checks (98.5%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| folio | 20 | 16 | 4 | 80.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| document-properties | 2 | 2 | 0 | 100.0% |
| fields-toc | 2 | 0 | 2 | 0.0% |
| headers-footers | 2 | 0 | 2 | 0.0% |
| images-shapes | 2 | 2 | 0 | 100.0% |
| lists | 2 | 2 | 0 | 100.0% |
| notes-comments | 2 | 2 | 0 | 100.0% |
| page-setup | 2 | 2 | 0 | 100.0% |
| sections-columns | 2 | 2 | 0 | 100.0% |
| styles | 2 | 2 | 0 | 100.0% |
| text-formatting | 2 | 2 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| docx | 10 | 8 | 2 | 80.0% |
| odt | 10 | 8 | 2 | 80.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `folio/fields-toc/docx/fields-toc-001.docx` | paragraph "Canción Niño Presupuesto 99" | outline_level=1 | outlineLevel 1 != none |
| `folio/fields-toc/docx/fields-toc-001.docx` | paragraph "Archive Signal Summary Planet 443" | outline_level=2 | outlineLevel 2 != none |
| `folio/fields-toc/docx/fields-toc-001.docx` | paragraph "Signal Été Été 251" | outline_level=3 | outlineLevel 3 != none |
| `folio/fields-toc/docx/fields-toc-001.docx` | paragraph "River Planet Canvas Pattern 903" | outline_level=1 | outlineLevel 1 != none |
| `folio/fields-toc/docx/fields-toc-001.docx` | paragraph "Mercado Mercado Informe 942" | outline_level=1 | outlineLevel 1 != none |
| `folio/fields-toc/odt/fields-toc-001.odt` | paragraph "Planet Lantern History 164" | outline_level=1 | outlineLevel 1 != none |
| `folio/fields-toc/odt/fields-toc-001.odt` | paragraph "Caffè Giardino Qualità Viaggio 184" | outline_level=3 | outlineLevel 3 != none |
| `folio/fields-toc/odt/fields-toc-001.odt` | paragraph "Wzrost Łódź 722" | outline_level=3 | outlineLevel 3 != none |
| `folio/headers-footers/docx/headers-footers-001.docx` | text "foresta finestra riunione 3107" | present | not found in the body, table cells, notes, comments or text boxes |
| `folio/headers-footers/docx/headers-footers-001.docx` | text "Reise Planet Signal 43292" | present | not found in the body, table cells, notes, comments or text boxes |
| `folio/headers-footers/docx/headers-footers-001.docx` | text "Sitzung Silber Flüstern 70659" | present | not found in the body, table cells, notes, comments or text boxes |
| `folio/headers-footers/odt/headers-footers-001.odt` | text "Bäckerei Silber Ernte 55056" | present | not found in the body, table cells, notes, comments or text boxes |
| `folio/headers-footers/odt/headers-footers-001.odt` | text "Fluss Stärke Hafen 16442" | present | not found in the body, table cells, notes, comments or text boxes |

## Bugs found in PulseOffice

- paragraph …: 8 failure(s), for example in `folio/fields-toc/docx/fields-toc-001.docx`: expected outline_level=1, PulseOffice gave outlineLevel 1 != none.
- text …: 5 failure(s), for example in `folio/headers-footers/docx/headers-footers-001.docx`: expected present, PulseOffice gave not found in the body, table cells, notes, comments or text boxes.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `folio/document-properties/docx/document-properties-001.docx` | pass (9.8 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__document-properties__docx__document-properties-001.docx` |
| `folio/document-properties/odt/document-properties-001.odt` | pass (9.1 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__document-properties__odt__document-properties-001.odt` |
| `folio/fields-toc/docx/fields-toc-001.docx` | FAIL (12.8 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__fields-toc__docx__fields-toc-001.docx` |
| `folio/fields-toc/odt/fields-toc-001.odt` | FAIL (9.8 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__fields-toc__odt__fields-toc-001.odt` |
| `folio/headers-footers/docx/headers-footers-001.docx` | FAIL (15.1 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__headers-footers__docx__headers-footers-001.docx` |
| `folio/headers-footers/odt/headers-footers-001.odt` | FAIL (14.3 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__headers-footers__odt__headers-footers-001.odt` |
| `folio/images-shapes/docx/images-shapes-001.docx` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__images-shapes__docx__images-shapes-001.docx` |
| `folio/images-shapes/odt/images-shapes-001.odt` | pass (9.6 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__images-shapes__odt__images-shapes-001.odt` |
| `folio/lists/docx/lists-001.docx` | pass (9.9 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__lists__docx__lists-001.docx` |
| `folio/lists/odt/lists-001.odt` | pass (10.4 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__lists__odt__lists-001.odt` |
| `folio/notes-comments/docx/notes-comments-001.docx` | pass (9.7 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__notes-comments__docx__notes-comments-001.docx` |
| `folio/notes-comments/odt/notes-comments-001.odt` | pass (10.2 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__notes-comments__odt__notes-comments-001.odt` |
| `folio/page-setup/docx/page-setup-001.docx` | pass (10.8 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__page-setup__docx__page-setup-001.docx` |
| `folio/page-setup/odt/page-setup-001.odt` | pass (8.7 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__page-setup__odt__page-setup-001.odt` |
| `folio/sections-columns/docx/sections-columns-001.docx` | pass (10.6 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__sections-columns__docx__sections-columns-001.docx` |
| `folio/sections-columns/odt/sections-columns-001.odt` | pass (8.7 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__sections-columns__odt__sections-columns-001.odt` |
| `folio/styles/docx/styles-001.docx` | pass (9.3 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__styles__docx__styles-001.docx` |
| `folio/styles/odt/styles-001.odt` | pass (8.8 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__styles__odt__styles-001.odt` |
| `folio/text-formatting/docx/text-formatting-001.docx` | pass (12.6 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__text-formatting__docx__text-formatting-001.docx` |
| `folio/text-formatting/odt/text-formatting-001.odt` | pass (10.2 s) | `tmp/direct-test-runs/2026-11-28-073130/<app>/folio__text-formatting__odt__text-formatting-001.odt` |
