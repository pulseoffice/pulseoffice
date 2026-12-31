# Open limits: the collection and the plan to close them

Requested by the user on 2026-12-30, after release 0.24.0. Collected from CLAUDE.md ("Open points"), docs/audit-queue.md, docs/worklog.md and the visual
battery. Details stay in those files; an entry is checked against the code before work starts, because some may already be done. This is no audit: nothing new is
searched for, but a defect met on the way is fixed.

Status: blocks 1 to 5 approved by the user on 2026-12-30, in this order; block 1 under way. macOS and Office checks wait until the user has the means (there is
no Microsoft Office available); a set of files to open can be prepared meanwhile.

## Block 1. Languages and visual checks
Closed 2026-12-30 (worklog, "Open limits, block 1"): pictures of menus, settings pages, open lists, side panels and tooltips on Linux (79 languages) and Windows (36, every non-Latin script), the installer
pages in its 59 languages, mirrored timeline and printed sparklines, bold headings in Chinese, Japanese, Korean and Malayalam, Armenian ligature, PPTX dates in ODP, sheet names in dialogs, Thai lines,
second reading of all the translations, density sweep in the 79 languages (worklog, "Open limits: density sweep in the 79 languages").

Doubts left to a native speaker:
- lb: participle endings before plural nouns ("déi ausgewielt Zeilen" / "ausgewielten Objeten"), "vu(n)" in about 30 texts; fo: Formgáva, Fyll dáturøð; is: Fylla með runu, áherslulitur for highlight and accent colour.
- sv: "Radband" (banded rows); be: Пастарызацыя (posterize); sl: Oris (outline of a document and of a shape); hr/sr: Pretapanje (Morph, Fade); mk: Редослед на слајдови (slide sorter).
- ko: 글맵시 (Fontwork); zh-Hant: 圖例 (Illustrations); uk/cs: name of the page break view; es: Devolver/Retirar (check in/out).
- fa: greyscale "سیاه و سفید طیفی"; ur: اتحاد (shape union); ckb: یەکێتی (union), ئەڵماس (diamond), ناونیشانی وەزیفی (job title), شیاوی دەستکاری (editable).
- hi, ne, sa: word for unprotected cells (may read as "unsafe"); hi: "Category" of number formats is the word of ranges; ne: कुनै पनि होइन for None, imperative api titles.
- pa: ਸੰਘ (shape union); bn, as, or: "Soft hyphen" is literal.
- te, kn: "Remove duplicates" (word also means fake), area chart (word for region); ta: "Python engine"; ml: Arrange, "No" in te and ml dialogs.
- th: ลบ for Subtract, การอ้างอิง for References and Citations; vi: Hợp / Kết hợp; ms: Berlian (diamond), Garis lorek (strikethrough), Huruf besar kecil (small capitals).
- hy: գրանցված փոփոխություններ (tracked changes); kk: көлеңкелеу (shading) near Shadow, Журнал for history and log; ka: დაბრუნება (Undo), დაკვრა (play).
- cy: Dechrau, capsiwn, diogelwch, Trosllinell; ga: Folaigh go buan (redact), in-eagair, Casta; gd: Tòiseachadh, Roghainn teacsa, Dèan flip, Cnàmh-sgeul; br: Steudañ (align and snap), adlavar (repeat), trolinenn, leadell; mt: Kamp b'disinn, kaxxa tal-kontroll, Bidu (Home and Start).
- sw: ziba / uzibaji (redact), Kichupo (tab), Muhtasari (outline, summary); fil: Pagsusuri (review, analysis).

## Block 2. Ledger
Closed 2026-12-30 (worklog, "Open limits, block 2"): several selected areas, names of unions, table look under explicit formats; combined charts with every group, pivot values on rows, workbook links to
names and whole columns, native dashes in ODS, CSV saved in its own form, own sort lists; manual calculation, `calcOnSave` and `@` were already done.
Left, declared: bubble and surface groups do not combine with others (XLSX255, ODF290); ODF charts have one stacking and one orientation (ODF021, ODF291). ODS has no place for a selection of several areas.

## Block 3. Folio
- Done 2026-12-30: body text around a floating header or footer object; header of a later page opens on its own page; note citations restarting per page
  in ODT; connector sites in the OOXML writers of Folio and Ledger; chart picker accents; resize bars over merged cells. Not opened in Word or Excel.

## Block 4. Deck
Closed 2026-12-30 (worklog, "Open limits, block 4"): motion paths as objects with three pens; date, footer and number placed on a single slide and in the master view; theme-linked text and master
shapes; PPTX text placeholders with their own type; first key in a placeholder. Not opened in PowerPoint. A drawn path starts at the centre of its object.

## Block 5. Shell and platform
- Closed 2026-12-30: shortcut for a single macro; later loading of format and agent assemblies at startup; connection sites of Deck in PPTX.
- Closed 2026-12-30: tests over 5 s (worklog, "Open limits, end of block 5").
- Closed 2026-12-30 on the Windows 11 virtual machine: printing on the PDF printer, mp4 export and its colours, media player (sound not heard), owner-only files, agent.
- Closed 2026-12-30 on Linux: accessibility tree of the panels, portal "read-only" choice, two monitors on a virtual display. The same day: a pass with Orca and monitors with different scales (worklog, "Open limits, end of block 5").
- Closed 2026-12-30: Python virtual environments and packages (tried on Linux only).

## Needs something this machine does not have
- **macOS**: notice after a restart, media player, menus and dialogs in the new languages, right to left. Needs a Mac.
- **Real Word, Excel and PowerPoint**: signatures and signature line, macro part kept on save, owner files, recorded changes, pivots, media starts, notes, wrap
  polygons, dates of 1904, old Word protection. Needs an Office installation or somebody opening a set of prepared files.
- **Native speakers** for the translations. **A real printer** on Windows.

## Not ours to close
- Orca hears nothing from an Avalonia 12.1.2 application, because the application has no parent in the accessibility tree; with that check of Orca switched off the app reads well. Other faults of the bridge are listed in the worklog, "Open limits, end of block 5".
- Caret and character review for screen readers: Avalonia 12.1.2 has no text provider. Flipped cropped pictures in other suites: OpenDocument has no mirror for a fill.
