import datetime
import math
import statistics
from decimal import Decimal, ROUND_HALF_UP

from ledger_functions import Catalogue, NOT_IN_FUNCTIONS_SHEETS, functions_in, ods_formula, plain, stable_name, xlsx_formula
from common import Result, TextSource, cell_expect, col_letter, color, expect, png, ref, serial, to_openformula, zip_add


class Formula:
    def __init__(self, text, value, check=True, compare_formula=True, tolerance=None, array=None):
        self.text = text
        self.value = value
        self.check = check
        self.compare_formula = compare_formula
        self.tolerance = tolerance
        self.array = array


class Sheet:
    def __init__(self, name):
        self.name = name
        self.cells = {}
        self.hidden_rows = set()
        self.validation_cells = {}
        self.styles = {}
        self.merges = []
        self.column_widths = {}
        self.row_heights = {}
        self.collapsed_rows = set()
        self.hidden_columns = set()
        self.row_group = None
        self.freeze = None
        self.comments = {}
        self.links = {}
        self.hidden = False
        self.tab_color = None
        self.protected = False
        self.print_setup = None
        self.column_group = None
        self.zoom = None
        self.grid_lines = True
        self.show_formulas = False
        self.right_to_left = False
        self.named_style = None
        self.row_breaks = []
        self.column_breaks = []
        self.overline_only_ods = False
        self.visible_comments = set()
        self.images = []
        self.shapes = []

    def set(self, row, col, value):
        self.cells[(row, col)] = value

    def extent(self):
        used = list(self.cells) + [(image["row"], image["col"]) for image in self.images]
        if not used:
            return 0, 0
        return max(r for r, _ in used) + 1, max(c for _, c in used) + 1


class Book:
    def __init__(self):
        self.sheets = []
        self.names = {}
        self.validations = []
        self.conditional = []
        self.charts = []
        self.filter = None
        self.pivot = None
        self.basic = []
        self.python = []
        self.properties = None
        self.structure_protected = False
        self.sheet_tabs = True
        self.headers = True
        self.iterative = False
        self.tables = []
        self.probes = []
        self.functions = []
        self.patches = {}

    def probe(self, id, tool, path, expected, sheet=None, args=None, compare=None, tolerance=None, location=None, what=None,
              formats=None):
        self.probes.append({"id": id, "sheet": sheet, "tool": tool, "args": args, "path": path, "expected": expected,
                            "compare": compare, "tolerance": tolerance, "location": location, "what": what, "formats": formats})

    def probes_for(self, fmt):
        return [{k: v for k, v in p.items() if k != "formats"} for p in self.probes if not p["formats"] or fmt in p["formats"]]

    def sheet(self, name):
        s = Sheet(name)
        self.sheets.append(s)
        return s

    def expected_cells(self):
        out = []
        for s in self.sheets:
            for (r, c), v in sorted(s.cells.items()):
                if isinstance(v, Formula) and v.check:
                    tol = v.tolerance
                    if tol is None and isinstance(v.value, float):
                        tol = max(1e-6, abs(v.value) * 1e-9)
                    out.append(cell_expect(s.name, ref(c, r), v.value, plain(v.text) if v.compare_formula else None, tol))
        return out


def round_half(x, digits):
    return float(Decimal(repr(x)).quantize(Decimal(1).scaleb(-digits), rounding=ROUND_HALF_UP))


def quote(name):
    if name.replace("_", "").isalnum() and name.isascii() and not name[0].isdigit():
        return name
    return "'" + name.replace("'", "''") + "'"


class Inputs:
    def __init__(self, rng, text, book):
        self.rng = rng
        s = book.sheet("Inputs")
        self.nums = [rng.randint(1, 500) for _ in range(20)]
        self.other = [round(rng.uniform(-50, 300), 2) for _ in range(20)]
        self.words = [text.words(1)[0] + rng.choice(["", " " + text.words(1)[0]]) for _ in range(10)]
        self.dates = [datetime.date(rng.randint(1995, 2030), rng.randint(1, 12), rng.randint(1, 28)) for _ in range(5)]
        self.keys = rng.sample(range(100, 999), 10)
        self.names = [text.words(1)[0] for _ in range(10)]
        self.prices = [round(rng.uniform(1, 900), 2) for _ in range(10)]
        for col, header in [(0, "Num"), (1, "Other"), (3, "Text"), (5, "Date"), (7, "Key"), (8, "Name"), (9, "Price")]:
            s.set(0, col, header)
        for i in range(20):
            s.set(i + 1, 0, self.nums[i])
            s.set(i + 1, 1, self.other[i])
        for i in range(10):
            s.set(i + 1, 3, self.words[i])
            s.set(i + 1, 7, self.keys[i])
            s.set(i + 1, 8, self.names[i])
            s.set(i + 1, 9, self.prices[i])
        for i in range(5):
            s.set(i + 1, 5, self.dates[i])
        db = book.sheet("Db")
        self.regions = ["North", "South", "East", "West"]
        self.db = [(rng.choice(self.regions), rng.randint(1, 120), round(rng.uniform(1, 99), 2)) for _ in range(30)]
        for c, h in enumerate(["Region", "Units", "Price"]):
            db.set(0, c, h)
        for r, row in enumerate(self.db):
            for c, v in enumerate(row):
                db.set(r + 1, c, v)
        self.crit_region = rng.choice(self.regions)
        self.crit_units = rng.randint(20, 90)
        db.set(0, 4, "Region")
        db.set(1, 4, self.crit_region)
        db.set(0, 6, "Units")
        db.set(1, 6, ">%d" % self.crit_units)

    def a(self, i):
        return "Inputs!A%d" % (i + 2)

    def pick(self, n=20):
        return self.rng.randrange(n)

    def span(self):
        a = self.rng.randrange(0, 15)
        b = self.rng.randrange(a + 1, 20)
        return a, b, "Inputs!A%d:A%d" % (a + 2, b + 2)


def fam_math(I):
    r = I.rng
    i, j = I.pick(), I.pick()
    a, b, rng_ = I.span()
    k = r.randint(2, 9)
    d = r.randint(0, 3)
    n = I.nums
    return r.choice([
        ("=SUM(%s)" % rng_, float(sum(n[a:b + 1]))),
        ("=PRODUCT(%s,Inputs!B%d)" % (I.a(i), j + 2), n[i] * I.other[j]),
        ("=ROUND(%s/7,%d)" % (I.a(i), d), round_half(n[i] / 7, d)),
        ("=MOD(%s,%d)" % (I.a(i), k), float(n[i] % k)),
        ("=POWER(%s,2)" % I.a(i), float(n[i] ** 2)),
        ("=ABS(Inputs!B%d)" % (j + 2), abs(I.other[j])),
        ("=INT(%s/%d)" % (I.a(i), k), float(math.floor(n[i] / k))),
        ("=SQRT(%s)" % I.a(i), math.sqrt(n[i])),
        ("=SUMPRODUCT(Inputs!A%d:A%d,Inputs!B%d:B%d)" % (a + 2, b + 2, a + 2, b + 2),
         sum(x * y for x, y in zip(n[a:b + 1], I.other[a:b + 1]))),
        ("=SUM(%s)*%d-%s" % (rng_, k, I.a(i)), float(sum(n[a:b + 1]) * k - n[i])),
    ])


def fam_stat(I):
    r = I.rng
    a, b, rng_ = I.span()
    vals = I.nums[a:b + 1]
    t = r.randint(50, 450)
    k = r.randint(1, len(vals))
    options = [
        ("=AVERAGE(%s)" % rng_, statistics.fmean(vals)),
        ("=MAX(%s)" % rng_, float(max(vals))),
        ("=MIN(%s)" % rng_, float(min(vals))),
        ("=COUNT(%s)" % rng_, float(len(vals))),
        ("=MEDIAN(%s)" % rng_, float(statistics.median(vals))),
        ("=COUNTIF(%s,\">%d\")" % (rng_, t), float(sum(1 for v in vals if v > t))),
        ("=LARGE(%s,%d)" % (rng_, k), float(sorted(vals, reverse=True)[k - 1])),
        ("=SMALL(%s,%d)" % (rng_, k), float(sorted(vals)[k - 1])),
    ]
    if len(vals) > 1:
        options += [("=STDEV(%s)" % rng_, statistics.stdev(vals)), ("=VAR(%s)" % rng_, statistics.variance(vals))]
    return r.choice(options)


def fam_text(I):
    r = I.rng
    i, j = r.randrange(10), r.randrange(10)
    w, v = I.words[i], I.words[j]
    t = lambda k: "Inputs!D%d" % (k + 2)
    n = r.randint(1, 4)
    ch = w[0]
    return r.choice([
        ("=LEN(%s)" % t(i), float(len(w))),
        ("=UPPER(%s)" % t(i), w.upper()),
        ("=LOWER(%s)" % t(i), w.lower()),
        ("=LEFT(%s,%d)" % (t(i), n), w[:n]),
        ("=RIGHT(%s,%d)" % (t(i), n), w[-n:]),
        ("=MID(%s,2,%d)" % (t(i), n), w[1:1 + n]),
        ("=CONCATENATE(%s,\" | \",%s)" % (t(i), t(j)), w + " | " + v),
        ("=REPT(%s,2)" % t(i), w * 2),
        ("=SUBSTITUTE(%s,\"%s\",\"#\")" % (t(i), ch), w.replace(ch, "#")),
        ("=EXACT(%s,%s)" % (t(i), t(j)), w == v),
        ("=%s&\"-\"&LEN(%s)" % (t(i), t(j)), "%s-%d" % (w, len(v))),
    ])


def edate(d, months):
    m = d.month - 1 + months
    y, m = d.year + m // 12, m % 12 + 1
    last = (datetime.date(y + (m == 12), m % 12 + 1, 1) - datetime.timedelta(days=1)).day
    return datetime.date(y, m, min(d.day, last))


def eomonth(d, months):
    e = edate(d.replace(day=1), months)
    return datetime.date(e.year + (e.month == 12), e.month % 12 + 1, 1) - datetime.timedelta(days=1)


def fam_date(I):
    r = I.rng
    i, j = r.randrange(5), r.randrange(5)
    d, e = I.dates[i], I.dates[j]
    f = lambda k: "Inputs!F%d" % (k + 2)
    k = r.randint(-14, 14)
    y, m, dd = r.randint(1990, 2040), r.randint(1, 12), r.randint(1, 28)
    return r.choice([
        ("=YEAR(%s)" % f(i), float(d.year)),
        ("=MONTH(%s)" % f(i), float(d.month)),
        ("=DAY(%s)" % f(i), float(d.day)),
        ("=WEEKDAY(%s)" % f(i), float((d.weekday() + 1) % 7 + 1)),
        ("=%s-%s" % (f(i), f(j)), float((d - e).days)),
        ("=DATE(%d,%d,%d)" % (y, m, dd), float(serial(datetime.date(y, m, dd)))),
        ("=EDATE(%s,%d)" % (f(i), k), float(serial(edate(d, k)))),
        ("=EOMONTH(%s,%d)" % (f(i), k), float(serial(eomonth(d, k)))),
        ("=YEAR(%s)*100+MONTH(%s)" % (f(i), f(j)), float(d.year * 100 + e.month)),
    ])


def fam_lookup(I):
    r = I.rng
    i = r.randrange(10)
    key = I.keys[i]
    c = r.randint(1, 3)
    table = [I.keys, I.names, I.prices]
    return r.choice([
        ("=VLOOKUP(%d,Inputs!H2:J11,2,0)" % key, I.names[i]),
        ("=VLOOKUP(%d,Inputs!H2:J11,3,0)" % key, I.prices[i]),
        ("=INDEX(Inputs!H2:J11,%d,%d)" % (i + 1, c), float(table[c - 1][i]) if c != 2 else I.names[i]),
        ("=MATCH(%d,Inputs!H2:H11,0)" % key, float(i + 1)),
        ("=HLOOKUP(\"Price\",Inputs!H1:J11,%d,0)" % (i + 2), I.prices[i]),
        ("=CHOOSE(%d,\"alpha\",\"beta\",\"gamma\")" % (i % 3 + 1), ["alpha", "beta", "gamma"][i % 3]),
        ("=INDEX(Inputs!I2:I11,MATCH(%d,Inputs!H2:H11,0))" % key, I.names[i]),
    ])


