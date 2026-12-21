#!/usr/bin/env python3
"""Coverage tables of the direct tests: which commands and file features the generated documents exercise.

The command inventory of each module is every `ledger.*`, `folio.*` or `deck.*` identifier found in the module's UI
project that has a `command.<id>.title` interface text. Each command is classified by the tables below (the second part
of the identifier selects the group, a full identifier overrides it). Without arguments the script prints the totals;
--write rewrites the generated sections of docs/direct-tests-coverage.md (summary, Ledger section, Folio and Deck
command tables) and leaves the hand-written feature tables as they are. See tools/direct-tests/README.md.
"""
import argparse
import collections
import glob
import json
import random
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))

C, P, N, X, O = "covered", "partial", "not file-based", "not achievable", "open"
STATUSES = (C, P, N, X, O)

UI = (N, "-", "-", "-", "view, navigation, dialog or tool action; nothing of its own is stored in the file")
EDIT = (N, "-", "-", "-", "editing action; the file holds only its result, checked under the feature it produces")

FOLIO = {
    "case": EDIT,
    "changes": (C, "tracked-changes", "tracked_changes, change_details", "ChangeCount, folio_doc_Changes (kind, author)", "insertions and deletions by several authors"),
    "charStyle": (P, "text-formatting", "runs", "folio_doc_ParagraphInfo runs", "direct run formatting is checked; named character styles are not generated"),
    "chart": (X, "-", "charts", "folio_doc_Objects", "the generator libraries cannot write charts inside text documents"),
    "clipboard": EDIT,
    "comment": (C, "notes-comments", "comments, comment_details", "folio_doc_Comments (author, text, replyTo, resolved)", ""),
    "contentControl": (C, "content-controls", "content_controls", "folio_doc_ContentControls (kind, title, tag, items)", ""),
    "draw": (P, "images-shapes", "shapes, object_details", "folio_doc_Objects", "preset shapes only; freeform, polygon and connector geometry is not generated"),
    "edit": EDIT,
    "file": UI,
    "form": (P, "-", "-", "-", "legacy form controls are not generated"),
    "format": (C, "text-formatting", "runs", "folio_doc_ParagraphInfo runs (bold, italic, underline, strike, colour, size, font, highlight, baseline, language, hidden)", ""),
    "hyperlink": (C, "links-bookmarks", "hyperlinks", "folio_doc_Hyperlinks (text, target)", ""),
    "image": (P, "images-shapes", "images, object_details", "folio_doc_Objects (pixel size)", "crop, tone, colour mode and image maps are not generated"),
    "index": (P, "fields-toc", "texts", "folio_doc_Find", "the table of contents is written and its entries found as text; no index reader checks the index structure"),
    "insert": (C, "several", "see the row notes", "see the row notes", ""),
    "language": (C, "text-formatting", "runs.language", "folio_doc_ParagraphInfo runs", ""),
    "list": (C, "lists", "paragraphs (list, list_level)", "folio_doc_ParagraphInfo (bullet, numbered, listLevel)", ""),
    "macro": (P, "document-properties", "scripts, probes folio.macro.module", "MacroCount, folio_doc_DocumentInfo macros", "ODT only: DOCX cannot carry the generated modules (declared loss)"),
    "mailMerge": UI,
    "object": (P, "images-shapes", "shapes, images, object_details", "folio_doc_Objects", "count, type and text are checked; wrap, rotation, flip, grouping, caption and alt text are not generated"),
    "page": (C, "page-setup, headers-footers", "page_setup", "folio_doc_PageStyles (orientation, size, margins, columns, headers, footers)", ""),
    "paragraph": (C, "paragraph-formatting", "paragraphs", "folio_doc_ParagraphInfo (align, spacing, indents, keep with next, page break, direction)", ""),
    "print": UI,
    "protect": (C, "document-properties", "probes folio.protect.document", "folio_doc_DocumentInfo protection", "read-only, comments, tracked changes and forms restrictions"),
    "spelling": UI,
    "style": (C, "styles", "styles, paragraphs.style, paragraphs.outline_level", "folio_doc_StyleInfo, folio_doc_ParagraphInfo", ""),
    "styles": UI,
    "table": (C, "tables", "tables, table_details", "TableCount, folio_doc_TableInfo (rows, columns, header rows, merges, header shading)", "column widths, row heights, number formats, cell protection and table styles are not checked"),
    "tools": UI,
    "view": UI,
    "zoom": UI,
}

