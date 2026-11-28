# Direct tests, 2026-11-28 07:28

- Selection: groups folio; categories content-controls, document-properties, links-bookmarks, notes-comments, page-setup, tracked-changes; formats all
- Apps: PulseOffice
- Run folder (screenshots, logs, per-document JSON): `tmp/direct-test-runs/2026-11-28-072847`

## Environment

- PulseOffice 0.12.0 (Debug build, commit 3a75efd7)
- .NET SDK 10.0.115; Xvfb 1600x1000x24, xdotool, ImageMagick

## PulseOffice verdict (decides pass or fail)

- Documents passed: 6 of 12 (50.0%); failed: 6 (50.0%)
- Checks passed: 282 of 295 decided checks (95.6%); 0 check(s) could not be verified through the agent and are listed below

### Per group

| Group | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| folio | 12 | 6 | 6 | 50.0% |

### Per category

| Category | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| content-controls | 2 | 2 | 0 | 100.0% |
| document-properties | 2 | 0 | 2 | 0.0% |
| links-bookmarks | 2 | 2 | 0 | 100.0% |
| notes-comments | 2 | 0 | 2 | 0.0% |
| page-setup | 2 | 0 | 2 | 0.0% |
| tracked-changes | 2 | 2 | 0 | 100.0% |

### Per format

| Format | Documents | Passed | Failed | Pass rate |
|---|---|---|---|---|
| docx | 6 | 3 | 3 | 50.0% |
| odt | 6 | 3 | 3 | 50.0% |

## Other apps (informational)


## Failed PulseOffice checks

| Document | Check | Expected | Actual |
|---|---|---|---|
| `folio/document-properties/docx/document-properties-001.docx` | paragraph "Journey Meeting Bridge Letter 368" | outline_level=1 | outlineLevel 1 != none |
| `folio/document-properties/odt/document-properties-001.odt` | paragraph "Oficina Planeta 693" | outline_level=1 | outlineLevel 1 != none |
| `folio/notes-comments/docx/notes-comments-001.docx` | text "crescita crescita sintesi 30784" | present | not found in the body nor in any table cell |
| `folio/notes-comments/docx/notes-comments-001.docx` | text "Signal schön Silber 37892" | present | not found in the body nor in any table cell |
| `folio/notes-comments/docx/notes-comments-001.docx` | text "bilancio viaggio crescita 13790" | present | not found in the body nor in any table cell |
| `folio/notes-comments/docx/notes-comments-001.docx` | text "viaggio riunione segnale 30261" | present | not found in the body nor in any table cell |
| `folio/notes-comments/docx/notes-comments-001.docx` | text "źródło list spotkanie 77347" | present | not found in the body nor in any table cell |
| `folio/notes-comments/docx/notes-comments-001.docx` | text "Müller Geschichte Markt 11999" | present | not found in the body nor in any table cell |
| `folio/notes-comments/odt/notes-comments-001.odt` | run completed | no exception | IOException: The process cannot access the file '/home/emessina/Sviluppo/pulseoffice/.worktrees/direct-cov-folio-deck/tmp/direct-test-runs/2026-11-28-072847/profiles/pulseoffice/folio__notes-comments__odt__notes-comments-001.odt/config/agent/access-code' because it is being used by another process. |
| `folio/page-setup/docx/page-setup-001.docx` | paragraph "Brücke Markt Gleichgewicht 802" | outline_level=1 | outlineLevel 1 != none |
| `folio/page-setup/docx/page-setup-001.docx` | page setup of Standard | orientation=Landscape, width_cm=29.7, height_cm=21.0, margins_cm={     "top": 1.5,     "bottom": 1.0,     "start": 2.5,     "end": 2.5    }, columns=3 | widthCm 29.7 != 21.001; heightCm 21 != 29.7; columns 3 != 1 |
| `folio/page-setup/odt/page-setup-001.odt` | paragraph "Brücke Quartal Flüstern Planet 938" | outline_level=1 | outlineLevel 1 != none |
| `folio/page-setup/odt/page-setup-001.odt` | page setup of Standard | orientation=Landscape, width_cm=21.0, height_cm=14.8, margins_cm={     "top": 1.5,     "bottom": 2.0,     "start": 1.0,     "end": 1.0    }, columns=2 | widthCm 21 != 14.801; heightCm 14.8 != 21.001 |

## Bugs found in PulseOffice

- page setup of Standard: 2 failure(s), for example in `folio/page-setup/docx/page-setup-001.docx`: expected orientation=Landscape, width_cm=29.7, height_cm=21.0, margins_cm={
    "top": 1.5,
    "bottom": 1.0,
    "start": 2.5,
    "end": 2.5
   }, columns=3, PulseOffice gave widthCm 29.7 != 21.001; heightCm 21 != 29.7; columns 3 != 1.
- paragraph …: 4 failure(s), for example in `folio/document-properties/docx/document-properties-001.docx`: expected outline_level=1, PulseOffice gave outlineLevel 1 != none.
- run completed: 1 failure(s), for example in `folio/notes-comments/odt/notes-comments-001.odt`: expected no exception, PulseOffice gave IOException: The process cannot access the file '/home/emessina/Sviluppo/pulseoffice/.worktrees/direct-cov-folio-deck/tmp/direct-test-runs/2026-11-28-072847/profiles/pulseoffice/folio__notes-comments__odt__notes-comments-001.odt/config/agent/access-code' because it is being used by another process..
- text …: 6 failure(s), for example in `folio/notes-comments/docx/notes-comments-001.docx`: expected present, PulseOffice gave not found in the body nor in any table cell.

## Checks that could not be verified

None.

## Comparison notes

The three apps agreed on which documents open.

## Documents

| Document | PulseOffice |  | Screenshots |
|---|---|---|
| `folio/content-controls/docx/content-controls-001.docx` | pass (9.6 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__content-controls__docx__content-controls-001.docx` |
| `folio/content-controls/odt/content-controls-001.odt` | pass (8.7 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__content-controls__odt__content-controls-001.odt` |
| `folio/document-properties/docx/document-properties-001.docx` | FAIL (9.6 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__document-properties__docx__document-properties-001.docx` |
| `folio/document-properties/odt/document-properties-001.odt` | FAIL (8.8 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__document-properties__odt__document-properties-001.odt` |
| `folio/links-bookmarks/docx/links-bookmarks-001.docx` | pass (10.6 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__links-bookmarks__docx__links-bookmarks-001.docx` |
| `folio/links-bookmarks/odt/links-bookmarks-001.odt` | pass (8.9 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__links-bookmarks__odt__links-bookmarks-001.odt` |
| `folio/notes-comments/docx/notes-comments-001.docx` | FAIL (9.6 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__notes-comments__docx__notes-comments-001.docx` |
| `folio/notes-comments/odt/notes-comments-001.odt` | FAIL (2.2 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__notes-comments__odt__notes-comments-001.odt` |
| `folio/page-setup/docx/page-setup-001.docx` | FAIL (10.6 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__page-setup__docx__page-setup-001.docx` |
| `folio/page-setup/odt/page-setup-001.odt` | FAIL (9.4 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__page-setup__odt__page-setup-001.odt` |
| `folio/tracked-changes/docx/tracked-changes-001.docx` | pass (9.5 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__tracked-changes__docx__tracked-changes-001.docx` |
| `folio/tracked-changes/odt/tracked-changes-001.odt` | pass (9 s) | `tmp/direct-test-runs/2026-11-28-072847/<app>/folio__tracked-changes__odt__tracked-changes-001.odt` |
