import datetime
import io

from common import MACRO_TEMPLATES, Result, TextSource, color, expect, macro_files, png, zip_add

HIGHLIGHTS = ["yellow", "green", "cyan", "magenta"]
HIGHLIGHT_RGB = {"yellow": "FFFF00", "green": "00FF00", "cyan": "00FFFF", "magenta": "FF00FF"}
FONTS = ["Liberation Serif", "Liberation Sans", "DejaVu Sans", "Liberation Mono", "DejaVu Serif"]
SHAPES = {"rect": ("rectangle", "M 0 0 L 21600 0 21600 21600 0 21600 Z N"),
          "ellipse": ("ellipse", "U 10800 10800 10800 10800 0 360 Z N"),
          "diamond": ("diamond", "M 10800 0 L 21600 10800 10800 21600 0 10800 Z N"),
          "triangle": ("isosceles-triangle", "M 10800 0 L 21600 21600 0 21600 Z N")}
AUTHORS = ["Ada Rossi", "Bruno Keller", "Chloé Martin", "Diego Ruiz", "Ewa Nowak"]
WRAPS = {"Parallel": ('<wp:wrapSquare wrapText="bothSides"/>', "parallel"), "Left": ('<wp:wrapSquare wrapText="left"/>', "left"),
         "Right": ('<wp:wrapSquare wrapText="right"/>', "right"), "Optimal": ('<wp:wrapSquare wrapText="largest"/>', "dynamic"),
         "Through": ('<wp:wrapNone/>', "run-through")}
RESTRICTIONS = ["ReadOnly", "Comments", "TrackedChanges", "Forms"]
DOCX_RESTRICTIONS = {"ReadOnly": "readOnly", "Comments": "comments", "TrackedChanges": "trackedChanges", "Forms": "forms"}


class Doc:
    def __init__(self):
        self.blocks = []
        self.styles = []
        self.header = None
        self.footer = None
        self.even_header = None
        self.first_header = None
        self.title = None
        self.texts = []
        self.details = {}
        self.page = {}
        self.properties = {}
        self.probes = []
        self.protection = None
        self.protect_marks = False
        self.recording = None
        self.macros = []

    def add(self, block):
        self.blocks.append(block)

    def detail(self, key, value):
        self.details.setdefault(key, []).append(value)

    def probe(self, id, tool, path, expected, compare=None, what=None, args=None):
        self.probes.append({"id": id, "sheet": None, "tool": tool, "args": args, "path": path, "expected": expected,
                            "compare": compare, "tolerance": None, "location": None, "what": what})


RUN_KEYS = {"b": "bold", "i": "italic", "u": "underline", "s": "strike", "color": "color", "size": "size",
            "font": "font", "hidden": "hidden", "lang": "language"}


def run_detail(text, fmt):
    d = {"text": text.strip()}
    for key, name in RUN_KEYS.items():
        if key in fmt:
            d[name] = fmt[key]
    if fmt.get("hl"):
        d["highlight"] = HIGHLIGHT_RGB[fmt["hl"]]
    if fmt.get("pos"):
        d["baseline"] = "Superscript" if fmt["pos"] == "sup" else "Subscript"
    return d


def run(text, **fmt):
    d = {"text": text}
    d.update(fmt)
    return d


def random_format(rng):
    f = {}
    for key, p in [("b", 0.3), ("i", 0.3), ("u", 0.2), ("s", 0.1)]:
        if rng.random() < p:
            f[key] = True
    if rng.random() < 0.3:
        f["color"] = color(rng)
    if rng.random() < 0.3:
        f["size"] = rng.choice([8, 9, 10, 11, 12, 14, 16, 18, 24, 28])
    if rng.random() < 0.2:
        f["font"] = rng.choice(FONTS)
    if rng.random() < 0.1:
        f["hl"] = rng.choice(HIGHLIGHTS)
    if rng.random() < 0.08:
        f["pos"] = rng.choice(["sup", "sub"])
    if rng.random() < 0.06:
        f["caps"] = True
    if rng.random() < 0.05:
        f["dunder"] = True
        f.pop("u", None)
    if rng.random() < 0.05:
        f["lang"] = rng.choice(["it-IT", "de-DE", "fr-FR", "es-ES"])
    return f


def rich_paragraph(rng, t, doc, keep=True):
    runs = []
    for _ in range(rng.randint(2, 8)):
        if keep and rng.random() < 0.3:
            txt = t.unique()
            doc.texts.append(txt)
            fmt = random_format(rng)
            runs.append(run(txt + " ", **fmt))
            if fmt:
                doc.detail("runs", run_detail(txt, fmt))
        else:
            runs.append(run(t.sentence() + " ", **random_format(rng)))
    return ("p", runs, {"align": rng.choice([None, None, "center", "right", "justify"])})


def plain(t, doc, text=None):
    text = text or t.unique(4)
    doc.texts.append(text)
    return ("p", [run(text)], {})


def heading(rng, t, doc, level):
    txt = t.title() + " " + str(rng.randint(1, 999))
    doc.texts.append(txt)
    doc.detail("paragraphs", {"text": txt, "outline_level": level})
    return ("h", level, txt)


def filler(rng, t, doc, n):
    for _ in range(n):
        doc.add(rich_paragraph(rng, t, doc) if rng.random() < 0.5 else ("p", [run(t.paragraph())], {}))


def list_items(rng, t, doc, depth, max_depth, count):
    items = []
    for _ in range(count):
        txt = t.unique(3)
        doc.texts.append(txt)
        children = []
        if depth < max_depth and rng.random() < 0.4:
            children = list_items(rng, t, doc, depth + 1, max_depth, rng.randint(1, 4))
        items.append((txt, children))
    return items


def record_list(doc, ordered, items, depth=0):
    for text, children in items:
        doc.detail("paragraphs", {"text": text, "list": "numbered" if ordered else "bullet", "list_level": min(depth, 8) + 1})
        record_list(doc, ordered, children, depth + 1)


def table_block(rng, t, doc, rows=None, cols=None):
    rows = rows or rng.randint(2, 12)
    cols = cols or rng.randint(2, 7)
    data = [[t.phrase(rng.randint(1, 3)) if rng.random() < 0.6 else str(rng.randint(0, 99999)) for _ in range(cols)]
            for _ in range(rows)]
    merges = []
    if rows > 2 and cols > 2 and rng.random() < 0.6:
        r, c = rng.randrange(1, rows - 1), rng.randrange(0, cols - 1)
        merges.append((r, c, rng.randint(1, min(2, rows - r)), 2))
    covered = {(r + i, c + j) for r, c, rs, cs in merges for i in range(rs) for j in range(cs) if (i, j) != (0, 0)}
    marker = t.unique(2)
    data[0][0] = marker
    doc.texts.append(marker)
    opts = {"header": rng.random() < 0.7, "merges": merges, "covered": covered,
            "shade": color(rng) if rng.random() < 0.5 else None}
    detail = {"marker": marker, "rows": rows, "columns": cols,
              "merges": [{"row": r + 1, "column": c + 1, "row_span": rs, "column_span": cs} for r, c, rs, cs in merges]}
    if opts["header"]:
        detail["header_rows"] = 1
        if opts["shade"]:
            detail["header_background"] = opts["shade"]
    doc.detail("table_details", detail)
    return ("table", data, opts)


def build_text_formatting(rng, t, i):
    doc = Doc()
    doc.add(heading(rng, t, doc, 1))
    for _ in range(rng.randint(8, 25)):
        doc.add(rich_paragraph(rng, t, doc))
    return doc, "Character formatting: bold, italic, underline, strike, colours, sizes, fonts, highlight, super/subscript; alignment."


def build_styles(rng, t, i):
    doc = Doc()
    for k in range(rng.randint(2, 5)):
        doc.styles.append({"name": "Custom %s %d" % (t.words(1, "en")[0].capitalize(), k),
                           "size": rng.choice([9, 10, 11, 12, 13, 14]), "bold": rng.random() < 0.4,
                           "italic": rng.random() < 0.3, "color": color(rng), "font": rng.choice(FONTS),
                           "space": rng.choice([0, 6, 12, 18])})
    for _ in range(rng.randint(6, 16)):
        r = rng.random()
        if r < 0.25:
            doc.add(heading(rng, t, doc, rng.randint(1, 3)))
        else:
            txt = t.unique(5)
            doc.texts.append(txt)
            name = rng.choice(doc.styles)["name"]
            doc.add(("p", [run(txt + " " + t.sentence())], {"style": name}))
            doc.detail("paragraphs", {"text": txt, "style": name})
    for st in doc.styles:
        doc.detail("styles", st["name"])
    return doc, "%d custom paragraph styles applied across paragraphs, with heading styles 1-3." % len(doc.styles)