FOLIO_IDS = {
    "changes.compare": UI, "changes.merge": UI, "changes.show": UI, "changes.manage": UI, "changes.next": UI, "changes.previous": UI,
    "changes.protect": (P, "-", "-", "folio_doc_DocumentInfo", "change-tracking protection is not generated"),
    "changes.record": (C, "tracked-changes", "probes folio.changes.record", "folio_doc_DocumentInfo trackChanges", ""),
    "changes.comment": (P, "-", "-", "folio_doc_Changes", "change comments are not generated"),
    "comment.next": UI, "comment.previous": UI, "comment.edit": EDIT, "comment.delete": EDIT, "comment.deleteAll": EDIT, "comment.deleteAuthor": EDIT,
    "comment.reply": (C, "notes-comments", "comment_details.reply_to", "folio_doc_Comments replyTo", ""),
    "comment.resolve": (C, "notes-comments", "comment_details.resolved", "folio_doc_Comments resolved", ""),
    "contentControl.properties": UI,
    "edit.citation": (P, "-", "-", "folio_doc_Fields", "bibliography citations are not generated"),
    "edit.field": (C, "fields-toc", "fields", "folio_doc_Fields", ""),
    "edit.footnote": (C, "notes-comments", "notes, note_details", "folio_doc_Notes", ""),
    "format.doubleUnderline": (P, "text-formatting", "texts", "-", "written; the run reader has no double-underline flag"),
    "format.smallCaps": (P, "text-formatting", "texts", "-", "written; the run reader has no small-caps flag"),
    "format.overline": (P, "-", "-", "-", "not generated; no reader flag"),
    "format.shadow": (P, "-", "-", "-", "not generated; no reader flag"),
    "format.outline": (P, "-", "-", "-", "not generated; no reader flag"),
    "format.ruby": (P, "-", "-", "-", "ruby text is not generated"),
    "format.borders": (P, "-", "-", "-", "paragraph borders are not generated"),
    "format.tabs": (P, "-", "-", "-", "tab stops are not generated"),
    "format.dropCap": (P, "-", "-", "-", "drop caps are not generated"),
    "format.theme": (P, "-", "-", "-", "themes are not generated"),
    "format.clear": EDIT, "format.paintbrush": EDIT, "format.character": UI, "format.paragraph": UI,
    "format.sections": (C, "sections-columns", "text_sections", "folio_doc_Sections, folio_doc_PageStyles", ""),
    "format.notes": (C, "notes-comments", "note_details", "folio_doc_Notes", ""),
    "format.comments": (C, "notes-comments", "comment_details", "folio_doc_Comments", ""),
    "format.titlePage": (C, "headers-footers", "page_setup.first_header", "folio_doc_PageStyles", ""),
    "hyperlink.open": UI, "hyperlink.remove": EDIT,
    "image.compress": UI, "image.externalEdit": UI, "image.save": UI, "image.sizeCheck": UI, "image.replace": EDIT,
    "insert.bookmark": (C, "links-bookmarks", "bookmarks", "folio_doc_Bookmarks", ""),
    "insert.hyperlink": (C, "links-bookmarks", "hyperlinks", "folio_doc_Hyperlinks", ""),
    "insert.footnote": (C, "notes-comments", "note_details", "folio_doc_Notes", ""),
    "insert.endnote": (C, "notes-comments", "note_details", "folio_doc_Notes", ""),
    "insert.table": (C, "tables", "table_details", "folio_doc_TableInfo", ""),
    "insert.image": (C, "images-shapes", "object_details", "folio_doc_Objects", ""),
    "insert.shape": (C, "images-shapes", "object_details", "folio_doc_Objects", ""),
    "insert.comment": (C, "notes-comments", "comment_details", "folio_doc_Comments", ""),
    "insert.section": (C, "sections-columns", "text_sections", "folio_doc_Sections", ""),
    "insert.pageBreak": (C, "headers-footers, paragraph-formatting", "paragraphs.page_break_before", "folio_doc_ParagraphInfo", ""),
    "insert.symbol": (C, "cross edge-cases", "texts", "folio_doc_Find", ""),
    "insert.tableOfContents": (P, "fields-toc", "texts", "folio_doc_Find", "entries found as text; the index structure has no reader"),
    "insert.textFrame": (P, "images-shapes", "object_details", "folio_doc_Objects", "text inside drawn shapes is generated; standalone frames are not"),
    "insert.columnBreak": (P, "-", "-", "folio_doc_ParagraphInfo", "column breaks are not generated"),
    "insert.lineBreak": (P, "fields-toc", "texts", "-", "line breaks occur in the table of contents only"),
    "insert.landscapeBreak": (P, "page-setup", "page_setup.orientation", "folio_doc_PageStyles", "one orientation per document; mixed orientations are not generated"),
    "insert.index": (P, "-", "-", "-", "alphabetical indexes are not generated"), "insert.indexEntry": (P, "-", "-", "-", "index entries are not generated"),
    "insert.crossReference": (P, "-", "-", "folio_doc_Fields", "cross-references are not generated"),
    "insert.bibliographyEntry": (P, "-", "-", "-", "bibliography entries are not generated"),
    "insert.fontwork": (P, "-", "-", "-", "fontwork is not generated"),
    "insert.qrCode": (P, "-", "-", "-", "QR codes are not generated"),
    "insert.dimensionLine": (P, "-", "-", "-", "dimension lines are not generated"),
    "insert.line": (P, "-", "-", "-", "lines are not generated"),
    "insert.envelope": (P, "-", "-", "-", "envelopes are not generated"),
    "insert.formula": (X, "-", "-", "-", "the generator libraries cannot write formula objects"),
    "insert.object": (X, "-", "-", "-", "the generator libraries cannot write embedded OLE objects in text documents"),
    "insert.chart": (X, "-", "-", "-", "the generator libraries cannot write charts in text documents"),
    "insert.media": (X, "-", "-", "-", "media in text documents cannot be written by the libraries"),
    "insert.signatureLine": (X, "-", "-", "-", "signature lines need a signing step outside the libraries"),
    "insert.document": UI, "insert.subdocument": UI, "insert.fieldDialog": UI, "insert.footnoteDialog": UI, "insert.breakDialog": UI,
    "insert.pageNumberWizard": UI, "insert.frameInteractive": UI, "insert.gallery": UI,
    "list.chapterNumbering": (P, "-", "-", "-", "chapter numbering is not generated"),
    "list.restart": (P, "lists", "paragraphs", "folio_doc_ParagraphInfo", "each list restarts; restart values are not checked"),
    "list.continue": (P, "-", "-", "-", "continued lists are not generated"),
    "list.bulletsNumbering": UI,
    "macro.editor": UI,
    "object.delete": EDIT, "object.selectNext": UI, "object.enterGroup": UI, "object.leaveGroup": UI, "object.properties": UI,
    "object.wrapDialog": UI, "object.openPackaged": UI, "object.hyperlink.open": UI, "object.positionSize": UI,
    "object.rotateLeft": (C, "images-shapes", "object_details.rotation", "folio_doc_Objects rotationDegrees", ""),
    "object.rotateRight": (C, "images-shapes", "object_details.rotation", "folio_doc_Objects rotationDegrees", ""),
    "object.rotate180": (C, "images-shapes", "object_details.rotation", "folio_doc_Objects rotationDegrees", ""),
    "object.rotateReset": (C, "images-shapes", "object_details.rotation", "folio_doc_Objects rotationDegrees", "unrotated shapes are generated too"),
    "page.borders": (P, "-", "-", "-", "page borders are not generated"),
    "page.watermark": (P, "-", "-", "-", "watermarks are not generated"),
    "page.columnsDialog": UI, "page.setup": UI,
    "paragraph.lineSpacing": (C, "paragraph-formatting", "paragraphs.line_spacing", "folio_doc_ParagraphInfo lineSpacing", "proportional spacing 1.15, 1.5 and 2"),
    "paragraph.border": (P, "-", "-", "-", "paragraph borders are not generated"),
    "paragraph.shading": (P, "-", "-", "-", "paragraph shading is not generated"),
    "paragraph.bullets": (C, "lists", "paragraphs.list", "folio_doc_ParagraphInfo", ""),
    "paragraph.numbering": (C, "lists", "paragraphs.list", "folio_doc_ParagraphInfo", ""),
    "protect.document": (C, "document-properties", "probes folio.protect.document", "folio_doc_DocumentInfo protection", ""),
    "style.textBody": (P, "-", "-", "-", "the built-in body style is not applied by the generator"),
    "style.horizontalLine": (P, "-", "-", "-", "not generated"),
    "style.edit": UI, "style.load": UI, "style.update": EDIT, "style.paragraph": UI,
    "table.headingRepeat": (C, "tables", "table_details.header_rows", "folio_doc_TableInfo", ""),
    "table.merge": (C, "tables", "table_details.merges", "folio_doc_TableInfo", ""),
    "table.properties": UI, "table.selectCell": UI, "table.selectColumn": UI, "table.selectRow": UI, "table.selectTable": UI, "table.sort": EDIT,
    "table.textToTable": EDIT, "table.toText": EDIT, "table.numberRecognition": UI,
    "tools.lineNumbering": (P, "-", "-", "-", "line numbering is not generated"),
    "tools.protectBookmarks": (P, "document-properties", "probes folio.tools.protectBookmarks", "folio_doc_DocumentInfo protectedBookmarks", "ODT only: Word has no field or bookmark protection (declared loss)"),
    "tools.protectFields": (P, "document-properties", "probes folio.tools.protectFields", "folio_doc_DocumentInfo protectedFields", "ODT only: Word has no field or bookmark protection (declared loss)"),
}
for tail in ("alignBottom", "alignMiddle", "alignTop", "columnWidth", "rowHeight", "numberFormat", "protect", "unprotect", "formula", "style",
             "minimalColumnWidth", "minimalRowHeight", "optimalColumnWidth", "optimalRowHeight", "distributeColumns", "distributeRows"):
    FOLIO_IDS["table." + tail] = (P, "tables", "-", "folio_doc_TableInfo", "not generated, or generated but not compared")