def fam_logical(I):
    r = I.rng
    i, j = I.pick(), I.pick()
    x, y = I.nums[i], I.nums[j]
    t, u = r.randint(1, 500), r.randint(1, 500)
    return r.choice([
        ("=IF(%s>%s,\"yes\",\"no\")" % (I.a(i), I.a(j)), "yes" if x > y else "no"),
        ("=AND(%s>%d,%s<%d)" % (I.a(i), t, I.a(j), u), x > t and y < u),
        ("=OR(%s>%d,%s<%d)" % (I.a(i), t, I.a(j), u), x > t or y < u),
        ("=NOT(%s>%d)" % (I.a(i), t), not x > t),
        ("=IFERROR(%s/0,\"err\")" % I.a(i), "err"),
        ("=IF(AND(%s>%d,%s>%d),%s,%s)" % (I.a(i), t, I.a(j), u, I.a(i), I.a(j)),
         float(x if (x > t and y > u) else y)),
        ("=IF(%s=%d,1,IF(%s>%d,2,3))" % (I.a(i), x, I.a(j), t), 1.0),
    ])


def fam_financial(I):
    r = I.rng
    rate = r.choice([0.02, 0.03, 0.045, 0.05, 0.06, 0.08])
    n = r.randint(6, 60)
    pv = r.randint(1000, 50000)
    pmt = r.randint(50, 900)
    a, b, rng_ = I.span()
    g = (1 + rate / 12) ** n
    h = (1 + rate) ** n
    vals = I.nums[a:b + 1]
    return r.choice([
        ("=PMT(%s/12,%d,%d)" % (rate, n, pv), -(pv * g) * (rate / 12) / (g - 1)),
        ("=FV(%s,%d,%d)" % (rate, n, -pmt), pmt * (h - 1) / rate),
        ("=PV(%s,%d,%d)" % (rate, n, -pmt), pmt * (1 - (1 + rate) ** -n) / rate),
        ("=NPV(%s,%s)" % (rate, rng_), sum(v / (1 + rate) ** (k + 1) for k, v in enumerate(vals))),
        ("=FV(%s/12,%d,0,%d)" % (rate, n, -pv), pv * g),
    ])


def fam_information(I):
    r = I.rng
    i = I.pick()
    k = r.randrange(10)
    return r.choice([
        ("=ISNUMBER(%s)" % I.a(i), True),
        ("=ISTEXT(Inputs!D%d)" % (k + 2), True),
        ("=ISNUMBER(Inputs!D%d)" % (k + 2), False),
        ("=ISBLANK(Inputs!Z%d)" % r.randint(50, 99), True),
        ("=ISEVEN(%s)" % I.a(i), I.nums[i] % 2 == 0),
        ("=ISODD(%s)" % I.a(i), I.nums[i] % 2 == 1),
        ("=ISERROR(1/0)", True),
        ("=N(%s)" % I.a(i), float(I.nums[i])),
        ("=ISLOGICAL(%s>1)" % I.a(i), True),
    ])


def fam_engineering(I):
    r = I.rng
    v = r.randint(1, 511)
    h = r.randint(16, 60000)
    return r.choice([
        ("=DEC2BIN(%d)" % v, format(v, "b")),
        ("=DEC2HEX(%d)" % h, format(h, "X")),
        ("=HEX2DEC(\"%s\")" % format(h, "X"), float(h)),
        ("=BIN2DEC(\"%s\")" % format(v, "b"), float(v)),
        ("=DEC2OCT(%d)" % h, format(h, "o")),
        ("=OCT2DEC(\"%s\")" % format(h, "o"), float(h)),
        ("=DELTA(%d,%d)" % (v, v), 1.0),
        ("=DELTA(%d,%d)" % (v, v + 1), 0.0),
        ("=GESTEP(%d,%d)" % (v, h), 1.0 if v >= h else 0.0),
    ])


def fam_database(I):
    r = I.rng
    region = [row for row in I.db if row[0] == I.crit_region]
    units = [row for row in I.db if row[1] > I.crit_units]
    choice = r.choice([
        ("=DSUM(Db!A1:C31,\"Units\",Db!E1:E2)", float(sum(x[1] for x in region))),
        ("=DCOUNT(Db!A1:C31,\"Price\",Db!G1:G2)", float(len(units))),
        ("=DMAX(Db!A1:C31,\"Price\",Db!E1:E2)", max((x[2] for x in region), default=0.0)),
        ("=DMIN(Db!A1:C31,\"Units\",Db!G1:G2)", float(min((x[1] for x in units), default=0))),
        ("=DSUM(Db!A1:C31,\"Price\",Db!G1:G2)", sum(x[2] for x in units)),
    ])
    if choice[0].startswith("=DMAX") and not region:
        return ("=DCOUNTA(Db!A1:C31,\"Region\",Db!E1:E2)", 0.0)
    return choice


FAMILIES = {
    "Math": fam_math, "Statistical": fam_stat, "Text": fam_text, "Date": fam_date, "Lookup": fam_lookup,
    "Logical": fam_logical, "Financial": fam_financial, "Information": fam_information,
    "Engineering": fam_engineering, "Database": fam_database,
}


def build_formulas(rng, text, index):
    book = Book()
    I = Inputs(rng, text, book)
    names = list(FAMILIES)
    chosen = [names[index % len(names)]] + rng.sample(names, rng.randint(2, 6))
    chosen = list(dict.fromkeys(chosen))
    for fam in chosen:
        s = book.sheet(fam)
        s.set(0, 0, "Formula")
        s.set(0, 1, "Result")
        for row in range(1, rng.randint(8, 20)):
            f, v = FAMILIES[fam](I)
            if isinstance(v, int) and not isinstance(v, bool):
                v = float(v)
            s.set(row, 0, f[1:])
            s.set(row, 1, Formula(f, v))
    return book, "Formula families: " + ", ".join(chosen) + "; inputs on 'Inputs' and 'Db', cross-sheet references."


def data_block(rng, text, sheet, rows, series, start_row=0, kind="int"):
    cats = [text.words(1)[0][:10] + " %d" % (i + 1) for i in range(rows)]
    names = [text.words(1)[0].capitalize() + str(k) for k in range(series)]
    sheet.set(start_row, 0, "Category")
    for k, n in enumerate(names):
        sheet.set(start_row, k + 1, n)
    for i in range(rows):
        sheet.set(start_row + i + 1, 0, cats[i])
        for k in range(series):
            sheet.set(start_row + i + 1, k + 1, rng.randint(5, 400) if kind == "int" else round(rng.uniform(1, 100), 2))
    return cats, names


CHART_TYPES = ["column", "bar", "line", "area", "pie", "doughnut", "scatter", "radar", "stock", "combo"]


def build_charts(rng, text, index):
    book = Book()
    count = rng.randint(1, 3)
    for n in range(count):
        kind = CHART_TYPES[(index + n * 3) % len(CHART_TYPES)]
        s = book.sheet("Chart %d %s" % (n + 1, kind))
        rows = rng.randint(4, 14)
        if kind == "stock":
            s.set(0, 0, "Date")
            for k, h in enumerate(["Open", "High", "Low", "Close"]):
                s.set(0, k + 1, h)
            day = datetime.date(2024, rng.randint(1, 12), 1)
            price = rng.uniform(20, 200)
            for i in range(rows):
                o = price
                c = max(1, o + rng.uniform(-8, 8))
                hi = max(o, c) + rng.uniform(0, 5)
                lo = max(0.5, min(o, c) - rng.uniform(0, 5))
                s.set(i + 1, 0, day + datetime.timedelta(days=i))
                for k, v in enumerate([o, hi, lo, c]):
                    s.set(i + 1, k + 1, round(v, 2))
                price = c
            series = 4
        else:
            series = 1 if kind == "pie" else rng.randint(2, 4) if kind != "doughnut" else rng.randint(1, 2)
            if kind == "combo":
                series = rng.randint(2, 4)
            data_block(rng, text, s, rows, series, kind="float" if kind == "scatter" else "int")
            if kind == "scatter":
                for i in range(rows):
                    s.set(i + 1, 0, round(rng.uniform(0, 50), 2))
                s.set(0, 0, "X")
        title = text.title()
        book.charts.append({"sheet": s, "type": kind, "rows": rows, "series": series if kind != "scatter" else series,
                            "title": title, "style": rng.randint(1, 48)})
        tot = s.extent()
        s.set(rows + 2, 0, "Total")
        for k in range(1, tot[1]):
            col = col_letter(k)
            vals = [s.cells[(i + 1, k)] for i in range(rows)]
            s.set(rows + 2, k, Formula("=SUM(%s2:%s%d)" % (col, col, rows + 1), float(sum(vals))))
    return book, "Charts: " + ", ".join(c["type"] for c in book.charts) + "; titles, legends, totals row."


def grid(rng, sheet, rows, cols, lo=-100, hi=1000):
    for c in range(cols):
        sheet.set(0, c, "C%d" % (c + 1))
    for r in range(1, rows + 1):
        for c in range(cols):
            sheet.set(r, c, rng.randint(lo, hi))


def build_conditional(rng, text, index):
    book = Book()
    s = book.sheet("Data")
    rows, cols = rng.randint(15, 60), rng.randint(4, 10)
    grid(rng, s, rows, cols)
    kinds = ["cellIs", "colorScale", "dataBar", "iconSet", "formula", "top10", "duplicate", "text"]
    for k in range(rng.randint(3, 8)):
        c = rng.randrange(cols)
        rg = "%s2:%s%d" % (col_letter(c), col_letter(c), rows + 1)
        book.conditional.append({"range": rg, "kind": kinds[(index + k) % len(kinds)], "value": rng.randint(0, 800),
                                 "color": color(rng), "col": col_letter(c)})
    s2 = book.sheet("Words")
    for r in range(rng.randint(10, 30)):
        s2.set(r, 0, text.phrase(2))
    s.set(rows + 2, 0, Formula("=SUM(A2:A%d)" % (rows + 1), float(sum(s.cells[(r, 0)] for r in range(1, rows + 1)))))
    for cf in book.conditional:
        conditional_probe(book, cf)
    return book, "Conditional formats: " + ", ".join(c["kind"] for c in book.conditional) + " (count = rules; each rule's kind and details are probed)."


CONDITIONAL_PROBES = {
    "cellIs": ("[Operator=GreaterThan].Operands.*", "value", "equals"),
    "colorScale": ("[Visual=ColorScale].RangeText", "range", "icontains"),
    "dataBar": ("[Visual=DataBar].RangeText", "range", "icontains"),
    "iconSet": ("[Visual=IconSet].RangeText", "range", "icontains"),
    "formula": ("*", "formula", "icontains"),
    "top10": ("[Operator=TopItems].RangeText", "range", "icontains"),
    "duplicate": ("[Operator=Duplicate].RangeText", "range", "icontains"),
    "text": ("[Operator=Between].Operands.*", "value", "equals"),
}


def conditional_probe(book, cf):
    path, source, compare = CONDITIONAL_PROBES[cf["kind"]]
    wanted = {"value": str(cf["value"]), "range": cf["range"], "formula": "MOD(%s2" % cf["col"]}[source]
    book.probe("ledger.conditional." + cf["kind"], "ledger_rules_List", path, wanted, sheet="Data", compare=compare,
               location="Data!" + cf["range"], what="conditional format rule of kind " + cf["kind"])