def build_lists(rng, t, i):
    doc = Doc()
    for _ in range(rng.randint(2, 6)):
        doc.add(plain(t, doc))
        ordered = rng.random() < 0.5
        items = list_items(rng, t, doc, 0, rng.randint(1, 4), rng.randint(2, 7))
        record_list(doc, ordered, items)
        doc.add(("list", ordered, items))
    return doc, "Bulleted and numbered lists nested up to five levels."


def build_tables(rng, t, i):
    doc = Doc()
    n = rng.randint(1, 5)
    for _ in range(n):
        doc.add(plain(t, doc))
        doc.add(table_block(rng, t, doc))
    return doc, "%d tables with header rows, merged cells and shading." % n


def build_images(rng, t, i):
    doc = Doc()
    images = shapes = 0
    for _ in range(rng.randint(2, 7)):
        doc.add(plain(t, doc))
        if rng.random() < 0.6:
            data, w, h = png(rng)
            doc.add(("image", data, w, h, rng.uniform(3, 14)))
            doc.detail("object_details", {"type": "image", "pixel_width": w, "pixel_height": h})
            images += 1
        else:
            txt = t.unique(2)
            doc.texts.append(txt)
            wrap, rotation = rng.choice(list(WRAPS)), rng.choice([0, 0, 15, 30, 45, 90, 330])
            doc.add(("shape", rng.choice(list(SHAPES)), txt, color(rng), rng.uniform(2, 8), rng.uniform(1.5, 5), wrap, rotation))
            doc.detail("object_details", {"type": "shape", "text": txt, "wrap": wrap, "rotation": rotation})
            shapes += 1
    doc.counts = {"images": images, "shapes": shapes}
    return doc, "%d images and %d drawn shapes with text, wrap modes and rotation." % (images, shapes)


def build_notes(rng, t, i):
    doc = Doc()
    notes = comments = 0
    for _ in range(rng.randint(4, 12)):
        runs = [run(t.sentence() + " ")]
        if rng.random() < 0.6:
            txt = t.unique(3)
            doc.texts.append(txt)
            kind = rng.choice(["footnote", "footnote", "endnote"])
            runs.append({"kind": kind, "text": txt})
            doc.detail("note_details", {"kind": kind.capitalize(), "text": txt})
            notes += 1
        anchor = t.unique(2)
        doc.texts.append(anchor)
        if rng.random() < 0.6:
            body, author = t.unique(2) + " " + t.sentence(), rng.choice(AUTHORS)
            resolved = rng.random() < 0.3
            replies = [(rng.choice(AUTHORS), t.unique(2) + " " + t.sentence()) for _ in range(rng.choice([0, 0, 1, 2]))]
            runs.append({"kind": "comment", "text": body, "author": author, "anchor": anchor, "resolved": resolved, "replies": replies})
            doc.detail("comment_details", {"author": author, "text": body, "resolved": resolved})
            for reply_author, reply in replies:
                doc.detail("comment_details", {"author": reply_author, "text": reply, "reply_to": body, "resolved": False})
            comments += 1
        else:
            runs.append(run(anchor))
        runs.append(run(" " + t.sentence()))
        doc.add(("p", runs, {}))
    doc.counts = {"notes": notes, "comments": comments}
    return doc, "%d footnotes/endnotes and %d comments, some resolved, some with replies." % (notes, comments)


def build_tracked(rng, t, i):
    doc = Doc()
    changes = 0
    for _ in range(rng.randint(4, 12)):
        txt = t.unique(3)
        doc.texts.append(txt)
        runs = [run(txt + " ")]
        for _ in range(rng.randint(0, 3)):
            kind, author = rng.choice(["ins", "del"]), rng.choice(AUTHORS)
            runs.append({"kind": kind, "text": t.phrase(3) + " ", "author": author})
            doc.detail("change_details", {"kind": "Insertion" if kind == "ins" else "Deletion", "author": author})
            runs.append(run(t.sentence() + " "))
            changes += 1
        doc.add(("p", runs, {}))
    doc.counts = {"tracked_changes": changes}
    doc.recording = rng.random() < 0.5
    doc.probe("folio.changes.record", "folio_doc_DocumentInfo", "trackChanges", doc.recording, what="change recording")
    return doc, "%d tracked insertions and deletions by several authors." % changes


def build_sections(rng, t, i):
    doc = Doc()
    filler(rng, t, doc, rng.randint(1, 3))
    for _ in range(rng.randint(1, 3)):
        inner = Doc()
        inner.texts = doc.texts
        filler(rng, t, inner, rng.randint(2, 6))
        columns = rng.randint(2, 4)
        doc.add(("section", columns, inner.blocks))
        doc.detail("text_sections", {"columns": columns})
        doc.add(plain(t, doc))
    return doc, "Sections with two to four text columns between single-column text."


def build_headers(rng, t, i):
    doc = Doc()
    doc.header = t.unique(3)
    doc.footer = t.unique(3)
    doc.texts += [doc.header, doc.footer]
    if rng.random() < 0.5:
        doc.even_header = t.unique(3)
        doc.texts.append(doc.even_header)
    if rng.random() < 0.5:
        doc.first_header = t.unique(3)
        doc.texts.append(doc.first_header)
    for k in range(rng.randint(2, 5)):
        filler(rng, t, doc, rng.randint(3, 8))
        doc.add(("pagebreak",))
    filler(rng, t, doc, 2)
    doc.page = {"header": doc.header, "footer": doc.footer}
    if doc.even_header:
        doc.page["even_header"] = doc.even_header
    if doc.first_header:
        doc.page["first_header"] = doc.first_header
    return doc, "Header and footer with page numbers%s%s; several pages." % (
        ", different even pages" if doc.even_header else "", ", different first page" if doc.first_header else "")


def build_fields(rng, t, i):
    doc = Doc()
    doc.title = t.title()
    doc.add(("toc",))
    doc.add(("pagebreak",))
    for _ in range(rng.randint(3, 8)):
        doc.add(heading(rng, t, doc, rng.randint(1, 3)))
        filler(rng, t, doc, rng.randint(1, 3))
        doc.add(("p", [run("Page "), {"kind": "field", "field": "page"}, run(" / "), {"kind": "field", "field": "pages"},
                       run(" - "), {"kind": "field", "field": "date"}, run(" - "), {"kind": "field", "field": "title"}], {}))
        doc.details.setdefault("fields", []).extend(["PageNumber", "PageCount", "Date", "Title"])
    return doc, "Table of contents over headings 1-3, page number, page count, date and title fields."


def build_paragraph_formatting(rng, t, i):
    doc = Doc()
    for k in range(rng.randint(6, 14)):
        txt = t.unique(4)
        doc.texts.append(txt)
        opts = {"align": rng.choice([None, "center", "right", "justify"]),
                "space_before": rng.choice([0, 6, 12, 18]), "space_after": rng.choice([0, 6, 12]),
                "indent_start": rng.choice([0, 0, 18, 36, 72]), "first_line": rng.choice([0, 0, 18, -18]),
                "keep_next": rng.random() < 0.3, "break_before": k > 0 and rng.random() < 0.2,
                "line": rng.choice([None, 1.15, 1.5, 2.0])}
        if opts["first_line"] < 0 and opts["indent_start"] < 18:
            opts["first_line"] = 0
        detail = {"text": txt, "space_before_pt": opts["space_before"], "space_after_pt": opts["space_after"],
                  "margin_start_pt": opts["indent_start"], "indent_pt": opts["first_line"]}
        if opts["align"]:
            detail["align"] = opts["align"].capitalize()
        if opts["line"]:
            detail["line_spacing"] = opts["line"]
        if opts["keep_next"]:
            detail["keep_with_next"] = True
        if opts["break_before"]:
            detail["page_break_before"] = True
        runs = [run(txt + " ")]
        if rng.random() < 0.3:
            hidden = t.unique(2)
            runs.append(run(hidden + " ", hidden=True))
            doc.detail("runs", {"text": hidden, "hidden": True})
        runs.append(run(t.sentence()))
        doc.add(("p", runs, opts))
        doc.detail("paragraphs", detail)
    for _ in range(rng.randint(1, 3)):
        txt = t.exotic(rng.choice(["ar", "he"]), 5) + " " + str(rng.randint(100, 9999))
        doc.texts.append(txt)
        doc.add(("p", [run(txt)], {"rtl": True, "align": "right"}))
        doc.detail("paragraphs", {"text": txt, "direction": "RightToLeft"})
    return doc, "Paragraph spacing, indents, first-line indents, line spacing, keep with next, page breaks before, hidden text and right-to-left paragraphs."


