import io
import math
from xml.sax.saxutils import escape

from common import Result, TextSource, color, expect, macro_files, png, zip_add, zip_replace

GEOMETRY = {
    "rect": ("RECTANGLE", "rectangle", "M 0 0 L 21600 0 21600 21600 0 21600 Z N"),
    "ellipse": ("OVAL", "ellipse", "U 10800 10800 10800 10800 0 360 Z N"),
    "diamond": ("DIAMOND", "diamond", "M 10800 0 L 21600 10800 10800 21600 0 10800 Z N"),
    "triangle": ("ISOSCELES_TRIANGLE", "isosceles-triangle", "M 10800 0 L 21600 21600 0 21600 Z N"),
    "arrow": ("RIGHT_ARROW", "right-arrow", "M 0 5400 L 16200 5400 16200 0 21600 10800 16200 21600 16200 16200 0 16200 Z N"),
}

TRANSITIONS = {
    "fade": ('<p:fade/>', "fade", "crossfade"),
    "push": ('<p:push dir="l"/>', "pushWipe", "fromRight"),
    "wipe": ('<p:wipe dir="r"/>', "barWipe", "leftToRight"),
    "cover": ('<p:cover dir="l"/>', "slideWipe", "fromRight"),
    "split": ('<p:split orient="vert" dir="out"/>', "barnDoorWipe", "vertical"),
    "dissolve": ('<p:dissolve/>', "dissolve", None),
    "circle": ('<p:circle/>', "ellipseWipe", "circle"),
    "checker": ('<p:checker dir="horz"/>', "checkerBoardWipe", "across"),
    "blinds": ('<p:blinds dir="vert"/>', "blindsWipe", "vertical"),
    "randomBar": ('<p:randomBar dir="horz"/>', "randomBarWipe", "horizontal"),
}

EFFECTS = {
    "appear": (1, "entr", 0, None, "ooo-entrance-appear", None),
    "fade": (10, "entr", 0, "fade", "ooo-entrance-fade-in", ("fade", "crossfade")),
    "wipe": (22, "entr", 4, "wipe(down)", "ooo-entrance-wipe", ("barWipe", "topToBottom")),
    "dissolve": (9, "entr", 0, "dissolve", "ooo-entrance-dissolve-in", ("dissolve", None)),
    "fade-out": (10, "exit", 0, "fade", "ooo-exit-fade-out", ("fade", "crossfade")),
    "spin": (8, "emph", 0, None, "ooo-emphasis-spin", None),
    "path-down": (42, "path", 0, None, "ooo-motionpath-down", None),
}
CATEGORIES = {"entr": "Entrance", "exit": "Exit", "emph": "Emphasis", "path": "MotionPath"}
ODP_CLASSES = {"entr": "entrance", "exit": "exit", "emph": "emphasis", "path": "motion-path"}
TRIGGERS = {"click": ("clickEffect", "on-click", "OnClick"), "with": ("withEffect", "with-previous", "WithPrevious"),
            "after": ("afterEffect", "after-previous", "AfterPrevious")}
MOTION_PATH = "M 0 0 L 0 0.25"

SPEEDS = {"fast": "fast", "med": "medium", "slow": "slow"}
CHARTS = ["column", "bar", "line", "pie", "doughnut", "area", "radar", "scatter"]
LAYOUT_NAMES = ["Title Slide", "Title and Content", "Section Header", "Two Content", "Comparison", "Title Only",
                "Blank", "Content with Caption", "Picture with Caption", "Title and Vertical Text",
                "Vertical Title and Text"]
W, H = 25.4, 14.2875


class Slide:
    def __init__(self, layout=1):
        self.layout = layout
        self.title = None
        self.bullets = []
        self.shapes = []
        self.table = None
        self.chart = None
        self.images = []
        self.notes = None
        self.transition = None
        self.animations = []
        self.hidden = False
        self.section = None
        self.comments = []
        self.boxes = []
        self.groups = []
        self.media = []
        self.background = None
        self.master_objects = True
        self.master_background = True


class Deck:
    def __init__(self):
        self.slides = []
        self.texts = []
        self.size = (W, H)
        self.layouts_checked = True
        self.sections_checked = True
        self.custom_shows = []
        self.loop = False
        self.footer = None
        self.slide_numbers = False
        self.macros = []
        self.probes = []
        self.master_fill = None
        self.date = None
        self.show = None

    def probe(self, id, tool, path, expected, compare=None, what=None, args=None, location=None, tolerance=None):
        self.probes.append({"id": id, "sheet": None, "tool": tool, "args": args, "path": path, "expected": expected,
                            "compare": compare, "tolerance": tolerance, "location": location, "what": what})


AUTHORS = ["Ada Rossi", "Bruno Keller", "Chloé Martin", "Diego Ruiz"]
LAYOUT_KINDS = ["TitleSlide", "TitleAndContent", "SectionHeader", "TwoContent", "Comparison", "TitleOnly", "Blank",
                "ContentWithCaption", "PictureWithCaption", "VerticalText", "VerticalTitleAndText"]
TRANSITION_KINDS = {"fade": "Fade", "push": "Push", "wipe": "Wipe", "cover": "Cover", "split": "Split",
                    "dissolve": "Dissolve"}
SIZES = {"16:9": (25.4, 14.2875), "4:3": (25.4, 19.05), "widescreen": (33.867, 19.05)}


def bullets(rng, t, deck, n=None):
    out = []
    level = 0
    for _ in range(n or rng.randint(2, 6)):
        txt = t.unique(3)
        deck.texts.append(txt)
        out.append((txt, level))
        level = max(0, min(level + rng.choice([-1, 0, 0, 1]), 3))
    return out


def titled(rng, t, deck, layout=1):
    s = Slide(layout)
    s.title = t.title() + " %d" % rng.randint(1, 999)
    deck.texts.append(s.title)
    return s


def random_shapes(rng, t, deck, n):
    shapes = []
    for _ in range(n):
        txt = t.unique(2) if rng.random() < 0.8 else ""
        if txt:
            deck.texts.append(txt)
        w, h = rng.uniform(2, 8), rng.uniform(1.5, 5)
        shapes.append({"kind": rng.choice(list(GEOMETRY)), "x": rng.uniform(0.5, W - w - 0.5), "y": rng.uniform(3, H - h - 0.3),
                       "w": w, "h": h, "fill": color(rng), "text": txt, "size": rng.choice([12, 14, 18, 20, 24, 28]),
                       "bold": rng.random() < 0.4, "rotation": rng.choice([0, 0, 0, 15, 30, 45, 90, 330])})
    return shapes


def build_layouts(rng, t, i):
    deck = Deck()
    order = list(range(11))
    rng.shuffle(order)
    for layout in order + [rng.randrange(11) for _ in range(rng.randint(0, 5))]:
        s = titled(rng, t, deck, layout)
        if layout not in (0, 2, 5, 6):
            s.bullets = bullets(rng, t, deck)
        if layout == 6:
            s.title = None
            deck.texts.pop()
            s.shapes = random_shapes(rng, t, deck, 1)
        deck.slides.append(s)
    return deck, "Every default slide layout (%s) with title and body placeholders filled." % ", ".join(LAYOUT_NAMES)


def build_shapes(rng, t, i):
    deck = Deck()
    for _ in range(rng.randint(3, 10)):
        s = titled(rng, t, deck, 5)
        s.shapes = random_shapes(rng, t, deck, rng.randint(2, 9))
        if rng.random() < 0.4:
            s.bullets = bullets(rng, t, deck, rng.randint(1, 3))
        deck.slides.append(s)
    deck.slides[-1].media.append({"name": "tone%d.wav" % (i + 1), "data": wav(rng), "x": 1.0, "y": 3.0, "w": 4.0, "h": 3.0})
    return deck, "Geometric shapes with fills, rotation and formatted text; outline text on some slides; a sound on the last slide."


def build_tables(rng, t, i):
    deck = Deck()
    for _ in range(rng.randint(2, 7)):
        s = titled(rng, t, deck, 5)
        rows, cols = rng.randint(2, 9), rng.randint(2, 6)
        data = [[t.phrase(rng.randint(1, 2)) if rng.random() < 0.6 else str(rng.randint(0, 9999)) for _ in range(cols)]
                for _ in range(rows)]
        data[0][0] = t.unique(2)
        deck.texts.append(data[0][0])
        s.table = data
        deck.slides.append(s)
    return deck, "Tables of various sizes, one per slide."


def build_charts(rng, t, i):
    deck = Deck()
    for k in range(rng.randint(2, 6)):
        s = titled(rng, t, deck, 5)
        kind = CHARTS[(i + k) % len(CHARTS)]
        series = 1 if kind == "pie" else rng.randint(1, 4)
        cats = [t.words(1)[0] for _ in range(rng.randint(3, 8))]
        s.chart = {"type": kind, "categories": cats,
                   "series": [(t.words(1)[0].capitalize() + str(n), [rng.randint(1, 100) for _ in cats]) for n in range(series)]}
        deck.slides.append(s)
    return deck, "Charts with embedded data workbooks: " + ", ".join(s.chart["type"] for s in deck.slides)