for tail in ("crop", "tone", "color", "colorReplacer", "imageMap"):
    FOLIO_IDS["image." + tail] = (P, "-", "-", "folio_doc_Objects", "not generated")
for tail in ("alpha", "alphaLow", "bullet", "number", "roman", "romanLow"):
    FOLIO_IDS["list.style." + tail] = (P, "lists", "paragraphs.list", "folio_doc_ParagraphInfo", "bullet and numbered lists are checked; the numbering format is not compared")

DECK = {
    "align": (P, "shapes-text", "shape_details", "deck_deck_Shapes", "positions are generated but only text and rotation are compared"),
    "order": (P, "shapes-text", "shapes", "deck_deck_Shapes", "z-order is not compared"),
    "anim": (C, "transitions-animations", "animations, animation_details", "deck_deck_Animations (category, trigger, delay per slide)", "entrance, emphasis, exit and motion-path presets on click, with and after the previous effect"),
    "animation": UI,
    "chart": (C, "charts", "charts", "deck_deck_Shapes chart content (type, series)", ""),
    "clipboard": EDIT,
    "connector": (P, "-", "-", "-", "connectors are not generated"),
    "convert": (P, "-", "-", "-", "converted geometry (curves, polygons, 3D) is not generated"),
    "customShows": (C, "sections-hidden", "probes deck.customShows", "deck_deck_ShowSettings customShows (name, slides)", ""),
    "design": (P, "-", "-", "deck_deck_Masters", "themes are not generated"),
    "draw": (P, "-", "-", "-", "point editing and glue points are not generated"),
    "edit": EDIT,
    "export": UI,
    "field": (P, "-", "-", "-", "slide fields are not generated"),
    "form": (P, "-", "-", "-", "form controls are not generated"),
    "format": (C, "text-formatting", "runs", "deck_deck_Shapes paragraphs runs (bold, italic, underline, size, colour, font)", ""),
    "guide": UI,
    "image": (P, "images", "images", "deck_deck_Shapes", "images are counted; crop, tone and colour mode are not generated"),
    "insert": (C, "several", "see the row notes", "see the row notes", ""),
    "layouts": (P, "layouts-masters", "slide_details.layout", "deck_deck_SlideInfo", "layouts are compared for PPTX only (ODP layouts come from conversion or are not written)"),
    "macro": UI,
    "master": (P, "layouts-masters", "-", "deck_deck_Masters", "only the default master is used; new masters cannot be created by the library"),
    "navigate": UI,
    "object": (P, "shapes-text, sections-hidden", "shapes, shape_details", "deck_deck_Shapes", "type, text, rotation and groups are checked; fill, line, flip, name, alt text and hidden shapes are not compared"),
    "paragraph": (P, "text-formatting", "-", "deck_deck_Shapes paragraphs", "alignment is generated in text boxes but not compared; spacing and anchoring are not generated"),
    "present": UI, "presentCustom": UI, "presentFromCurrent": UI, "presentPresenter": UI, "rehearse": UI,
    "review": UI,
    "section": (C, "sections-hidden", "slide_sections", "deck_deck_Sections", "PPTX only; ODF has no slide sections (PulseOffice keeps them in its own extension, which a neutral generator should not write)"),
    "setupShow": (C, "media-show, sections-hidden", "probes deck.setupShow, deck.setupShow.loop, deck.setupShow.pen", "deck_deck_ShowSettings (kind, loop, range, advance, animations, pen colour)", "kiosk mode, last slide of the range and pen colour in PPTX only: ODF has no attribute for them (declared)"),
    "slide": (C, "sections-hidden, layouts-masters", "slides, slide_details", "SlideCount, deck_deck_SlideInfo (hidden, layout)", ""),
    "slideSize": (C, "sections-hidden", "show", "deck_deck_ShowSettings (slide size)", ""),
    "slideshow": UI,
    "spelling": UI,
    "style": (P, "-", "-", "-", "named graphic styles are not generated"),
    "table": (C, "tables", "tables, table_details", "deck_deck_Shapes table content (rows, columns, first cell)", "borders and table styles are not generated"),
    "text": EDIT,
    "tools": UI,
    "transition": (C, "transitions-animations", "transitions, transition_details", "deck_deck_Transition (kind)", ""),
    "view": UI,
    "zoom": UI,
}
DECK_IDS = {
    "anim.play": UI,
    "chart.edit": UI,
    "format.strikethrough": (P, "-", "-", "-", "not generated"), "format.subscript": (P, "-", "-", "-", "not generated"),
    "format.superscript": (P, "-", "-", "-", "not generated"), "format.overline": (P, "-", "-", "-", "not generated"),
    "format.shadow": (P, "-", "-", "-", "not generated"), "format.outline": (P, "-", "-", "-", "not generated"),
    "format.smallCaps": (P, "-", "-", "-", "not generated"), "format.doubleUnderline": (P, "-", "-", "-", "not generated"),
    "format.highlight": (P, "-", "-", "-", "not generated"), "format.fontwork": (P, "-", "-", "-", "not generated"),
    "format.textFrame": (P, "-", "-", "-", "text frame options are not generated"),
    "format.bulletsNumbering": (C, "layouts-masters, cross edge-cases", "texts", "deck_deck_Shapes", "nested bullets up to nine levels"),
    "format.character": UI, "format.paragraph": UI, "format.clear": EDIT,
    "image.compress": UI, "image.externalEdit": UI, "image.save": UI, "image.sizeCheck": UI, "image.replace": EDIT, "image.originalSize": EDIT,
    "insert.table": (C, "tables", "table_details", "deck_deck_Shapes", ""),
    "insert.image": (C, "images", "images", "deck_deck_Shapes", ""),
    "insert.photoAlbum": (C, "images", "images", "deck_deck_Shapes", ""),
    "insert.chart": (C, "charts", "charts", "deck_deck_Shapes", ""),
    "insert.comment": (C, "sections-hidden", "comments, comment_details", "deck_deck_Comments (author, text)", ""),
    "insert.textBox": (C, "text-formatting", "runs", "deck_deck_Shapes", ""),
    "insert.symbol": (C, "cross edge-cases", "texts", "deck_deck_Shapes", ""),
    "insert.media": (C, "shapes-text, media-show", "shape_details (media), probes deck.insert.media", "deck_deck_Shapes media (mediaKind)", "WAV sounds and MP4 videos"),
    "insert.animatedImage": (P, "-", "-", "-", "animated images are not generated"),
    "insert.hyperlink": (P, "-", "-", "-", "hyperlinks in slides are not generated"),
    "insert.field": (P, "-", "-", "-", "fields are not generated"),
    "insert.headerFooter": (C, "sections-hidden, media-show", "probes deck.insert.headerFooter, deck.insert.slideNumber, deck.insert.dateTime", "deck_deck_ShowSettings headerFooter (footer text, shown, slide number, fixed and automatic date)", ""),
    "insert.fontwork": (P, "-", "-", "-", "not generated"), "insert.qr": (P, "-", "-", "-", "not generated"),
    "insert.imageLink": (P, "-", "-", "-", "linked images are not generated"),
    "insert.shape.dimensionLine": (P, "-", "-", "-", "not generated"),
    "insert.flowChartShapes": (P, "shapes-text", "shapes", "deck_deck_Shapes", "a few presets only"),
    "insert.symbolShapes": (P, "shapes-text", "shapes", "deck_deck_Shapes", "a few presets only"),
    "insert.formula": (X, "-", "-", "-", "the generator libraries cannot write formula objects"),
    "insert.object": (X, "-", "-", "-", "the generator libraries cannot write OLE objects"),
    "insert.gallery": UI, "insert.shape.gallery": UI,
    "layouts.gallery": UI, "layouts.rename": (P, "-", "-", "deck_deck_Masters", "not generated"),
    "object.group": (C, "sections-hidden", "shape_details (group)", "deck_deck_Groups children", ""),
    "object.ungroup": EDIT, "object.enterGroup": UI, "object.leaveGroup": UI, "object.delete": EDIT, "object.showHidden": UI,
    "object.rotateLeft": (C, "shapes-text", "shape_details.rotation", "deck_deck_Shapes rotationDegrees", ""),
    "object.rotateRight": (C, "shapes-text", "shape_details.rotation", "deck_deck_Shapes rotationDegrees", ""),
    "object.mediaOptions": (C, "media-show", "probes deck.object.mediaOptions", "deck_deck_Shapes media (loop, muted, volume, start, startDelayMs, stopAfterSlides, hideWhenStopped, rewind, fullScreen, trim, fades)", "trim and fades in PPTX only: ODF has no attribute for them (declared)"),
    "object.openPackaged": UI, "object.positionSize": UI,
    "paragraph.bullets": (C, "layouts-masters", "texts", "deck_deck_Shapes", "bulleted outlines"),
    **{"paragraph." + tail: (C, "text-formatting", "paragraph_details.align", "deck_deck_Shapes paragraphs align", "text boxes aligned left, centre, right and justified")
       for tail in ("alignLeft", "alignCenter", "alignRight", "alignJustify", "alignStart", "alignEnd")},
    "paragraph.moveDown": EDIT, "paragraph.moveUp": EDIT,
    "paragraph.indent": (C, "layouts-masters", "texts", "deck_deck_Shapes", "bullet levels"),
    "paragraph.outdent": (C, "layouts-masters", "texts", "deck_deck_Shapes", "bullet levels"),
    "paragraph.rightToLeft": (P, "cross edge-cases", "texts", "deck_deck_Shapes", "right-to-left text is generated; the direction is not compared"),
    "section.removeEmpty": EDIT, "section.removeEmptyHere": EDIT, "section.renameEmptyHere": EDIT,
    "slide.backgroundFill": (C, "backgrounds", "probes deck.slide.background", "deck_deck_Background (colour, gradient kind)", "solid, linear and radial gradient fills"),
    "slide.backgroundImage": (C, "backgrounds", "probes deck.slide.backgroundImage", "deck_deck_Background hasImage", ""), "slide.clearBackground": EDIT,
    "slide.masterBackground": (C, "backgrounds", "probes deck.slide.masterBackground", "deck_deck_Background (no own fill, showMasterBackground)", "hiding the master background is ODP only: PPTX has no flag for it (declared)"),
    "slide.masterObjects": (C, "backgrounds", "probes deck.slide.masterObjects", "deck_deck_Background showMasterObjects", ""),
    "slide.saveBackground": UI, "slide.insertFromFile": UI,
    "slide.rename": (P, "-", "-", "deck_deck_SlideInfo name", "slide names are not compared"),
    "slide.summary": (P, "-", "-", "-", "summary slides are not generated"),
    "slide.expand": (P, "-", "-", "-", "not generated"),
    "table.sort": EDIT, "table.sortAscending": EDIT, "table.sortDescending": EDIT, "table.selectColumn": UI, "table.selectRow": UI, "table.edit": UI,
    "table.borders": (P, "-", "-", "-", "not generated"), "table.style": (P, "-", "-", "-", "not generated"),
    "table.styleOptions": (P, "-", "-", "-", "not generated"), "table.cellLayout": (P, "-", "-", "-", "not generated"),
    "transition.dialog": UI,
}

