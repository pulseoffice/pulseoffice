import datetime
import io
import random
import re
import zipfile

WORDS = {
    "en": "office report quarter budget growth market river mountain silver window garden morning planet signal "
          "harbor engine forest letter meeting summary journey balance history pattern lantern compass meadow "
          "thunder velvet crystal orbit archive canvas bridge harvest whisper anchor beacon".split(),
    "it": "ufficio relazione trimestre bilancio crescita mercato fiume montagna argento finestra giardino mattina "
          "pianeta segnale porto motore foresta lettera riunione sintesi viaggio equilibrio storia città perché "
          "caffè università qualità libertà".split(),
    "de": "Bericht Quartal Wachstum Markt Fluss Berg Silber Fenster Garten Morgen Planet Signal Hafen Motor Wald "
          "Brief Sitzung Übersicht Reise Gleichgewicht Geschichte Brücke Ernte Flüstern Anker Stärke Tür schön "
          "Müller Bäckerei".split(),
    "fr": "bureau rapport trimestre budget croissance marché rivière montagne argent fenêtre jardin matin planète "
          "signal port moteur forêt lettre réunion résumé voyage équilibre histoire été élève garçon naïve "
          "château".split(),
    "es": "oficina informe trimestre presupuesto crecimiento mercado río montaña plata ventana jardín mañana planeta "
          "señal puerto motor bosque carta reunión resumen viaje equilibrio historia niño corazón canción "
          "árbol".split(),
    "pl": "biuro raport kwartał budżet wzrost rynek rzeka góra srebro okno ogród poranek planeta sygnał port "
          "silnik las list spotkanie podróż równowaga historia źródło żółw łódź".split(),
}

EXOTIC = {
    "ar": "مرحبا بالعالم تقرير السوق نهر جبل حديقة صباح رسالة اجتماع ملخص رحلة تاريخ".split(),
    "he": "שלום עולם דוח שוק נהר הר גן בוקר מכתב פגישה סיכום מסע היסטוריה".split(),
    "zh": "你好 世界 报告 市场 河流 山脉 花园 早晨 信件 会议 摘要 旅程 历史 办公室".split(),
    "ja": "こんにちは 世界 報告 市場 川 山 庭 朝 手紙 会議 要約 旅 歴史 事務所".split(),
    "ru": "привет мир отчёт рынок река гора сад утро письмо встреча итог путешествие история".split(),
    "el": "γεια κόσμος αναφορά αγορά ποτάμι βουνό κήπος πρωί γράμμα συνάντηση".split(),
    "emoji": "🙂 🚀 🌍 📈 ✨ 🎉 🧪 📄 🔢 🎨".split(),
}

LANGS = list(WORDS)


class TextSource:
    def __init__(self, rng):
        self.rng = rng
        self.used = set()

    def words(self, n, lang=None):
        lang = lang or self.rng.choice(LANGS)
        pool = WORDS.get(lang) or EXOTIC[lang]
        return [self.rng.choice(pool) for _ in range(n)]

    def phrase(self, n=None, lang=None):
        n = n or self.rng.randint(2, 5)
        return " ".join(self.words(n, lang))

    def unique(self, n=3, lang=None):
        while True:
            text = self.phrase(n, lang) + " " + str(self.rng.randint(100, 99999))
            if text not in self.used:
                self.used.add(text)
                return text

    def sentence(self, lang=None):
        w = self.words(self.rng.randint(5, 14), lang)
        w[0] = w[0][:1].upper() + w[0][1:]
        return " ".join(w) + self.rng.choice([".", ".", ".", "!", "?", ";"])

    def paragraph(self, lang=None):
        lang = lang or self.rng.choice(LANGS)
        return " ".join(self.sentence(lang) for _ in range(self.rng.randint(2, 6)))

    def title(self, lang=None):
        return " ".join(w[:1].upper() + w[1:] for w in self.words(self.rng.randint(2, 4), lang))

    def exotic(self, lang=None, n=6):
        lang = lang or self.rng.choice(list(EXOTIC))
        return " ".join(self.rng.choice(EXOTIC[lang]) for _ in range(n))


def color(rng):
    return "%02X%02X%02X" % (rng.randint(0, 220), rng.randint(0, 220), rng.randint(0, 220))


def png(rng, width=None, height=None):
    from PIL import Image, ImageDraw
    width = width or rng.randint(160, 520)
    height = height or rng.randint(120, 400)
    img = Image.new("RGB", (width, height), tuple(rng.randint(180, 255) for _ in range(3)))
    draw = ImageDraw.Draw(img)
    for _ in range(rng.randint(4, 18)):
        x0, y0 = rng.randint(0, width - 10), rng.randint(0, height - 10)
        x1, y1 = rng.randint(x0 + 5, width), rng.randint(y0 + 5, height)
        fill = tuple(rng.randint(0, 255) for _ in range(3))
        rng.choice([draw.rectangle, draw.ellipse])([x0, y0, x1, y1], fill=fill)
    buf = io.BytesIO()
    img.save(buf, "PNG")
    return buf.getvalue(), width, height


DETAIL_KEYS = {
    "runs", "paragraphs", "table_details", "object_details", "comment_details", "note_details", "change_details",
    "fields", "hyperlinks", "bookmarks", "content_controls", "text_sections", "page_setup", "styles", "properties",
    "slide_details", "shape_details", "transition_details", "animation_details", "slide_sections", "show",
    "paragraph_details",
}