def build_links(rng, t, i):
    doc = Doc()
    for k in range(rng.randint(3, 8)):
        label = t.unique(2)
        target = "https://example.org/%s/%d" % (t.words(1, "en")[0], rng.randint(1, 9999))
        name = "mark_%d_%d" % (k, rng.randint(100, 999))
        doc.texts.append(label)
        doc.add(("p", [run(t.sentence() + " "), {"kind": "link", "text": label, "target": target},
                       run(" "), {"kind": "bookmark", "name": name, "text": t.phrase(2)}, run(" " + t.sentence())], {}))
        doc.detail("hyperlinks", {"text": label, "target": target})
        doc.detail("bookmarks", name)
        filler(rng, t, doc, rng.randint(0, 2))
    return doc, "External hyperlinks and named bookmarks."


PAGE_SIZES = {"A4": (21.0, 29.7), "Letter": (21.59, 27.94), "A5": (14.8, 21.0)}


def build_page_setup(rng, t, i):
    doc = Doc()
    size = rng.choice(list(PAGE_SIZES))
    width, height = PAGE_SIZES[size]
    landscape = rng.random() < 0.5
    if landscape:
        width, height = height, width
    margins = {side: rng.choice([1.0, 1.5, 2.0, 2.5, 3.0]) for side in ("top", "bottom", "start", "end")}
    columns = rng.choice([1, 1, 2, 3])
    doc.page = {"orientation": "Landscape" if landscape else "Portrait", "width_cm": width, "height_cm": height,
                "margins_cm": margins, "columns": columns}
    doc.add(heading(rng, t, doc, 1))
    filler(rng, t, doc, rng.randint(4, 10))
    return doc, "Page size %s, %s, custom margins and %d page column(s)." % (size, "landscape" if landscape else "portrait", columns)


def build_properties(rng, t, i):
    doc = Doc()
    doc.properties = {"title": t.title("en") + " %d" % rng.randint(1, 999), "subject": t.phrase(3, "en"),
                      "author": rng.choice(AUTHORS), "keywords": ", ".join(t.words(3, "en"))}
    doc.title = doc.properties["title"]
    doc.add(heading(rng, t, doc, 1))
    filler(rng, t, doc, rng.randint(2, 5))
    doc.protection = RESTRICTIONS[i % len(RESTRICTIONS)]
    doc.protect_marks = rng.random() < 0.5
    doc.probe("folio.protect.document", "folio_doc_DocumentInfo", "protection", doc.protection, what="document protection")
    for k in range(rng.randint(1, 3)):
        language = rng.choice(list(MACRO_TEMPLATES))
        doc.macros.append(("Macro%d" % (k + 1), language, rng.randint(1, 999)))
        doc.probe("folio.macro.module", "folio_doc_DocumentInfo", "macros.[name=Macro%d].language" % (k + 1), language,
                  what="macro module Macro%d" % (k + 1))
    return doc, "Document properties (title, subject, author, keywords), %s protection and %d macro modules." % (doc.protection, len(doc.macros))


def build_controls(rng, t, i):
    doc = Doc()
    for k in range(rng.randint(2, 6)):
        kind = rng.choice(["PlainText", "CheckBox", "DropDownList"])
        title, tag = "Field %d" % (k + 1), "tag%d" % rng.randint(100, 999)
        items = [t.words(1, "en")[0] + str(n) for n in range(rng.randint(2, 4))] if kind == "DropDownList" else []
        value = t.unique(2) if kind == "PlainText" else (items[0] if items else "")
        if kind == "PlainText":
            doc.texts.append(value)
        doc.add(("p", [run(t.sentence() + " "), {"kind": "control", "control": kind, "title": title, "tag": tag,
                                                  "items": items, "text": value}, run(" " + t.sentence())], {}))
        detail = {"kind": kind, "title": title, "tag": tag}
        if items:
            detail["items"] = items
        doc.detail("content_controls", detail)
    return doc, "Content controls: plain text, check box and drop-down list with title and tag."


BUILDERS = {
    "text-formatting": build_text_formatting, "styles": build_styles, "lists": build_lists, "tables": build_tables,
    "images-shapes": build_images, "notes-comments": build_notes, "tracked-changes": build_tracked,
    "sections-columns": build_sections, "headers-footers": build_headers, "fields-toc": build_fields,
    "paragraph-formatting": build_paragraph_formatting, "links-bookmarks": build_links, "page-setup": build_page_setup,
    "document-properties": build_properties, "content-controls": build_controls,
}