LEDGER_RULES = {}


def r(ids, feature, cat, field, checker, status, note=""):
    for i in ids.split():
        LEDGER_RULES["ledger." + i] = (feature, cat, field, checker, status, note)


cf, pr = "cell-formatting", "`ledger.probes`"
r("align.left align.center align.right align.justify align.wrap align.top", "horizontal/vertical alignment, wrap", cf, pr + " `ledger.style.align|justify|valign|wrap`", "`ledger_cells_Info` Style", C)
r("align.middle align.bottom align.general", "other vertical alignments, general", cf, pr + " `ledger.style.valign`", "`ledger_cells_Info` Style", P, "only top is generated; the same attribute")
r("align.indent align.outdent", "indent", cf, pr + " `ledger.style.indent`", "`ledger_cells_Info` Style.Indent", C)
r("format.bold format.italic format.underline format.strikethrough format.doubleUnderline format.shadow format.outline format.subscript format.superscript", "font attributes", cf, pr + " `ledger.style.*`", "`ledger_cells_Info` Style.Font", C)
r("format.overline", "overline", cf, pr + " `ledger.style.overline` (ODS)", "`ledger_cells_Info` Style.Font.Overline", P, "XLSX has no overline attribute")
r("format.grow format.shrink font.size", "font size", cf, pr + " `ledger.style.size`", "`ledger_cells_Info` Style.Font.Size", C)
r("font.family", "font family", cf, pr + " `ledger.style.font`", "Style.Font.Family", C)
r("font.color", "font colour", cf, pr + " `ledger.style.color`", "Style.Font.ColorHex", C)
r("fill.color fill.red fill.green fill.yellow fill.none", "cell background", cf, pr + " `ledger.style.background`", "Style.BackgroundHex", C)
r("border.apply border.more", "cell borders", cf, pr + " `ledger.style.border`", "Style.Borders", C)
r("format.thousands number.decimal number.percent number.date number.currency number.scientific number.time number.text number.format number.more number.moreDecimals number.fewerDecimals number.integer number.general", "number formats", cf, pr + " `ledger.numberformat.code`", "`ledger_cells_Info` NumberFormat", C)
r("merge.cells merge.centre", "merged cells", cf, pr + " `ledger.merges.range`", "`ledger_cells_Info` MergedRange", C)
r("layout.columnWidth layout.rowHeight", "column widths, row heights", cf, pr + " `ledger.columns.width`, `ledger.rows.height`", "`ledger_cells_Columns`/`Rows` Millimetres", C)
r("layout.hideColumns layout.hideRows layout.showColumns layout.showRows", "hidden rows and columns", cf, pr + " `ledger.rows.hidden`, `ledger.columns.hidden`", "`ledger_cells_Rows`/`Columns` Hidden", C)
r("outline.groupRows outline.groupColumns", "outline groups", cf, pr + " `ledger.outline.rows|columns`", "`ledger_cells_Sheet` RowGroups/ColumnGroups", C)
r("outline.collapse outline.expand", "collapsed group state", cf, pr + " `ledger.rows.hidden`", "hidden rows only", P, "collapsed state itself not read")
r("view.freezeAtSelection view.freezeFirstColumn view.freezeFirstRow view.unfreeze", "frozen panes", cf, pr + " `ledger.view.frozen`", "`ledger_cells_Sheet` Frozen", C)
r("view.zoom100 view.zoom150 view.zoom200 view.zoom50 view.zoom75 view.zoomIn view.zoomOut view.zoomReset view.zoomTo", "sheet zoom", cf, pr + " `ledger.view.zoom`", "`ledger_cells_Sheet` Zoom", C)
r("view.gridLines", "grid lines", cf, pr + " `ledger.view.gridlines`", "`ledger_cells_Sheet` GridLines", C)
r("sheet.rightToLeft", "right-to-left sheet", cf, pr + " `ledger.sheets.righttoleft`", "`ledger_cells_Sheet` RightToLeft", C)
r("style.apply style.createFromSelection", "named cell styles", cf, pr + " `ledger.style.named`", "`ledger_cells_Info` StyleName", C)
r("worksheet.hide worksheet.show", "hidden sheets", "sheet-settings", pr + " `ledger.sheets.hidden`", "`ledger_book_Describe` Sheets", C)
r("worksheet.colour", "tab colour", "sheet-settings", pr + " `ledger.sheets.tabcolor`", "`ledger_book_Describe` Sheets", C)
r("worksheet.protect", "sheet protection", "sheet-settings", pr + " `ledger.sheets.protection`", "`ledger_book_Describe` Sheets.Protected", C)
r("file.protectStructure", "workbook structure protection", "sheet-settings", pr + " `ledger.book.structure`", "`ledger_book_Describe` Protection", C)
r("calc.iterations", "iterative calculation", "sheet-settings", pr + " `ledger.calc.iterations`", "`ledger_book_Describe` Calculation", C)
r("print.setRange print.addRange", "print ranges", "sheet-settings", pr + " `ledger.print.area`", "`ledger_page_Describe` PrintRanges", C)
r("print.repeatRows", "repeated title rows", "sheet-settings", pr + " `ledger.print.titlerows`", "`ledger_page_Describe` TitleRows", C)
r("print.pageSetup", "page orientation, header", "sheet-settings", pr + " `ledger.print.orientation|header`", "`ledger_page_Describe` PageStyle.Setup", C)
r("break.insertRow", "manual row breaks", "sheet-settings", pr + " `ledger.print.breaks`", "`ledger_page_Describe` RowBreaks", C)
r("name.define", "defined names", "multi-sheet-names, sheet-settings", "`named_ranges`, probe `ledger.names.reference`", "`ledger_doc_properties` Names, `ledger_book_Names`", C)
r("database.define insert.table", "database ranges / tables", "sheet-settings", pr + " `ledger.tables.name`", "`ledger_book_Tables`", C)
r("select.arrayFormula", "array formulas", "sheet-settings", pr + " `ledger.cells.array`", "`ledger_cells_Info` ArrayFormulaRange", C)
r("comment.edit", "cell comments with author", "comments-links", "`comments`, probes `ledger.comments.text|author`", "`ledger_comments_Thread`", C)
r("comment.toggleShown comment.showAll comment.hideAll", "comment always shown", "objects", pr + " `ledger.comments.visible` (ODS)", "`ledger_comments_Thread` IsAlwaysVisible", P, "the XLSX library cannot write visible comments")
r("insert.hyperlink object.hyperlink", "cell hyperlinks", "comments-links", pr + " `ledger.hyperlinks.url`", "`ledger_cells_Info` Hyperlink", P, "object hyperlinks not generated")
r("chart.area chart.bar chart.column chart.doughnut chart.line chart.pie chart.gallery", "charts by type, series, title", "charts", "`charts`, probe `ledger.charts.title`", "`ledger_objects_List` ChartType/SeriesCount/ChartTitle", C)
r("pivot.edit data.pivotCreate", "pivot tables", "pivot", "probe `ledger.pivot.count`, GETPIVOTDATA cell", "`ledger_book_Describe` Pivots", C)
r("data.autoFilter data.standardFilter data.sort data.sortAscending data.sortDescending data.filterClear", "autofilter and sort", "filters-sorting", "probes `ledger.filter.autofilter|hidden`, SUBTOTAL cells", "`ledger_filter_State`, `ledger_cells_Rows` Filtered", C)
r("data.subtotals", "subtotals", "filters-sorting", "`cells` SUBTOTAL", "cell values", P, "SUBTOTAL formulas only, no outline from the subtotal tool")
r("data.multipleOperations", "multiple operations", "functions", "`cells`", "MULTIPLE.OPERATIONS value", C)
r("data.externalLinks data.provider data.providerRefresh data.refresh data.streams data.xmlSource database.refresh", "external data, links, streams", None, None, None, X, "needs live data sources; documents must stay self-contained")
r("insert.objectFile", "embedded OLE objects", None, None, None, X, "the libraries cannot write embedded objects into spreadsheets")
r("insert.textBox gallery.calloutShapes gallery.flowChartShapes gallery.symbolShapes shape.gallery", "drawn shapes and text boxes", "objects", "`shapes`, probes `ledger.shapes.text|name` (ODS)", "`ledger_objects_List`", P, "the XLSX library cannot draw shapes; only rectangles and ellipses")
r("object.rename", "object names", "objects", pr + " `ledger.shapes.name` (ODS)", "`ledger_objects_List` Name", P, "ODS only")
r("object.anchor object.positionSize", "object anchor and size", "objects", "`images`, `shapes`", "object count", P, "anchor and size not compared")
r("image.crop image.resetCrop image.color image.tone image.altText image.imageMap image.raster image.svg image.originalSize image.fitToCell image.replace", "image properties", "objects", "`images`", "image count", P, "images placed; crop, colour mode, alt text, SVG not generated")
r("image.gallery", "inserted images", "objects", "`images`, probe `ledger.images.kind`", "`ledger_objects_List` Kind", C)
r("sparkline.insert sparkline.group sparkline.edit sparkline.ungroup", "sparklines", None, None, None, X, "no generator library writes them and ODF has no standard element for them")
r("form.properties form.tabOrder", "form controls", None, None, None, X, "the XLSX library cannot write form controls; ODS controls not generated yet")
r("macro.editor", "macro modules", "macros-scripts", "`scripts`", "`MacroCount`", P, "ODS only: the XLSX library cannot write VBA projects")
r("format.tableStyles format.theme", "table styles, themes", None, None, None, O, "not generated yet")
r("break.insertColumn", "manual column breaks", "sheet-settings", pr + " `ledger.print.columnbreaks`", "`ledger_page_Describe` ColumnBreaks", C)
r("pivot.chart", "pivot charts", "pivot", pr + " `ledger.pivot.chart`", "`ledger_objects_Describe` PivotSource", C, "ODS chart with a data-pilot source; the XLSX file is converted from it")
r("pivot.calculatedField", "pivot calculated fields", "pivot", pr + " `ledger.pivot.calculated` (XLSX)", "`ledger_book_Describe` Pivots.CalculatedFields", P, "XLSX only: a cache field with a formula patched into the converted workbook; ODF data pilots have none, and PulseOffice's own extension (ODF028) is not written by an independent producer")
r("conditional.condition conditional.greater conditional.colorScale conditional.dataBars conditional.negative", "conditional formats", "conditional-formatting", "`conditional_formats`, probes `ledger.conditional.<kind>`", "`ledger_rules_List` Visual, Operator, Operands, RangeText", C, "count plus each rule's kind and its operand or range")
r("data.validation", "validation", "validation", "`validations`, probes `ledger.validation.<kind>`, `ledger.validation.inputtitle`", "`ledger_validation_List` Kind, Operator, FirstFormula, ListValues, InputTitle", C, "count plus each rule's kind, limits and input help")
r("data.advancedFilter", "advanced filter", "data-tools", pr + " `ledger.filter.advanced`", "`ledger_filter_State` AdvancedFilter", C, "criteria range; ODS database range, XLSX `_xlnm.Criteria`")
r("data.consolidate", "consolidation settings", "data-tools", pr + " `ledger.consolidation.*`", "`ledger_book_Describe` Consolidation", C, "function, sources, labels")
r("analysis.scenarios", "scenarios", "data-tools", pr + " `ledger.scenarios.*`", "`ledger_cells_Sheet` Scenarios", C, "names, comment, values")
r("insert.media", "media", "drawings", pr + " `ledger.objects.media` (ODS)", "`ledger_objects_List` Kind", P, "ODS only; PulseOffice drops the sound in ODS sheets (queued in docs/audit-queue.md); XLSX media is not written")
r("object.group object.ungroup object.enterGroup object.leaveGroup", "object grouping", "drawings", pr + " `ledger.objects.group|groupchildren`", "`ledger_objects_List` Type, `ledger_objects_Describe`", C)
r("object.flipHorizontal object.flipVertical object.rotateLeft object.rotateRight", "rotation and flip", "drawings", pr + " `ledger.objects.rotation|fliph|flipv`", "`ledger_objects_Describe` RotationDegrees, FlipHorizontal, FlipVertical", C)
r("object.fill object.lineColor", "object fill and line", "drawings", pr + " `ledger.objects.fill|line`", "`ledger_objects_Describe` Style", C)
r("object.toBack object.toFront object.forward object.backward", "z-order", "drawings", pr + " `ledger.objects.order`", "`ledger_objects_List` order", C)
r("connector.curved connector.elbow connector.straight connector.sites", "connectors", "drawings", pr + " `ledger.objects.connector|connectorkind|connectorends`", "`ledger_objects_List` Type, `ledger_objects_Describe` Shape, Start", C)
r("shapeText.leftToRight shapeText.rightToLeft", "shape text direction", "drawings", pr + " `ledger.objects.direction`", "`ledger_objects_Describe` Directions", C)
r("shape.dimensionLine", "dimension lines", "drawings", pr + " `ledger.objects.dimension` (ODS)", "`ledger_objects_Describe` Dimension", P, "ODS only: XLSX has no dimension-line object; PulseOffice writes a line with its own urn:pulseoffice extension, which no independent producer writes, so an XLSX file could only test that extension against itself")
r("insert.fontwork", "fontwork", "drawings", pr + " `ledger.objects.fontwork|fontworktext`", "`ledger_objects_List` Type, `ledger_objects_Describe` Text", C)
r("insert.qrCode", "QR codes", None, None, None, N, "a QR code is stored as an ordinary vector picture, which the drawings and images categories already check")
r("insert.fieldDate insert.fieldTitle insert.sheetName", "fields", None, None, None, N, "these commands write an ordinary cell formula or value, which the formulas category already checks")
r("changes.record changes.show review.protectChanges", "tracked changes", "data-tools", pr + " `ledger.changes.author|recording` (ODS)", "`ledger_book_Describe` TrackedChanges", P, "ODS only: the XLSX reader has no shared-workbook revisions (queued in docs/audit-queue.md)")
r("spelling.languageAll spelling.languageSelection", "cell language", "sheet-settings", pr + " `ledger.style.language` (ODS)", "`ledger_cells_Info` Style.Language", P, "ODS only: XLSX cells carry no language")
r("spelling.hyphenation", "hyphenation", None, None, None, N, "shows the hyphenation points of a word in a dialog; nothing is stored in the document")
r("sheet.events", "sheet events", "data-tools", pr + " `ledger.events.activate` (ODS)", "`ledger_cells_Sheet` Events", P, "ODS only: XLSX has no sheet event bindings outside VBA")
r("sheet.labels", "label ranges", "data-tools", pr + " `ledger.labels.ranges` (ODS)", "`ledger_cells_Sheet` LabelRanges", P, "ODS only: XLSX has no label ranges")
r("calc.automatic", "automatic calculation", None, None, None, N, "the model keeps no automatic-calculation flag in the file")
r("draw.curve draw.curveFilled draw.freehand draw.freehandFilled draw.polygon draw.polygonConstrained draw.polygonConstrainedFilled draw.polygonFilled", "freeform and polygon shapes", "drawings", pr + " `ledger.objects.freeform`", "`ledger_objects_List` Type", C, "a closed polygon; curves and freehand lines are the same freeform path")
r("insert.symbol insert.leftToRightMark insert.rightToLeftMark insert.narrowNonBreakingSpace insert.nonBreakingHyphen insert.nonBreakingSpace insert.softHyphen insert.wordJoiner insert.zeroWidthSpace", "special characters in cell text", "cross edge-cases", "`texts`", "`ledger_sheet_Find`", P, "unicode text is generated; these particular control characters are not")
r("insert.signatureLine", "signature line", None, None, None, X, "needs a signing step outside the libraries")
r("insert.formula", "formula object", None, None, None, X, "the libraries cannot write formula objects")
r("shapeText.bulletsNumbering", "lists in shape text", "drawings", pr + " `ledger.objects.list|listtext`", "`ledger_objects_Describe` Lists, Text", C)
r("view.headers view.sheetTabs view.formulas", "view settings", "view-settings", pr + " `ledger.view.formulas|headers|sheettabs`", "`ledger_cells_Sheet` ShowFormulas, Headers, SheetTabs", C, "XLSX sheetView/workbookView attributes, ODS view settings")
r("merge.split name.fromLabels outline.auto", "results already covered (merges, defined names, outline groups)", None, None, None, N, "editing action; its result is covered under merged cells, defined names and outline groups")
r("insert.currentDate insert.currentTime", "date and time values", "formulas, functions", "`cells`", "cell values", C)