def expect(**values):
    base = {
        "pages": None, "sheets": None, "slides": None, "texts": [], "cells": [], "charts": [],
        "shapes": None, "images": None, "tables": None, "comments": None, "notes": None,
        "tracked_changes": None, "conditional_formats": None, "validations": None, "named_ranges": None,
        "transitions": None, "animations": None, "scripts": None, "probes": None,
    }
    for key, value in values.items():
        if key not in base and key not in DETAIL_KEYS:
            raise KeyError(key)
        if key in DETAIL_KEYS and not value:
            continue
        base[key] = value
    return base


def cell_expect(sheet, ref, value, formula=None, tolerance=None):
    if isinstance(value, float) and tolerance is None and formula is not None:
        tolerance = max(1e-9, abs(value) * 1e-9)
    return {"sheet": sheet, "ref": ref, "formula": formula, "value": value, "tolerance": tolerance}


def col_letter(index):
    letters = ""
    index += 1
    while index:
        index, rem = divmod(index - 1, 26)
        letters = chr(65 + rem) + letters
    return letters


def ref(col, row):
    return "%s%d" % (col_letter(col), row + 1)


EXCEL_EPOCH = datetime.date(1899, 12, 30)


def serial(date):
    return (date - EXCEL_EPOCH).days


_TOKEN = re.compile(
    r'"(?:[^"]|"")*"'
    r"|(?P<sheet>'(?:[^']|'')+'|[A-Za-z_][A-Za-z0-9_]*)!(?P<sref>\$?[A-Z]{1,3}\$?\d+(?::\$?[A-Z]{1,3}\$?\d+)?)"
    r"|(?<![A-Za-z0-9_.$])(?P<ref>\$?[A-Z]{1,3}\$?\d+(?::\$?[A-Z]{1,3}\$?\d+)?)(?![A-Za-z0-9_(])"
    r"|(?P<comma>,)"
)


def to_openformula(formula):
    body = formula[1:] if formula.startswith("=") else formula

    def sub(m):
        if m.group("sheet"):
            sheet = m.group("sheet")
            if not sheet.startswith("'"):
                sheet = "'" + sheet + "'" if not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", sheet) else sheet
            parts = m.group("sref").split(":")
            if len(parts) == 1:
                return "[$%s.%s]" % (sheet, parts[0])
            return "[$%s.%s:.%s]" % (sheet, parts[0], parts[1])
        if m.group("ref"):
            parts = m.group("ref").split(":")
            if len(parts) == 1:
                return "[.%s]" % parts[0]
            return "[.%s:.%s]" % (parts[0], parts[1])
        if m.group("comma"):
            return ";"
        return m.group(0)

    return "of:=" + _TOKEN.sub(sub, body)


def zip_add(path, files):
    with zipfile.ZipFile(path) as src:
        items = [(info, src.read(info.filename)) for info in src.infolist()]
    entries = "".join(
        '<manifest:file-entry manifest:full-path="%s" manifest:media-type="%s"/>' % (name, media)
        for name, (_, media) in files.items())
    with zipfile.ZipFile(path, "w") as dst:
        for info, data in items:
            if info.filename == "META-INF/manifest.xml":
                data = data.decode("utf-8").replace("</manifest:manifest>", entries + "</manifest:manifest>").encode()
            compress = zipfile.ZIP_STORED if info.filename == "mimetype" else zipfile.ZIP_DEFLATED
            dst.writestr(info.filename, data, compress_type=compress)
        for name, (data, _) in files.items():
            dst.writestr(name, data, compress_type=zipfile.ZIP_DEFLATED)


def zip_replace(path, name, transform):
    with zipfile.ZipFile(path) as src:
        items = [(info, src.read(info.filename)) for info in src.infolist()]
    with zipfile.ZipFile(path, "w") as dst:
        for info, data in items:
            if info.filename == name:
                data = transform(data.decode("utf-8")).encode("utf-8")
            compress = zipfile.ZIP_STORED if info.filename == "mimetype" else zipfile.ZIP_DEFLATED
            dst.writestr(info.filename, data, compress_type=compress)


class Result:
    def __init__(self, expect, notes, producer="python", source=None):
        self.expect = expect
        self.notes = notes
        self.producer = producer
        self.source = source


MACRO_TEMPLATES = {"JavaScript": ("js", "function {name}() {{\n  return {value};\n}}\n"),
                   "Python": ("py", "def {name}():\n    return {value}\n")}


def macro_files(macros):
    folder = "Scripts/pulseoffice/"
    files, modules = {}, ""
    for name, language, value in macros:
        extension, template = MACRO_TEMPLATES[language]
        path = "%s%s.%s" % (folder, name, extension)
        files[path] = (template.format(name=name, value=value).encode("utf-8"), "text/plain")
        modules += '<script:module script:name="%s" script:language="%s" xlink:href="%s"/>' % (name, language, path)
    files[folder + "index.xml"] = (('<?xml version="1.0" encoding="UTF-8"?><script:module-index '
                                    'xmlns:script="urn:oasis:names:tc:opendocument:xmlns:script:1.0" '
                                    'xmlns:xlink="http://www.w3.org/1999/xlink">%s</script:module-index>' % modules).encode("utf-8"), "text/xml")
    return files