class DocxWriter:
    W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main"

    def __init__(self, model):
        import docx
        self.docx = docx
        self.model = model
        self.d = docx.Document()
        self.footnotes = []
        self.endnotes = []
        self.next_id = 100
        self.bullet = self.number = None
        self.threads = []

    def ident(self):
        self.next_id += 1
        return self.next_id

    def write(self, path):
        from docx.enum.style import WD_STYLE_TYPE
        from docx.shared import Pt, RGBColor
        m = self.model
        if m.title:
            self.d.core_properties.title = m.title
        props = self.d.core_properties
        if m.properties:
            props.subject = m.properties["subject"]
            props.author = m.properties["author"]
            props.keywords = m.properties["keywords"]
        self.page_setup()
        for s in m.styles:
            st = self.d.styles.add_style(s["name"], WD_STYLE_TYPE.PARAGRAPH)
            st.base_style = self.d.styles["Normal"]
            st.font.size = Pt(s["size"])
            st.font.bold = s["bold"]
            st.font.italic = s["italic"]
            st.font.color.rgb = RGBColor.from_string(s["color"])
            st.font.name = s["font"]
            st.paragraph_format.space_after = Pt(s["space"])
        self.blocks(m.blocks)
        self.headers()
        self.notes_parts()
        self.comments_extended()
        self.settings()
        self.d.save(path)

    def settings(self):
        m = self.model
        element = self.d.settings.element
        early = {"writeProtection", "view", "zoom", "removePersonalInformation", "removeDateAndTime", "doNotDisplayPageBoundaries",
                 "displayBackgroundShape", "embedTrueTypeFonts", "embedSystemFonts", "saveSubsetFonts", "mirrorMargins",
                 "hideSpellingErrors", "hideGrammaticalErrors", "activeWritingStyle", "proofState", "formsDesign",
                 "attachedTemplate", "linkStyles", "documentType", "mailMerge", "revisionView"}
        position = next((k for k, child in enumerate(element) if child.tag.split("}")[-1] not in early), len(element))
        if m.protection:
            element.insert(position, self.xml('<w:documentProtection %s w:edit="%s" w:enforcement="1"/>' % (self.ns(), DOCX_RESTRICTIONS[m.protection])))
        if m.recording:
            element.insert(position, self.xml('<w:trackRevisions %s/>' % self.ns()))

    def comments_extended(self):
        from docx.opc.packuri import PackURI
        from docx.opc.part import Part
        if not any(parent is not None or resolved for _, parent, resolved in self.threads):
            return
        w14 = "http://schemas.microsoft.com/office/word/2010/wordml"
        ids = []
        for n, (comment, _, _) in enumerate(self.threads):
            para = comment._comment_elm.findall("{%s}p" % self.W)[-1]
            ids.append("%08X" % (0x10000000 + n))
            para.set("{%s}paraId" % w14, ids[-1])
        body = "".join('<w15:commentEx w15:paraId="%s"%s w15:done="%d"/>' % (
            ids[n], ' w15:paraIdParent="%s"' % ids[parent] if parent is not None else "", 1 if resolved else 0)
            for n, (_, parent, resolved) in enumerate(self.threads))
        xml = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w15:commentsEx '
               'xmlns:w15="http://schemas.microsoft.com/office/word/2012/wordml">%s</w15:commentsEx>') % body
        part = Part(PackURI("/word/commentsExtended.xml"),
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.commentsExtended+xml",
                    xml.encode("utf-8"), self.d.part.package)
        self.d.part.relate_to(part, "http://schemas.microsoft.com/office/2011/relationships/commentsExtended")

    def blocks(self, blocks):
        for b in blocks:
            getattr(self, "b_" + b[0])(*b[1:])

    def page_setup(self):
        from docx.enum.section import WD_ORIENT
        from docx.shared import Cm
        page = self.model.page
        if "orientation" not in page:
            return
        sec = self.d.sections[0]
        sec.orientation = WD_ORIENT.LANDSCAPE if page["orientation"] == "Landscape" else WD_ORIENT.PORTRAIT
        sec.page_width, sec.page_height = Cm(page["width_cm"]), Cm(page["height_cm"])
        m = page["margins_cm"]
        sec.top_margin, sec.bottom_margin = Cm(m["top"]), Cm(m["bottom"])
        sec.left_margin, sec.right_margin = Cm(m["start"]), Cm(m["end"])
        if page["columns"] > 1:
            self.columns(sec._sectPr, page["columns"])

    def columns(self, sect, count):
        cols = sect.find("{%s}cols" % self.W)
        if cols is None:
            sect.append(self.xml('<w:cols %s w:num="%d" w:space="425"/>' % (self.ns(), count)))
            return
        cols.set("{%s}num" % self.W, str(count))
        cols.set("{%s}space" % self.W, "425")

    def b_h(self, level, text):
        self.d.add_heading(text, level)

    def b_pagebreak(self):
        from docx.enum.text import WD_BREAK
        self.d.add_paragraph().add_run().add_break(WD_BREAK.PAGE)

    def b_p(self, runs, opts, container=None):
        from docx.enum.text import WD_ALIGN_PARAGRAPH
        p = (container or self.d).add_paragraph(style=opts.get("style"))
        align = opts.get("align")
        if align:
            p.alignment = {"center": WD_ALIGN_PARAGRAPH.CENTER, "right": WD_ALIGN_PARAGRAPH.RIGHT,
                           "justify": WD_ALIGN_PARAGRAPH.JUSTIFY}[align]
        if opts.get("rtl"):
            p._p.get_or_add_pPr().append(self.xml('<w:bidi %s/>' % self.ns()))
        pf = p.paragraph_format
        from docx.shared import Pt
        if "space_before" in opts:
            pf.space_before, pf.space_after = Pt(opts["space_before"]), Pt(opts["space_after"])
            pf.left_indent, pf.first_line_indent = Pt(opts["indent_start"]), Pt(opts["first_line"])
            pf.keep_with_next = opts["keep_next"] or None
            pf.page_break_before = opts["break_before"] or None
            if opts["line"]:
                pf.line_spacing = opts["line"]
        for r in runs:
            self.run(p, r, opts.get("rtl"))
        return p

    def ns(self):
        return 'xmlns:w="%s"' % self.W

    def xml(self, text):
        from docx.oxml import parse_xml
        return parse_xml(text)

    def run(self, p, r, rtl=False):
        from docx.enum.text import WD_COLOR_INDEX
        from docx.shared import Pt, RGBColor
        from xml.sax.saxutils import escape
        kind = r.get("kind")
        if kind in ("footnote", "endnote"):
            nid = len(self.footnotes if kind == "footnote" else self.endnotes) + 1
            (self.footnotes if kind == "footnote" else self.endnotes).append((nid, r["text"]))
            p._p.append(self.xml('<w:r %s><w:rPr><w:vertAlign w:val="superscript"/></w:rPr><w:%sReference w:id="%d"/></w:r>' % (
                self.ns(), kind, nid)))
            return
        if kind == "comment":
            anchor = p.add_run(r["anchor"])
            parent = len(self.threads)
            self.threads.append((self.d.add_comment(anchor, text=r["text"], author=r["author"], initials=r["author"][:1]), None, r.get("resolved", False)))
            for author, text in r.get("replies", []):
                self.threads.append((self.d.add_comment(anchor, text=text, author=author, initials=author[:1]), parent, False))
            return
        if kind in ("ins", "del"):
            tag = "w:t" if kind == "ins" else "w:delText"
            p._p.append(self.xml('<w:%s %s w:id="%d" w:author="%s" w:date="2025-03-0%dT10:00:00Z"><w:r><%s xml:space="preserve">%s</%s></w:r></w:%s>' % (
                kind, self.ns(), self.ident(), escape(r["author"]), self.next_id % 9 + 1, tag, escape(r["text"]), tag, kind)))
            return
        if kind == "link":
            from docx.opc.constants import RELATIONSHIP_TYPE as RT
            rid = p.part.relate_to(r["target"], RT.HYPERLINK, is_external=True)
            p._p.append(self.xml('<w:hyperlink %s xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" r:id="%s"><w:r><w:rPr><w:rStyle w:val="Hyperlink"/></w:rPr><w:t xml:space="preserve">%s</w:t></w:r></w:hyperlink>' % (
                self.ns(), rid, escape(r["text"]))))
            return
        if kind == "bookmark":
            bid = self.ident()
            p._p.append(self.xml('<w:bookmarkStart %s w:id="%d" w:name="%s"/>' % (self.ns(), bid, r["name"])))
            p._p.append(self.xml('<w:r %s><w:t xml:space="preserve">%s</w:t></w:r>' % (self.ns(), escape(r["text"]))))
            p._p.append(self.xml('<w:bookmarkEnd %s w:id="%d"/>' % (self.ns(), bid)))
            return
        if kind == "control":
            self.control(p, r)
            return
        if kind == "field":
            instr = {"page": "PAGE", "pages": "NUMPAGES", "date": 'DATE \\@ "yyyy-MM-dd"', "title": "TITLE"}[r["field"]]
            p._p.append(self.xml('<w:fldSimple %s w:instr="%s"><w:r><w:t>%s</w:t></w:r></w:fldSimple>' % (
                self.ns(), escape(instr, {'"': "&quot;"}), "1" if r["field"] in ("page", "pages") else escape(self.model.title or ""))))
            return
        x = p.add_run(r["text"])
        f = x.font
        f.bold = r.get("b")
        f.italic = r.get("i")
        f.underline = r.get("u")
        f.strike = r.get("s")
        if r.get("color"):
            f.color.rgb = RGBColor.from_string(r["color"])
        if r.get("size"):
            f.size = Pt(r["size"])
        if r.get("font"):
            f.name = r["font"]
        if r.get("hl"):
            f.highlight_color = getattr(WD_COLOR_INDEX, {"green": "BRIGHT_GREEN", "cyan": "TURQUOISE", "magenta": "PINK"}.get(r["hl"], "YELLOW"))
        if r.get("pos") == "sup":
            f.superscript = True
        elif r.get("pos") == "sub":
            f.subscript = True
        if rtl:
            f.rtl = True
        if r.get("caps"):
            f.small_caps = True
        if r.get("dunder"):
            from docx.enum.text import WD_UNDERLINE
            f.underline = WD_UNDERLINE.DOUBLE
        if r.get("hidden"):
            f.hidden = True
        if r.get("lang"):
            x._r.get_or_add_rPr().append(self.xml('<w:lang %s w:val="%s"/>' % (self.ns(), r["lang"])))

    def control(self, p, r):
        from xml.sax.saxutils import escape
        w14 = 'xmlns:w14="http://schemas.microsoft.com/office/word/2010/wordml"'
        kind = r["control"]
        if kind == "CheckBox":
            pr = '<w14:checkbox><w14:checked w14:val="0"/><w14:checkedState w14:val="2612"/><w14:uncheckedState w14:val="2610"/></w14:checkbox>'
            content = "\u2610"
        elif kind == "DropDownList":
            pr = "<w:dropDownList>%s</w:dropDownList>" % "".join(
                '<w:listItem w:displayText="%s" w:value="%s"/>' % (escape(i), escape(i)) for i in r["items"])
            content = escape(r["text"])
        else:
            pr = "<w:text/>"
            content = escape(r["text"])
        p._p.append(self.xml(
            '<w:sdt %s %s><w:sdtPr><w:alias w:val="%s"/><w:tag w:val="%s"/><w:id w:val="%d"/>%s</w:sdtPr>'
            '<w:sdtContent><w:r><w:t xml:space="preserve">%s</w:t></w:r></w:sdtContent></w:sdt>' % (
                self.ns(), w14, escape(r["title"]), escape(r["tag"]), self.ident(), pr, content)))

    def numbering(self, ordered):
        nb = self.d.part.numbering_part.element
        aid = 90 + (1 if ordered else 0)
        if (ordered and self.number is None) or (not ordered and self.bullet is None):
            levels = ""
            for l in range(9):
                if ordered:
                    fmt = ["decimal", "lowerLetter", "lowerRoman"][l % 3]
                    text = "%%%d." % (l + 1)
                else:
                    fmt, text = "bullet", ["•", "◦", "▪"][l % 3]
                levels += '<w:lvl w:ilvl="%d"><w:start w:val="1"/><w:numFmt w:val="%s"/><w:lvlText w:val="%s"/><w:lvlJc w:val="left"/><w:pPr><w:ind w:left="%d" w:hanging="360"/></w:pPr></w:lvl>' % (
                    l, fmt, text, 720 * (l + 1))
            abstract = self.xml('<w:abstractNum %s w:abstractNumId="%d"><w:multiLevelType w:val="hybridMultilevel"/>%s</w:abstractNum>' % (
                self.ns(), aid, levels))
            first = nb.find("{%s}num" % self.W)
            if first is not None:
                first.addprevious(abstract)
            else:
                nb.append(abstract)
            if ordered:
                self.number = aid
            else:
                self.bullet = aid
        nid = 200 + len(nb.findall("{%s}num" % self.W))
        nb.append(self.xml('<w:num %s w:numId="%d"><w:abstractNumId w:val="%d"/><w:lvlOverride w:ilvl="0"><w:startOverride w:val="1"/></w:lvlOverride></w:num>' % (
            self.ns(), nid, aid)))
        return nid

    def b_list(self, ordered, items):
        nid = self.numbering(ordered)

        def emit(items, level):
            for text, children in items:
                p = self.d.add_paragraph(text, style="List Paragraph")
                p._p.get_or_add_pPr().append(self.xml('<w:numPr %s><w:ilvl w:val="%d"/><w:numId w:val="%d"/></w:numPr>' % (
                    self.ns(), min(level, 8), nid)))
                emit(children, level + 1)
        emit(items, 0)

    def b_table(self, data, opts):
        from docx.oxml.ns import qn
        rows, cols = len(data), len(data[0])
        tb = self.d.add_table(rows=rows, cols=cols)
        tb.style = "Table Grid"
        for r, c, rs, cs in opts["merges"]:
            tb.cell(r, c).merge(tb.cell(r + rs - 1, c + cs - 1))
        for r in range(rows):
            for c in range(cols):
                if (r, c) in opts["covered"]:
                    continue
                cell = tb.cell(r, c)
                cell.text = data[r][c]
                if r == 0 and opts["header"]:
                    for x in cell.paragraphs[0].runs:
                        x.font.bold = True
                    if opts["shade"]:
                        cell._tc.get_or_add_tcPr().append(self.xml('<w:shd %s w:val="clear" w:color="auto" w:fill="%s"/>' % (
                            self.ns(), opts["shade"])))
        if opts["header"]:
            tr = tb.rows[0]._tr
            tr.get_or_add_trPr().append(self.xml('<w:tblHeader %s/>' % self.ns()))

    def b_image(self, data, w, h, width_cm):
        from docx.shared import Cm
        self.d.add_picture(io.BytesIO(data), width=Cm(width_cm))

    def b_shape(self, kind, text, fill, w_cm, h_cm, wrap=None, rotation=0):
        from xml.sax.saxutils import escape
        prst = {"rect": "rect", "ellipse": "ellipse", "diamond": "diamond", "triangle": "triangle"}[kind]
        cx, cy = int(w_cm * 360000), int(h_cm * 360000)
        sid = self.ident()
        p = self.d.add_paragraph()
        p._p.append(self.xml(
            '<w:r %s xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing" '
            'xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" '
            'xmlns:wps="http://schemas.microsoft.com/office/word/2010/wordprocessingShape"><w:drawing>'
            '<wp:anchor distT="0" distB="0" distL="114300" distR="114300" simplePos="0" relativeHeight="%d" behindDoc="0" locked="0" layoutInCell="1" allowOverlap="1">'
            '<wp:simplePos x="0" y="0"/><wp:positionH relativeFrom="column"><wp:posOffset>0</wp:posOffset></wp:positionH>'
            '<wp:positionV relativeFrom="paragraph"><wp:posOffset>0</wp:posOffset></wp:positionV>'
            '<wp:extent cx="%d" cy="%d"/><wp:effectExtent l="0" t="0" r="0" b="0"/>%s'
            '<wp:docPr id="%d" name="Shape %d"/><wp:cNvGraphicFramePr/>'
            '<a:graphic><a:graphicData uri="http://schemas.microsoft.com/office/word/2010/wordprocessingShape"><wps:wsp><wps:cNvSpPr/>'
            '<wps:spPr><a:xfrm%s><a:off x="0" y="0"/><a:ext cx="%d" cy="%d"/></a:xfrm><a:prstGeom prst="%s"><a:avLst/></a:prstGeom>'
            '<a:solidFill><a:srgbClr val="%s"/></a:solidFill><a:ln w="12700"><a:solidFill><a:srgbClr val="000000"/></a:solidFill></a:ln></wps:spPr>'
            '<wps:txbx><w:txbxContent><w:p><w:pPr><w:jc w:val="center"/></w:pPr><w:r><w:t>%s</w:t></w:r></w:p></w:txbxContent></wps:txbx>'
            '<wps:bodyPr rot="0" vert="horz" anchor="ctr"/></wps:wsp></a:graphicData></a:graphic></wp:anchor></w:drawing></w:r>' % (
                self.ns(), sid, cx, cy, WRAPS[wrap][0] if wrap else '<wp:wrapTopAndBottom/>', sid, sid,
                ' rot="%d"' % (rotation * 60000) if rotation else "", cx, cy, prst, fill, escape(text))))

    def b_section(self, columns, blocks):
        from docx.enum.section import WD_SECTION
        self.d.add_section(WD_SECTION.CONTINUOUS)
        self.blocks(blocks)
        self.d.add_section(WD_SECTION.CONTINUOUS)
        sect = self.d.sections[-2]._sectPr
        self.columns(sect, columns)

    def b_toc(self):
        from xml.sax.saxutils import escape
        heads = [b for b in self.model.blocks if b[0] == "h"]
        self.d.add_paragraph("Contents", style="Title")
        p = self.d.add_paragraph()
        p._p.append(self.xml('<w:r %s><w:fldChar w:fldCharType="begin"/></w:r>' % self.ns()))
        p._p.append(self.xml('<w:r %s><w:instrText xml:space="preserve"> TOC \\o "1-3" \\h \\z \\u </w:instrText></w:r>' % self.ns()))
        p._p.append(self.xml('<w:r %s><w:fldChar w:fldCharType="separate"/></w:r>' % self.ns()))
        for k, (_, level, text) in enumerate(heads):
            if k:
                p._p.append(self.xml('<w:r %s><w:br/></w:r>' % self.ns()))
            p._p.append(self.xml('<w:r %s><w:t xml:space="preserve">%s%s</w:t></w:r>' % (self.ns(), "    " * (level - 1), escape(text))))
        p._p.append(self.xml('<w:r %s><w:fldChar w:fldCharType="end"/></w:r>' % self.ns()))

    def header_paragraph(self, part, text, page=False):
        p = part.paragraphs[0]
        p.text = text
        if page:
            p.add_run(" - ")
            self.run(p, {"kind": "field", "field": "page"})
            p.add_run(" / ")
            self.run(p, {"kind": "field", "field": "pages"})

    def headers(self):
        m = self.model
        if not (m.header or m.footer):
            return
        sec = self.d.sections[0]
        if m.header:
            self.header_paragraph(sec.header, m.header)
        if m.footer:
            self.header_paragraph(sec.footer, m.footer, True)
        if m.even_header:
            self.d.settings.odd_and_even_pages_header_footer = True
            self.header_paragraph(sec.even_page_header, m.even_header)
            self.header_paragraph(sec.even_page_footer, m.footer, True)
        if m.first_header:
            sec.different_first_page_header_footer = True
            self.header_paragraph(sec.first_page_header, m.first_header)

    def notes_parts(self):
        from docx.opc.constants import RELATIONSHIP_TYPE as RT
        from docx.opc.packuri import PackURI
        from docx.opc.part import Part
        from xml.sax.saxutils import escape
        for kind, notes in (("footnote", self.footnotes), ("endnote", self.endnotes)):
            if not notes:
                continue
            body = '<w:%s w:type="separator" w:id="-1"><w:p><w:r><w:separator/></w:r></w:p></w:%s>' % (kind, kind)
            body += '<w:%s w:type="continuationSeparator" w:id="0"><w:p><w:r><w:continuationSeparator/></w:r></w:p></w:%s>' % (kind, kind)
            for nid, text in notes:
                body += ('<w:%s w:id="%d"><w:p><w:r><w:rPr><w:vertAlign w:val="superscript"/></w:rPr><w:%sRef/></w:r>'
                         '<w:r><w:t xml:space="preserve"> %s</w:t></w:r></w:p></w:%s>') % (kind, nid, kind, escape(text), kind)
            xml = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:%ss %s>%s</w:%ss>' % (kind, self.ns(), body, kind)
            ct = "application/vnd.openxmlformats-officedocument.wordprocessingml.%ss+xml" % kind
            part = Part(PackURI("/word/%ss.xml" % kind), ct, xml.encode("utf-8"), self.d.part.package)
            self.d.part.relate_to(part, RT.FOOTNOTES if kind == "footnote" else RT.ENDNOTES)