def build_validation(rng, text, index):
    book = Book()
    s = book.sheet("Form")
    s.set(0, 0, "Field")
    s.set(0, 1, "Value")
    choices = [text.words(1)[0] for _ in range(rng.randint(3, 6))]
    choices = list(dict.fromkeys(choices))
    lists = book.sheet("Lists")
    for i, w in enumerate(choices):
        lists.set(i, 0, w)
    kinds = ["list", "listRange", "whole", "decimal", "date", "textLength", "custom"]
    row = 1
    for k in range(rng.randint(3, 9)):
        kind = kinds[(index + k) % len(kinds)]
        lo, hi = rng.randint(0, 50), rng.randint(60, 500)
        v = {"kind": kind, "lo": lo, "hi": hi, "choices": choices, "count": len(choices),
             "cell": (row, 1), "title": text.title(), "message": text.sentence(), "error": text.sentence()}
        s.set(row, 0, "%s %s" % (kind, text.words(1)[0]))
        if kind in ("list", "listRange"):
            s.set(row, 1, choices[0])
        elif kind == "date":
            s.set(row, 1, datetime.date(2025, 6, 1))
            v["lo"], v["hi"] = serial(datetime.date(2025, 1, 1)), serial(datetime.date(2025, 12, 31))
        elif kind == "textLength":
            s.set(row, 1, "abc")
        else:
            s.set(row, 1, lo + 1)
        book.validations.append(v)
        s.validation_cells[(row, 1)] = len(book.validations) - 1
        row += 1
    for v in book.validations:
        validation_probe(book, v)
    return book, "Validations: " + ", ".join(v["kind"] for v in book.validations) + ", with input help and error alerts " \
                 "(each rule's kind, limits and input help are probed)."


def validation_probe(book, v):
    where = "Form!" + ref(v["cell"][1], v["cell"][0])
    kind = v["kind"]
    model = {"list": "List", "listRange": "List", "whole": "WholeNumber", "decimal": "Decimal", "date": "Date",
             "textLength": "TextLength", "custom": "Custom"}[kind]
    checks = {
        "list": ("[Kind=List].ListValues.*", v["choices"][0], "equals"),
        "listRange": ("[Kind=List].FirstFormula", "$A$%d" % v["count"], "icontains"),
        "whole": ("[Kind=WholeNumber].FirstFormula", str(v["lo"]), "icontains"),
        "decimal": ("[Kind=Decimal].Operator", "Greater", "equals"),
        "date": ("[Kind=Date].Operator", "Between", "equals"),
        "textLength": ("[Kind=TextLength].Operator", "LessOrEqual", "equals"),
        "custom": ("[Kind=Custom].FirstFormula", "MOD(B%d" % (v["cell"][0] + 1), "icontains"),
    }
    path, wanted, compare = checks[kind]
    book.probe("ledger.validation." + kind, "ledger_validation_List", path, wanted, sheet="Form", compare=compare,
               location=where, what="validation rule of kind " + model)
    book.probe("ledger.validation.inputtitle", "ledger_validation_List", "[Kind=%s].InputTitle" % model, v["title"][:32],
               sheet="Form", location=where, what="validation input help title")


def build_pivot(rng, text, index):
    book = Book()
    s = book.sheet("Data")
    regions = list(dict.fromkeys(text.words(1)[0] for _ in range(rng.randint(3, 5))))
    products = list(dict.fromkeys(text.words(1)[0].upper() for _ in range(rng.randint(2, 4))))
    for c, h in enumerate(["Region", "Product", "Units", "Revenue"]):
        s.set(0, c, h)
    rows = rng.randint(30, 120)
    data = []
    for r in range(rows):
        row = (rng.choice(regions), rng.choice(products), rng.randint(1, 50), round(rng.uniform(10, 999), 2))
        data.append(row)
        for c, v in enumerate(row):
            s.set(r + 1, c, v)
    summary = book.sheet("Summary")
    summary.set(0, 0, "Region")
    summary.set(0, 1, "Units")
    summary.set(0, 2, "Revenue")
    summary.set(0, 3, "Count")
    summary.set(0, 4, "Average")
    n = rows + 1
    for i, reg in enumerate(regions):
        rr = [d for d in data if d[0] == reg]
        summary.set(i + 1, 0, reg)
        summary.set(i + 1, 1, Formula("=SUMIF(Data!A2:A%d,A%d,Data!C2:C%d)" % (n, i + 2, n), float(sum(d[2] for d in rr))))
        summary.set(i + 1, 2, Formula("=SUMIF(Data!A2:A%d,A%d,Data!D2:D%d)" % (n, i + 2, n), sum(d[3] for d in rr)))
        summary.set(i + 1, 3, Formula("=COUNTIF(Data!A2:A%d,A%d)" % (n, i + 2), float(len(rr))))
        summary.set(i + 1, 4, Formula("=AVERAGEIF(Data!A2:A%d,A%d,Data!C2:C%d)" % (n, i + 2, n),
                                      statistics.fmean(d[2] for d in rr) if rr else 0.0, check=bool(rr)))
    p = products[0]
    summary.set(len(regions) + 2, 0, p)
    summary.set(len(regions) + 2, 1, Formula(
        "=SUMIFS(Data!C2:C%d,Data!B2:B%d,\"%s\",Data!A2:A%d,\"%s\")" % (n, n, p, n, regions[0]),
        float(sum(d[2] for d in data if d[1] == p and d[0] == regions[0]))))
    totals = {}
    for d in data:
        totals.setdefault(d[0], {}).setdefault(d[1], 0)
        totals[d[0]][d[1]] += d[2]
    book.pivot = {"rows": rows, "regions": regions, "products": products, "totals": totals}
    summary.set(len(regions) + 3, 0, "GETPIVOTDATA")
    summary.set(len(regions) + 3, 1, Formula('=GETPIVOTDATA("Units",Pivot!A1,"Region","%s")' % regions[0],
                                             float(sum(totals.get(regions[0], {}).values()))))
    book.functions.append("GETPIVOTDATA")
    book.probe("ledger.pivot.count", "ledger_book_Describe", "Pivots.#", 1, what="pivot tables")
    book.sheet("Pivot")
    import ledger_tools
    book.patches = {"ods": lambda path: ledger_tools.pivot_chart_ods(path, len(regions) + 3, products),
                    "xlsx": ledger_tools.pivot_calculated_field_xlsx}
    book.probe("ledger.pivot.calculated", "ledger_book_Describe", "Pivots.0.CalculatedFields", "Revenue/Units", compare="contains",
               location="Pivot", what="calculated pivot field Price = Revenue/Units", formats=["xlsx"])
    book.probe("ledger.pivot.chart", "ledger_objects_Describe", "Content.PivotSource", "DataPilot", sheet="Pivot",
               args={"id": "PivotChart"}, compare="icontains", location="Pivot", what="pivot chart linked to the pivot table")
    return book, ("Pivot over Region x Product summing Units with a pivot chart linked to it, plus SUMIF/COUNTIF/AVERAGEIF/SUMIFS "
                  "summaries.")


def build_filters(rng, text, index):
    book = Book()
    s = book.sheet("Table")
    heads = ["Id", "Name", "Group", "Amount", "Score"]
    for c, h in enumerate(heads):
        s.set(0, c, h)
    groups = list(dict.fromkeys(text.words(1)[0] for _ in range(rng.randint(2, 5))))
    rows = [(i + 1, text.words(1)[0], rng.choice(groups), rng.randint(1, 9999), round(rng.uniform(0, 100), 1))
            for i in range(rng.randint(20, 200))]
    key = rng.choice([3, 4, 0])
    desc = rng.random() < 0.5
    rows.sort(key=lambda x: x[key], reverse=desc)
    keep = rng.choice(groups)
    for r, row in enumerate(rows):
        for c, v in enumerate(row):
            s.set(r + 1, c, v)
        if row[2] != keep:
            s.hidden_rows.add(r + 1)
    n = len(rows) + 1
    visible = [x for x in rows if x[2] == keep]
    s.set(n + 1, 2, "Visible sum")
    s.set(n + 1, 3, Formula("=SUBTOTAL(109,D2:D%d)" % n, float(sum(x[3] for x in visible))))
    s.set(n + 2, 2, "All sum")
    s.set(n + 2, 3, Formula("=SUM(D2:D%d)" % n, float(sum(x[3] for x in rows))))
    s.set(n + 3, 2, "Visible count")
    s.set(n + 3, 3, Formula("=SUBTOTAL(103,B2:B%d)" % n, float(len(visible))))
    book.probe("ledger.filter.autofilter", "ledger_filter_State", "AutoFilter", None, sheet="Table", compare="exists",
               location="Table!A1:E%d" % n, what="autofilter")
    book.probe("ledger.filter.hidden", "ledger_cells_Rows", "*.Filtered", True, sheet="Table", args={"first": 2, "count": n - 1},
               location="Table!A2:E%d" % n, what="rows hidden by the filter")
    book.filter = {"sheet": s, "range": "A1:E%d" % n, "rows": n, "key": key, "desc": desc, "keep": keep}
    return book, "Sorted by %s (%s), autofilter on Group = %s with filtered rows hidden; SUBTOTAL over visible rows." % (
        heads[key], "descending" if desc else "ascending", keep)


SHEET_NAME_STYLES = [
    lambda t, r: t.title(),
    lambda t, r: "%d %s" % (r.randint(1990, 2030), t.words(1)[0]),
    lambda t, r: t.words(1)[0] + "'s data",
    lambda t, r: (t.phrase(8).replace(" ", "_"))[:31],
    lambda t, r: t.exotic("zh", 3)[:20],
    lambda t, r: t.exotic("ar", 2)[:20],
    lambda t, r: "Q%d-%s (draft)" % (r.randint(1, 4), t.words(1)[0]),
    lambda t, r: t.exotic("ru", 2)[:20],
    lambda t, r: "#%d & %s" % (r.randint(1, 99), t.words(1)[0]),
]


def build_multisheet(rng, text, index):
    book = Book()
    names = []
    for k in range(rng.randint(5, 14)):
        while True:
            name = SHEET_NAME_STYLES[(index + k) % len(SHEET_NAME_STYLES)](text, rng).strip().strip("'")
            name = "".join(ch for ch in name if ch not in "[]:*?/\\")[:31].strip()
            if name and name.lower() not in [n.lower() for n in names] and name.lower() != "summary":
                break
        names.append(name)
    values = {}
    for name in names:
        s = book.sheet(name)
        vals = [rng.randint(1, 1000) for _ in range(10)]
        values[name] = vals
        for i, v in enumerate(vals):
            s.set(i, 0, v)
        s.set(0, 1, text.phrase(3))
    summary = book.sheet("Summary")
    row = 0
    for name in names:
        q = quote(name)
        i = rng.randrange(10)
        summary.set(row, 0, name)
        summary.set(row, 1, Formula("=SUM(%s!A1:A10)" % q, float(sum(values[name]))))
        summary.set(row, 2, Formula("=%s!A%d*2" % (q, i + 1), float(values[name][i] * 2)))
        row += 1
    a, b = rng.sample(names, 2)
    summary.set(row, 1, Formula("=%s!A1+%s!A2" % (quote(a), quote(b)), float(values[a][0] + values[b][1])))
    pool = ["Revenue", "Costs", "Margin", "Forecast", "Baseline", "Inventory", "Budget"]
    for nm in rng.sample(pool, rng.randint(2, 5)):
        sheet = rng.choice(names)
        book.names[nm] = (sheet, "$A$1:$A$10")
        row += 1
        summary.set(row, 0, nm)
        summary.set(row, 1, Formula("=SUM(%s)" % nm, float(sum(values[sheet]))))
        summary.set(row, 2, Formula("=MAX(%s)-MIN(%s)" % (nm, nm), float(max(values[sheet]) - min(values[sheet]))))
    return book, "%d sheets with unusual names (spaces, apostrophes, CJK, Arabic, Cyrillic, digits), cross-sheet and named-range formulas." % (len(names) + 1)