def build_images(rng, t, i):
    deck = Deck()
    for _ in range(rng.randint(2, 7)):
        s = titled(rng, t, deck, 5)
        for _ in range(rng.randint(1, 3)):
            data, w, h = png(rng)
            width = rng.uniform(3, 10)
            s.images.append((data, rng.uniform(0.5, W - width - 0.5), rng.uniform(3, 6), width, width * h / w))
        deck.slides.append(s)
    return deck, "Generated PNG images, one to three per slide."


def build_transitions(rng, t, i):
    deck = Deck()
    names = list(TRANSITIONS)
    for k in range(rng.randint(3, 10)):
        s = titled(rng, t, deck, 5)
        s.shapes = random_shapes(rng, t, deck, rng.randint(1, 5))
        if rng.random() < 0.85:
            s.transition = (names[(i + k) % len(names)], rng.choice(list(SPEEDS)))
        for idx in rng.sample(range(len(s.shapes)), rng.randint(0, len(s.shapes))):
            trigger = "click" if not s.animations else rng.choice(["click", "click", "with", "after"])
            s.animations.append((idx, rng.choice(list(EFFECTS)), trigger, rng.choice([0, 0, 250, 500, 1000])))
        deck.slides.append(s)
    return deck, "Slide transitions (%s) and entrance, emphasis, exit and motion-path animations on click, with or after the previous one, with delays." % ", ".join(
        sorted({s.transition[0] for s in deck.slides if s.transition}))


def build_notes(rng, t, i):
    deck = Deck()
    for _ in range(rng.randint(3, 12)):
        s = titled(rng, t, deck, 1)
        s.bullets = bullets(rng, t, deck)
        if rng.random() < 0.85:
            s.notes = t.unique(4) + " " + t.paragraph()
            deck.texts.append(s.notes.split(" ")[0])
        deck.slides.append(s)
    return deck, "Speaker notes on most slides, with outline text."


def random_runs(rng, t, deck):
    runs = []
    for _ in range(rng.randint(2, 5)):
        txt = t.unique(2)
        deck.texts.append(txt)
        fmt = {"bold": rng.random() < 0.4, "italic": rng.random() < 0.3, "underline": rng.random() < 0.25,
               "size": rng.choice([12, 14, 18, 24, 32]), "color": color(rng) if rng.random() < 0.5 else None,
               "font": rng.choice([None, "Liberation Sans", "DejaVu Serif"])}
        runs.append((txt + " ", fmt))
    return runs


def build_text_formatting(rng, t, i):
    deck = Deck()
    for _ in range(rng.randint(2, 6)):
        s = titled(rng, t, deck, 5)
        for _ in range(rng.randint(1, 3)):
            align = rng.choice(["l", "ctr", "r", "just"])
            s.boxes.append({"x": rng.uniform(0.5, 4), "y": rng.uniform(3, 8), "w": rng.uniform(10, 18), "h": 3,
                            "align": align, "paragraphs": [random_runs(rng, t, deck) for _ in range(rng.randint(1, 3))]})
        deck.slides.append(s)
    return deck, "Text boxes with bold, italic, underline, sizes, colours and fonts per run, and paragraph alignment."