LOEXT = "urn:org:documentfoundation:names:experimental:office:xmlns:loext:1.0"
OFFICE = "urn:oasis:names:tc:opendocument:xmlns:office:1.0"


class OdtWriter:
    def __init__(self, model):
        from odf.opendocument import OpenDocumentText
        self.model = model
        self.d = OpenDocumentText()
        self.auto = {}
        self.changes = []
        self.counter = 0
        self.body = []

    def name(self, prefix):
        self.counter += 1
        return "%s%d" % (prefix, self.counter)

    def write(self, path):
        from odf import dc, style as S, text as X
        from odf.office import ChangeInfo
        m = self.model
        if m.title:
            self.d.meta.addElement(dc.Title(text=m.title))
        if m.properties:
            from odf import meta as MT
            self.d.meta.addElement(dc.Subject(text=m.properties["subject"]))
            self.d.meta.addElement(MT.InitialCreator(text=m.properties["author"]))
            self.d.meta.addElement(dc.Creator(text=m.properties["author"]))
            for word in m.properties["keywords"].split(", "):
                self.d.meta.addElement(MT.Keyword(text=word))
        std = S.Style(name="Standard", family="paragraph", attributes={"class": "text"})
        self.d.styles.addElement(std)
        for level, size in [(1, "20pt"), (2, "16pt"), (3, "13pt")]:
            h = S.Style(name="Heading_20_%d" % level, displayname="Heading %d" % level, family="paragraph",
                        parentstylename="Standard", defaultoutlinelevel=str(level))
            h.addElement(S.TextProperties(fontsize=size, fontweight="bold"))
            h.addElement(S.ParagraphProperties(margintop="0.4cm", marginbottom="0.2cm"))
            self.d.styles.addElement(h)
        for s in m.styles:
            st = S.Style(name=s["name"].replace(" ", "_20_"), displayname=s["name"], family="paragraph", parentstylename="Standard")
            st.addElement(S.TextProperties(fontsize="%dpt" % s["size"], fontweight="bold" if s["bold"] else "normal",
                                           fontstyle="italic" if s["italic"] else "normal", color="#" + s["color"],
                                           fontfamily=s["font"]))
            st.addElement(S.ParagraphProperties(marginbottom="%dpt" % s["space"]))
            self.d.styles.addElement(st)
        self.page_styles()
        self.blocks(m.blocks, self.body)
        if self.changes or m.recording:
            tc = X.TrackedChanges()
            if m.recording is False:
                tc.setAttrNS(X.TEXTNS, "track-changes", "false")
            for cid, kind, author, txt in self.changes:
                region = X.ChangedRegion(check_grammar=False)
                region.setAttrNS(X.TEXTNS, "id", cid)
                region.setAttrNS("http://www.w3.org/XML/1998/namespace", "id", cid)
                el = X.Insertion() if kind == "ins" else X.Deletion()
                info = ChangeInfo()
                info.addElement(dc.Creator(text=author))
                info.addElement(dc.Date(text="2025-03-01T10:00:00"))
                el.addElement(info)
                if kind == "del":
                    el.addElement(X.P(text=txt))
                region.addElement(el)
                tc.addElement(region)
            self.d.text.addElement(tc)
        for el in self.body:
            self.d.text.addElement(el)
        self.settings()
        self.d.save(path)
        if m.macros:
            zip_add(path, macro_files(m.macros))

    def settings(self):
        from odf.config import ConfigItem, ConfigItemSet
        m = self.model
        items = []
        if m.protection:
            items.append(("PulseDocumentRestriction", "string", m.protection))
            items.append(("ProtectForm", "boolean", "true" if m.protection == "Forms" else "false"))
        if m.protect_marks:
            items += [("ProtectFields", "boolean", "true"), ("ProtectBookmarks", "boolean", "true")]
        if not items:
            return
        group = ConfigItemSet(name="ooo:configuration-settings")
        for name, kind, value in items:
            group.addElement(ConfigItem(name=name, type=kind, text=value))
        self.d.settings.addElement(group)

    def page_styles(self):
        from odf import style as S, text as X
        m = self.model
        pl = S.PageLayout(name="pm1")
        page = m.page if "orientation" in m.page else {
            "orientation": "Portrait", "width_cm": 21, "height_cm": 29.7, "columns": 1,
            "margins_cm": {"top": 2, "bottom": 2, "start": 2, "end": 2}}
        mg = page["margins_cm"]
        plp = S.PageLayoutProperties(pagewidth="%.2fcm" % page["width_cm"], pageheight="%.2fcm" % page["height_cm"],
                                     margintop="%.2fcm" % mg["top"], marginbottom="%.2fcm" % mg["bottom"],
                                     marginleft="%.2fcm" % mg["start"], marginright="%.2fcm" % mg["end"],
                                     printorientation=page["orientation"].lower())
        if page["columns"] > 1:
            cols = S.Columns(columncount=str(page["columns"]), columngap="0.75cm")
            for _ in range(page["columns"]):
                cols.addElement(S.Column(relwidth="1000*"))
            plp.addElement(cols)
        pl.addElement(plp)
        hs = S.HeaderStyle()
        hs.addElement(S.HeaderFooterProperties(minheight="0.6cm", marginbottom="0.3cm"))
        pl.addElement(hs)
        fs = S.FooterStyle()
        fs.addElement(S.HeaderFooterProperties(minheight="0.6cm", margintop="0.3cm"))
        pl.addElement(fs)
        self.d.automaticstyles.addElement(pl)
        mp = S.MasterPage(name="Standard", pagelayoutname=pl)
        if m.header:
            h = S.Header()
            h.addElement(X.P(text=m.header))
            mp.addElement(h)
            if m.even_header:
                hl = S.HeaderLeft()
                hl.addElement(X.P(text=m.even_header))
                mp.addElement(hl)
        if m.footer:
            f = S.Footer()
            p = X.P(text=m.footer + " - ")
            p.addElement(X.PageNumber(selectpage="current", text="1"))
            p.addText(" / ")
            p.addElement(X.PageCount(text="1"))
            f.addElement(p)
            mp.addElement(f)
        self.d.masterstyles.addElement(mp)
        if m.first_header:
            fp = S.MasterPage(name="First_20_Page", displayname="First Page", pagelayoutname=pl, nextstylename="Standard")
            h = S.Header()
            h.addElement(X.P(text=m.first_header))
            fp.addElement(h)
            self.d.masterstyles.addElement(fp)
            first = S.Style(name="PFirst", family="paragraph", parentstylename="Standard", masterpagename="First_20_Page")
            self.d.automaticstyles.addElement(first)
            self.first_style = first
        else:
            self.first_style = None

    def blocks(self, blocks, out):
        for b in blocks:
            getattr(self, "b_" + b[0])(out, *b[1:])

    def para_style(self, opts):
        from odf import style as S
        extra = tuple(opts.get(k) for k in ("space_before", "space_after", "indent_start", "first_line", "keep_next", "break_before", "line"))
        key = ("p", opts.get("style"), opts.get("align"), opts.get("rtl"), opts.get("break") or opts.get("break_before"), extra)
        if self.first_style is not None and not opts.get("style"):
            st, self.first_style = self.first_style, None
            return st
        if key not in self.auto:
            if not any(key[2:5]) and not any(v for v in extra if v is not None and v is not False):
                self.auto[key] = (opts.get("style") or "Standard").replace(" ", "_20_")
            else:
                st = S.Style(name=self.name("P"), family="paragraph",
                             parentstylename=(opts.get("style") or "Standard").replace(" ", "_20_"))
                pp = {}
                if opts.get("align"):
                    pp["textalign"] = {"right": "end", "center": "center", "justify": "justify"}[opts["align"]]
                if opts.get("rtl"):
                    pp["writingmode"] = "rl-tb"
                if opts.get("break") or opts.get("break_before"):
                    pp["breakbefore"] = "page"
                if "space_before" in opts:
                    pp.update(margintop="%dpt" % opts["space_before"], marginbottom="%dpt" % opts["space_after"],
                              marginleft="%dpt" % opts["indent_start"], textindent="%dpt" % opts["first_line"])
                    if opts["keep_next"]:
                        pp["keepwithnext"] = "always"
                    if opts["line"]:
                        pp["lineheight"] = "%d%%" % round(opts["line"] * 100)
                st.addElement(S.ParagraphProperties(**pp))
                self.d.automaticstyles.addElement(st)
                self.auto[key] = st
        return self.auto[key]

    def text_style(self, r):
        from odf import style as S
        key = tuple(sorted((k, v) for k, v in r.items() if k != "text"))
        if not key:
            return None
        if key not in self.auto:
            tp = {}
            if r.get("b"):
                tp["fontweight"] = "bold"
            if r.get("i"):
                tp["fontstyle"] = "italic"
            if r.get("u"):
                tp.update(textunderlinestyle="solid", textunderlinewidth="auto", textunderlinecolor="font-color")
            if r.get("s"):
                tp.update(textlinethroughstyle="solid", textlinethroughtype="single")
            if r.get("color"):
                tp["color"] = "#" + r["color"]
            if r.get("size"):
                tp["fontsize"] = "%dpt" % r["size"]
            if r.get("font"):
                tp["fontfamily"] = r["font"]
            if r.get("hl"):
                tp["backgroundcolor"] = "#" + HIGHLIGHT_RGB[r["hl"]]
            if r.get("pos"):
                tp["textposition"] = "super 58%" if r["pos"] == "sup" else "sub 58%"
            if r.get("caps"):
                tp["fontvariant"] = "small-caps"
            if r.get("dunder"):
                tp.update(textunderlinestyle="solid", textunderlinetype="double", textunderlinewidth="auto")
            if r.get("lang"):
                tp["language"], tp["country"] = r["lang"].split("-")
            st = S.Style(name=self.name("T"), family="text")
            props = S.TextProperties(**tp)
            if r.get("hidden"):
                from odf import text as X
                props.setAttrNS(X.TEXTNS, "display", "none")
            st.addElement(props)
            self.d.automaticstyles.addElement(st)
            self.auto[key] = st
        return self.auto[key]

    def b_h(self, out, level, text):
        from odf import text as X
        h = X.H(outlinelevel=str(level), stylename="Heading_20_%d" % level, text=text)
        out.append(h)

    def b_pagebreak(self, out):
        from odf import text as X
        self.pending_break = True

    def b_p(self, out, runs, opts):
        from odf import dc, text as X
        from odf.office import Annotation
        if getattr(self, "pending_break", False):
            opts = dict(opts, **{"break": True})
            self.pending_break = False
        p = X.P(stylename=self.para_style(opts))
        for r in runs:
            kind = r.get("kind")
            if kind in ("footnote", "endnote"):
                nid = self.name("ftn")
                note = X.Note(id=nid, noteclass=kind)
                note.addElement(X.NoteCitation(text=str(self.counter)))
                body = X.NoteBody()
                body.addElement(X.P(text=r["text"]))
                note.addElement(body)
                p.addElement(note)
            elif kind == "comment":
                parent = self.name("comment")
                a = Annotation()
                a.setAttrNS(OFFICE, "name", parent)
                if r.get("resolved"):
                    a.setAttrNS(LOEXT, "resolved", "true")
                a.addElement(dc.Creator(text=r["author"]))
                a.addElement(dc.Date(text="2025-04-01T09:30:00"))
                a.addElement(X.P(text=r["text"]))
                p.addElement(a)
                for author, text in r.get("replies", []):
                    reply = Annotation()
                    reply.setAttrNS(OFFICE, "name", self.name("comment"))
                    reply.setAttrNS(LOEXT, "parent-name", parent)
                    reply.addElement(dc.Creator(text=author))
                    reply.addElement(dc.Date(text="2025-04-02T09:30:00"))
                    reply.addElement(X.P(text=text))
                    p.addElement(reply, check_grammar=False)
                p.addText(r["anchor"])
            elif kind in ("ins", "del"):
                cid = self.name("ct")
                self.changes.append((cid, kind, r["author"], r["text"]))
                if kind == "ins":
                    p.addElement(X.ChangeStart(changeid=cid))
                    p.addText(r["text"])
                    p.addElement(X.ChangeEnd(changeid=cid))
                else:
                    p.addElement(X.Change(changeid=cid))
            elif kind == "link":
                p.addElement(X.A(href=r["target"], type="simple", text=r["text"]))
            elif kind == "bookmark":
                p.addElement(X.BookmarkStart(name=r["name"]))
                p.addText(r["text"])
                p.addElement(X.BookmarkEnd(name=r["name"]))
            elif kind == "control":
                p.addElement(self.control(r), check_grammar=False)
            elif kind == "field":
                f = r["field"]
                if f == "page":
                    p.addElement(X.PageNumber(selectpage="current", text="1"))
                elif f == "pages":
                    p.addElement(X.PageCount(text="1"))
                elif f == "date":
                    today = datetime.date(2025, 1, 1)
                    p.addElement(X.Date(datevalue=today.isoformat(), text=today.isoformat()))
                else:
                    p.addElement(X.Title(text=self.model.title or ""))
            else:
                st = self.text_style(r)
                if st is None:
                    p.addText(r["text"])
                else:
                    p.addElement(X.Span(stylename=st, text=r["text"]))
        out.append(p)

    def control(self, r):
        from odf.element import Element
        ns = "urn:org:documentfoundation:names:experimental:office:xmlns:loext:1.0"
        el = Element(qname=(ns, "content-control"), check_grammar=False)
        el.setAttrNS(ns, "alias", r["title"])
        el.setAttrNS(ns, "tag", r["tag"])
        if r["control"] == "CheckBox":
            el.setAttrNS(ns, "checkbox", "true")
            el.setAttrNS(ns, "checked", "false")
            el.setAttrNS(ns, "checked-state", "\u2612")
            el.setAttrNS(ns, "unchecked-state", "\u2610")
            el.addText("\u2610", check_grammar=False)
            return el
        if r["control"] == "DropDownList":
            el.setAttrNS(ns, "dropdown", "true")
            for item in r["items"]:
                li = Element(qname=(ns, "list-item"), check_grammar=False)
                li.setAttrNS(ns, "display-text", item)
                li.setAttrNS(ns, "value", item)
                el.addElement(li, check_grammar=False)
        else:
            el.setAttrNS(ns, "plain-text", "true")
        el.addText(r["text"], check_grammar=False)
        return el

    def list_style(self, ordered):
        from odf import style as S, text as X
        key = ("list", ordered)
        if key not in self.auto:
            ls = X.ListStyle(name=self.name("L"))
            for l in range(10):
                if ordered:
                    lv = X.ListLevelStyleNumber(level=str(l + 1), numsuffix=".", numformat=["1", "a", "i"][l % 3])
                else:
                    lv = X.ListLevelStyleBullet(level=str(l + 1), bulletchar=["•", "◦", "▪"][l % 3])
                lv.addElement(S.ListLevelProperties(spacebefore="%.2fcm" % (0.6 * (l + 1)), minlabelwidth="0.6cm"))
                ls.addElement(lv)
            self.d.automaticstyles.addElement(ls)
            self.auto[key] = ls
        return self.auto[key]

    def b_list(self, out, ordered, items):
        from odf import text as X

        def emit(items, top):
            lst = X.List(stylename=self.list_style(ordered)) if top else X.List()
            for text, children in items:
                li = X.ListItem()
                li.addElement(X.P(stylename="Standard", text=text))
                if children:
                    li.addElement(emit(children, False))
                lst.addElement(li)
            return lst
        out.append(emit(items, True))

    def b_table(self, out, data, opts):
        from odf import style as S, table as T, text as X
        rows, cols = len(data), len(data[0])
        cs = S.Style(name=self.name("C"), family="table-cell")
        cs.addElement(S.TableCellProperties(border="0.5pt solid #000000", padding="0.1cm"))
        self.d.automaticstyles.addElement(cs)
        hs = S.Style(name=self.name("C"), family="table-cell")
        props = {"border": "0.5pt solid #000000", "padding": "0.1cm"}
        if opts["shade"]:
            props["backgroundcolor"] = "#" + opts["shade"]
        hs.addElement(S.TableCellProperties(**props))
        self.d.automaticstyles.addElement(hs)
        bold = self.text_style({"text": "", "b": True})
        t = T.Table(name=self.name("Table"))
        t.addElement(T.TableColumn(numbercolumnsrepeated=str(cols)))
        spans = {(r, c): (rs, cs_) for r, c, rs, cs_ in opts["merges"]}
        for r in range(rows):
            tr = T.TableRow()
            for c in range(cols):
                if (r, c) in opts["covered"]:
                    tr.addElement(T.CoveredTableCell())
                    continue
                attrs = {"stylename": hs if r == 0 and opts["header"] else cs, "valuetype": "string"}
                if (r, c) in spans:
                    attrs["numberrowsspanned"] = str(spans[(r, c)][0])
                    attrs["numbercolumnsspanned"] = str(spans[(r, c)][1])
                cell = T.TableCell(**attrs)
                p = X.P()
                if r == 0 and opts["header"]:
                    p.addElement(X.Span(stylename=bold, text=data[r][c]))
                else:
                    p.addText(data[r][c])
                cell.addElement(p)
                tr.addElement(cell)
            if r == 0 and opts["header"]:
                hr = T.TableHeaderRows()
                hr.addElement(tr)
                t.addElement(hr)
            else:
                t.addElement(tr)
        out.append(t)

    def b_image(self, out, data, w, h, width_cm):
        from odf import draw as D, text as X
        href = self.d.addPictureFromString(data, "image/png")
        p = X.P(stylename="Standard")
        fr = D.Frame(width="%.2fcm" % width_cm, height="%.2fcm" % (width_cm * h / w), anchortype="as-char", name=self.name("Image"))
        fr.addElement(D.Image(href=href))
        p.addElement(fr)
        out.append(p)

    def b_shape(self, out, kind, text, fill, w_cm, h_cm, wrap=None, rotation=0):
        import math
        from odf import draw as D, style as S, text as X
        gs = S.Style(name=self.name("gr"), family="graphic")
        gs.addElement(S.GraphicProperties(fill="solid", fillcolor="#" + fill, stroke="solid", strokecolor="#000000",
                                          wrap=WRAPS[wrap][1] if wrap else "none", verticalpos="top", verticalrel="paragraph",
                                          horizontalpos="center", horizontalrel="paragraph"))
        self.d.automaticstyles.addElement(gs)
        p = X.P(stylename="Standard")
        extra = {}
        if rotation:
            a = math.radians(rotation)
            ox = w_cm / 2 - (w_cm / 2 * math.cos(a) - h_cm / 2 * math.sin(a))
            oy = h_cm / 2 - (w_cm / 2 * math.sin(a) + h_cm / 2 * math.cos(a))
            extra["transform"] = "rotate (%.6f) translate (%.3fcm %.3fcm)" % (-a, ox, oy)
        sh = D.CustomShape(stylename=gs, width="%.2fcm" % w_cm, height="%.2fcm" % h_cm, anchortype="paragraph",
                           name=self.name("Shape"), **extra)
        sh.addElement(X.P(text=text))
        gtype, path = SHAPES[kind]
        sh.addElement(D.EnhancedGeometry(type=gtype, viewbox="0 0 21600 21600", enhancedpath=path))
        p.addElement(sh)
        out.append(p)
        spacer = X.P(stylename="Standard")
        out.append(spacer)

    def b_section(self, out, columns, blocks):
        from odf import style as S, text as X
        st = S.Style(name=self.name("Sect"), family="section")
        sp = S.SectionProperties()
        cols = S.Columns(columncount=str(columns), columngap="0.5cm")
        for _ in range(columns):
            cols.addElement(S.Column(relwidth="1000*"))
        sp.addElement(cols)
        st.addElement(sp)
        self.d.automaticstyles.addElement(st)
        sec = X.Section(name=self.name("Section"), stylename=st)
        inner = []
        self.blocks(blocks, inner)
        for el in inner:
            sec.addElement(el)
        out.append(sec)

    def b_toc(self, out):
        from odf import text as X
        toc = X.TableOfContent(name="Table of Contents1", protected="true")
        toc.addElement(X.TableOfContentSource(outlinelevel="3"))
        body = X.IndexBody()
        title = X.IndexTitle(name="Table of Contents1_Head")
        title.addElement(X.P(text="Contents"))
        body.addElement(title)
        for b in self.model.blocks:
            if b[0] == "h":
                body.addElement(X.P(text="    " * (b[1] - 1) + b[2]))
        toc.addElement(body)
        out.append(toc)