LEDGER_GROUP_REASONS = {
    "clipboard": "clipboard action", "select": "selection", "trace": "detective arrows are not stored", "spelling": "proofing tool",
    "view": "view option not stored in the file", "zoom": "view action", "text": "transforms existing text",
    "fill": "fills values (the values are covered)", "calc": "recalculation action", "data": "dialog or action",
    "worksheet": "sheet structure action (sheet names are covered)", "sheet": "structure action", "cells": "structure action",
    "comment": "removal action", "conditional": "dialog", "chart": "editing action", "pivot": "editing action",
    "format": "dialog or action", "image": "export or external tool", "object": "editing action", "draw": "editing aid",
    "edit": "document comparison", "file": "dialog", "formula": "dialog", "tools": "tool", "analysis": "solver dialog",
    "merge": "action", "number": "dialog", "insert": "dialog", "database": "action", "name": "dialog", "print": "action",
    "review": "action", "style": "action", "changes": "dialog", "shape": "editing action", "cell": "action",
    "break": "removal action", "outline": "action", "align": "action", "layout": "action"
}

LEDGER_MODEL = [
    ("Cell values: numbers, text, booleans, dates", "every category", "`cells`, `texts`", "`ledger_sheet_Number`/`Read`/`Find`", C, ""),
    ("Cell values: error values", "cross/edge-cases", "`cells`", "`ledger_sheet_Read`", C, "owned by the cross group"),
    ("Formulas (canonical text and value)", "formulas, functions", "`cells.formula`, `cells.value`", "`ledger_sheet_Formula`/`Number`", C, ""),
    ("Array formulas", "sheet-settings", "probe `ledger.cells.array`", "`ledger_cells_Info`", C, ""),
    ("Dynamic array spill ranges", "functions", "`cells` (wrapped in aggregates)", "values", P, "spilled ranges are not written as spill cells"),
    ("Cell styles (font, fill, borders, alignment, rotation, indent, number format)", "cell-formatting", "probes `ledger.style.*`, `ledger.numberformat.code`", "`ledger_cells_Info`", C, ""),
    ("Named cell styles", "cell-formatting", "probe `ledger.style.named`", "`ledger_cells_Info` StyleName", C, ""),
    ("Rich text runs inside a cell", None, None, None, O, "not generated yet"),
    ("Merged regions", "cell-formatting", "probe `ledger.merges.range`", "`ledger_cells_Info`", C, ""),
    ("Row and column sizes, hidden, filtered", "cell-formatting, filters-sorting", "probes `ledger.rows.*`, `ledger.columns.*`, `ledger.filter.hidden`", "`ledger_cells_Rows`/`Columns`", C, ""),
    ("Outline groups", "cell-formatting", "probes `ledger.outline.*`", "`ledger_cells_Sheet`", C, ""),
    ("Frozen panes, zoom, grid lines, right-to-left", "cell-formatting", "probes `ledger.view.*`, `ledger.sheets.righttoleft`", "`ledger_cells_Sheet`", C, ""),
    ("Comments (text, author, visibility)", "comments-links, objects", "`comments`, probes `ledger.comments.*`", "`ledger_comments_Thread`", C, "visibility ODS only"),
    ("Comment replies, resolved state, mentions", None, None, None, X, "neither library writes threaded comments"),
    ("Hyperlinks", "comments-links", "probe `ledger.hyperlinks.url`", "`ledger_cells_Info`", C, ""),
    ("Validations", "validation", "`validations`, probes `ledger.validation.*`", "`ledger_validation_List`", C, "kind, limits, input help"),
    ("Conditional formats", "conditional-formatting", "`conditional_formats`, probes `ledger.conditional.*`", "`ledger_rules_List`", C, "kind and operand or range"),
    ("Charts (type, series, title)", "charts", "`charts`, probe `ledger.charts.title`", "`ledger_objects_List`", C, "axis scales, per-series formats and data labels not compared"),
    ("Images", "objects", "`images`, probe `ledger.images.kind`", "`ledger_objects_List`", C, ""),
    ("Shapes with text", "objects", "`shapes`, probes `ledger.shapes.*`", "`ledger_objects_List`", P, "ODS only"),
    ("Form controls", None, None, None, X, "the XLSX library cannot write them; ODS controls not generated yet"),
    ("Pivot tables", "pivot", "probe `ledger.pivot.count`, GETPIVOTDATA", "`ledger_book_Describe`", C, "layout of the pivot not compared"),
    ("Defined names", "multi-sheet-names, sheet-settings", "`named_ranges`, probe", "`ledger_book_Names`", C, ""),
    ("Database ranges / tables", "sheet-settings", "probe `ledger.tables.name`", "`ledger_book_Tables`", C, ""),
    ("Autofilter and sort state", "filters-sorting", "probes `ledger.filter.*`", "`ledger_filter_State`", C, ""),
    ("Advanced filter, consolidation, scenarios", "data-tools", "probes `ledger.filter.advanced`, `ledger.consolidation.*`, `ledger.scenarios.*`", "`ledger_filter_State`, `ledger_book_Describe`, `ledger_cells_Sheet`", C, ""),
    ("Label ranges, sheet events", "data-tools", "probes `ledger.labels.ranges`, `ledger.events.activate`", "`ledger_cells_Sheet`", P, "ODS only: XLSX has neither"),
    ("Drawn objects: groups, connectors, rotation, flip, fill, line, z-order, text direction", "drawings", "probes `ledger.objects.*`", "`ledger_objects_List`/`Describe`", C, ""),
    ("View settings: formulas, headers, sheet tabs", "view-settings", "probes `ledger.view.formulas|headers|sheettabs`", "`ledger_cells_Sheet`", C, ""),
    ("Sparklines", None, None, None, X, "no library writes them; no standard ODF element"),
    ("External data, query bindings, links", None, None, None, X, "need live sources"),
    ("Tracked changes, versions", "data-tools", "probes `ledger.changes.*`", "`ledger_book_Describe` TrackedChanges", P, "ODS only; versions not generated"),
    ("Macros (Basic modules, Python scripts)", "macros-scripts", "`scripts`", "`MacroCount`", P, "ODS only"),
    ("Sheet protection, structure protection", "sheet-settings", "probes `ledger.sheets.protection`, `ledger.book.structure`", "`ledger_book_Describe`", C, ""),
    ("Hidden sheets, tab colours", "sheet-settings", "probes `ledger.sheets.hidden|tabcolor`", "`ledger_book_Describe`", C, ""),
    ("Page style (orientation, header), print ranges, title rows, row breaks", "sheet-settings", "probes `ledger.print.*`", "`ledger_page_Describe`", C, "column breaks, margins, scaling not generated"),
    ("Calculation settings (iteration)", "sheet-settings", "probe `ledger.calc.iterations`", "`ledger_book_Describe`", C, "1904 epoch not generated"),
    ("Document properties", "sheet-settings", "probes `ledger.properties.*`", "`ledger_doc_properties`", C, ""),
]