def build_sections_hidden(rng, t, i):
    deck = Deck()
    name = list(SIZES)[i % len(SIZES)]
    deck.size = SIZES[name]
    sections = ["Part %d %s" % (k + 1, t.words(1, "en")[0].capitalize()) for k in range(rng.randint(2, 4))]
    count = rng.randint(len(sections) + 1, 10)
    for k in range(count):
        s = titled(rng, t, deck, 1)
        s.bullets = bullets(rng, t, deck, 2)
        s.hidden = k > 0 and rng.random() < 0.3
        s.section = sections[k * len(sections) // count]
        for _ in range(rng.randint(0, 2)):
            s.comments.append((rng.choice(AUTHORS), t.sentence()))
        if rng.random() < 0.4:
            s.groups.append(random_shapes(rng, t, deck, rng.randint(2, 4)))
        deck.slides.append(s)
    for k in range(rng.randint(1, 2)):
        slides = sorted(rng.sample(range(1, count + 1), rng.randint(1, min(3, count))))
        deck.custom_shows.append(("Custom %d %s" % (k + 1, t.words(1, "en")[0].capitalize()), slides))
    deck.loop = rng.random() < 0.5
    deck.footer = t.unique(2)
    deck.slide_numbers = rng.random() < 0.6
    for show_name, slides in deck.custom_shows:
        deck.probe("deck.customShows", "deck_deck_ShowSettings", "customShows.[name=%s].slides" % show_name, slides,
                   what="custom show " + show_name)
    deck.probe("deck.setupShow.loop", "deck_deck_ShowSettings", "loop", deck.loop, what="show loops")
    deck.probe("deck.insert.headerFooter", "deck_deck_ShowSettings", "headerFooter.footerText", deck.footer, what="slide footer text")
    deck.probe("deck.insert.headerFooter", "deck_deck_ShowSettings", "headerFooter.showFooter", True, what="slide footer shown")
    deck.probe("deck.insert.slideNumber", "deck_deck_ShowSettings", "headerFooter.showSlideNumber", deck.slide_numbers, what="slide numbers shown")
    for k in range(rng.randint(1, 2)):
        language = rng.choice(["JavaScript", "Python"])
        deck.macros.append(("Macro%d" % (k + 1), language, rng.randint(1, 999)))
    return deck, "Slide size %s, sections, hidden slides, slide comments, grouped shapes, custom shows, loop, footer, slide numbers and %d macro modules." % (name, len(deck.macros))


BACKGROUND_KINDS = ["solid", "linear", "radial", "image", "master", "no-master-objects"]
ODP_ONLY_BACKGROUNDS = ["no-master-background"]


def background_probes(deck, n, s, fmt):
    args = {"slide": n}
    where = "slide %d" % n
    bg = s.background

    def probe(path, expected, compare=None, what=""):
        deck.probe("deck.slide.background", "deck_deck_Background", path, expected, compare, what + " on " + where, args, where)

    if bg["kind"] == "solid":
        probe("color", "#" + bg["color"], "iequals", "solid background colour")
        probe("hasImage", False, what="no background image")
    elif bg["kind"] in ("linear", "radial"):
        probe("fill", "Gradient", what="gradient background")
        probe("gradientKind", "Linear" if bg["kind"] == "linear" else "Radial", what="gradient kind")
    elif bg["kind"] == "image":
        deck.probe("deck.slide.backgroundImage", "deck_deck_Background", "hasImage", True, None, "background image on " + where, args, where)
    else:
        deck.probe("deck.slide.masterBackground", "deck_deck_Background", "fill", None, "absent", "no own background fill on " + where, args, where)
        deck.probe("deck.slide.masterBackground", "deck_deck_Background", "color", None, "absent", "no own background colour on " + where, args, where)
        deck.probe("deck.slide.masterBackground", "deck_deck_Background", "showMasterBackground", s.master_background,
                   None, "master background shown on " + where, args, where)
    deck.probe("deck.slide.masterObjects", "deck_deck_Background", "showMasterObjects", s.master_objects, None,
               "master objects shown on " + where, args, where)


def build_backgrounds(rng, t, i, fmt):
    deck = Deck()
    deck.master_fill = color(rng)
    kinds = BACKGROUND_KINDS + (ODP_ONLY_BACKGROUNDS if fmt == "odp" else [])
    rng.shuffle(kinds)
    kinds += [rng.choice(BACKGROUND_KINDS) for _ in range(rng.randint(0, 3))]
    for kind in kinds:
        s = titled(rng, t, deck, 5)
        if rng.random() < 0.5:
            s.shapes = random_shapes(rng, t, deck, 1)
        if kind == "solid":
            s.background = {"kind": "solid", "color": color(rng)}
        elif kind in ("linear", "radial"):
            s.background = {"kind": kind, "stops": [color(rng), color(rng)], "angle": rng.choice([0, 45, 90, 135])}
        elif kind == "image":
            data, _, _ = png(rng)
            s.background = {"kind": "image", "data": data}
        else:
            s.background = {"kind": "master"}
            s.master_objects = kind != "no-master-objects"
            s.master_background = kind != "no-master-background"
        deck.slides.append(s)
    for n, s in enumerate(deck.slides, 1):
        background_probes(deck, n, s, fmt)
    notes = "Master background colour #%s; slide backgrounds: %s." % (deck.master_fill, ", ".join(kinds))
    if fmt == "pptx":
        notes += " PPTX has no flag that hides the master background on a slide (a declared loss): only the ODP copy checks it."
    return deck, notes


def mp4(rng):
    import struct
    brand = b"ftyp" + b"isom" + struct.pack(">I", 512) + b"isom" + b"mp41"
    payload = bytes(rng.randint(0, 255) for _ in range(64))
    return struct.pack(">I", 4 + len(brand)) + brand + struct.pack(">I", 8 + len(payload)) + b"free" + payload


VOLUMES_DB = [0, -3, -6, -10, -20]
MEDIA_STARTS = {"WhenClicked": None, "InClickSequence": ("clickEffect", "on-click"),
                "WithPrevious": ("withEffect", "with-previous"), "AfterPrevious": ("afterEffect", "after-previous")}


def media_item(rng, n, kind):
    video = kind == "Video"
    return {"name": ("clip%d.mp4" if video else "tone%d.wav") % n, "data": mp4(rng) if video else wav(rng),
            "mime": "video/mp4" if video else "audio/wav", "kind": kind,
            "x": rng.uniform(1, 8), "y": rng.uniform(3, 6), "w": 6.0, "h": 4.0 if video else 3.0,
            "loop": rng.random() < 0.5, "muted": rng.random() < 0.25,
            "volume": round(10 ** (rng.choice(VOLUMES_DB) / 20), 4), "start": rng.choice(list(MEDIA_STARTS)),
            "delay": rng.choice([0, 250, 1500]), "slides": rng.choice([1, 1, 3, 999]), "hide": rng.random() < 0.25,
            "rewind": rng.random() < 0.25, "full_screen": video and rng.random() < 0.25,
            "trim_start": rng.choice([0, 250, 1000]), "trim_end": rng.choice([0, 500, 1500]),
            "fade_in": rng.choice([0, 250, 750]), "fade_out": rng.choice([0, 500, 1000])}


def media_probes(deck, n, media, fmt):
    args = {"slide": n}
    where = "slide %d" % n

    def probe(path, expected, what, tolerance=None):
        deck.probe("deck.object.mediaOptions", "deck_deck_Shapes", "[type=media]." + path, expected, None, what + " on " + where,
                   args, where, tolerance)

    deck.probe("deck.insert.media", "deck_deck_Shapes", "[type=media].mediaKind", media["kind"], None,
               "media kind on " + where, args, where)
    probe("loop", media["loop"], "media loops")
    probe("muted", media["muted"], "media muted")
    probe("volume", media["volume"], "media volume", 0.002)
    probe("start", media["start"], "media start")
    if media["start"] != "WhenClicked":
        probe("startDelayMs", media["delay"], "media start delay")
    if fmt == "pptx":
        probe("stopAfterSlides", media["slides"], "slides the media plays across")
        probe("hideWhenStopped", media["hide"], "media hidden while not playing")
        probe("rewind", media["rewind"], "media rewinds after playing")
        probe("fullScreen", media["full_screen"], "video plays full screen")
        probe("trimStartMs", media["trim_start"], "media trim start", 1)
        probe("trimEndMs", media["trim_end"], "media trim end", 1)
        probe("fadeInMs", media["fade_in"], "media fade-in", 1)
        probe("fadeOutMs", media["fade_out"], "media fade-out", 1)


def build_media_show(rng, t, i, fmt):
    deck = Deck()
    kinds = ["Audio", "Video"] + [rng.choice(["Audio", "Video"]) for _ in range(rng.randint(0, 3))]
    for k, kind in enumerate(kinds):
        s = titled(rng, t, deck, 5)
        s.media.append(media_item(rng, k + 1, kind))
        deck.slides.append(s)
    for _ in range(rng.randint(0, 3)):
        s = titled(rng, t, deck, 1)
        s.bullets = bullets(rng, t, deck, 2)
        deck.slides.append(s)
    count = len(deck.slides)
    kinds_show = ["Speaker", "Window"] + (["Kiosk"] if fmt == "pptx" else [])
    kind = kinds_show[i % len(kinds_show)]
    first = rng.randint(1, max(1, count // 2))
    deck.show = {"kind": kind, "loop": kind == "Kiosk" or rng.random() < 0.5, "from": first,
                 "to": rng.randint(first, count) if fmt == "pptx" else 0,
                 "manual": rng.random() < 0.5, "no_animation": rng.random() < 0.4, "pen": color(rng)}
    deck.footer = t.unique(2)
    deck.slide_numbers = rng.random() < 0.6
    deck.date = ("fixed", "%02d/%02d/20%02d" % (rng.randint(1, 28), rng.randint(1, 12), rng.randint(20, 30))) if i % 2 == 0 else ("auto", None)
    for n, s in enumerate(deck.slides, 1):
        for media in s.media:
            media_probes(deck, n, media, fmt)
    show = deck.show

    def probe(id, path, expected, what, compare=None):
        deck.probe(id, "deck_deck_ShowSettings", path, expected, compare, what)

    probe("deck.setupShow", "kind", kind, "show kind")
    probe("deck.setupShow.loop", "loop", show["loop"], "show loops")
    probe("deck.setupShow", "fromSlide", show["from"] if fmt == "pptx" or show["from"] > 1 else 0, "show starts from slide")
    probe("deck.setupShow", "advance", "Manual" if show["manual"] else "UseTimings", "show advance")
    probe("deck.setupShow", "withoutAnimation", show["no_animation"], "show without animations")
    if fmt == "pptx":
        probe("deck.setupShow", "toSlide", show["to"], "show ends at slide")
        probe("deck.setupShow.pen", "penColor", "#" + show["pen"], "pen colour", "iequals")
    probe("deck.insert.headerFooter", "headerFooter.footerText", deck.footer, "slide footer text")
    probe("deck.insert.headerFooter", "headerFooter.showFooter", True, "slide footer shown")
    probe("deck.insert.slideNumber", "headerFooter.showSlideNumber", deck.slide_numbers, "slide numbers shown")
    probe("deck.insert.dateTime", "headerFooter.showDate", True, "date shown")
    probe("deck.insert.dateTime", "headerFooter.dateIsFixed", deck.date[0] == "fixed", "date is fixed")
    if deck.date[0] == "fixed":
        probe("deck.insert.dateTime", "headerFooter.fixedDate", deck.date[1], "fixed date text")
    notes = "%s, show kind %s, %s date, footer and %s; media options loop, mute, volume and start%s." % (
        ", ".join(kinds), kind, "fixed" if deck.date[0] == "fixed" else "automatic",
        "slide numbers" if deck.slide_numbers else "no slide numbers",
        ", trim, fades, slides to play across, hiding, rewinding and full screen" if fmt == "pptx" else "")
    if fmt == "odp":
        notes += (" ODF has no attributes for media trim, fades, slides to play across, hiding, rewinding and full screen, kiosk mode, the last slide of the range or the pen colour"
                  " (declared losses): only the PPTX copy checks them.")
    return deck, notes


BUILDERS = {
    "layouts-masters": build_layouts, "shapes-text": build_shapes, "tables": build_tables, "charts": build_charts,
    "images": build_images, "transitions-animations": build_transitions, "speaker-notes": build_notes,
    "text-formatting": build_text_formatting, "sections-hidden": build_sections_hidden,
    "backgrounds": build_backgrounds, "media-show": build_media_show,
}
FORMAT_AWARE = {"backgrounds", "media-show"}
NATIVE_ODP = {"shapes-text", "transitions-animations", "speaker-notes", "text-formatting", "sections-hidden",
              "backgrounds", "media-show"}


def wav(rng):
    import struct
    rate, frames = 8000, 800
    samples = bytes(128 + (40 if (k // (8 + rng.randint(0, 4))) % 2 else -40) for k in range(frames))
    return (b"RIFF" + struct.pack("<I", 36 + frames) + b"WAVEfmt " + struct.pack("<IHHIIHH", 16, 1, 1, rate, rate, 1, 8)
            + b"data" + struct.pack("<I", frames) + samples)


def write_pptx(deck, path):
    from lxml import etree
    from pptx import Presentation
    from pptx.chart.data import CategoryChartData, XyChartData
    from pptx.dml.color import RGBColor
    from pptx.enum.chart import XL_CHART_TYPE
    from pptx.enum.shapes import MSO_SHAPE, PP_PLACEHOLDER
    from pptx.util import Cm, Pt
    prs = Presentation()
    prs.slide_width, prs.slide_height = Cm(deck.size[0]), Cm(deck.size[1])
    if deck.master_fill:
        pptx_background(prs.slide_master, {"kind": "solid", "color": deck.master_fill})
    comment_parts = []
    for s in deck.slides:
        slide = prs.slides.add_slide(prs.slide_layouts[s.layout])
        body = [p for p in slide.placeholders if p.placeholder_format.idx != 0 and p.has_text_frame
                and p.placeholder_format.type != PP_PLACEHOLDER.PICTURE]
        if s.title and slide.shapes.title is not None:
            slide.shapes.title.text = s.title
        elif s.title:
            tb = slide.shapes.add_textbox(Cm(1), Cm(0.5), Cm(W - 2), Cm(2))
            tb.text_frame.text = s.title
        if s.bullets:
            target = body[0].text_frame if body else slide.shapes.add_textbox(Cm(1), Cm(3), Cm(W - 2), Cm(8)).text_frame
            for k, (txt, level) in enumerate(s.bullets):
                p = target.paragraphs[0] if k == 0 else target.add_paragraph()
                p.text = txt
                p.level = level
        ids = []
        for sh in s.shapes:
            shape = slide.shapes.add_shape(getattr(MSO_SHAPE, GEOMETRY[sh["kind"]][0]), Cm(sh["x"]), Cm(sh["y"]), Cm(sh["w"]), Cm(sh["h"]))
            shape.fill.solid()
            shape.fill.fore_color.rgb = RGBColor.from_string(sh["fill"])
            shape.rotation = sh["rotation"]
            if sh["text"]:
                shape.text_frame.text = sh["text"]
                run = shape.text_frame.paragraphs[0].runs[0]
                run.font.size = Pt(sh["size"])
                run.font.bold = sh["bold"]
            ids.append(shape.shape_id)
        if s.table:
            rows, cols = len(s.table), len(s.table[0])
            tbl = slide.shapes.add_table(rows, cols, Cm(1), Cm(3), Cm(W - 2), Cm(0.8 * rows)).table
            for r in range(rows):
                for c in range(cols):
                    tbl.cell(r, c).text = s.table[r][c]
        if s.chart:
            ch = s.chart
            if ch["type"] == "scatter":
                data = XyChartData()
                for name, vals in ch["series"]:
                    ser = data.add_series(name)
                    for x, y in enumerate(vals):
                        ser.add_data_point(x + 1, y)
            else:
                data = CategoryChartData()
                data.categories = ch["categories"]
                for name, vals in ch["series"]:
                    data.add_series(name, vals)
            kind = {"column": "COLUMN_CLUSTERED", "bar": "BAR_CLUSTERED", "line": "LINE_MARKERS", "pie": "PIE",
                    "doughnut": "DOUGHNUT", "area": "AREA", "radar": "RADAR", "scatter": "XY_SCATTER"}[ch["type"]]
            gf = slide.shapes.add_chart(getattr(XL_CHART_TYPE, kind), Cm(1.5), Cm(3), Cm(W - 3), Cm(H - 4), data)
            gf.chart.has_legend = True
        for data, x, y, w, h in s.images:
            slide.shapes.add_picture(io.BytesIO(data), Cm(x), Cm(y), Cm(w), Cm(h))
        for media in s.media:
            poster, _, _ = png(__import__("random").Random(len(media["data"])), 32, 24)
            movie = slide.shapes.add_movie(io.BytesIO(media["data"]), Cm(media["x"]), Cm(media["y"]), Cm(media["w"]), Cm(media["h"]),
                                           poster_frame_image=io.BytesIO(poster), mime_type=media.get("mime", "audio/wav"))
            if "loop" in media:
                pptx_media_options(slide, movie, media)
        if s.background and s.background["kind"] != "master":
            pptx_background(slide, s.background)
        if not s.master_objects:
            slide._element.set("showMasterSp", "0")
        if deck.footer:
            pptx_footer(slide, deck, prs.slides.index(slide) + 1)
        for box in s.boxes:
            frame = slide.shapes.add_textbox(Cm(box["x"]), Cm(box["y"]), Cm(box["w"]), Cm(box["h"])).text_frame
            for k, runs in enumerate(box["paragraphs"]):
                p = frame.paragraphs[0] if k == 0 else frame.add_paragraph()
                from pptx.enum.text import PP_ALIGN
                p.alignment = {"l": PP_ALIGN.LEFT, "ctr": PP_ALIGN.CENTER, "r": PP_ALIGN.RIGHT, "just": PP_ALIGN.JUSTIFY}[box["align"]]
                for txt, fmt in runs:
                    r = p.add_run()
                    r.text = txt
                    r.font.bold, r.font.italic, r.font.underline = fmt["bold"], fmt["italic"], fmt["underline"]
                    r.font.size = Pt(fmt["size"])
                    if fmt["color"]:
                        r.font.color.rgb = RGBColor.from_string(fmt["color"])
                    if fmt["font"]:
                        r.font.name = fmt["font"]
        for group in s.groups:
            g = slide.shapes.add_group_shape()
            for sh in group:
                child = g.shapes.add_shape(getattr(MSO_SHAPE, GEOMETRY[sh["kind"]][0]), Cm(sh["x"]), Cm(sh["y"]), Cm(sh["w"]), Cm(sh["h"]))
                child.fill.solid()
                child.fill.fore_color.rgb = RGBColor.from_string(sh["fill"])
                if sh["text"]:
                    child.text_frame.text = sh["text"]
        if s.hidden:
            slide._element.set("show", "0")
        if s.comments:
            comment_parts.append((slide, s.comments))
        if s.notes:
            slide.notes_slide.notes_text_frame.text = s.notes
        el = slide._element
        ns = 'xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"'
        if s.transition:
            name, speed = s.transition
            el.append(etree.fromstring('<p:transition %s spd="%s">%s</p:transition>' % (
                ns, speed, TRANSITIONS[name][0])))
        if s.animations:
            el.append(etree.fromstring(pptx_timing(ns, [(ids[i], e, trigger, delay) for i, e, trigger, delay in s.animations])))
    if comment_parts:
        pptx_comments(prs, comment_parts)
    if any(s.section for s in deck.slides):
        pptx_sections(prs, deck)
    if deck.custom_shows:
        pptx_custom_shows(prs, deck)
    prs.save(path)
    if deck.show:
        pptx_show(path, deck.show)
    elif deck.loop:
        pptx_loop(path)


def pptx_footer(slide, deck, number):
    from lxml import etree
    pns = 'xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"'
    tree = slide.shapes._spTree
    base = 900 + 10 * number
    w, h = int(deck.size[0] * 360000), int(deck.size[1] * 360000)
    parts = [("ftr", 11, 0.36, '<a:r><a:rPr lang="en-US"/><a:t>%s</a:t></a:r>' % escape(deck.footer))]
    if deck.date:
        parts.append(("dt", 10, 0.04, '<a:r><a:rPr lang="en-US"/><a:t>%s</a:t></a:r>' % escape(deck.date[1]) if deck.date[0] == "fixed"
                      else '<a:fld id="{5D3F2A61-0B6C-4C55-9A57-4D2E1F7A3B10}" type="datetime1"><a:rPr lang="en-US"/><a:t>1/1/2026</a:t></a:fld>'))
    if deck.slide_numbers:
        parts.append(("sldNum", 12, 0.72, '<a:fld id="{B6F15528-21DE-4FAA-801E-634DDDAF4B2B}" type="slidenum"><a:rPr lang="en-US"/><a:t>%d</a:t></a:fld>' % number))
    for k, (kind, idx, left, run) in enumerate(parts):
        tree.append(etree.fromstring(
            '<p:sp %s><p:nvSpPr><p:cNvPr id="%d" name="%s %d"/><p:cNvSpPr><a:spLocks noGrp="1"/></p:cNvSpPr><p:nvPr><p:ph type="%s" sz="quarter" idx="%d"/></p:nvPr></p:nvSpPr>'
            '<p:spPr><a:xfrm><a:off x="%d" y="%d"/><a:ext cx="%d" cy="%d"/></a:xfrm></p:spPr><p:txBody><a:bodyPr/><a:lstStyle/><a:p>%s</a:p></p:txBody></p:sp>' % (
                pns, base + k, kind, number, kind, idx, int(w * left), int(h * 0.92), int(w * 0.25), int(h * 0.06), run)))


def drawing_fill(fill, rid=None):
    if fill["kind"] == "solid":
        return '<a:solidFill><a:srgbClr val="%s"/></a:solidFill>' % fill["color"]
    if fill["kind"] == "image":
        return '<a:blipFill dpi="0" rotWithShape="1"><a:blip r:embed="%s"/><a:srcRect/><a:stretch><a:fillRect/></a:stretch></a:blipFill>' % rid
    stops = "".join('<a:gs pos="%d"><a:srgbClr val="%s"/></a:gs>' % (100000 * k, c) for k, c in enumerate(fill["stops"]))
    shade = ('<a:lin ang="%d" scaled="0"/>' % (fill["angle"] * 60000) if fill["kind"] == "linear"
             else '<a:path path="circle"><a:fillToRect l="50000" t="50000" r="50000" b="50000"/></a:path>')
    return '<a:gradFill rotWithShape="1"><a:gsLst>%s</a:gsLst>%s</a:gradFill>' % (stops, shade)


def pptx_background(slide, fill):
    from lxml import etree
    rid = None
    if fill["kind"] == "image":
        _, rid = slide.part.get_or_add_image_part(io.BytesIO(fill["data"]))
    element = etree.fromstring(
        '<p:bg xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"'
        ' xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><p:bgPr>%s<a:effectLst/></p:bgPr></p:bg>' % drawing_fill(fill, rid))
    csld = slide._element.find("{http://schemas.openxmlformats.org/presentationml/2006/main}cSld")
    old = csld.find("{http://schemas.openxmlformats.org/presentationml/2006/main}bg")
    if old is not None:
        csld.remove(old)
    csld.insert(0, element)


def pptx_media_options(slide, movie, media):
    from lxml import etree
    pns = "http://schemas.openxmlformats.org/presentationml/2006/main"
    p14 = "http://schemas.microsoft.com/office/powerpoint/2010/main"
    spid = movie.shape_id
    if media["trim_start"] or media["trim_end"] or media["fade_in"] or media["fade_out"]:
        node = movie._element.find(".//{%s}media" % p14)
        if media["trim_start"] or media["trim_end"]:
            trim = etree.SubElement(node, "{%s}trim" % p14)
            if media["trim_start"]:
                trim.set("st", str(media["trim_start"]))
            if media["trim_end"]:
                trim.set("end", str(media["trim_end"]))
        if media["fade_in"] or media["fade_out"]:
            fade = etree.SubElement(node, "{%s}fade" % p14)
            if media["fade_in"]:
                fade.set("in", str(media["fade_in"]))
            if media["fade_out"]:
                fade.set("out", str(media["fade_out"]))
    timing = slide._element.find("{%s}timing" % pns)
    for cmedia in timing.iter("{%s}cMediaNode" % pns):
        if cmedia.find("{%s}tgtEl/{%s}spTgt" % (pns, pns)).get("spid") != str(spid):
            continue
        cmedia.set("vol", str(int(round(media["volume"] * 100000))))
        if media["muted"]:
            cmedia.set("mute", "1")
        if media["loop"]:
            cmedia.find("{%s}cTn" % pns).set("repeatCount", "indefinite")
        if media["slides"] > 1:
            cmedia.set("numSld", str(media["slides"]))
        if media["hide"]:
            cmedia.set("showWhenStopped", "0")
        if media["rewind"]:
            cmedia.find("{%s}cTn" % pns).set("fill", "remove")
        if media["full_screen"]:
            cmedia.getparent().set("fullScrn", "1")
    commanded = MEDIA_STARTS[media["start"]]
    if commanded:
        root = timing.find("{%s}tnLst/{%s}par/{%s}cTn/{%s}childTnLst" % (pns, pns, pns, pns))
        sequence = root.find("{%s}seq" % pns)
        play = ('<p:par xmlns:p="%s"><p:cTn id="0" presetID="1" presetClass="mediacall" presetSubtype="0" fill="hold" nodeType="%s">'
                '<p:stCondLst><p:cond delay="%d"/></p:stCondLst><p:childTnLst><p:cmd type="call" cmd="playFrom(0.0)"><p:cBhvr>'
                '<p:cTn id="0" dur="1" fill="hold"/><p:tgtEl><p:spTgt spid="%d"/></p:tgtEl></p:cBhvr></p:cmd></p:childTnLst></p:cTn></p:par>') % (pns, commanded[0], media["delay"], spid)
        if sequence is None:
            sequence = etree.fromstring(
                '<p:seq xmlns:p="%s" concurrent="1" nextAc="seek"><p:cTn id="0" dur="indefinite" nodeType="mainSeq"><p:childTnLst>'
                '<p:par><p:cTn id="0" fill="hold"><p:stCondLst><p:cond delay="indefinite"/>%s'
                '</p:stCondLst><p:childTnLst><p:par><p:cTn id="0" fill="hold"><p:stCondLst><p:cond delay="0"/></p:stCondLst><p:childTnLst/>'
                '</p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn>'
                '<p:prevCondLst><p:cond evt="onPrev" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst>'
                '<p:nextCondLst><p:cond evt="onNext" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst></p:seq>'
                % (pns, "" if media["start"] == "InClickSequence" else '<p:cond evt="onBegin" delay="0"><p:tn val="0"/></p:cond>'))
            root.insert(0, sequence)
        step = sequence.findall(".//{%s}par" % pns)[1].find("{%s}cTn/{%s}childTnLst" % (pns, pns))
        effect = etree.fromstring(play)
        step.append(effect)
    ids = [ctn for ctn in timing.iter("{%s}cTn" % pns)]
    for k, ctn in enumerate(ids, 1):
        ctn.set("id", str(k))
    main = sequence.find("{%s}cTn" % pns) if commanded else None
    if main is not None:
        for tn in sequence.iter("{%s}tn" % pns):
            tn.set("val", main.get("id"))


def pptx_show(path, show):
    kind = {"Speaker": "<p:present/>", "Window": '<p:browse/>', "Kiosk": "<p:kiosk/>"}[show["kind"]]
    attrs = ' loop="1"' if show["loop"] else ""
    attrs += ' showNarration="1"'
    if show["no_animation"]:
        attrs += ' showAnimation="0"'
    if show["manual"]:
        attrs += ' useTimings="0"'
    rng = '<p:sldRg st="%d" end="%d"/>' % (show["from"], show["to"])
    element = '<p:showPr%s>%s%s<p:penClr><a:srgbClr val="%s"/></p:penClr></p:showPr>' % (attrs, kind, rng, show["pen"])

    def transform(xml):
        if 'xmlns:a=' not in xml.split(">", 2)[1]:
            xml = xml.replace("<p:presentationPr ", '<p:presentationPr xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" ', 1)
        return xml.replace("<p:extLst>", element + "<p:extLst>", 1)

    zip_replace(path, "ppt/presProps.xml", transform)


def pptx_custom_shows(prs, deck):
    from lxml import etree
    rns = "http://schemas.openxmlformats.org/officeDocument/2006/relationships"
    rids = [sid.get("{%s}id" % rns) for sid in prs.part._element.sldIdLst]
    shows = "".join('<p:custShow name="%s" id="%d"><p:sldLst>%s</p:sldLst></p:custShow>' % (
        escape(name), k, "".join('<p:sld r:id="%s"/>' % rids[n - 1] for n in slides)) for k, (name, slides) in enumerate(deck.custom_shows))
    element = etree.fromstring('<p:custShowLst xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:r="%s">%s</p:custShowLst>' % (rns, shows))
    root = prs.part._element
    anchor = root.find("{http://schemas.openxmlformats.org/presentationml/2006/main}notesSz")
    anchor.addnext(element)


def pptx_loop(path):
    zip_replace(path, "ppt/presProps.xml", lambda xml: xml.replace(
        "<p:extLst>", '<p:showPr loop="1" showNarration="1"><p:present/><p:sldAll/></p:showPr><p:extLst>', 1))


def pptx_comments(prs, parts):
    from pptx.opc.packuri import PackURI
    from pptx.opc.package import Part
    pns = "http://schemas.openxmlformats.org/presentationml/2006/main"
    authors = sorted({a for _, comments in parts for a, _ in comments})
    xml = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:cmAuthorLst xmlns:p="%s">%s</p:cmAuthorLst>' % (
        pns, "".join('<p:cmAuthor id="%d" name="%s" initials="%s" lastIdx="99" clrIdx="%d"/>' % (k, escape(a), escape(a[:1]), k)
                     for k, a in enumerate(authors)))
    rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/"
    author_part = Part(PackURI("/ppt/commentAuthors.xml"),
                       "application/vnd.openxmlformats-officedocument.presentationml.commentAuthors+xml",
                       prs.part.package, xml.encode("utf-8"))
    prs.part.relate_to(author_part, rel + "commentAuthors")
    for n, (slide, comments) in enumerate(parts):
        body = "".join('<p:cm authorId="%d" dt="2025-05-0%dT10:00:00.000" idx="%d"><p:pos x="%d" y="10"/><p:text>%s</p:text></p:cm>' % (
            authors.index(a), k % 9 + 1, k + 1, 10 + 100 * k, escape(text)) for k, (a, text) in enumerate(comments))
        xml = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:cmLst xmlns:p="%s">%s</p:cmLst>' % (pns, body)
        part = Part(PackURI("/ppt/comments/comment%d.xml" % (n + 1)),
                    "application/vnd.openxmlformats-officedocument.presentationml.comments+xml",
                    prs.part.package, xml.encode("utf-8"))
        slide.part.relate_to(part, rel + "comments")


def pptx_sections(prs, deck):
    from lxml import etree
    import uuid
    ids = [sid.get("id") for sid in prs.part._element.sldIdLst]
    order = []
    for s, sid in zip(deck.slides, ids):
        if not order or order[-1][0] != s.section:
            order.append((s.section, []))
        order[-1][1].append(sid)
    p14 = "http://schemas.microsoft.com/office/powerpoint/2010/main"
    sections = "".join('<p14:section name="%s" id="{%s}"><p14:sldIdLst>%s</p14:sldIdLst></p14:section>' % (
        escape(name), str(uuid.UUID(int=k + 1)).upper(), "".join('<p14:sldId id="%s"/>' % i for i in slides))
        for k, (name, slides) in enumerate(order))
    ext = etree.fromstring('<p:extLst xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:p14="%s">'
                           '<p:ext uri="{521415D9-36F7-43E2-AB2F-B90AF26B5E84}"><p14:sectionLst>%s</p14:sectionLst></p:ext></p:extLst>' % (p14, sections))
    prs.part._element.append(ext)


def pptx_timing(ns, anims):
    counter = [2]

    def nid():
        counter[0] += 1
        return counter[0]

    def behaviour(klass, flt, spid):
        if klass == "emph":
            return ('<p:animRot by="21600000"><p:cBhvr><p:cTn id="%d" dur="500" fill="hold"/><p:tgtEl><p:spTgt spid="%d"/></p:tgtEl>'
                    '<p:attrNameLst><p:attrName>r</p:attrName></p:attrNameLst></p:cBhvr></p:animRot>') % (nid(), spid)
        if klass == "path":
            return ('<p:animMotion origin="layout" path="%s E" pathEditMode="relative" ptsTypes="AA"><p:cBhvr><p:cTn id="%d" dur="500" fill="hold"/>'
                    '<p:tgtEl><p:spTgt spid="%d"/></p:tgtEl><p:attrNameLst><p:attrName>ppt_x</p:attrName><p:attrName>ppt_y</p:attrName></p:attrNameLst>'
                    '</p:cBhvr></p:animMotion>') % (MOTION_PATH, nid(), spid)
        inner = ""
        if flt:
            inner += ('<p:animEffect transition="%s" filter="%s"><p:cBhvr><p:cTn id="%d" dur="500"/><p:tgtEl><p:spTgt spid="%d"/></p:tgtEl></p:cBhvr></p:animEffect>' % (
                "out" if klass == "exit" else "in", flt, nid(), spid))
        inner += ('<p:set><p:cBhvr><p:cTn id="%d" dur="1" fill="hold"><p:stCondLst><p:cond delay="%s"/></p:stCondLst></p:cTn>'
                  '<p:tgtEl><p:spTgt spid="%d"/></p:tgtEl><p:attrNameLst><p:attrName>style.visibility</p:attrName></p:attrNameLst></p:cBhvr>'
                  '<p:to><p:strVal val="%s"/></p:to></p:set>') % (nid(), "499" if klass == "exit" else "0", spid, "hidden" if klass == "exit" else "visible")
        return inner

    groups = []
    for spid, effect, trigger, delay in anims:
        if trigger == "click" or not groups:
            groups.append([[]])
        elif trigger == "after":
            groups[-1].append([])
        groups[-1][-1].append((spid, effect, trigger, delay))
    pars = ""
    for group in groups:
        steps = ""
        for k, step in enumerate(group):
            effects = ""
            for spid, effect, trigger, delay in step:
                preset, klass, subtype, flt, _, _ = EFFECTS[effect]
                effects += ('<p:par><p:cTn id="%d" presetID="%d" presetClass="%s" presetSubtype="%d" fill="hold" grpId="0" nodeType="%s">'
                            '<p:stCondLst><p:cond delay="%d"/></p:stCondLst><p:childTnLst>%s</p:childTnLst></p:cTn></p:par>') % (
                    nid(), preset, klass, subtype, TRIGGERS[trigger][0], delay, behaviour(klass, flt, spid))
            steps += ('<p:par><p:cTn id="%d" fill="hold"><p:stCondLst><p:cond delay="%d"/></p:stCondLst><p:childTnLst>%s</p:childTnLst></p:cTn></p:par>') % (
                nid(), 1500 * k, effects)
        pars += ('<p:par><p:cTn id="%d" fill="hold"><p:stCondLst><p:cond delay="%s"/></p:stCondLst><p:childTnLst>%s</p:childTnLst></p:cTn></p:par>') % (
            nid(), "indefinite" if group[0][0][2] == "click" else "0", steps)
    return ('<p:timing %s><p:tnLst><p:par><p:cTn id="1" dur="indefinite" restart="never" nodeType="tmRoot"><p:childTnLst>'
            '<p:seq concurrent="1" nextAc="seek"><p:cTn id="2" dur="indefinite" nodeType="mainSeq"><p:childTnLst>%s</p:childTnLst></p:cTn>'
            '<p:prevCondLst><p:cond evt="onPrev" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst>'
            '<p:nextCondLst><p:cond evt="onNext" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst></p:seq>'
            '</p:childTnLst></p:cTn></p:par></p:tnLst></p:timing>') % (ns, pars)


PRESENTATION_NS = "urn:oasis:names:tc:opendocument:xmlns:presentation:1.0"


def pframe(D, cls, style, **attrs):
    fr = D.Frame(**attrs)
    fr.setAttrNS(PRESENTATION_NS, "class", cls)
    fr.setAttrNS(PRESENTATION_NS, "style-name", style.getAttribute("name"))
    return fr


def odp_background(doc, props, bg, n):
    from odf import draw as D
    if bg["kind"] == "solid":
        props.setAttribute("fill", "solid")
        props.setAttribute("fillcolor", "#" + bg["color"])
    elif bg["kind"] == "image":
        href = doc.addPicture("Pictures/background%d.png" % (n + 1), "image/png", bg["data"])
        name = "bgimage%d" % (n + 1)
        doc.styles.addElement(D.FillImage(name=name, href=href, type="simple", show="embed", actuate="onLoad"))
        props.setAttribute("fill", "bitmap")
        props.setAttribute("fillimagename", name)
        props.setAttribute("repeat", "stretch")
    else:
        name = "bggradient%d" % (n + 1)
        doc.styles.addElement(D.Gradient(name=name, style="linear" if bg["kind"] == "linear" else "radial",
                                         startcolor="#" + bg["stops"][0], endcolor="#" + bg["stops"][1],
                                         angle=str(bg["angle"] * 10), border="0%", cx="50%", cy="50%"))
        props.setAttribute("fill", "gradient")
        props.setAttribute("fillgradientname", name)


def write_odp(deck, path):
    from odf import anim as A, draw as D, presentation as PR, style as S, text as X
    from odf.opendocument import OpenDocumentPresentation
    doc = OpenDocumentPresentation()
    pl = S.PageLayout(name="PM1")
    pl.addElement(S.PageLayoutProperties(pagewidth="%.4fcm" % deck.size[0], pageheight="%.4fcm" % deck.size[1], printorientation="landscape",
                                         margintop="0cm", marginbottom="0cm", marginleft="0cm", marginright="0cm"))
    doc.automaticstyles.addElement(pl)
    dp = S.Style(name="dpDefault", family="drawing-page")
    dp.addElement(S.DrawingPageProperties(fill="solid", fillcolor="#" + (deck.master_fill or "FFFFFF")))
    doc.styles.addElement(dp)
    title_style = S.Style(name="Default-title", family="presentation")
    title_style.addElement(S.TextProperties(fontsize="32pt", fontweight="bold"))
    doc.styles.addElement(title_style)
    outline_style = S.Style(name="Default-outline1", family="presentation")
    outline_style.addElement(S.TextProperties(fontsize="20pt"))
    doc.styles.addElement(outline_style)
    notes_style = S.Style(name="Default-notes", family="presentation")
    notes_style.addElement(S.TextProperties(fontsize="14pt"))
    doc.styles.addElement(notes_style)
    master = S.MasterPage(name="Default", pagelayoutname=pl, stylename=dp)
    doc.masterstyles.addElement(master)
    cache = {}
    sid = [0]
    media_files = {}
    if deck.footer:
        decl = PR.FooterDecl(name="ftr1")
        decl.addText(deck.footer)
        doc.presentation.addElement(decl)
    if deck.date:
        decl = PR.DateTimeDecl(name="dtd1", source="fixed" if deck.date[0] == "fixed" else "current-date")
        if deck.date[0] == "fixed":
            decl.addText(deck.date[1])
        doc.presentation.addElement(decl)
    for n, s in enumerate(deck.slides):
        attrs = {"name": "page%d" % (n + 1), "masterpagename": master}
        if deck.footer:
            attrs["usefootername"] = "ftr1"
        if deck.date:
            attrs["usedatetimename"] = "dtd1"
        bg = s.background if s.background and s.background["kind"] != "master" else None
        if s.transition or s.hidden or deck.footer or bg or not s.master_objects or not s.master_background:
            name, speed = s.transition or (None, None)
            key = ("tr", name, speed, s.hidden, n if bg else None, s.master_objects, s.master_background)
            if key not in cache:
                st = S.Style(name="dp%d" % (len(cache) + 1), family="drawing-page")
                props = S.DrawingPageProperties()
                if bg:
                    odp_background(doc, props, bg, n)
                if not s.master_objects:
                    props.setAttrNS(PRESENTATION_NS, "background-objects-visible", "false")
                if not s.master_background:
                    props.setAttrNS(PRESENTATION_NS, "background-visible", "false")
                if name:
                    _, smil_type, subtype = TRANSITIONS[name]
                    props.setAttribute("transitiontype", "manual")
                    props.setAttribute("transitionspeed", SPEEDS[speed])
                    props.setAttrNS("urn:oasis:names:tc:opendocument:xmlns:smil-compatible:1.0", "type", smil_type)
                    if subtype:
                        props.setAttrNS("urn:oasis:names:tc:opendocument:xmlns:smil-compatible:1.0", "subtype", subtype)
                if s.hidden:
                    props.setAttrNS(PRESENTATION_NS, "visibility", "hidden")
                if deck.footer:
                    props.setAttrNS(PRESENTATION_NS, "display-footer", "true")
                    props.setAttrNS(PRESENTATION_NS, "display-page-number", "true" if deck.slide_numbers else "false")
                    props.setAttrNS(PRESENTATION_NS, "display-date-time", "true" if deck.date else "false")
                st.addElement(props)
                doc.automaticstyles.addElement(st)
                cache[key] = st
            attrs["stylename"] = cache[key]
        page = D.Page(**attrs)
        if s.title:
            fr = pframe(D, "title", title_style, x="1cm", y="0.5cm",
                         width="%.2fcm" % (W - 2), height="2.2cm")
            tb = D.TextBox()
            tb.addElement(X.P(text=s.title))
            fr.addElement(tb)
            page.addElement(fr)
        if s.bullets:
            fr = pframe(D, "outline", outline_style, x="1cm", y="3cm",
                         width="%.2fcm" % (W - 2), height="%.2fcm" % (H - 4))
            tb = D.TextBox()
            for txt, level in s.bullets:
                outer = X.List()
                cur = outer
                for _ in range(level):
                    li = X.ListItem()
                    inner = X.List()
                    li.addElement(inner)
                    cur.addElement(li)
                    cur = inner
                li = X.ListItem()
                li.addElement(X.P(text=txt))
                cur.addElement(li)
                tb.addElement(outer)
            fr.addElement(tb)
            page.addElement(fr)
        ids = []
        for sh in s.shapes:
            key = ("gr", sh["fill"])
            if key not in cache:
                st = S.Style(name="gr%d" % (len(cache) + 1), family="graphic")
                st.addElement(S.GraphicProperties(fill="solid", fillcolor="#" + sh["fill"], stroke="solid", strokecolor="#000000"))
                doc.automaticstyles.addElement(st)
                cache[key] = st
            tkey = ("tx", sh["size"], sh["bold"])
            if tkey not in cache:
                tst = S.Style(name="T%d" % (len(cache) + 1), family="text")
                tst.addElement(S.TextProperties(fontsize="%dpt" % sh["size"], fontweight="bold" if sh["bold"] else "normal"))
                doc.automaticstyles.addElement(tst)
                cache[tkey] = tst
            sid[0] += 1
            ident = "id%d" % sid[0]
            extra = {}
            if sh["rotation"]:
                a = math.radians(sh["rotation"])
                cx, cy = sh["x"] + sh["w"] / 2, sh["y"] + sh["h"] / 2
                ox = cx - (sh["w"] / 2 * math.cos(a) - sh["h"] / 2 * math.sin(a))
                oy = cy - (sh["w"] / 2 * math.sin(a) + sh["h"] / 2 * math.cos(a))
                extra["transform"] = "rotate (%.6f) translate (%.3fcm %.3fcm)" % (-a, ox, oy)
            else:
                extra["x"], extra["y"] = "%.3fcm" % sh["x"], "%.3fcm" % sh["y"]
            cs = D.CustomShape(stylename=cache[key], width="%.3fcm" % sh["w"], height="%.3fcm" % sh["h"],
                               name="Shape %d" % sid[0], **extra)
            cs.setAttrNS("http://www.w3.org/XML/1998/namespace", "id", ident)
            cs.setAttrNS("urn:oasis:names:tc:opendocument:xmlns:drawing:1.0", "id", ident)
            if sh["text"]:
                p = X.P()
                p.addElement(X.Span(stylename=cache[tkey], text=sh["text"]))
                cs.addElement(p)
            _, gtype, gpath = GEOMETRY[sh["kind"]]
            cs.addElement(D.EnhancedGeometry(type=gtype, viewbox="0 0 21600 21600", enhancedpath=gpath))
            page.addElement(cs)
            ids.append(ident)
        for box in s.boxes:
            fr = D.Frame(x="%.3fcm" % box["x"], y="%.3fcm" % box["y"], width="%.3fcm" % box["w"], height="%.3fcm" % box["h"])
            tb = D.TextBox()
            for runs in box["paragraphs"]:
                pkey = ("pa", box["align"])
                if pkey not in cache:
                    pst = S.Style(name="P%d" % (len(cache) + 1), family="paragraph")
                    pst.addElement(S.ParagraphProperties(textalign={"l": "start", "ctr": "center", "r": "end", "just": "justify"}[box["align"]]))
                    doc.automaticstyles.addElement(pst)
                    cache[pkey] = pst
                para = X.P(stylename=cache[pkey])
                for txt, fmt in runs:
                    rkey = ("rn",) + tuple(sorted((k, v) for k, v in fmt.items()))
                    if rkey not in cache:
                        tp = {"fontsize": "%dpt" % fmt["size"], "fontweight": "bold" if fmt["bold"] else "normal",
                              "fontstyle": "italic" if fmt["italic"] else "normal"}
                        if fmt["underline"]:
                            tp.update(textunderlinestyle="solid", textunderlinewidth="auto", textunderlinecolor="font-color")
                        if fmt["color"]:
                            tp["color"] = "#" + fmt["color"]
                        if fmt["font"]:
                            tp["fontfamily"] = fmt["font"]
                        rst = S.Style(name="T%d" % (len(cache) + 1), family="text")
                        rst.addElement(S.TextProperties(**tp))
                        doc.automaticstyles.addElement(rst)
                        cache[rkey] = rst
                    para.addElement(X.Span(stylename=cache[rkey], text=txt))
                tb.addElement(para)
            fr.addElement(tb)
            page.addElement(fr)
        for group in s.groups:
            g = D.G()
            for sh in group:
                key = ("gr", sh["fill"])
                if key not in cache:
                    st = S.Style(name="gr%d" % (len(cache) + 1), family="graphic")
                    st.addElement(S.GraphicProperties(fill="solid", fillcolor="#" + sh["fill"], stroke="solid", strokecolor="#000000"))
                    doc.automaticstyles.addElement(st)
                    cache[key] = st
                cs = D.CustomShape(stylename=cache[key], x="%.3fcm" % sh["x"], y="%.3fcm" % sh["y"],
                                   width="%.3fcm" % sh["w"], height="%.3fcm" % sh["h"])
                if sh["text"]:
                    cs.addElement(X.P(text=sh["text"]))
                _, gtype, gpath = GEOMETRY[sh["kind"]]
                cs.addElement(D.EnhancedGeometry(type=gtype, viewbox="0 0 21600 21600", enhancedpath=gpath))
                g.addElement(cs)
            page.addElement(g)
        commanded = []
        for media in s.media:
            href = "Media/" + media["name"]
            mime = "video/mp4" if media.get("kind") == "Video" else "audio/x-wav"
            media_files[href] = (media["data"], mime)
            fr = D.Frame(x="%.3fcm" % media["x"], y="%.3fcm" % media["y"], width="%.3fcm" % media["w"], height="%.3fcm" % media["h"])
            plugin = D.Plugin(href=href, mimetype=mime)
            if "loop" in media:
                sid[0] += 1
                ident = "id%d" % sid[0]
                fr.setAttrNS("http://www.w3.org/XML/1998/namespace", "id", ident)
                fr.setAttrNS("urn:oasis:names:tc:opendocument:xmlns:drawing:1.0", "id", ident)
                decibels = 0 if media["volume"] >= 1 else round(20 * math.log10(media["volume"]))
                for pname, pvalue in (("Loop", media["loop"]), ("Mute", media["muted"]), ("VolumeDB", decibels)):
                    plugin.addElement(D.Param(name=pname, value=str(pvalue).lower()))
                if MEDIA_STARTS[media["start"]]:
                    commanded.append((ident, MEDIA_STARTS[media["start"]][1], media["delay"]))
            fr.addElement(plugin)
            page.addElement(fr)
        for k, (author, text) in enumerate(s.comments):
            from odf import dc
            from odf.office import Annotation
            a = Annotation(x="%.2fcm" % (1 + k), y="1cm", width="4cm", height="2cm")
            a.addElement(dc.Creator(text=author))
            a.addElement(dc.Date(text="2025-05-01T10:00:00"))
            a.addElement(X.P(text=text))
            page.addElement(a, check_grammar=False)
        if commanded:
            root = A.Par(nodetype="timing-root")
            seq = A.Seq(nodetype="main-sequence")
            outer = A.Par(begin="indefinite" if commanded[0][1] == "on-click" else "0s")
            mid = A.Par(begin="0s")
            for target, trigger, delay in commanded:
                node = A.Par(begin="%gs" % (delay / 1000), fill="hold", nodetype=trigger,
                             presetclass="media-call", presetid="ooo-media-start")
                node.addElement(A.Command(begin="0s", targetelement=target, command="play"))
                mid.addElement(node)
            outer.addElement(mid)
            seq.addElement(outer)
            root.addElement(seq)
            page.addElement(root)
        if s.animations:
            root = A.Par(nodetype="timing-root")
            seq = A.Seq(nodetype="main-sequence")
            for idx, effect, trigger, delay in s.animations:
                _, klass, _, _, odp_id, flt = EFFECTS[effect]
                outer = A.Par(begin="next" if trigger == "click" else "0s")
                mid = A.Par(begin="0s")
                node = A.Par(begin="%gs" % (delay / 1000), fill="hold", nodetype=TRIGGERS[trigger][1],
                             presetclass=ODP_CLASSES[klass], presetid=odp_id)
                target = ids[idx]
                if klass == "emph":
                    node.addElement(A.Animatetransform(dur="0.5s", fill="hold", targetelement=target, attributename="transform",
                                                       type="rotate", by="360"))
                elif klass == "path":
                    node.addElement(A.Animatemotion(dur="0.5s", fill="hold", targetelement=target, attributename="transform", path=MOTION_PATH))
                else:
                    if flt and klass != "exit":
                        node.addElement(A.Set(begin="0s", dur="0.001s", fill="hold", targetelement=target,
                                              attributename="visibility", to="visible"))
                    if flt:
                        tf = A.Transitionfilter(dur="0.5s", targetelement=target, type=flt[0],
                                                mode="out" if klass == "exit" else "in")
                        if flt[1]:
                            tf.setAttribute("subtype", flt[1])
                        node.addElement(tf)
                    if not flt or klass == "exit":
                        node.addElement(A.Set(begin="0.5s" if klass == "exit" else "0s", dur="0.001s", fill="hold",
                                              targetelement=target, attributename="visibility",
                                              to="hidden" if klass == "exit" else "visible"))
                mid.addElement(node)
                outer.addElement(mid)
                seq.addElement(outer)
            root.addElement(seq)
            page.addElement(root)
        if s.notes:
            notes = PR.Notes()
            fr = pframe(D, "notes", notes_style, x="2cm", y="14cm",
                         width="17cm", height="12cm")
            tb = D.TextBox()
            tb.addElement(X.P(text=s.notes))
            fr.addElement(tb)
            notes.addElement(fr)
            page.addElement(notes)
        doc.presentation.addElement(page)
    if deck.custom_shows or deck.loop or deck.show:
        settings = PR.Settings()
        if deck.loop or (deck.show and deck.show["loop"]):
            settings.setAttrNS(PRESENTATION_NS, "endless", "true")
        if deck.show:
            show = deck.show
            if show["kind"] == "Window":
                settings.setAttrNS(PRESENTATION_NS, "full-screen", "false")
            if show["from"] > 1:
                settings.setAttrNS(PRESENTATION_NS, "start-page", "page%d" % show["from"])
            if show["manual"]:
                settings.setAttrNS(PRESENTATION_NS, "force-manual", "true")
            if show["no_animation"]:
                settings.setAttrNS(PRESENTATION_NS, "animations", "disabled")
        for name, slides in deck.custom_shows:
            settings.addElement(PR.Show(name=name, pages=",".join("page%d" % k for k in slides)))
        doc.presentation.addElement(settings)
    doc.save(path)
    media_files.update(macro_files(deck.macros) if deck.macros else {})
    if media_files:
        zip_add(path, media_files)


def generate(ctx):
    t = TextSource(ctx.rng)
    if ctx.category in FORMAT_AWARE:
        deck, notes = BUILDERS[ctx.category](ctx.rng, t, ctx.index, ctx.format)
    else:
        deck, notes = BUILDERS[ctx.category](ctx.rng, t, ctx.index)
    if ctx.format == "pptx" and deck.macros:
        notes += " PPTX cannot carry the generated macro modules (a declared loss): only the ODP copy checks them."
    producer, source = "python", None
    deck.layouts_checked = ctx.format == "pptx"
    deck.sections_checked = ctx.format == "pptx"
    if ctx.format == "pptx":
        write_pptx(deck, ctx.path)
    elif ctx.category in NATIVE_ODP:
        write_odp(deck, ctx.path)
    else:
        source = ctx.staging("pptx")
        write_pptx(deck, source)
        producer = "converted"
    return Result(deck_expect(deck, ctx.format), notes, producer, source)


DETAIL_LIMIT = 60


def deck_details(deck):
    d = {"slide_details": [], "shape_details": [], "runs": [], "transition_details": [], "animation_details": [],
         "table_details": [], "comment_details": [], "slide_sections": [], "paragraph_details": []}
    for n, s in enumerate(deck.slides, 1):
        slide = {"slide": n, "hidden": s.hidden}
        if deck.layouts_checked:
            slide["layout"] = LAYOUT_KINDS[s.layout]
        d["slide_details"].append(slide)
        for sh in s.shapes:
            if sh["text"]:
                d["shape_details"].append({"slide": n, "text": sh["text"], "rotation": sh["rotation"]})
                d["runs"].append({"slide": n, "text": sh["text"], "bold": sh["bold"], "size": sh["size"]})
        for group in s.groups:
            d["shape_details"].append({"slide": n, "type": "group", "children": len(group)})
        for box in s.boxes:
            for runs in box["paragraphs"]:
                d["paragraph_details"].append({"slide": n, "text": runs[0][0].strip(),
                                               "align": {"l": "Left", "ctr": "Center", "r": "Right", "just": "Justify"}[box["align"]]})
                for txt, fmt in runs:
                    r = {"slide": n, "text": txt.strip(), "bold": fmt["bold"], "italic": fmt["italic"],
                         "underline": fmt["underline"], "size": fmt["size"]}
                    if fmt["color"]:
                        r["color"] = fmt["color"]
                    if fmt["font"]:
                        r["font"] = fmt["font"]
                    d["runs"].append(r)
        if s.transition:
            d["transition_details"].append({"slide": n, "kind": TRANSITION_KINDS.get(s.transition[0])})
        for _, effect, trigger, delay in s.animations:
            d["animation_details"].append({"slide": n, "category": CATEGORIES[EFFECTS[effect][1]], "trigger": TRIGGERS[trigger][2],
                                           "delay_ms": delay})
        for media in s.media:
            d["shape_details"].append({"slide": n, "type": "media"})
        if s.table:
            d["table_details"].append({"slide": n, "marker": s.table[0][0], "rows": len(s.table), "columns": len(s.table[0])})
        for author, text in s.comments:
            d["comment_details"].append({"slide": n, "author": author, "text": text})
        if s.section and deck.sections_checked:
            if not d["slide_sections"] or d["slide_sections"][-1]["name"] != s.section:
                d["slide_sections"].append({"name": s.section, "slides": []})
            d["slide_sections"][-1]["slides"].append(n)
    return {key: values[:DETAIL_LIMIT] for key, values in d.items()}


def deck_expect(deck, fmt="odp"):
    s = deck.slides
    return expect(probes=deck.probes or None, scripts=len(deck.macros) if deck.macros and fmt == "odp" else None,
        show={"slide_width_cm": round(deck.size[0], 3), "slide_height_cm": round(deck.size[1], 3)},
        comments=sum(len(x.comments) for x in s), **deck_details(deck),
        slides=len(s), texts=deck.texts[:40],
        shapes=sum(len(x.shapes) + len(x.groups) for x in s), images=sum(len(x.images) for x in s),
        tables=sum(1 for x in s if x.table), notes=sum(1 for x in s if x.notes),
        charts=[{"where": str(n + 1), "type": x.chart["type"], "series": len(x.chart["series"])} for n, x in enumerate(s) if x.chart],
        transitions=sum(1 for x in s if x.transition), animations=sum(len(x.animations) for x in s))