def render(model, fmt, path):
    (DocxWriter if fmt == "docx" else OdtWriter)(model).write(path)


def counts(model):
    c = {"tables": 0, "images": 0, "shapes": 0, "notes": 0, "comments": 0, "tracked_changes": 0}

    def walk(blocks):
        for b in blocks:
            if b[0] == "table":
                c["tables"] += 1
            elif b[0] == "image":
                c["images"] += 1
            elif b[0] == "shape":
                c["shapes"] += 1
            elif b[0] == "section":
                walk(b[2])
            elif b[0] == "p":
                for r in b[1]:
                    k = r.get("kind")
                    if k in ("footnote", "endnote"):
                        c["notes"] += 1
                    elif k == "comment":
                        c["comments"] += 1
                    elif k in ("ins", "del"):
                        c["tracked_changes"] += 1
    walk(model.blocks)
    return c


ODT_ONLY_PROBES = ("folio.macro.", "folio.tools.protect")


def generate(ctx):
    t = TextSource(ctx.rng)
    model, notes = BUILDERS[ctx.category](ctx.rng, t, ctx.index)
    if model.protect_marks:
        model.probe("folio.tools.protectFields", "folio_doc_DocumentInfo", "protectedFields", True, what="protected fields")
        model.probe("folio.tools.protectBookmarks", "folio_doc_DocumentInfo", "protectedBookmarks", True, what="protected bookmarks")
    render(model, ctx.format, ctx.path)
    if ctx.format == "docx" and (model.macros or model.protect_marks):
        notes += " DOCX carries neither the generated macro modules nor field and bookmark protection (declared losses): only the ODT copy checks them."
    return Result(model_expect(model, ctx.format), notes)


DETAIL_LIMIT = 60


def model_expect(model, fmt="odt"):
    c = counts(model)
    details = {key: values[:DETAIL_LIMIT] for key, values in model.details.items()}
    probes = [p for p in model.probes if fmt == "odt" or not p["id"].startswith(ODT_ONLY_PROBES)]
    return expect(texts=model.texts[:40], tables=c["tables"], images=c["images"], shapes=c["shapes"], notes=c["notes"],
                  comments=c["comments"], tracked_changes=c["tracked_changes"], page_setup=model.page,
                  properties=model.properties, probes=probes or None,
                  scripts=len(model.macros) if model.macros and fmt == "odt" else None, **details)