def build_large(rng, text, index):
    book = Book()
    s = book.sheet("Data")
    rows = rng.randint(1500, 3000)
    cols = rng.randint(10, 16)
    words = text.words(50)
    base = datetime.date(2020, 1, 1)
    kinds = ["int"] * (cols - 3) + ["float", "text", "date"]
    rng.shuffle(kinds)
    for c in range(cols):
        s.set(0, c, "%s_%d" % (kinds[c], c))
    sums = [0.0] * cols
    for r in range(1, rows + 1):
        for c, k in enumerate(kinds):
            if k == "int":
                v = rng.randint(-1000, 100000)
                sums[c] += v
            elif k == "float":
                v = round(rng.uniform(0, 1000), 3)
                sums[c] += v
            elif k == "text":
                v = words[rng.randrange(50)]
            else:
                v = base + datetime.timedelta(days=rng.randint(0, 3000))
            s.set(r, c, v)
    for c, k in enumerate(kinds):
        if k in ("int", "float"):
            col = col_letter(c)
            s.set(rows + 1, c, Formula("=SUM(%s2:%s%d)" % (col, col, rows + 1), float(sums[c])))
    st = book.sheet("Stats")
    num = [c for c, k in enumerate(kinds) if k == "int"]
    for i, c in enumerate(num[:6]):
        col = col_letter(c)
        vals = [s.cells[(r, c)] for r in range(1, rows + 1)]
        st.set(i, 0, Formula("=MAX(Data!%s2:%s%d)" % (col, col, rows + 1), float(max(vals))))
        st.set(i, 1, Formula("=COUNTIF(Data!%s2:%s%d,\">50000\")" % (col, col, rows + 1),
                             float(sum(1 for v in vals if v > 50000))))
        st.set(i, 2, Formula("=AVERAGE(Data!%s2:%s%d)" % (col, col, rows + 1), statistics.fmean(vals)))
    return book, "%d x %d data cells (%d cells) with column sums and statistics." % (rows, cols, rows * cols)


BASIC_TEMPLATES = [
    'Sub {name}()\n    Dim oSheet As Object\n    oSheet = ThisComponent.Sheets.getByIndex(0)\n    oSheet.getCellByPosition({c}, {r}).setValue({v})\nEnd Sub\n',
    'Function {name}(x As Double) As Double\n    {name} = x * {v} + {c}\nEnd Function\n',
    'Sub {name}()\n    Dim i As Integer\n    For i = 0 To {r}\n        ThisComponent.Sheets.getByIndex(0).getCellByPosition({c}, i).setString("{w}" & i)\n    Next i\nEnd Sub\n',
]

PYTHON_TEMPLATE = '''def {name}(*args):
    doc = XSCRIPTCONTEXT.getDocument()
    sheet = doc.Sheets.getByIndex(0)
    sheet.getCellByPosition({c}, {r}).setValue({v})


g_exportedScripts = ({name},)
'''


def build_macros(rng, text, index):
    book = Book()
    s = book.sheet("Macros")
    vals = [rng.randint(1, 100) for _ in range(rng.randint(5, 20))]
    for i, v in enumerate(vals):
        s.set(i, 0, v)
    s.set(len(vals), 0, Formula("=SUM(A1:A%d)" % len(vals), float(sum(vals))))
    s.set(0, 2, text.sentence())
    for m in range(rng.randint(1, 3)):
        body = "".join(rng.choice(BASIC_TEMPLATES).format(
            name="Proc%d_%d" % (m, k), c=rng.randint(3, 9), r=rng.randint(1, 30), v=rng.randint(1, 999),
            w=text.words(1)[0].replace('"', "")) for k in range(rng.randint(1, 4)))
        book.basic.append(("Module%d" % (m + 1), "REM  %s\n\n" % text.sentence() + body))
    for p in range(rng.randint(0, 2)):
        book.python.append(("script%d.py" % (p + 1), PYTHON_TEMPLATE.format(
            name="run_%d" % p, c=rng.randint(3, 9), r=rng.randint(1, 30), v=rng.randint(1, 999))))
    return book, "Embedded macro modules (%d) and Python scripts (%d); content must survive opening and saving." % (
        len(book.basic), len(book.python))


FUNCTION_FAMILIES = ["Math", "Statistical", "Distributions", "Text", "Date", "Lookup", "Logical", "Financial",
                     "Information", "Engineering", "Database", "Arrays", "Compatibility"]


def build_functions(rng, text, index):
    book = Book()
    data = book.sheet("FnData")
    sheets = {family: book.sheet("Fn" + family) for family in FUNCTION_FAMILIES}
    catalogue = Catalogue(rng, 1, len(book.sheets)).build()
    for (r, c), v in catalogue.data.items():
        data.set(r, c, v)
    data.set(0, 17, Formula("=1+2", 3.0))
    data.set(0, 20, Formula("=U2*2", 2.0))
    rows = {family: 1 for family in FUNCTION_FAMILIES}
    for family in FUNCTION_FAMILIES:
        sheets[family].set(0, 0, "Function")
        sheets[family].set(0, 1, "Result")
        sheets[family].set(0, 2, "Check")
    for entry in catalogue.entries:
        s = sheets[entry.family]
        row = rows[entry.family]
        rows[entry.family] += 1
        s.set(row, 0, entry.name)
        compare = stable_name(entry.name) and "~" not in entry.formula and all(stable_name(n) for n in functions_in(entry.formula))
        s.set(row, 1, Formula(entry.formula, entry.value, compare_formula=compare, tolerance=entry.tolerance))
        s.set(row, 2, "property" if entry.kind == "property" else "value")
        book.functions.append(entry.name)
    return book, "Every spreadsheet function in at least one formula (%d formulas over %d family sheets, inputs on FnData); " \
                 "values computed in Python, volatile and environment functions checked through properties." % (
                     len(catalogue.entries), len(FUNCTION_FAMILIES))


NUMBER_FORMATS = [("0.00", 1234.5678, "0.00"), ("0.0%", 0.256, "%"), ("#,##0", 1234567, "#,##0"), ("yyyy-mm-dd", 45000, "yy"),
                  ("$#,##0.00", 99.5, "$"), ("0.00E+00", 123456.0, "E+"), ("hh:mm:ss", 0.5, "ss"), ("@", "text", "@")]
FONTS = ["Liberation Sans", "Liberation Serif", "DejaVu Sans Mono"]


def build_formatting(rng, text, index):
    book = Book()
    s = book.sheet("Format")
    s.set(0, 0, "Item")
    s.set(0, 1, "Styled")
    for r in range(1, 24):
        s.set(r, 0, text.words(1)[0] + " %d" % r)
        s.set(r, 1, rng.randint(1, 999))
    probe = book.probe
    specs = [
        ("bold", {"bold": True}, "Style.Font.Bold", True, None),
        ("italic", {"italic": True}, "Style.Font.Italic", True, None),
        ("underline", {"underline": True}, "Style.Font.Underline", True, None),
        ("strike", {"strike": True}, "Style.Font.Strikethrough", True, None),
        ("size", {"size": rng.choice([8, 14, 18, 24])}, "Style.Font.Size", None, None),
        ("font", {"font": rng.choice(FONTS)}, "Style.Font.Family", None, None),
        ("color", {"color": color(rng)}, "Style.Font.ColorHex", None, "iequals"),
        ("background", {"background": color(rng)}, "Style.BackgroundHex", None, "iequals"),
        ("align", {"align": rng.choice(["center", "right"])}, "Style.Horizontal", None, "iequals"),
        ("wrap", {"wrap": True}, "Style.WrapText", True, None),
        ("rotation", {"rotation": rng.choice([45, 90])}, "Style.RotationDegrees", None, None),
        ("border", {"border": True}, "Style.Borders.Left.Style", "None", "differs"),
        ("valign", {"valign": "top"}, "Style.Vertical", "Top", "iequals"),
        ("indent", {"indent": 2}, "Style.Indent", 1, "atleast"),
        ("doubleunderline", {"double_underline": True}, "Style.Font.DoubleUnderline", True, None),
        ("superscript", {"script": "superscript"}, "Style.Font.Script", "Superscript", "iequals"),
        ("subscript", {"script": "subscript"}, "Style.Font.Script", "Subscript", "iequals"),
        ("shadow", {"shadow": True}, "Style.Font.Shadow", True, None),
        ("outline", {"outline": True}, "Style.Font.Outline", True, None),
        ("justify", {"align": "justify"}, "Style.Horizontal", "Justify", "iequals"),
    ]
    if index % 2 == 0:
        specs.append(("overline", {"overline": True}, "Style.Font.Overline", True, None))
    only_ods = {"overline"}
    for r, (key, style, path, expected, compare) in enumerate(specs, start=1):
        if expected is None:
            expected = list(style.values())[0]
        if key == "color" or key == "background":
            expected = "#" + style[key]
        if key == "overline":
            s.overline_only_ods = True
        s.styles[(r, 1)] = style
        probe("ledger.style." + key, "ledger_cells_Info", path, expected, sheet="Format", args={"reference": "B%d" % (r + 1)},
              compare=compare, location="Format!B%d" % (r + 1), what="cell style " + key, formats=["ods"] if key in only_ods else None)
    n = book.sheet("Numbers")
    for r, (code, value, part) in enumerate(NUMBER_FORMATS):
        n.set(r, 0, value)
        n.styles[(r, 0)] = {"number_format": code}
        probe("ledger.numberformat.code", "ledger_cells_Info", "NumberFormat", part, sheet="Numbers",
              args={"reference": "A%d" % (r + 1)}, compare="icontains", location="Numbers!A%d" % (r + 1), what="number format " + code)
    s.merges.append("D2:E3")
    s.set(1, 3, "merged " + text.words(1)[0])
    probe("ledger.merges.range", "ledger_cells_Info", "MergedRange", "D2:E3", sheet="Format", args={"reference": "D2"},
          location="Format!D2", what="merged cells")
    width = rng.choice([30, 45, 60])
    s.column_widths[0] = width
    probe("ledger.columns.width", "ledger_cells_Columns", "0.Millimetres", float(width), sheet="Format",
          args={"first": 1, "count": 1}, tolerance=3.0, location="Format!A:A", what="column width in mm")
    height = rng.choice([10, 15, 20])
    s.row_heights[5] = height
    probe("ledger.rows.height", "ledger_cells_Rows", "0.Millimetres", float(height), sheet="Format",
          args={"first": 6, "count": 1}, tolerance=1.0, location="Format!6:6", what="row height in mm")
    s.collapsed_rows.add(9)
    probe("ledger.rows.hidden", "ledger_cells_Rows", "0.Hidden", True, sheet="Format", args={"first": 10, "count": 1},
          location="Format!10:10", what="hidden row")
    s.hidden_columns.add(6)
    s.set(0, 6, "hidden column")
    probe("ledger.columns.hidden", "ledger_cells_Columns", "0.Hidden", True, sheet="Format", args={"first": 7, "count": 1},
          location="Format!G:G", what="hidden column")
    fr, fc = rng.randint(1, 3), rng.randint(0, 2)
    s.freeze = (fr, fc)
    probe("ledger.view.frozen", "ledger_cells_Sheet", "Frozen.Rows", fr, sheet="Format", location="Format", what="frozen rows")
    probe("ledger.view.frozen", "ledger_cells_Sheet", "Frozen.Columns", fc, sheet="Format", location="Format", what="frozen columns")
    s.row_group = (11, 12)
    s.column_group = (8, 9)
    s.set(0, 8, "grouped")
    s.set(0, 9, "columns")
    probe("ledger.outline.columns", "ledger_cells_Sheet", "ColumnGroups.#", 1, sheet="Format", compare="atleast", location="Format!I:J",
          what="column outline group")
    zoom = rng.choice([75, 125, 150])
    s.zoom = zoom
    s.grid_lines = False
    probe("ledger.view.zoom", "ledger_cells_Sheet", "Zoom", zoom / 100, sheet="Format", tolerance=0.01, location="Format", what="sheet zoom")
    probe("ledger.view.gridlines", "ledger_cells_Sheet", "GridLines", False, sheet="Format", location="Format", what="grid lines shown")
    rtl = book.sheet("RightToLeft")
    rtl.set(0, 0, text.exotic("ar", 2))
    rtl.right_to_left = True
    probe("ledger.sheets.righttoleft", "ledger_cells_Sheet", "RightToLeft", True, sheet="RightToLeft", location="RightToLeft",
          what="right-to-left sheet")
    s.named_style = (22, 1, "Accent Pro")
    probe("ledger.style.named", "ledger_cells_Info", "StyleName", "Accent Pro", sheet="Format", args={"reference": "B23"},
          location="Format!B23", what="named cell style")
    probe("ledger.outline.rows", "ledger_cells_Sheet", "RowGroups.#", 1, sheet="Format", compare="atleast", location="Format!12:13",
          what="row outline group")
    total = sum(s.cells[(r, 1)] for r in range(1, 13))
    s.set(24, 1, Formula("=SUM(B2:B13)", float(total)))
    return book, "Cell formatting: font attributes, colours, alignment, wrap, rotation, borders, number formats, merges, " \
                 "column widths, row heights, hidden rows and columns, frozen panes, outline groups."