def titles(root):
    texts = json.loads((root / "src/PulseOffice.Localization/Resources/en.json").read_text(encoding="utf-8"))
    return {key[8:-6] for key in texts if key.startswith("command.") and key.endswith(".title")}


def inventory(root, module, project):
    known = titles(root)
    found = set()
    for path in glob.glob(str(root / project / "**/*.cs"), recursive=True):
        found |= set(re.findall(r'"(%s\.[A-Za-z0-9.]+)"' % module, Path(path).read_text(encoding="utf-8")))
    return sorted(command for command in found if command in known)


def classified(commands, groups, ids):
    rows = []
    for command in commands:
        rest = command.split(".", 1)[1]
        group = rest.split(".")[0]
        info = ids.get(rest) or groups.get(group) or (N, "-", "-", "-", "not classified yet")
        rows.append((command, group, info))
    return rows


def command_section(title, rows):
    counts = collections.Counter(row[2][0] for row in rows)
    out = ["### %s commands" % title, "",
           "%d commands with a title in the interface texts: %d covered, %d partial, %d not file-based, %d not achievable." % (
               len(rows), counts[C], counts[P], counts[N], counts[X]), "",
           "| Group | Commands | Status | Generator category | Manifest field | Checker | Notes |", "|---|---|---|---|---|---|---|"]
    grouped = collections.OrderedDict()
    for command, group, info in rows:
        grouped.setdefault((group, info), []).append(command.split(".", 1)[1])
    for (group, info), names in grouped.items():
        status, category, field, checker, notes = info
        out.append("| %s | %s | %s | %s | %s | %s | %s |" % (group, ", ".join("`%s`" % name for name in names), status, category, field, checker, notes))
    return "\n".join(out) + "\n\n", counts


