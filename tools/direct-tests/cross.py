import deck as decks
import folio
import ledger
from common import EXOTIC, Result, TextSource, png

TEXT_EDGES = ["empty", "huge-text", "unicode-rtl-cjk", "nested-lists", "long-words"]
SHEET_EDGES = ["empty", "many-sheets", "long-names", "unicode", "big-strings", "errors"]
SLIDE_EDGES = ["empty", "many-slides", "unicode-rtl-cjk", "huge-text", "nested-bullets", "many-shapes"]


def text_edge(rng, t, kind):
    doc = folio.Doc()
    if kind == "huge-text":
        for _ in range(rng.randint(800, 2000)):
            doc.add(("p", [folio.run(t.paragraph())], {}))
        for k in range(0, 5):
            doc.blocks.insert(rng.randrange(len(doc.blocks)), folio.plain(t, doc))
    elif kind == "unicode-rtl-cjk":
        for lang in list(EXOTIC) * rng.randint(1, 3):
            txt = t.exotic(lang, rng.randint(4, 12))
            doc.texts.append(txt)
            doc.add(("p", [folio.run(txt)], {"rtl": lang in ("ar", "he"), "align": "right" if lang in ("ar", "he") else None}))
        doc.add(("p", [folio.run("Mixed: abc " + t.exotic("he", 3) + " 123 " + t.exotic("ar", 3) + " def")], {}))
        doc.add(("p", [folio.run("é ä नमस्ते \U0001F468‍\U0001F469‍\U0001F467 ⁦isolate⁩")], {}))
    elif kind == "nested-lists":
        def chain(depth):
            txt = t.unique(2)
            doc.texts.append(txt)
            return [(txt, chain(depth + 1) if depth < 8 else [])] + [(t.phrase(2), []) for _ in range(rng.randint(0, 2))]
        for _ in range(rng.randint(1, 3)):
            doc.add(("list", rng.random() < 0.5, chain(0)))
    elif kind == "long-words":
        word = "".join(rng.choice("abcdefghijklmnopqrstuvwxyz") for _ in range(rng.randint(500, 3000)))
        doc.texts.append(word[:40])
        doc.add(("p", [folio.run(word)], {}))
        doc.add(("table", [[word[:200]]], {"header": False, "merges": [], "covered": set(), "shade": None}))
    return doc