def build_comments_links(rng, text, index):
    book = Book()
    s = book.sheet("Notes")
    authors = ["Ada", "Linus", "Grace", "Alan"]
    count = rng.randint(2, 5)
    for k in range(count):
        r = k * 2 + 1
        s.set(r, 0, text.words(1)[0])
        body = text.sentence()
        author = rng.choice(authors)
        s.comments[(r, 0)] = (body, author)
        book.probe("ledger.comments.text", "ledger_comments_Thread", "Text", body.split()[0], sheet="Notes",
                   args={"reference": "A%d" % (r + 1)}, compare="contains", location="Notes!A%d" % (r + 1), what="comment text")
        book.probe("ledger.comments.author", "ledger_comments_Thread", "Author", author, sheet="Notes",
                   args={"reference": "A%d" % (r + 1)}, location="Notes!A%d" % (r + 1), what="comment author")
    links = book.sheet("Links")
    for k in range(rng.randint(2, 4)):
        url = "https://example.com/%s/%d" % (text.words(1)[0].encode("ascii", "ignore").decode() or "page", rng.randint(1, 999))
        label = "link %d" % (k + 1)
        links.set(k, 0, label)
        links.links[(k, 0)] = url
        book.probe("ledger.hyperlinks.url", "ledger_cells_Info", "Hyperlink", url, sheet="Links", args={"reference": "A%d" % (k + 1)},
                   location="Links!A%d" % (k + 1), what="cell hyperlink")
    book.comment_count = count
    return book, "%d cell comments with authors and cell hyperlinks." % count


def build_sheet_settings(rng, text, index):
    book = Book()
    main = book.sheet("Main")
    rows = rng.randint(8, 20)
    main.set(0, 0, "Name")
    main.set(0, 1, "Amount")
    main.set(0, 2, "Double")
    for r in range(1, rows + 1):
        main.set(r, 0, text.words(1)[0])
        main.set(r, 1, rng.randint(1, 500))
    main.set(1, 2, Formula("=B2:B4*2", float(main.cells[(1, 1)] * 2), compare_formula=False, array="C2:C4"))
    book.probe("ledger.cells.array", "ledger_cells_Info", "ArrayFormulaRange", "C2:C4", sheet="Main", args={"reference": "C2"},
               location="Main!C2", what="array formula range")
    book.tables.append({"name": "Sales", "sheet": "Main", "range": "A1:B%d" % (rows + 1)})
    book.probe("ledger.tables.name", "ledger_book_Tables", "*.Name", "Sales", compare="iequals", location="Main!A1:B%d" % (rows + 1),
               what="database range or table")
    book.names["Amounts"] = ("Main", "$B$2:$B$%d" % (rows + 1))
    main.set(rows + 2, 1, Formula("=SUM(Amounts)", float(sum(main.cells[(r, 1)] for r in range(1, rows + 1)))))
    book.probe("ledger.names.reference", "ledger_book_Names", "[Name=Amounts]", None, compare="exists", what="defined name")
    hidden = book.sheet("Hidden data")
    hidden.set(0, 0, text.phrase(2))
    hidden.hidden = True
    book.probe("ledger.sheets.hidden", "ledger_book_Describe", "Sheets.[Name=Hidden data].IsHidden", True, location="Hidden data",
               what="hidden sheet")
    tab = color(rng)
    main.tab_color = tab
    book.probe("ledger.sheets.tabcolor", "ledger_book_Describe", "Sheets.[Name=Main].TabColorHex", "#" + tab, compare="iequals",
               location="Main", what="sheet tab colour")
    locked = book.sheet("Locked")
    locked.set(0, 0, text.phrase(2))
    locked.protected = True
    book.probe("ledger.sheets.protection", "ledger_book_Describe", "Sheets.[Name=Locked].Protected", True, location="Locked",
               what="sheet protection")
    main.print_setup = {"landscape": True, "area": "A1:B%d" % (rows + 1), "header": text.title()}
    book.probe("ledger.print.area", "ledger_page_Describe", "PrintRanges.*", "A1:B%d" % (rows + 1), sheet="Main", compare="icontains",
               location="Main", what="print range")
    book.probe("ledger.print.orientation", "ledger_page_Describe", "PageStyle.Setup.Orientation", "Landscape", sheet="Main",
               compare="icontains", location="Main", what="page orientation")
    main.row_breaks = [10]
    main.column_breaks = [2]
    book.probe("ledger.print.columnbreaks", "ledger_page_Describe", "ColumnBreaks.*", 3, sheet="Main", location="Main!C:C",
               what="manual column page break")
    main.styles[(1, 0)] = {"language": ("de", "DE")}
    book.probe("ledger.style.language", "ledger_cells_Info", "Style.Language", "de", sheet="Main", args={"reference": "A2"},
               compare="icontains", location="Main!A2", what="cell text language", formats=["ods"])
    book.probe("ledger.print.breaks", "ledger_page_Describe", "RowBreaks.*", 11, sheet="Main", location="Main!11:11",
               what="manual row page break")
    book.probe("ledger.print.titlerows", "ledger_page_Describe", "TitleRows.Count", 1, sheet="Main", location="Main!1:1",
               what="rows repeated on every page")
    book.probe("ledger.print.header", "ledger_page_Describe", "PageStyle.Setup.Header.*", main.print_setup["header"], sheet="Main",
               compare="contains", location="Main", what="page header text")
    book.structure_protected = True
    book.probe("ledger.book.structure", "ledger_book_Describe", "Protection.Structure", True, what="workbook structure protection")
    book.iterative = True
    book.probe("ledger.calc.iterations", "ledger_book_Describe", "Calculation.Iterative", True, what="iterative calculation")
    props = {"title": text.title(), "subject": text.phrase(3), "author": "Direct Tests", "keywords": "direct, tests"}
    book.properties = props
    for key, path in [("title", "Title"), ("subject", "Subject"), ("author", "Author")]:
        book.probe("ledger.properties." + key, "ledger_doc_properties", path, props[key], what="document " + key)
    return book, "Sheet and workbook settings: array formula, table, defined name, hidden sheet, tab colour, protection, " \
                 "print range and orientation, document properties."


def build_objects(rng, text, index):
    book = Book()
    s = book.sheet("Objects")
    for r in range(20):
        s.set(r, 0, rng.randint(1, 99))
    for k in range(rng.randint(1, 3)):
        data, w, h = png(rng)
        s.images.append({"data": data, "row": k * 8 + 1, "col": 2, "width": w, "height": h})
    for k in range(rng.randint(1, 3)):
        s.shapes.append({"kind": rng.choice(["rect", "ellipse"]), "text": text.unique(2), "row": k * 6 + 2, "col": 8})
    book.probe("ledger.comments.visible", "ledger_comments_Thread", "IsAlwaysVisible", True, sheet="Objects", args={"reference": "A1"},
               location="Objects!A1", what="comment always shown", formats=["ods"])
    for k in range(len(s.shapes)):
        book.probe("ledger.shapes.name", "ledger_objects_List", "*.Name", "Shape %d" % (k + 1), sheet="Objects", location="Objects",
                   what="shape name", formats=["ods"])
    s.comments[(0, 0)] = (text.sentence(), "Ada")
    s.visible_comments = {(0, 0)}
    book.probe("ledger.images.kind", "ledger_objects_List", "*.Kind", "Image", sheet="Objects", compare="icontains",
               location="Objects", what="placed image")
    return book, "Placed images (both formats) and drawn shapes with text (ODS; the XLSX library cannot draw shapes)."


BUILDERS = {
    "functions": build_functions, "cell-formatting": build_formatting, "comments-links": build_comments_links,
    "sheet-settings": build_sheet_settings, "objects": build_objects,
    "formulas": build_formulas, "charts": build_charts, "conditional-formatting": build_conditional,
    "validation": build_validation, "pivot": build_pivot, "filters-sorting": build_filters,
    "multi-sheet-names": build_multisheet, "large-data": build_large, "macros-scripts": build_macros,
}


def _register_tools():
    import ledger_tools
    BUILDERS.update(ledger_tools.builders(Book, Formula))


_register_tools()

CONVERTED_ODS = {"charts", "conditional-formatting"}


def write_xlsx(book, path):
    import openpyxl
    from openpyxl.styles import Font, PatternFill
    from openpyxl.workbook.defined_name import DefinedName
    wb = openpyxl.Workbook()
    wb.remove(wb.active)
    sheets = {}
    for s in book.sheets:
        ws = wb.create_sheet(s.name)
        sheets[s.name] = ws
        for (r, c), v in s.cells.items():
            ws.cell(r + 1, c + 1, xlsx_formula(v.text) if isinstance(v, Formula) else v)
            if isinstance(v, datetime.date):
                ws.cell(r + 1, c + 1).number_format = "yyyy-mm-dd"
        for r in s.hidden_rows:
            ws.row_dimensions[r + 1].hidden = True
        if s.cells:
            for c in range(min(3, s.extent()[1])):
                ws.cell(1, c + 1).font = Font(bold=True)
    for name, (sheet, rng_) in book.names.items():
        dn = DefinedName(name, attr_text="%s!%s" % (quote(sheet), rng_))
        wb.defined_names[name] = dn
    add_xlsx_features(book, wb, sheets)
    add_xlsx_charts(book, sheets)
    add_xlsx_conditional(book, sheets)
    add_xlsx_validation(book, sheets)
    if book.filter:
        f = book.filter
        ws = sheets[f["sheet"].name]
        ws.auto_filter.ref = f["range"]
        ws.auto_filter.add_filter_column(2, [f["keep"]])
        col = col_letter(f["key"])
        ws.auto_filter.add_sort_condition("%s2:%s%d" % (col, col, f["rows"]), descending=f["desc"])
        ws.freeze_panes = "A2"
    wb.save(path)