def ledger_rows(commands):
    rows = []
    for command in commands:
        rule = LEDGER_RULES.get(command) or (None, None, None, None, N, LEDGER_GROUP_REASONS.get(command.split(".")[1], "action"))
        feature, category, field, checker, status, note = rule
        rows.append((command, feature or "", category or "", field or "", checker or "", status, note))
    return rows


def ledger_functions():
    import ledger_functions as functions
    names = functions.all_names()
    catalogue = functions.Catalogue(random.Random(1), 1, 14).build()
    kinds = {entry.name: entry.kind for entry in catalogue.entries}
    families = {entry.name: entry.family for entry in catalogue.entries}
    return names, kinds, families


def ledger_section(rows, model, functions):
    names, kinds, families = functions
    counts = collections.Counter(row[5] for row in rows)
    model_counts = collections.Counter(row[4] for row in model)
    properties = sum(1 for name in names if kinds.get(name) == "property")
    out = ["## Ledger", "",
           "Inventory built from the command registry (%d command ids with an interface title in `PulseOffice.Sheets.UI`; ids built at run time, such as per-type insert variants, are not listed), the model types under `PulseOffice.Sheets` and the %d functions of [ledger-functions.md](ledger-functions.md)." % (len(rows), len(names)), "",
           "Status: **covered** = written in both formats by the generator and checked through the agent; **partial** = one format only, a count instead of the detail, or a narrower variant; **not file-based** = an action, view or dialog that leaves nothing in the file beyond what other rows cover; **not achievable** = a library or format limit (reason given); **open** = file-based but not generated yet.", "",
           "### Totals", "",
           "| | Features | Covered | Partial | Not file-based | Not achievable | Open |", "|---|---|---|---|---|---|---|",
           "| Commands | %d | %d | %d | %d | %d | %d |" % ((len(rows),) + tuple(counts[status] for status in STATUSES)),
           "| Model features | %d | %d | %d | %d | %d | %d |" % ((len(model),) + tuple(model_counts[status] for status in STATUSES)),
           "| Functions | %d | %d | %d | 0 | 0 | 0 |" % (len(names), len(names) - properties, properties), "",
           "Functions: every one of the %d appears in the `functions` category (GETPIVOTDATA in `pivot`) with a value computed in Python; *partial* are the %d whose result depends on the clock, randomness or the environment (or on an unpublished algorithm, the exponential smoothing family), checked through a property that must be TRUE (for example `TODAY()=INT(NOW())`, `ISERROR(WEBSERVICE(\"\"))`). The formula text is compared too, except for names whose stored form differs between the two formats (CEILING, FLOOR and their variants, F.DIST and F.INV and their legacy forms, and the LAMBDA/LET families, whose parameter prefixes are format specific)." % (len(names), properties), "",
           "### Model features", "",
           "| Feature | Category | Manifest field | Checker | Status | Notes |", "|---|---|---|---|---|---|"]
    for row in model:
        out.append("| %s | %s | %s | %s | %s | %s |" % (row[0], row[1] or "—", row[2] or "—", row[3] or "—", row[4], row[5]))
    out += ["", "### Commands", "", "| Command | Feature in the file | Category | Manifest field | Checker | Status | Notes |", "|---|---|---|---|---|---|---|"]
    order = {C: 0, P: 1, O: 2, X: 3, N: 4}
    for row in sorted(rows, key=lambda item: (order[item[5]], item[0])):
        out.append("| `%s` | %s | %s | %s | %s | %s | %s |" % (row[0], row[1] or "—", row[2] or "—", row[3] or "—", row[4] or "—", row[5], row[6]))
    out += ["", "### Functions", "", "| Family sheet | Functions (value checks) | Property checks |", "|---|---|---|"]
    by_family = {}
    for name in names:
        by_family.setdefault(families.get(name, "Pivot (pivot category)"), []).append(name)
    for family, members in by_family.items():
        values = [name for name in members if kinds.get(name, "value") == "value"]
        checks = [name for name in members if kinds.get(name) == "property"]
        out.append("| %s | %s | %s |" % (family, ", ".join(values) or "—", ", ".join(checks) or "—"))
    return "\n".join(out) + "\n\n", counts, model_counts, (len(names) - properties, properties)