def sheet_edge(rng, t, kind):
    book = ledger.Book()
    if kind == "empty":
        book.sheet("Sheet1")
    elif kind == "many-sheets":
        for k in range(rng.randint(60, 200)):
            s = book.sheet("S%03d %s" % (k, t.words(1)[0])[:31])
            s.set(0, 0, k)
        last = book.sheets[-1].name
        book.sheets[0].set(1, 0, ledger.Formula("=%s!A1+1" % ledger.quote(last), float(len(book.sheets))))
    elif kind == "long-names":
        names = set()
        for k in range(rng.randint(3, 10)):
            name = (t.phrase(10) if k % 2 else t.exotic(None, 10))[:31].strip()
            name = "".join(ch for ch in name if ch not in "[]:*?/\\'")
            if name.lower() in names:
                continue
            names.add(name.lower())
            s = book.sheet(name)
            s.set(0, 0, len(name))
    elif kind == "unicode":
        s = book.sheet(t.exotic("ja", 2))
        for r, lang in enumerate(list(EXOTIC) * 3):
            s.set(r, 0, t.exotic(lang, rng.randint(2, 8)))
            s.set(r, 1, ledger.Formula("=LEN(A%d)" % (r + 1), float(len(s.cells[(r, 0)].encode("utf-16-le")) // 2)))
    elif kind == "big-strings":
        s = book.sheet("Big")
        for r in range(rng.randint(3, 10)):
            n = rng.choice([1000, 5000, 32767])
            s.set(r, 0, (t.paragraph() * 400)[:n])
            s.set(r, 1, ledger.Formula("=LEN(A%d)" % (r + 1), float(len(s.cells[(r, 0)]))))
    else:
        s = book.sheet("Errors")
        cases = [("=1/0", "#DIV/0!"), ("=NA()", "#N/A"), ("=SQRT(-1)", "#NUM!"), ("=\"a\"+1", "#VALUE!"),
                 ("=ISERROR(1/0)", True), ("=IFERROR(NA(),\"ok\")", "ok"), ("=ERROR.TYPE(1/0)", 2.0)]
        for r, (f, v) in enumerate(cases):
            s.set(r, 0, f[1:])
            s.set(r, 1, ledger.Formula(f, v, check=not str(v).startswith("#")))
    return book


def slide_edge(rng, t, kind):
    deck = decks.Deck()
    if kind == "many-slides":
        for _ in range(rng.randint(80, 200)):
            deck.slides.append(decks.titled(rng, t, deck, 1))
            deck.slides[-1].bullets = [(t.phrase(3), 0)]
        deck.texts = deck.texts[:40]
    elif kind == "unicode-rtl-cjk":
        for lang in EXOTIC:
            s = decks.Slide(1)
            s.title = t.exotic(lang, 3)
            s.bullets = [(t.exotic(lang, rng.randint(3, 9)), 0) for _ in range(3)]
            deck.texts.append(s.title)
            deck.slides.append(s)
    elif kind == "huge-text":
        s = decks.titled(rng, t, deck, 1)
        s.bullets = [(t.paragraph(), rng.randint(0, 2)) for _ in range(rng.randint(40, 120))]
        deck.slides.append(s)
    elif kind == "nested-bullets":
        s = decks.titled(rng, t, deck, 1)
        for level in list(range(9)) + list(range(8, -1, -1)):
            txt = t.unique(2)
            deck.texts.append(txt)
            s.bullets.append((txt, min(level, 8)))
        deck.slides.append(s)
    elif kind == "many-shapes":
        s = decks.titled(rng, t, deck, 5)
        s.shapes = decks.random_shapes(rng, t, deck, rng.randint(80, 200))
        deck.slides.append(s)
    return deck


def embedded(ctx, t):
    rng, fmt = ctx.rng, ctx.format
    if fmt in ("odt", "docx"):
        doc = folio.Doc()
        for _ in range(rng.randint(3, 6)):
            doc.add(folio.plain(t, doc))
            choice = rng.choice(["table", "image", "shape"])
            if choice == "table":
                doc.add(folio.table_block(rng, t, doc))
            elif choice == "image":
                data, w, h = png(rng)
                doc.add(("image", data, w, h, rng.uniform(4, 12)))
            else:
                txt = t.unique(2)
                doc.texts.append(txt)
                doc.add(("shape", rng.choice(list(folio.SHAPES)), txt, folio.color(rng), 5, 2.5))
        folio.render(doc, fmt, ctx.path)
        return Result(folio.model_expect(doc), "Tables, images and shapes in a text document. Embedded charts and "
                      "spreadsheet objects in text documents cannot be produced by the libraries.")
    if fmt in ("xlsx", "ods"):
        book, notes = ledger.build_charts(rng, t, ctx.index)
        images = []
        for s in book.sheets:
            images.append((s.name, png(rng)[0]))
        if fmt == "xlsx":
            path = ctx.path
        else:
            path = ctx.staging("xlsx")
        ledger.write_xlsx(book, path)
        add_xlsx_images(path, images)
        e = ledger.expect(sheets=[s.name for s in book.sheets], cells=book.expected_cells(),
                          charts=[{"where": c["sheet"].name, "type": c["type"], "series": c["series"]} for c in book.charts],
                          images=len(images))
        return Result(e, "Charts and images placed on sheets. " + notes, "python" if fmt == "xlsx" else "converted",
                      None if fmt == "xlsx" else path)
    deck = decks.Deck()
    for k in range(rng.randint(2, 5)):
        s = decks.titled(rng, t, deck, 5)
        kind = rng.choice(["chart", "table", "image"])
        if kind == "chart":
            cats = [t.words(1)[0] for _ in range(rng.randint(3, 6))]
            s.chart = {"type": decks.CHARTS[(ctx.index + k) % len(decks.CHARTS)], "categories": cats,
                       "series": [("S%d" % n, [rng.randint(1, 99) for _ in cats]) for n in range(1 if k % 3 == 0 else 2)]}
            if s.chart["type"] == "pie":
                s.chart["series"] = s.chart["series"][:1]
        elif kind == "table":
            s.table = [[t.phrase(1) for _ in range(3)] for _ in range(4)]
        else:
            data, w, h = png(rng)
            s.images.append((data, 2, 3, 8, 8 * h / w))
        deck.slides.append(s)
    deck.layouts_checked = deck.sections_checked = fmt == "pptx"
    if fmt == "pptx":
        decks.write_pptx(deck, ctx.path)
        return Result(decks.deck_expect(deck), "Charts with embedded workbooks, tables and images on slides.")
    source = ctx.staging("pptx")
    decks.write_pptx(deck, source)
    return Result(decks.deck_expect(deck), "Charts, tables and images on slides.", "converted", source)


def add_xlsx_images(path, images):
    import io
    import openpyxl
    from openpyxl.drawing.image import Image
    wb = openpyxl.load_workbook(path)
    for name, data in images:
        img = Image(io.BytesIO(data))
        wb[name].add_image(img, "H20")
    wb.save(path)


def generate(ctx):
    t = TextSource(ctx.rng)
    if ctx.category == "embedded-objects":
        return embedded(ctx, t)
    fmt = ctx.format
    if fmt in ("odt", "docx"):
        kind = TEXT_EDGES[ctx.index % len(TEXT_EDGES)]
        doc = text_edge(ctx.rng, t, kind)
        folio.render(doc, fmt, ctx.path)
        return Result(folio.model_expect(doc), "Edge case: " + kind)
    if fmt in ("ods", "xlsx"):
        kind = SHEET_EDGES[ctx.index % len(SHEET_EDGES)]
        book = sheet_edge(ctx.rng, t, kind)
        (ledger.write_xlsx if fmt == "xlsx" else ledger.write_ods)(book, ctx.path)
        e = ledger.expect(sheets=[s.name for s in book.sheets], cells=book.expected_cells())
        return Result(e, "Edge case: " + kind)
    kind = SLIDE_EDGES[ctx.index % len(SLIDE_EDGES)]
    deck = slide_edge(ctx.rng, t, kind)
    deck.layouts_checked = deck.sections_checked = fmt == "pptx"
    (decks.write_pptx if fmt == "pptx" else decks.write_odp)(deck, ctx.path)
    return Result(decks.deck_expect(deck), "Edge case: " + kind)