def add_xlsx_features(book, wb, sheets):
    import io
    from openpyxl.comments import Comment
    from openpyxl.drawing.image import Image
    from openpyxl.styles import Alignment, Border, Font, PatternFill, Side
    from openpyxl.worksheet.formula import ArrayFormula
    from openpyxl.worksheet.table import Table
    for s in book.sheets:
        ws = sheets[s.name]
        for (r, c), style in s.styles.items():
            cell = ws.cell(r + 1, c + 1)
            if any(k in style for k in ("bold", "italic", "underline", "strike", "size", "font", "color", "double_underline",
                                        "script", "shadow", "outline")):
                underline = "double" if style.get("double_underline") else "single" if style.get("underline") else None
                cell.font = Font(bold=style.get("bold", False), italic=style.get("italic", False), underline=underline,
                                 strike=style.get("strike", False), size=style.get("size", 11), name=style.get("font", "Calibri"),
                                 color=style.get("color"), vertAlign=style.get("script"), shadow=style.get("shadow"),
                                 outline=style.get("outline"))
            if "background" in style:
                cell.fill = PatternFill("solid", fgColor=style["background"])
            if any(k in style for k in ("align", "wrap", "rotation", "valign", "indent")):
                cell.alignment = Alignment(horizontal=style.get("align", "left" if "indent" in style else None),
                                           vertical=style.get("valign"), wrap_text=style.get("wrap"),
                                           text_rotation=style.get("rotation", 0), indent=style.get("indent", 0))
            if style.get("border"):
                side = Side(style="thin", color="000000")
                cell.border = Border(left=side, right=side, top=side, bottom=side)
            if "number_format" in style:
                cell.number_format = style["number_format"]
        for merge in s.merges:
            ws.merge_cells(merge)
        for c, mm in s.column_widths.items():
            ws.column_dimensions[col_letter(c)].width = (mm / 25.4 * 96 - 5) / 7
        for r, mm in s.row_heights.items():
            ws.row_dimensions[r + 1].height = mm / 25.4 * 72
        for r in s.collapsed_rows:
            ws.row_dimensions[r + 1].hidden = True
        for c in s.hidden_columns:
            ws.column_dimensions[col_letter(c)].hidden = True
        if s.row_group:
            ws.row_dimensions.group(s.row_group[0] + 1, s.row_group[1] + 1, outline_level=1)
        if s.freeze:
            ws.freeze_panes = ws.cell(s.freeze[0] + 1, s.freeze[1] + 1)
        if s.column_group:
            ws.column_dimensions.group(col_letter(s.column_group[0]), col_letter(s.column_group[1]), outline_level=1)
        if s.zoom:
            ws.sheet_view.zoomScale = s.zoom
        if not s.grid_lines:
            ws.sheet_view.showGridLines = False
        if s.show_formulas:
            ws.sheet_view.showFormulas = True
        if not book.headers:
            ws.sheet_view.showRowColHeaders = False
        if s.right_to_left:
            ws.sheet_view.rightToLeft = True
        if s.named_style:
            from openpyxl.styles import NamedStyle
            r, c, name = s.named_style
            if name not in wb.named_styles:
                named = NamedStyle(name=name)
                named.font = Font(bold=True, color="1F4E79")
                wb.add_named_style(named)
            ws.cell(r + 1, c + 1).style = name
        for r in s.row_breaks:
            from openpyxl.worksheet.pagebreak import Break
            ws.row_breaks.append(Break(id=r))
        for c in s.column_breaks:
            from openpyxl.worksheet.pagebreak import Break
            ws.col_breaks.append(Break(id=c))
        for (r, c), (body, author) in s.comments.items():
            ws.cell(r + 1, c + 1).comment = Comment(body, author)
        for (r, c), url in s.links.items():
            ws.cell(r + 1, c + 1).hyperlink = url
        if s.hidden:
            ws.sheet_state = "hidden"
        if s.tab_color:
            ws.sheet_properties.tabColor = s.tab_color
        if s.protected:
            ws.protection.sheet = True
        if s.print_setup:
            ws.page_setup.orientation = "landscape" if s.print_setup["landscape"] else "portrait"
            ws.print_area = s.print_setup["area"]
            ws.oddHeader.center.text = s.print_setup["header"]
            ws.print_title_rows = "1:1"
        for (r, c), v in s.cells.items():
            if isinstance(v, Formula) and v.array:
                ws.cell(r + 1, c + 1).value = ArrayFormula(v.array, xlsx_formula(v.text))
        for image in s.images:
            picture = Image(io.BytesIO(image["data"]))
            ws.add_image(picture, "%s%d" % (col_letter(image["col"]), image["row"] + 1))
    for table in book.tables:
        sheets[table["sheet"]].add_table(Table(displayName=table["name"], ref=table["range"]))
    if not book.sheet_tabs:
        wb.views[0].showSheetTabs = False
    if book.structure_protected:
        from openpyxl.workbook.protection import WorkbookProtection
        wb.security = WorkbookProtection(lockStructure=True)
    if book.iterative:
        wb.calculation.iterate = True
    if book.properties:
        wb.properties.title = book.properties["title"]
        wb.properties.subject = book.properties["subject"]
        wb.properties.creator = book.properties["author"]
        wb.properties.keywords = book.properties["keywords"]


def add_xlsx_charts(book, sheets):
    from openpyxl.chart import (AreaChart, BarChart, DoughnutChart, LineChart, PieChart, RadarChart, Reference,
                                ScatterChart, Series, StockChart)
    from openpyxl.chart.axis import ChartLines
    from openpyxl.chart.updown_bars import UpDownBars
    for ch in book.charts:
        ws = sheets[ch["sheet"].name]
        rows, series, kind = ch["rows"], ch["series"], ch["type"]
        data = Reference(ws, min_col=2, min_row=1, max_col=1 + series, max_row=rows + 1)
        cats = Reference(ws, min_col=1, min_row=2, max_row=rows + 1)
        if kind in ("column", "bar"):
            c = BarChart()
            c.type = "col" if kind == "column" else "bar"
            c.add_data(data, titles_from_data=True)
            c.set_categories(cats)
        elif kind == "line":
            c = LineChart()
            c.add_data(data, titles_from_data=True)
            c.set_categories(cats)
        elif kind == "area":
            c = AreaChart()
            c.grouping = "stacked"
            c.add_data(data, titles_from_data=True)
            c.set_categories(cats)
        elif kind == "pie":
            c = PieChart()
            c.add_data(data, titles_from_data=True)
            c.set_categories(cats)
        elif kind == "doughnut":
            c = DoughnutChart()
            c.add_data(data, titles_from_data=True)
            c.set_categories(cats)
        elif kind == "radar":
            c = RadarChart()
            c.type = "marker"
            c.add_data(data, titles_from_data=True)
            c.set_categories(cats)
        elif kind == "scatter":
            c = ScatterChart()
            c.style = 13
            for k in range(series):
                values = Reference(ws, min_col=2 + k, min_row=1, max_row=rows + 1)
                s = Series(values, cats, title_from_data=True)
                s.marker.symbol = "circle"
                s.graphicalProperties.line.noFill = True
                c.series.append(s)
        elif kind == "stock":
            c = StockChart()
            c.add_data(data, titles_from_data=True)
            c.set_categories(cats)
            for s in c.series:
                s.graphicalProperties.line.noFill = True
            c.hiLowLines = ChartLines()
            c.upDownBars = UpDownBars()
        else:
            c = BarChart()
            first = Reference(ws, min_col=2, min_row=1, max_col=series, max_row=rows + 1)
            c.add_data(first, titles_from_data=True)
            c.set_categories(cats)
            line = LineChart()
            line.add_data(Reference(ws, min_col=1 + series, min_row=1, max_row=rows + 1), titles_from_data=True)
            line.y_axis.axId = 200
            line.y_axis.crosses = "max"
            c += line
        c.title = ch["title"]
        c.width, c.height = 18, 9
        ws.add_chart(c, "%s3" % col_letter(series + 3))


def add_xlsx_conditional(book, sheets):
    from openpyxl.formatting.rule import (CellIsRule, ColorScaleRule, DataBarRule, FormulaRule, IconSetRule, Rule)
    from openpyxl.styles import Font, PatternFill
    from openpyxl.styles.differential import DifferentialStyle
    if not book.conditional:
        return
    ws = sheets["Data"]
    for cf in book.conditional:
        fill = PatternFill(start_color=cf["color"], end_color=cf["color"], fill_type="solid")
        k = cf["kind"]
        if k == "cellIs":
            rule = CellIsRule(operator="greaterThan", formula=[str(cf["value"])], fill=fill)
        elif k == "colorScale":
            rule = ColorScaleRule(start_type="min", start_color="F8696B", mid_type="percentile", mid_value=50,
                                  mid_color="FFEB84", end_type="max", end_color="63BE7B")
        elif k == "dataBar":
            rule = DataBarRule(start_type="min", end_type="max", color=cf["color"])
        elif k == "iconSet":
            rule = IconSetRule("3TrafficLights1", "percent", [0, 33, 67])
        elif k == "formula":
            rule = FormulaRule(formula=["MOD(%s2,2)=0" % cf["col"]], fill=fill, font=Font(bold=True))
        elif k == "top10":
            rule = Rule(type="top10", rank=5, dxf=DifferentialStyle(fill=fill))
        elif k == "duplicate":
            rule = Rule(type="duplicateValues", dxf=DifferentialStyle(fill=fill))
        else:
            rule = CellIsRule(operator="between", formula=["0", str(cf["value"])], font=Font(italic=True, color=cf["color"]))
        ws.conditional_formatting.add(cf["range"], rule)


def add_xlsx_validation(book, sheets):
    from openpyxl.worksheet.datavalidation import DataValidation
    if not book.validations:
        return
    ws = sheets["Form"]
    for v in book.validations:
        k = v["kind"]
        if k == "list":
            dv = DataValidation(type="list", formula1='"%s"' % ",".join(v["choices"]))
        elif k == "listRange":
            dv = DataValidation(type="list", formula1="Lists!$A$1:$A$%d" % v["count"])
        elif k == "whole":
            dv = DataValidation(type="whole", operator="between", formula1=str(v["lo"]), formula2=str(v["hi"]))
        elif k == "decimal":
            dv = DataValidation(type="decimal", operator="greaterThan", formula1=str(v["lo"]))
        elif k == "date":
            dv = DataValidation(type="date", operator="between", formula1=str(v["lo"]), formula2=str(v["hi"]))
        elif k == "textLength":
            dv = DataValidation(type="textLength", operator="lessThanOrEqual", formula1=str(v["hi"] % 20 + 3))
        else:
            r = v["cell"][0] + 1
            dv = DataValidation(type="custom", formula1="MOD(B%d,2)=0" % r)
        dv.promptTitle = v["title"][:32]
        dv.prompt = v["message"][:255]
        dv.errorTitle = "Error"
        dv.error = v["error"][:255]
        dv.showInputMessage = True
        dv.showErrorMessage = True
        ws.add_data_validation(dv)
        dv.add(ref(v["cell"][1], v["cell"][0]))


def odf_condition(v):
    k = v["kind"]
    if k == "list":
        return "of:cell-content-is-in-list(%s)" % ";".join('"%s"' % c for c in v["choices"])
    if k == "listRange":
        return "of:cell-content-is-in-list([$Lists.$A$1:.$A$%d])" % v["count"]
    if k == "whole":
        return "of:cell-content-is-whole-number() and cell-content-is-between(%d;%d)" % (v["lo"], v["hi"])
    if k == "decimal":
        return "of:cell-content-is-decimal-number() and cell-content()>%d" % v["lo"]
    if k == "date":
        return "of:cell-content-is-date() and cell-content-is-between(%d;%d)" % (v["lo"], v["hi"])
    if k == "textLength":
        return "of:cell-content-text-length()<=%d" % (v["hi"] % 20 + 3)
    return "of:is-true-formula(MOD([.B%d];2)=0)" % (v["cell"][0] + 1)


def odf_addr(sheet, a1):
    q = "'" + sheet.replace("'", "''") + "'"
    if ":" in a1:
        a, b = a1.split(":")
        return "%s.%s:%s.%s" % (q, a, q, b)
    return "%s.%s" % (q, a1)