def summary_section(ledger, folio, deck, model_counts, functions):
    def line(label, counts):
        return "| %s | %d | %s |" % (label, sum(counts.values()), " | ".join(str(counts[status]) for status in STATUSES))
    out = ["## Summary", "",
           "Generated by `tools/direct-tests/coverage.py --write`; the per-module sections below give the detail.", "",
           "| | Total | Covered | Partial | Not file-based | Not achievable | Open |", "|---|---|---|---|---|---|---|",
           line("Ledger commands", ledger), line("Ledger model features", model_counts),
           "| Ledger functions | %d | %d | %d | 0 | 0 | 0 |" % (sum(functions), functions[0], functions[1]),
           line("Folio commands", folio), line("Deck commands", deck), ""]
    return "\n".join(out) + "\n"


def replace(text, start, end, body):
    begin = text.index(start)
    finish = text.index(end, begin + len(start))
    return text[:begin] + body + text[finish:]


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--root", type=Path, default=ROOT, help="repository root (default: this checkout)")
    parser.add_argument("--write", action="store_true", help="rewrite the generated sections of docs/direct-tests-coverage.md")
    args = parser.parse_args()
    root = args.root.resolve()
    ledger = ledger_rows(inventory(root, "ledger", "src/PulseOffice.Sheets.UI"))
    ledger_text, ledger_counts, model_counts, functions = ledger_section(ledger, LEDGER_MODEL, ledger_functions())
    folio_text, folio_counts = command_section("Folio", classified(inventory(root, "folio", "src/PulseOffice.Documents.UI"), FOLIO, FOLIO_IDS))
    deck_text, deck_counts = command_section("Deck", classified(inventory(root, "deck", "src/PulseOffice.Presentations.UI"), DECK, DECK_IDS))
    summary = summary_section(ledger_counts, folio_counts, deck_counts, model_counts, functions)
    print(summary)
    if not args.write:
        return
    path = root / "docs/direct-tests-coverage.md"
    text = path.read_text(encoding="utf-8")
    text = replace(text, "## Summary\n", "\n## Ledger\n", summary)
    text = replace(text, "## Ledger\n", "\n## Folio\n", ledger_text)
    text = replace(text, "### Folio commands\n", "\n## Deck\n", folio_text)
    text = replace(text, "### Deck commands\n", "\n## Cross-module\n", deck_text)
    path.write_text(text, encoding="utf-8")
    print("written", path)


if __name__ == "__main__":
    main()
