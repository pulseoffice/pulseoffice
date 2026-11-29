# Direct-test analysis: Folio and the cross text documents (2026-11-29)

Input: the first full run (`2026-11-28-1204-folio-ledger-deck-cross`). Scope: group `folio` (every category) and the
`odt`/`docx` documents of group `cross`. 273 failed checks fell in scope; no other folio document failed a check.

## Failures by kind

| Kind | Count | Root cause | Class | Fix |
|---|---|---|---|---|
| `folio.paragraphs.formatting` in paragraph-formatting docx, `lineSpacing 2 != 1` | 158 | The DOCX reader stores `w:spacing w:line w:lineRule="auto"` as a proportional `LineHeight` (rendered correctly, as the screenshots show double and 1.5 spacing), but the agent's paragraph description reported only the `LineSpacing` factor, which stayed 1 | (a) product, agent/macro description | `ContentDescriber` reports a proportional line height as `lineSpacing` and adds `lineHeight` (mode, value); `ParagraphLineSpacingDescriptionTests` |
| `folio.paragraphs.formatting` in fields-toc odt, `outlineLevel N != none` | 105 | The table of contents repeats each heading's text; the checker took the first paragraph with that text, a TOC entry, not the heading | (b) checker | `FolioDetailVerifier` scores every paragraph with the same text and keeps the best match |
| `folio.object_details.placement` in images-shapes odt, pixel size missing | 49 | The ODT reader took the pixel size only from our own `pt:pixel-width`/`pt:pixel-height`; images written by other applications got 0 x 0 | (a) product, ODT reader | the pixel size falls back to the picture header (`ImageHeader`), as the DOCX reader already did; `DirectTestOdtImagePixelsTests` |
| `folio.document.opened.in.the.right.module` in cross edge-cases odt (001, 006, 011, 016), welcome page | 4 | An empty `office:text` gave a body with no block; `FolioEditor.FirstBodyParagraph` threw "Sequence contains no elements" and the open failed | (a) product, ODT reader | the ODT reader adds one empty paragraph to an empty body, as the DOCX reader does; `DirectTestOdtEmptyBodyTests` |
| `folio.paragraphs.formatting` in paragraph-formatting odt 019, `marginStartPt 0 != none` | 1 | A paragraph with no direct formatting has no margin or indent value; absent means 0 | (b) checker | spacing, margin and indent fields read an absent value as 0 |

## Other suites

- Both other suites opened every document in scope. OnlyOffice stacks consecutive as-character images of the
  images-shapes ODT documents on top of each other and moves the paragraph text beside them (for example
  images-shapes-002): its own layout of `text:anchor-type="as-char"` frames, recorded only.
- The reference suite renders those documents like PulseOffice.

## Notes

- The Folio ribbon line-spacing box shows 1,0 for a DOCX paragraph with double spacing: it reads the `LineSpacing`
  factor like the old description did. Queued, not fixed here.
- `OdtDrawings` builds raster images inside drawings without a pixel size either; not covered by any failing check.

## Rerun

The 64 documents of this scope that had failed (273 failed checks) were run again in PulseOffice after the fixes:
64 of 64 passed, 2310 of 2310 checks (`2026-11-29-0736-edge-cases-001-and-63-more`).