class OdsStyles:
    def __init__(self, doc, bold):
        self.doc = doc
        self.bold = bold
        self.cache = {}
        self.count = 0

    def name(self, prefix):
        self.count += 1
        return "%s%d" % (prefix, self.count)

    def cell(self, spec):
        from odf.style import ParagraphProperties, Style, TableCellProperties, TextProperties
        key = ("cell", tuple(sorted(spec.items())))
        if key in self.cache:
            return self.cache[key]
        attrs = {"name": self.name("ce"), "family": "table-cell"}
        if "number_format" in spec:
            attrs["datastylename"] = self.number_style(spec["number_format"])
        style = Style(**attrs)
        text = {}
        if spec.get("bold"):
            text["fontweight"] = "bold"
        if spec.get("italic"):
            text["fontstyle"] = "italic"
        if spec.get("underline"):
            text.update(textunderlinestyle="solid", textunderlinewidth="auto", textunderlinecolor="font-color")
        if spec.get("strike"):
            text["textlinethroughstyle"] = "solid"
        if "size" in spec:
            text["fontsize"] = "%dpt" % spec["size"]
        if "font" in spec:
            text["fontname"] = self.font(spec["font"])
            text["fontfamily"] = spec["font"]
        if "color" in spec:
            text["color"] = "#" + spec["color"]
        if spec.get("double_underline"):
            text.update(textunderlinestyle="solid", textunderlinetype="double", textunderlinewidth="auto", textunderlinecolor="font-color")
        if "script" in spec:
            text["textposition"] = ("super" if spec["script"] == "superscript" else "sub") + " 58%"
        if spec.get("shadow"):
            text["textshadow"] = "1pt 1pt"
        if spec.get("outline"):
            text["textoutline"] = "true"
        if "language" in spec:
            text.update(language=spec["language"][0], country=spec["language"][1])
        if spec.get("overline"):
            text.update(textoverlinestyle="solid", textoverlinewidth="auto", textoverlinecolor="font-color")
        if text:
            style.addElement(TextProperties(**text))
        cellprops = {}
        if "background" in spec:
            cellprops["backgroundcolor"] = "#" + spec["background"]
        if spec.get("wrap"):
            cellprops["wrapoption"] = "wrap"
        if "rotation" in spec:
            cellprops["rotationangle"] = str(spec["rotation"])
        if spec.get("border"):
            cellprops["border"] = "0.06pt solid #000000"
        if "valign" in spec:
            cellprops["verticalalign"] = {"top": "top", "center": "middle", "bottom": "bottom"}[spec["valign"]]
        if cellprops:
            style.addElement(TableCellProperties(**cellprops))
        paragraph = {}
        if "align" in spec:
            paragraph["textalign"] = {"center": "center", "right": "end", "justify": "justify"}[spec["align"]]
        if "indent" in spec:
            paragraph.update(textalign="start", marginleft="%.2fmm" % (spec["indent"] * 3.53))
        if paragraph:
            style.addElement(ParagraphProperties(**paragraph))
        self.doc.automaticstyles.addElement(style)
        self.cache[key] = style
        return style

    def font(self, family):
        from odf.style import FontFace
        if ("font", family) not in self.cache:
            self.doc.fontfacedecls.addElement(FontFace(name=family, fontfamily=family))
            self.cache[("font", family)] = family
        return family

    def number_style(self, code):
        from odf import number as N
        name = self.name("N")
        if code == "0.0%":
            style = N.PercentageStyle(name=name)
            style.addElement(N.Number(decimalplaces="1", minintegerdigits="1"))
            style.addElement(N.Text(text="%"))
        elif code == "yyyy-mm-dd":
            style = N.DateStyle(name=name)
            style.addElement(N.Year(style="long"))
            style.addElement(N.Text(text="-"))
            style.addElement(N.Month(style="long"))
            style.addElement(N.Text(text="-"))
            style.addElement(N.Day(style="long"))
        elif code == "$#,##0.00":
            style = N.CurrencyStyle(name=name)
            style.addElement(N.CurrencySymbol(language="en", country="US", text="$"))
            style.addElement(N.Number(decimalplaces="2", minintegerdigits="1", grouping="true"))
        elif code == "0.00E+00":
            style = N.NumberStyle(name=name)
            style.addElement(N.ScientificNumber(decimalplaces="2", minintegerdigits="1", minexponentdigits="2"))
        elif code == "hh:mm:ss":
            style = N.TimeStyle(name=name)
            style.addElement(N.Hours(style="long"))
            style.addElement(N.Text(text=":"))
            style.addElement(N.Minutes(style="long"))
            style.addElement(N.Text(text=":"))
            style.addElement(N.Seconds(style="long"))
        elif code == "@":
            style = N.TextStyle(name=name)
            style.addElement(N.TextContent())
        else:
            style = N.NumberStyle(name=name)
            if code == "#,##0":
                style.addElement(N.Number(decimalplaces="0", minintegerdigits="1", grouping="true"))
            else:
                style.addElement(N.Number(decimalplaces="2", minintegerdigits="1"))
        self.doc.automaticstyles.addElement(style)
        return name

    def column(self, mm=None, page_break=False):
        from odf.style import Style, TableColumnProperties
        style = Style(name=self.name("co"), family="table-column")
        props = {"columnwidth": "%.2fmm" % (mm or 22.58)}
        if page_break:
            props["breakbefore"] = "page"
        style.addElement(TableColumnProperties(**props))
        self.doc.automaticstyles.addElement(style)
        return style

    def named(self, name):
        from odf.style import Style, TextProperties
        key = ("named", name)
        if key not in self.cache:
            style = Style(name=name.replace(" ", "_20_"), displayname=name, family="table-cell", parentstylename="Default")
            style.addElement(TextProperties(fontweight="bold", color="#1F4E79"))
            self.doc.styles.addElement(style)
            self.cache[key] = style
        return self.cache[key]

    def row(self, mm=None, page_break=False):
        from odf.style import Style, TableRowProperties
        style = Style(name=self.name("ro"), family="table-row")
        props = {}
        if mm is not None:
            props.update(rowheight="%.2fmm" % mm, useoptimalrowheight="false")
        if page_break:
            props["breakbefore"] = "page"
        style.addElement(TableRowProperties(**props))
        self.doc.automaticstyles.addElement(style)
        return style

    def table(self, sheet):
        from odf.style import Footer, Header, MasterPage, PageLayout, PageLayoutProperties, Style, TableProperties
        from odf.text import P
        attrs = {"name": self.name("ta"), "family": "table"}
        if sheet.print_setup:
            layout = PageLayout(name=self.name("pm"))
            landscape = sheet.print_setup["landscape"]
            layout.addElement(PageLayoutProperties(printorientation="landscape" if landscape else "portrait",
                                                   pagewidth="297mm" if landscape else "210mm",
                                                   pageheight="210mm" if landscape else "297mm"))
            self.doc.automaticstyles.addElement(layout)
            master = MasterPage(name=self.name("Page"), pagelayoutname=layout)
            header = Header()
            header.addElement(P(text=sheet.print_setup["header"]))
            master.addElement(header)
            master.addElement(Footer())
            self.doc.masterstyles.addElement(master)
            attrs["masterpagename"] = master
        style = Style(**attrs)
        props = TableProperties(display="false" if sheet.hidden else "true")
        if sheet.right_to_left:
            props.setAttribute("writingmode", "rl-tb")
        if sheet.tab_color:
            from odf.namespaces import TABLENS
            props.setAttrNS(TABLENS, "tab-color", "#" + sheet.tab_color)
        style.addElement(props)
        self.doc.automaticstyles.addElement(style)
        return style


def ods_table(doc, T, P, s, styles):
    attrs = {"name": s.name, "stylename": styles.table(s)}
    if s.protected:
        attrs["protected"] = "true"
    if s.print_setup:
        attrs["printranges"] = odf_addr(s.name, s.print_setup["area"])
    t = T.Table(**attrs)
    if s.shapes:
        from odf import draw
        holder = T.Shapes()
        for k, shape in enumerate(s.shapes):
            kind = draw.Rect if shape["kind"] == "rect" else draw.Ellipse
            element = kind(width="40mm", height="15mm", x="%dmm" % (60 + shape["col"] * 5),
                           y="%dmm" % (shape["row"] * 5))
            element.attributes[(draw.DRAWNS, "name")] = "Shape %d" % (k + 1)
            element.addElement(P(text=shape["text"]))
            holder.addElement(element)
        t.addElement(holder)
    rows, cols = s.extent()
    column_group = None
    for c in range(cols):
        column = {}
        if c in s.column_widths or c in s.column_breaks:
            column["stylename"] = styles.column(s.column_widths.get(c), c in s.column_breaks)
        if c in s.hidden_columns:
            column["visibility"] = "collapse"
        if s.column_group and c == s.column_group[0]:
            column_group = T.TableColumnGroup()
            t.addElement(column_group)
        (column_group if column_group is not None else t).addElement(T.TableColumn(**column))
        if s.column_group and c == s.column_group[1]:
            column_group = None
    covered = set()
    spans = {}
    for merge in s.merges:
        a, b = merge.split(":")
        (r0, c0), (r1, c1) = a1(a), a1(b)
        spans[(r0, c0)] = (r1 - r0 + 1, c1 - c0 + 1)
        covered |= {(r, c) for r in range(r0, r1 + 1) for c in range(c0, c1 + 1)} - {(r0, c0)}
    group = None
    for r in range(rows):
        row = {}
        if r in s.hidden_rows:
            row["visibility"] = "filter"
        if r in s.collapsed_rows:
            row["visibility"] = "collapse"
        if r in s.row_heights or r in s.row_breaks:
            row["stylename"] = styles.row(s.row_heights.get(r), r in s.row_breaks)
        tr = T.TableRow(**row)
        for c in range(cols):
            if (r, c) in covered:
                tr.addElement(T.CoveredTableCell())
                continue
            v = s.cells.get((r, c))
            spec = s.styles.get((r, c))
            style = styles.cell(spec) if spec else (styles.bold if r == 0 and v is not None else None)
            if s.named_style and s.named_style[:2] == (r, c):
                style = styles.named(s.named_style[2])
            cell = ods_cell(T, P, v, s.validation_cells.get((r, c)), style)
            if (r, c) in spans:
                cell.setAttribute("numberrowsspanned", str(spans[(r, c)][0]))
                cell.setAttribute("numbercolumnsspanned", str(spans[(r, c)][1]))
            if isinstance(v, Formula) and v.array:
                (r0, c0), (r1, c1) = (a1(x) for x in v.array.split(":"))
                cell.setAttribute("numbermatrixrowsspanned", str(r1 - r0 + 1))
                cell.setAttribute("numbermatrixcolumnsspanned", str(c1 - c0 + 1))
            if (r, c) in s.comments:
                from odf.dc import Creator
                from odf.office import Annotation
                body, author = s.comments[(r, c)]
                note = Annotation(display="true") if (r, c) in s.visible_comments else Annotation()
                note.addElement(Creator(text=author))
                note.addElement(P(text=body))
                cell.addElement(note)
            if (r, c) in s.links:
                from odf.text import A
                for child in list(cell.childNodes):
                    if child.qname[1] == "p":
                        cell.removeChild(child)
                paragraph = P()
                paragraph.addElement(A(href=s.links[(r, c)], text=str(v)))
                cell.addElement(paragraph)
            for image in s.images:
                if (image["row"], image["col"]) == (r, c):
                    from odf import draw
                    href = doc.addPictureFromString(image["data"], "image/png")
                    frame = draw.Frame(width="%.1fmm" % (image["width"] * 0.2), height="%.1fmm" % (image["height"] * 0.2), x="0mm", y="0mm")
                    frame.addElement(draw.Image(href=href))
                    cell.addElement(frame)
            tr.addElement(cell)
        if s.print_setup and r == 0:
            header_rows = T.TableHeaderRows()
            header_rows.addElement(tr)
            t.addElement(header_rows)
            continue
        if s.row_group and r == s.row_group[0]:
            group = T.TableRowGroup()
            t.addElement(group)
        (group if group is not None else t).addElement(tr)
        if s.row_group and r == s.row_group[1]:
            group = None
    if s.row_group and s.row_group[1] >= rows:
        pass
    return t


def a1(text):
    letters = "".join(ch for ch in text if ch.isalpha())
    digits = "".join(ch for ch in text if ch.isdigit())
    col = 0
    for ch in letters:
        col = col * 26 + ord(ch.upper()) - 64
    return int(digits) - 1, col - 1


def ods_settings(doc, book):
    frozen = [s for s in book.sheets if s.freeze or s.zoom or not s.grid_lines or s.show_formulas or not book.headers]
    if not frozen and book.sheet_tabs:
        return
    from odf.config import ConfigItem, ConfigItemMapEntry, ConfigItemMapIndexed, ConfigItemMapNamed, ConfigItemSet
    view = ConfigItemSet(name="ooo:view-settings")
    views = ConfigItemMapIndexed(name="Views")
    entry = ConfigItemMapEntry()
    entry.addElement(ConfigItem(name="ViewId", type="string", text="view1"))
    entry.addElement(ConfigItem(name="HasSheetTabs", type="boolean", text="true" if book.sheet_tabs else "false"))
    entry.addElement(ConfigItem(name="HasColumnRowHeaders", type="boolean", text="true" if book.headers else "false"))
    tables = ConfigItemMapNamed(name="Tables")
    for s in frozen:
        rows, cols = s.freeze or (0, 0)
        item = ConfigItemMapEntry(name=s.name)
        if s.zoom:
            item.addElement(ConfigItem(name="ZoomValue", type="int", text=str(s.zoom)))
            item.addElement(ConfigItem(name="ZoomType", type="short", text="0"))
        if not s.grid_lines:
            item.addElement(ConfigItem(name="ShowGrid", type="boolean", text="false"))
        if s.show_formulas:
            item.addElement(ConfigItem(name="ShowFormulas", type="boolean", text="true"))
        for name, kind, value in [("HorizontalSplitMode", "short", 2 if cols else 0), ("VerticalSplitMode", "short", 2 if rows else 0),
                                  ("HorizontalSplitPosition", "int", cols), ("VerticalSplitPosition", "int", rows),
                                  ("ActiveSplitRange", "short", 2), ("PositionLeft", "int", 0), ("PositionRight", "int", cols),
                                  ("PositionTop", "int", 0), ("PositionBottom", "int", rows)]:
            item.addElement(ConfigItem(name=name, type=kind, text=str(value)))
        tables.addElement(item)
    entry.addElement(tables)
    views.addElement(entry)
    view.addElement(views)
    doc.settings.addElement(view)


def ods_meta(doc, book):
    if not book.properties:
        return
    from odf import dc, meta
    doc.meta.addElement(dc.Title(text=book.properties["title"]))
    doc.meta.addElement(dc.Subject(text=book.properties["subject"]))
    doc.meta.addElement(meta.InitialCreator(text=book.properties["author"]))
    doc.meta.addElement(dc.Creator(text=book.properties["author"]))
    for word in book.properties["keywords"].split(", "):
        doc.meta.addElement(meta.Keyword(text=word))


def write_ods(book, path):
    from odf import table as T
    from odf.opendocument import OpenDocumentSpreadsheet
    from odf.style import Style, TableColumnProperties, TextProperties
    from odf.text import P
    doc = OpenDocumentSpreadsheet()
    bold = Style(name="hdr", family="table-cell")
    bold.addElement(TextProperties(fontweight="bold"))
    doc.automaticstyles.addElement(bold)
    if book.validations:
        cvs = T.ContentValidations()
        for i, v in enumerate(book.validations):
            cv = T.ContentValidation(name="val%d" % (i + 1), condition=odf_condition(v), allowemptycell="true",
                                     basecelladdress=odf_addr("Form", ref(v["cell"][1], v["cell"][0])))
            if v["kind"] in ("list", "listRange"):
                cv.setAttribute("displaylist", "unsorted")
            hm = T.HelpMessage(title=v["title"][:32], display="true")
            hm.addElement(P(text=v["message"]))
            cv.addElement(hm)
            em = T.ErrorMessage(title="Error", display="true", messagetype="stop")
            em.addElement(P(text=v["error"]))
            cv.addElement(em)
            cvs.addElement(cv)
        doc.spreadsheet.addElement(cvs)
    if book.pivot:
        fill_pivot_output(book)
    if book.iterative:
        settings = T.CalculationSettings()
        settings.addElement(T.Iteration(status="enable"))
        doc.spreadsheet.addElement(settings)
    if book.structure_protected:
        doc.spreadsheet.setAttribute("structureprotected", "true")
    styles = OdsStyles(doc, bold)
    for s in book.sheets:
        doc.spreadsheet.addElement(ods_table(doc, T, P, s, styles))
    ods_settings(doc, book)
    ods_meta(doc, book)
    if book.names:
        ne = T.NamedExpressions()
        for name, (sheet, rng_) in book.names.items():
            a, b = rng_.split(":")
            q = "$'" + sheet.replace("'", "''") + "'"
            ne.addElement(T.NamedRange(name=name, cellrangeaddress="%s.%s:.%s" % (q, a, b), basecelladdress="%s.$A$1" % q))
        doc.spreadsheet.addElement(ne)
    dbr = T.DatabaseRanges()
    for table in book.tables:
        dbr.addElement(T.DatabaseRange(name=table["name"], targetrangeaddress=odf_addr(table["sheet"], table["range"]), containsheader="true"))
    if book.filter:
        f = book.filter
        db = T.DatabaseRange(name="__Anonymous_Sheet_DB__0", targetrangeaddress=odf_addr(f["sheet"].name, f["range"]),
                             displayfilterbuttons="true")
        flt = T.Filter()
        flt.addElement(T.FilterCondition(fieldnumber="2", value=f["keep"], operator="=", datatype="text"))
        db.addElement(flt)
        so = T.Sort()
        so.addElement(T.SortBy(fieldnumber=str(f["key"]), datatype="automatic", order="descending" if f["desc"] else "ascending"))
        db.addElement(so)
        dbr.addElement(db)
    if book.filter or book.tables:
        doc.spreadsheet.addElement(dbr)
    if book.pivot:
        p = book.pivot
        dpts = T.DataPilotTables()
        out_rows = len(p["regions"]) + 3
        dpt = T.DataPilotTable(name="DataPilot1", targetrangeaddress=odf_addr("Pivot", "A1:%s%d" % (
            col_letter(len(p["products"]) + 1), out_rows)), buttons=odf_addr("Pivot", "A1") + " " + odf_addr("Pivot", "B1") + " " + odf_addr("Pivot", "A2"))
        dpt.addElement(T.SourceCellRange(cellrangeaddress=odf_addr("Data", "A1:D%d" % (p["rows"] + 1))))
        for fld, orient, fn in [("Region", "row", None), ("Product", "column", None), ("Units", "data", "sum")]:
            df = T.DataPilotField(sourcefieldname=fld, orientation=orient)
            if fn:
                df.setAttribute("function", fn)
            df.addElement(T.DataPilotLevel(showempty="false"))
            dpt.addElement(df)
        dpts.addElement(dpt)
        doc.spreadsheet.addElement(dpts)
    doc.save(path)
    files = {}
    if book.basic:
        lb = '<?xml version="1.0" encoding="UTF-8"?>\n<library:library xmlns:library="http://openoffice.org/2000/library" library:name="Standard" library:readonly="false" library:passwordprotected="false">%s</library:library>' % "".join(
            '<library:element library:name="%s"/>' % n for n, _ in book.basic)
        lc = '<?xml version="1.0" encoding="UTF-8"?>\n<library:libraries xmlns:library="http://openoffice.org/2000/library" xmlns:xlink="http://www.w3.org/1999/xlink"><library:library library:name="Standard" library:link="false"/></library:libraries>'
        files["Basic/script-lc.xml"] = (lc.encode(), "text/xml")
        files["Basic/Standard/script-lb.xml"] = (lb.encode(), "text/xml")
        for n, code in book.basic:
            from xml.sax.saxutils import escape
            xml = '<?xml version="1.0" encoding="UTF-8"?>\n<script:module xmlns:script="http://openoffice.org/2000/script" script:name="%s" script:language="StarBasic">%s</script:module>' % (n, escape(code))
            files["Basic/Standard/%s.xml" % n] = (xml.encode(), "text/xml")
    for n, code in book.python:
        files["Scripts/python/%s" % n] = (code.encode(), "")
    if files:
        zip_add(path, files)


def ods_cell(T, P, v, validation, style):
    attrs = {}
    if validation is not None:
        attrs["contentvalidationname"] = "val%d" % (validation + 1)
    if style is not None:
        attrs["stylename"] = style
    if v is None:
        return T.TableCell(**attrs)
    if isinstance(v, Formula):
        val = v.value
        attrs["formula"] = to_openformula(ods_formula(v.text))
        if isinstance(val, bool):
            cell = T.TableCell(valuetype="boolean", booleanvalue="true" if val else "false", **attrs)
            cell.addElement(P(text="TRUE" if val else "FALSE"))
        elif isinstance(val, (int, float)):
            cell = T.TableCell(valuetype="float", value=repr(float(val)), **attrs)
            cell.addElement(P(text=repr(float(val))))
        else:
            cell = T.TableCell(valuetype="string", stringvalue=str(val), **attrs)
            cell.addElement(P(text=str(val)))
        return cell
    if isinstance(v, bool):
        cell = T.TableCell(valuetype="boolean", booleanvalue="true" if v else "false", **attrs)
        cell.addElement(P(text="TRUE" if v else "FALSE"))
    elif isinstance(v, (int, float)):
        cell = T.TableCell(valuetype="float", value=str(v), **attrs)
        cell.addElement(P(text=str(v)))
    elif isinstance(v, datetime.date):
        cell = T.TableCell(valuetype="date", datevalue=v.isoformat(), **attrs)
        cell.addElement(P(text=v.isoformat()))
    else:
        cell = T.TableCell(valuetype="string", **attrs)
        cell.addElement(P(text=str(v)))
    return cell


def fill_pivot_output(book):
    p = book.pivot
    s = [x for x in book.sheets if x.name == "Pivot"][0]
    s.set(0, 0, "Sum - Units")
    s.set(0, 1, "Product")
    s.set(1, 0, "Region")
    for j, prod in enumerate(p["products"]):
        s.set(1, j + 1, prod)
    s.set(1, len(p["products"]) + 1, "Total Result")
    for i, reg in enumerate(p["regions"]):
        s.set(i + 2, 0, reg)
        for j, prod in enumerate(p["products"]):
            v = p["totals"].get(reg, {}).get(prod)
            if v is not None:
                s.set(i + 2, j + 1, v)
        s.set(i + 2, len(p["products"]) + 1, sum(p["totals"].get(reg, {}).values()))
    last = len(p["regions"]) + 2
    s.set(last, 0, "Total Result")
    for j, prod in enumerate(p["products"]):
        s.set(last, j + 1, sum(p["totals"].get(r, {}).get(prod, 0) for r in p["regions"]))
    s.set(last, len(p["products"]) + 1, sum(sum(x.values()) for x in p["totals"].values()))


def generate(ctx):
    text = TextSource(ctx.rng)
    book, notes = BUILDERS[ctx.category](ctx.rng, text, ctx.index)
    fmt = ctx.format
    producer = "python"
    source = None
    if fmt == "xlsx":
        if ctx.category == "pivot":
            source = ctx.staging("ods")
            write_ods(book, source)
            if "ods" in book.patches:
                book.patches["ods"](source)
            producer = "converted"
            notes += " Converted from a generated ODS so that the workbook carries a real pivot table."
        else:
            write_xlsx(book, ctx.path)
    else:
        if ctx.category in CONVERTED_ODS:
            source = ctx.staging("xlsx")
            write_xlsx(book, source)
            producer = "converted"
        else:
            write_ods(book, ctx.path)
    if fmt in book.patches:
        book.patches[fmt](ctx.path)
    texts = []
    for s in book.sheets:
        for v in s.cells.values():
            if isinstance(v, str) and len(v) > 8 and len(texts) < 6 and not v.startswith(("=", ">")):
                texts.append(v)
    scripts = None
    if ctx.category == "macros-scripts":
        scripts = len(book.python) if fmt == "ods" else None
        if fmt == "ods" and book.basic:
            notes += " Basic modules are discarded on opening by design (declared loss ODF041): only the Python scripts are counted."
        if fmt == "xlsx":
            notes += " XLSX cannot carry generated macros (VBA projects cannot be produced by the libraries): only content preservation is checked."
    comments = getattr(book, "comment_count", None)
    if ctx.category == "objects":
        shapes = sum(len(s.shapes) for s in book.sheets) if fmt == "ods" else None
        images = sum(len(s.images) for s in book.sheets)
        if fmt == "ods":
            for s in book.sheets:
                for shape in s.shapes:
                    book.probe("ledger.shapes.text", "ledger_objects_List", "*.Text", shape["text"], sheet=s.name,
                               compare="contains", location=s.name, what="shape text")
    else:
        shapes = None
        images = 0 if ctx.category == "charts" else None
    for chart in book.charts:
        book.probe("ledger.charts.title", "ledger_objects_List", "*.ChartTitle", chart["title"], sheet=chart["sheet"].name,
                   location=chart["sheet"].name, what="chart title")
    e = expect(
        sheets=[s.name for s in book.sheets],
        texts=texts,
        cells=book.expected_cells(),
        charts=[{"where": c["sheet"].name, "type": c["type"], "series": c["series"]} for c in book.charts],
        conditional_formats=len(book.conditional) if ctx.category == "conditional-formatting" else None,
        validations=len(book.validations) if ctx.category == "validation" else None,
        named_ranges=sorted(book.names) if book.names else None,
        scripts=scripts,
        images=images,
        shapes=shapes,
        comments=comments,
    )
    e["ledger"] = {"probes": book.probes_for(fmt), "functions": sorted(set(book.functions))} if book.probes or book.functions else None
    return Result(e, notes, producer, source)
