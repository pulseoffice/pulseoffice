import datetime
import math
import re

import ledger_stats as st
from common import serial
from ledger_names import ODS_NAMES, XLSX_NAMES

PREFIXES = ("_xlfn._xlws.", "_xlfn.", "COM.MICROSOFT.", "ORG.OPENOFFICE.", "ORG.LIBREOFFICE.", "LEGACY.")
CALL = re.compile(r'"(?:[^"]|"")*"|(?<![A-Za-z0-9_.~])([A-Z][A-Z0-9._]*)\(')
PROPERTY = "property"


def rename(formula, table):
    def sub(m):
        if m.group(1) is None:
            return m.group(0)
        return table.get(m.group(1), m.group(1)) + "("
    return CALL.sub(sub, formula)


def plain(formula):
    return formula.replace("~", "")


def xlsx_formula(formula):
    return rename(formula, XLSX_NAMES).replace("~", "_xlpm.")


def ods_formula(formula):
    return rename(plain(formula), ODS_NAMES)


def stable_name(name):
    for table in (XLSX_NAMES, ODS_NAMES):
        stored = table.get(name, name)
        for prefix in PREFIXES:
            if stored.startswith(prefix):
                stored = stored[len(prefix):]
        if stored != name:
            return False
    return True


def functions_in(formula):
    return {m.group(1) for m in CALL.finditer(plain(formula)) if m.group(1)}


class Entry:
    def __init__(self, family, name, formula, value, tolerance=None, kind="value"):
        self.family, self.name, self.formula, self.value, self.tolerance, self.kind = family, name, formula, value, tolerance, kind


class Catalogue:
    def __init__(self, rng, sheet_index, sheet_count):
        self.rng = rng
        self.entries = []
        self.data = {}
        self.sheet_index = sheet_index
        self.sheet_count = sheet_count
        self.family = "Math"

    def put(self, col, row, value):
        self.data[(row - 1, ord(col) - 65 if len(col) == 1 else 26 + ord(col[1]) - 65)] = value

    def add(self, name, formula, value, tolerance=None, kind="value"):
        if isinstance(value, int) and not isinstance(value, bool):
            value = float(value)
        if isinstance(value, float) and tolerance is None:
            tolerance = max(1e-9, abs(value) * 1e-9)
        self.entries.append(Entry(self.family, name, "=" + formula, value, tolerance, kind))

    def prop(self, name, formula):
        self.add(name, formula, True, kind=PROPERTY)

    def loose(self, name, formula, value, relative=1e-6):
        self.add(name, formula, value, max(1e-9, abs(value) * relative))

    def build(self):
        r = self.rng
        xs = r.sample(range(2, 60), 10)
        ys = r.sample(range(1, 90), 10)
        self.xs, self.ys = xs, ys
        for i in range(10):
            self.put("A", i + 1, xs[i])
            self.put("B", i + 1, ys[i])
        self.put("A", 11, "skip")
        words = ["alpha", "beta", "gamma", "delta", "omega"]
        for i, w in enumerate(words):
            self.put("C", i + 1, w)
        actual = [[r.randint(10, 40), r.randint(10, 40)] for _ in range(3)]
        expected = [[r.randint(15, 35) + 0.5, r.randint(15, 35) + 0.5] for _ in range(3)]
        for i in range(3):
            self.put("G", i + 1, actual[i][0])
            self.put("H", i + 1, actual[i][1])
            self.put("I", i + 1, expected[i][0])
            self.put("J", i + 1, expected[i][1])
        regions = ["North", "South", "East"]
        db = []
        units = r.sample(range(5, 99), 10)
        for i in range(10):
            row = [regions[i % 3], units[i], round(r.uniform(1, 50), 2)]
            db.append(row)
        self.put("L", 1, "Region")
        self.put("M", 1, "Units")
        self.put("N", 1, "Price")
        for i, row in enumerate(db):
            self.put("L", i + 2, row[0])
            self.put("M", i + 2, row[1])
            self.put("N", i + 2, row[2])
        region = r.choice(regions)
        self.put("P", 1, "Region")
        self.put("P", 2, region)
        key = r.choice(units)
        self.put("Q", 1, "Units")
        self.put("Q", 2, key)
        self.formula_cells = {("R", 1): "=1+2", ("U", 1): "=U2*2"}
        self.put("U", 2, 1)
        for i, v in enumerate([3, 3, 5, 7, 7]):
            self.put("V", i + 1, v)
        for (row, col), v in {(1, "W"): 2, (1, "X"): 1, (2, "W"): 4, (2, "X"): 3}.items():
            self.put(col, row, v)
        for i, (v, p) in enumerate([(1, 0.2), (2, 0.5), (3, 0.3)]):
            self.put("Y", i + 1, v)
            self.put("Z", i + 1, p)
        for i in range(12):
            self.put("AA", i + 1, i + 1)
            self.put("AB", i + 1, 10 + 2 * (i + 1) + (3 if i % 4 == 0 else 0))
        self.math(xs, ys)
        self.stat(xs, ys, actual, expected)
        self.text()
        self.date()
        self.lookup(xs, ys)
        self.logic()
        self.financial()
        self.information()
        self.engineering()
        self.database(db, region, key)
        self.arrays(xs, ys)
        self.compat(xs)
        return self

    def math(self, xs, ys):
        self.family = "Math"
        r = self.rng
        X, Y = "FnData!A1:A10", "FnData!B1:B10"
        a = r.randint(2, 9) + 0.3
        self.add("ABS", "ABS(-%s)" % a, a)
        v = round(r.uniform(0.1, 0.9), 3)
        for name, fn in [("ACOS", math.acos), ("ASIN", math.asin), ("ATAN", math.atan), ("ATANH", math.atanh),
                         ("COS", math.cos), ("SIN", math.sin), ("TAN", math.tan), ("COSH", math.cosh),
                         ("SINH", math.sinh), ("TANH", math.tanh), ("ASINH", math.asinh), ("EXP", math.exp),
                         ("LN", math.log), ("LOG10", math.log10), ("SQRT", math.sqrt), ("DEGREES", math.degrees),
                         ("RADIANS", math.radians), ("FISHER", math.atanh), ("FISHERINV", math.tanh),
                         ("ERF.PRECISE", math.erf), ("ERFC.PRECISE", math.erfc)]:
            self.add(name, "%s(%s)" % (name, v), fn(v))
        w = v + 1.5
        self.add("ACOSH", "ACOSH(%s)" % w, math.acosh(w))
        self.add("ACOT", "ACOT(%s)" % w, math.atan(1 / w))
        self.add("ACOTH", "ACOTH(%s)" % w, 0.5 * math.log((w + 1) / (w - 1)))
        self.add("COT", "COT(%s)" % v, 1 / math.tan(v))
        self.add("COTH", "COTH(%s)" % v, 1 / math.tanh(v))
        self.add("CSC", "CSC(%s)" % v, 1 / math.sin(v))
        self.add("CSCH", "CSCH(%s)" % v, 1 / math.sinh(v))
        self.add("SEC", "SEC(%s)" % v, 1 / math.cos(v))
        self.add("SECH", "SECH(%s)" % v, 1 / math.cosh(v))
        self.add("ATAN2", "ATAN2(%s,%s)" % (w, v), math.atan2(v, w))
        self.add("PI", "PI()*2", math.pi * 2)
        self.add("SUM", "SUM(%s)" % X, sum(xs))
        self.add("PRODUCT", "PRODUCT(FnData!A1:A3)", xs[0] * xs[1] * xs[2])
        self.add("SUMSQ", "SUMSQ(%s)" % X, sum(x * x for x in xs))
        self.add("SUMPRODUCT", "SUMPRODUCT(%s,%s)" % (X, Y), sum(x * y for x, y in zip(xs, ys)))
        self.add("SUMX2MY2", "SUMX2MY2(%s,%s)" % (X, Y), sum(x * x - y * y for x, y in zip(xs, ys)))
        self.add("SUMX2PY2", "SUMX2PY2(%s,%s)" % (X, Y), sum(x * x + y * y for x, y in zip(xs, ys)))
        self.add("SUMXMY2", "SUMXMY2(%s,%s)" % (X, Y), sum((x - y) ** 2 for x, y in zip(xs, ys)))
        t = sorted(xs)[4]
        self.add("SUMIF", 'SUMIF(%s,">%d")' % (X, t), sum(x for x in xs if x > t))
        self.add("SUMIFS", 'SUMIFS(%s,%s,">%d",%s,"<50")' % (Y, X, t, Y), sum(y for x, y in zip(xs, ys) if x > t and y < 50))
        self.add("SUBTOTAL", "SUBTOTAL(9,%s)" % X, sum(xs))
        self.add("AGGREGATE", "AGGREGATE(9,6,%s)" % X, sum(xs))
        d = r.randint(0, 3)
        num = round(r.uniform(-500, 500), 5)
        self.add("ROUND", "ROUND(%s,%d)" % (num, d), float(st_round(num, d)))
        self.add("ROUNDUP", "ROUNDUP(%s,%d)" % (abs(num), d), math.ceil(abs(num) * 10 ** d - 1e-9) / 10 ** d)
        self.add("ROUNDDOWN", "ROUNDDOWN(%s,%d)" % (abs(num), d), math.floor(abs(num) * 10 ** d + 1e-9) / 10 ** d)
        self.add("TRUNC", "TRUNC(%s)" % num, float(math.trunc(num)))
        self.add("INT", "INT(%s)" % num, float(math.floor(num)))
        self.add("MOD", "MOD(%d,%d)" % (xs[0], 7), xs[0] % 7)
        self.add("SIGN", "SIGN(%s)" % num, float((num > 0) - (num < 0)))
        self.add("POWER", "POWER(%d,3)" % xs[1], xs[1] ** 3)
        self.add("CEILING", "CEILING(4.3,2)", 6)
        self.add("CEILING.MATH", "CEILING.MATH(4.3)", 5)
        self.add("CEILING.PRECISE", "CEILING.PRECISE(4.3,2)", 6)
        self.add("CEILING.XCL", "CEILING.XCL(4.3,2)", 6)
        self.add("ISO.CEILING", "ISO.CEILING(4.3,2)", 6)
        self.add("FLOOR", "FLOOR(4.7,2)", 4)
        self.add("FLOOR.MATH", "FLOOR.MATH(4.7)", 4)
        self.add("FLOOR.PRECISE", "FLOOR.PRECISE(4.7,2)", 4)
        self.add("FLOOR.XCL", "FLOOR.XCL(4.7,2)", 4)
        self.add("EVEN", "EVEN(3.2)", 4)
        self.add("ODD", "ODD(3.2)", 5)
        self.add("FACT", "FACT(6)", 720)
        self.add("GCD", "GCD(%d,%d)" % (xs[0] * 6, xs[1] * 6), math.gcd(xs[0] * 6, xs[1] * 6))
        self.add("LCM", "LCM(%d,%d)" % (xs[0], xs[1]), xs[0] * xs[1] // math.gcd(xs[0], xs[1]))
        self.add("COMBIN", "COMBIN(10,3)", 120)
        self.add("COMBINA", "COMBINA(4,3)", 20)
        self.add("PERMUT", "PERMUT(10,3)", 720)
        self.add("PERMUTATIONA", "PERMUTATIONA(4,3)", 64)
        self.add("LOG", "LOG(%d,2)" % (2 ** d * 8), math.log2(2 ** d * 8))
        self.add("GAMMA", "GAMMA(5)", 24)
        self.add("GAMMALN", "GAMMALN(%s)" % w, math.lgamma(w))
        self.add("GAMMALN.PRECISE", "GAMMALN.PRECISE(%s)" % w, math.lgamma(w))
        self.add("ROMAN", "ROMAN(1994)", "MCMXCIV")
        self.add("ARABIC", 'ARABIC("MCMXCIV")', 1994)
        self.add("MDETERM", "MDETERM(FnData!W1:X2)", 2)
        self.add("MINVERSE", "INDEX(MINVERSE(FnData!W1:X2),1,1)", 1.5)
        self.add("MMULT", "INDEX(MMULT(FnData!W1:X2,FnData!W1:X2),1,1)", 8)
        self.add("MUNIT", "SUM(MUNIT(3))", 3)
        self.add("RAND", "AND(RAND()>=0,RAND()<1)", True, kind=PROPERTY)
        self.add("RANDARRAY", "ROWS(RANDARRAY(3,2))", 3, kind=PROPERTY)

    def stat(self, xs, ys, actual, expected):
        self.family = "Statistical"
        X, Y = "FnData!A1:A10", "FnData!B1:B10"
        XA = "FnData!A1:A11"
        n = len(xs)
        m = st.mean(xs)
        self.add("AVERAGE", "AVERAGE(%s)" % X, m)
        self.add("AVERAGEA", "AVERAGEA(%s)" % XA, sum(xs) / 11)
        t = sorted(xs)[4]
        above = [x for x in xs if x > t]
        self.add("AVERAGEIF", 'AVERAGEIF(%s,">%d")' % (X, t), st.mean(above))
        both = [y for x, y in zip(xs, ys) if x > t]
        self.add("AVERAGEIFS", 'AVERAGEIFS(%s,%s,">%d")' % (Y, X, t), st.mean(both))
        self.add("AVEDEV", "AVEDEV(%s)" % X, sum(abs(x - m) for x in xs) / n)
        self.add("COUNT", "COUNT(%s)" % XA, 10)
        self.add("COUNTA", "COUNTA(%s)" % XA, 11)
        self.add("COUNTBLANK", "COUNTBLANK(FnData!A1:A12)", 1)
        self.add("COUNTIF", 'COUNTIF(%s,">%d")' % (X, t), len(above))
        self.add("COUNTIFS", 'COUNTIFS(%s,">%d",%s,"<50")' % (X, t, Y), sum(1 for x, y in zip(xs, ys) if x > t and y < 50))
        self.add("MAX", "MAX(%s)" % X, max(xs))
        self.add("MIN", "MIN(%s)" % X, min(xs))
        self.add("MAXA", "MAXA(%s)" % XA, max(xs))
        self.add("MINA", "MINA(%s)" % XA, 0)
        self.add("MAXIFS", 'MAXIFS(%s,%s,">%d")' % (Y, X, t), max(both))
        self.add("MINIFS", 'MINIFS(%s,%s,">%d")' % (Y, X, t), min(both))
        self.add("MEDIAN", "MEDIAN(%s)" % X, (sorted(xs)[4] + sorted(xs)[5]) / 2)
        self.add("MODE", "MODE(FnData!V1:V5)", 3)
        self.add("MODE.SNGL", "MODE.SNGL(FnData!V1:V5)", 3)
        self.add("MODE.MULT", "SUM(MODE.MULT(FnData!V1:V5))", 10)
        self.add("LARGE", "LARGE(%s,2)" % X, sorted(xs)[-2])
        self.add("SMALL", "SMALL(%s,2)" % X, sorted(xs)[1])
        withzero = xs + [0]
        self.add("STDEV", "STDEV(%s)" % X, math.sqrt(st.var_s(xs)))
        self.add("STDEV.S", "STDEV.S(%s)" % X, math.sqrt(st.var_s(xs)))
        self.add("STDEV.P", "STDEV.P(%s)" % X, math.sqrt(st.var_p(xs)))
        self.add("STDEVP", "STDEVP(%s)" % X, math.sqrt(st.var_p(xs)))
        self.add("STDEVA", "STDEVA(%s)" % XA, math.sqrt(st.var_s(withzero)))
        self.add("STDEVPA", "STDEVPA(%s)" % XA, math.sqrt(st.var_p(withzero)))
        self.add("VAR", "VAR(%s)" % X, st.var_s(xs))
        self.add("VAR.S", "VAR.S(%s)" % X, st.var_s(xs))
        self.add("VAR.P", "VAR.P(%s)" % X, st.var_p(xs))
        self.add("VARP", "VARP(%s)" % X, st.var_p(xs))
        self.add("VARA", "VARA(%s)" % XA, st.var_s(withzero))
        self.add("VARPA", "VARPA(%s)" % XA, st.var_p(withzero))
        self.add("DEVSQ", "DEVSQ(%s)" % X, sum((x - m) ** 2 for x in xs))
        self.add("GEOMEAN", "GEOMEAN(%s)" % X, math.exp(sum(math.log(x) for x in xs) / n))
        self.add("HARMEAN", "HARMEAN(%s)" % X, n / sum(1 / x for x in xs))
        self.add("TRIMMEAN", "TRIMMEAN(%s,0.2)" % X, st.mean(sorted(xs)[1:-1]))
        self.add("KURT", "KURT(%s)" % X, st.kurt(xs))
        self.add("SKEW", "SKEW(%s)" % X, st.skew_s(xs))
        self.add("SKEWP", "SKEWP(%s)" % X, st.skew_p(xs))
        slope, intercept = st.regression(xs, ys)
        corr = st.correlation(xs, ys)
        self.add("CORREL", "CORREL(%s,%s)" % (X, Y), corr)
        self.add("PEARSON", "PEARSON(%s,%s)" % (X, Y), corr)
        self.add("RSQ", "RSQ(%s,%s)" % (Y, X), corr * corr)
        cov = sum((x - m) * (y - st.mean(ys)) for x, y in zip(xs, ys))
        self.add("COVAR", "COVAR(%s,%s)" % (X, Y), cov / n)
        self.add("COVARIANCE.P", "COVARIANCE.P(%s,%s)" % (X, Y), cov / n)
        self.add("COVARIANCE.S", "COVARIANCE.S(%s,%s)" % (X, Y), cov / (n - 1))
        self.add("SLOPE", "SLOPE(%s,%s)" % (Y, X), slope)
        self.add("INTERCEPT", "INTERCEPT(%s,%s)" % (Y, X), intercept)
        resid = sum((y - (slope * x + intercept)) ** 2 for x, y in zip(xs, ys))
        self.add("STEYX", "STEYX(%s,%s)" % (Y, X), math.sqrt(resid / (n - 2)))
        self.add("FORECAST", "FORECAST(30,%s,%s)" % (Y, X), slope * 30 + intercept)
        self.add("FORECAST.LINEAR", "FORECAST.LINEAR(30,%s,%s)" % (Y, X), slope * 30 + intercept)
        self.add("TREND", "TREND(%s,%s,30)" % (Y, X), slope * 30 + intercept)
        self.add("LINEST", "INDEX(LINEST(%s,%s),1,1)" % (Y, X), slope)
        lslope, lint = st.regression(xs, [math.log(y) for y in ys])
        self.add("LOGEST", "INDEX(LOGEST(%s,%s),1,1)" % (Y, X), math.exp(lslope))
        self.add("GROWTH", "GROWTH(%s,%s,30)" % (Y, X), math.exp(lint + lslope * 30))
        s = sorted(xs)
        self.add("PERCENTILE", "PERCENTILE(%s,0.3)" % X, st.percentile_inc(xs, 0.3))
        self.add("PERCENTILE.INC", "PERCENTILE.INC(%s,0.3)" % X, st.percentile_inc(xs, 0.3))
        self.add("PERCENTILE.EXC", "PERCENTILE.EXC(%s,0.3)" % X, st.percentile_exc(xs, 0.3))
        self.add("QUARTILE", "QUARTILE(%s,1)" % X, st.percentile_inc(xs, 0.25))
        self.add("QUARTILE.INC", "QUARTILE.INC(%s,3)" % X, st.percentile_inc(xs, 0.75))
        self.add("QUARTILE.EXC", "QUARTILE.EXC(%s,1)" % X, st.percentile_exc(xs, 0.25))
        k = s[3]
        self.add("PERCENTRANK", "PERCENTRANK(%s,%d)" % (X, k), st.truncate(3 / 9, 3))
        self.add("PERCENTRANK.INC", "PERCENTRANK.INC(%s,%d)" % (X, k), st.truncate(3 / 9, 3))
        self.add("PERCENTRANK.EXC", "PERCENTRANK.EXC(%s,%d)" % (X, k), st.truncate(4 / 11, 3))
        self.add("RANK", "RANK(%d,%s)" % (k, X), 7)
        self.add("RANK.EQ", "RANK.EQ(%d,%s)" % (k, X), 7)
        self.add("RANK.AVG", "RANK.AVG(%d,%s,1)" % (k, X), 4)
        self.add("STANDARDIZE", "STANDARDIZE(%d,%s,4)" % (k, m), (k - m) / 4)
        self.add("FREQUENCY", "INDEX(FREQUENCY(%s,FnData!A1),1,1)" % X, sum(1 for x in xs if x <= xs[0]))
        self.add("PROB", "PROB(FnData!Y1:Y3,FnData!Z1:Z3,2)", 0.5)
        sd = math.sqrt(st.var_s(xs))
        z = st.NORMAL.inv_cdf(0.975)
        self.add("CONFIDENCE", "CONFIDENCE(0.05,4,%d)" % n, z * 4 / math.sqrt(n))
        self.add("CONFIDENCE.NORM", "CONFIDENCE.NORM(0.05,4,%d)" % n, z * 4 / math.sqrt(n))
        self.loose("CONFIDENCE.T", "CONFIDENCE.T(0.05,4,%d)" % n, st.t_inv(0.975, n - 1) * 4 / math.sqrt(n))
        zt = 1 - st.NORMAL.cdf((m - 25) / (sd / math.sqrt(n)))
        self.add("Z.TEST", "Z.TEST(%s,25)" % X, zt)
        self.add("ZTEST", "ZTEST(%s,25)" % X, zt)
        pooled = ((n - 1) * st.var_s(xs) + (n - 1) * st.var_s(ys)) / (2 * n - 2)
        tt = abs(m - st.mean(ys)) / math.sqrt(pooled * 2 / n)
        tp = 2 * (1 - st.t_cdf(tt, 2 * n - 2))
        self.loose("T.TEST", "T.TEST(%s,%s,2,2)" % (X, Y), tp)
        self.loose("TTEST", "TTEST(%s,%s,2,2)" % (X, Y), tp)
        ratio = st.var_s(xs) / st.var_s(ys)
        fcdf = st.f_cdf(ratio, n - 1, n - 1)
        fp = 2 * min(fcdf, 1 - fcdf)
        self.loose("F.TEST", "F.TEST(%s,%s)" % (X, Y), fp)
        self.loose("FTEST", "FTEST(%s,%s)" % (X, Y), fp)
        chi = sum((actual[i][j] - expected[i][j]) ** 2 / expected[i][j] for i in range(3) for j in range(2))
        cp = 1 - st.chi2_cdf(chi, 2)
        self.loose("CHISQ.TEST", "CHISQ.TEST(FnData!G1:H3,FnData!I1:J3)", cp)
        self.loose("CHITEST", "CHITEST(FnData!G1:H3,FnData!I1:J3)", cp)
        self.distributions()

    def distributions(self):
        self.family = "Distributions"
        r = self.rng
        x = round(r.uniform(0.5, 3.5), 3)
        mu, sigma = round(r.uniform(-1, 1), 2), round(r.uniform(0.5, 2), 2)
        nd = st.NormalDist(mu, sigma)
        self.add("NORM.DIST", "NORM.DIST(%s,%s,%s,TRUE)" % (x, mu, sigma), nd.cdf(x))
        self.add("NORMDIST", "NORMDIST(%s,%s,%s,FALSE)" % (x, mu, sigma), nd.pdf(x))
        p = nd.cdf(x)
        self.loose("NORM.INV", "NORM.INV(%r,%s,%s)" % (p, mu, sigma), x)
        self.loose("NORMINV", "NORMINV(%r,%s,%s)" % (p, mu, sigma), x)
        z = round(r.uniform(-2, 2), 3)
        self.add("NORM.S.DIST", "NORM.S.DIST(%s,TRUE)" % z, st.NORMAL.cdf(z))
        self.add("NORMSDIST", "NORMSDIST(%s)" % z, st.NORMAL.cdf(z))
        pz = st.NORMAL.cdf(z)
        self.loose("NORM.S.INV", "NORM.S.INV(%r)" % pz, z)
        self.loose("NORMSINV", "NORMSINV(%r)" % pz, z)
        self.add("GAUSS", "GAUSS(%s)" % z, st.NORMAL.cdf(z) - 0.5)
        self.add("PHI", "PHI(%s)" % z, st.NORMAL.pdf(z))
        lp = st.NORMAL.cdf((math.log(x) - mu) / sigma)
        self.add("LOGNORM.DIST", "LOGNORM.DIST(%s,%s,%s,TRUE)" % (x, mu, sigma), lp)
        self.add("LOGNORMDIST", "LOGNORMDIST(%s,%s,%s)" % (x, mu, sigma), lp)
        self.loose("LOGNORM.INV", "LOGNORM.INV(%r,%s,%s)" % (lp, mu, sigma), x)
        self.loose("LOGINV", "LOGINV(%r,%s,%s)" % (lp, mu, sigma), x)
        lam = round(r.uniform(0.2, 2), 2)
        self.add("EXPON.DIST", "EXPON.DIST(%s,%s,TRUE)" % (x, lam), 1 - math.exp(-lam * x))
        self.add("EXPONDIST", "EXPONDIST(%s,%s,FALSE)" % (x, lam), lam * math.exp(-lam * x))
        a, b = round(r.uniform(1.5, 4), 2), round(r.uniform(0.5, 2), 2)
        self.add("WEIBULL", "WEIBULL(%s,%s,%s,TRUE)" % (x, a, b), 1 - math.exp(-(x / b) ** a))
        self.add("WEIBULL.DIST", "WEIBULL.DIST(%s,%s,%s,TRUE)" % (x, a, b), 1 - math.exp(-(x / b) ** a))
        gp = st.gamma_p(a, x / b)
        self.add("GAMMA.DIST", "GAMMA.DIST(%s,%s,%s,TRUE)" % (x, a, b), gp)
        self.add("GAMMADIST", "GAMMADIST(%s,%s,%s,TRUE)" % (x, a, b), gp)
        self.loose("GAMMA.INV", "GAMMA.INV(%r,%s,%s)" % (gp, a, b), x)
        self.loose("GAMMAINV", "GAMMAINV(%r,%s,%s)" % (gp, a, b), x)
        bx = round(r.uniform(0.1, 0.9), 3)
        bp = st.beta_i(bx, a, b + 1)
        self.add("BETA.DIST", "BETA.DIST(%s,%s,%s,TRUE)" % (bx, a, b + 1), bp)
        self.add("BETADIST", "BETADIST(%s,%s,%s)" % (bx, a, b + 1), bp)
        self.loose("BETA.INV", "BETA.INV(%r,%s,%s)" % (bp, a, b + 1), bx)
        self.loose("BETAINV", "BETAINV(%r,%s,%s)" % (bp, a, b + 1), bx)
        df = r.randint(3, 12)
        c = round(r.uniform(1, 10), 3)
        cl = st.chi2_cdf(c, df)
        self.add("CHISQ.DIST", "CHISQ.DIST(%s,%d,TRUE)" % (c, df), cl)
        self.add("CHISQ.DIST.RT", "CHISQ.DIST.RT(%s,%d)" % (c, df), 1 - cl)
        self.add("CHIDIST", "CHIDIST(%s,%d)" % (c, df), 1 - cl)
        self.add("CHISQDIST", "CHISQDIST(%s,%d)" % (c, df), cl)
        self.loose("CHISQ.INV", "CHISQ.INV(%r,%d)" % (cl, df), c)
        self.loose("CHISQ.INV.RT", "CHISQ.INV.RT(%r,%d)" % (1 - cl, df), c)
        self.loose("CHIINV", "CHIINV(%r,%d)" % (1 - cl, df), c)
        self.loose("CHISQINV", "CHISQINV(%r,%d)" % (cl, df), c)
        tv = round(r.uniform(0.3, 2.5), 3)
        tl = st.t_cdf(tv, df)
        self.add("T.DIST", "T.DIST(%s,%d,TRUE)" % (tv, df), tl)
        self.add("T.DIST.RT", "T.DIST.RT(%s,%d)" % (tv, df), 1 - tl)
        self.add("T.DIST.2T", "T.DIST.2T(%s,%d)" % (tv, df), 2 * (1 - tl))
        self.add("TDIST", "TDIST(%s,%d,2)" % (tv, df), 2 * (1 - tl))
        self.loose("T.INV", "T.INV(%r,%d)" % (tl, df), tv)
        self.loose("T.INV.2T", "T.INV.2T(%r,%d)" % (2 * (1 - tl), df), tv)
        self.loose("TINV", "TINV(%r,%d)" % (2 * (1 - tl), df), tv)
        d2 = df + 3
        fl = st.f_cdf(c / 3, df, d2)
        fx = c / 3
        self.add("F.DIST", "F.DIST(%r,%d,%d,TRUE)" % (fx, df, d2), fl)
        self.add("F.DIST.RT", "F.DIST.RT(%r,%d,%d)" % (fx, df, d2), 1 - fl)
        self.add("FDIST", "FDIST(%r,%d,%d)" % (fx, df, d2), 1 - fl)
        self.loose("F.INV", "F.INV(%r,%d,%d)" % (fl, df, d2), fx)
        self.loose("F.INV.RT", "F.INV.RT(%r,%d,%d)" % (1 - fl, df, d2), fx)
        self.loose("FINV", "FINV(%r,%d,%d)" % (1 - fl, df, d2), fx)
        n, k, pr = r.randint(8, 20), 0, round(r.uniform(0.2, 0.7), 2)
        k = r.randint(1, n - 2)
        pmf = math.comb(n, k) * pr ** k * (1 - pr) ** (n - k)
        cdf = sum(math.comb(n, i) * pr ** i * (1 - pr) ** (n - i) for i in range(k + 1))
        self.add("BINOM.DIST", "BINOM.DIST(%d,%d,%s,FALSE)" % (k, n, pr), pmf)
        self.add("BINOMDIST", "BINOMDIST(%d,%d,%s,TRUE)" % (k, n, pr), cdf)
        self.add("B", "B(%d,%s,%d)" % (n, pr, k), pmf)
        alpha = round(r.uniform(0.2, 0.8), 2)
        crit = next(i for i in range(n + 1) if sum(math.comb(n, j) * pr ** j * (1 - pr) ** (n - j) for j in range(i + 1)) >= alpha)
        self.add("BINOM.INV", "BINOM.INV(%d,%s,%s)" % (n, pr, alpha), crit)
        self.add("CRITBINOM", "CRITBINOM(%d,%s,%s)" % (n, pr, alpha), crit)
        f, s = r.randint(1, 6), r.randint(1, 5)
        nb = math.comb(f + s - 1, s - 1) * pr ** s * (1 - pr) ** f
        self.add("NEGBINOM.DIST", "NEGBINOM.DIST(%d,%d,%s,FALSE)" % (f, s, pr), nb)
        self.add("NEGBINOMDIST", "NEGBINOMDIST(%d,%d,%s)" % (f, s, pr), nb)
        big, succ, draw = 30, r.randint(5, 15), r.randint(4, 10)
        hk = r.randint(1, min(succ, draw))
        hp = math.comb(succ, hk) * math.comb(big - succ, draw - hk) / math.comb(big, draw)
        self.add("HYPGEOM.DIST", "HYPGEOM.DIST(%d,%d,%d,%d,FALSE)" % (hk, draw, succ, big), hp)
        self.add("HYPGEOMDIST", "HYPGEOMDIST(%d,%d,%d,%d)" % (hk, draw, succ, big), hp)
        mean = round(r.uniform(1, 6), 2)
        pk = r.randint(0, 8)
        pp = math.exp(-mean) * mean ** pk / math.factorial(pk)
        self.add("POISSON", "POISSON(%d,%s,FALSE)" % (pk, mean), pp)
        self.add("POISSON.DIST", "POISSON.DIST(%d,%s,FALSE)" % (pk, mean), pp)

    def text(self):
        self.family = "Text"
        r = self.rng
        words = ["alpha", "beta", "gamma", "delta", "omega"]
        i = r.randrange(5)
        w = words[i]
        cell = "FnData!C%d" % (i + 1)
        self.add("LEN", "LEN(%s)" % cell, len(w))
        self.add("LENB", "LENB(%s)" % cell, len(w))
        self.add("LEFT", "LEFT(%s,2)" % cell, w[:2])
        self.add("LEFTB", "LEFTB(%s,2)" % cell, w[:2])
        self.add("RIGHT", "RIGHT(%s,2)" % cell, w[-2:])
        self.add("RIGHTB", "RIGHTB(%s,2)" % cell, w[-2:])
        self.add("MID", "MID(%s,2,3)" % cell, w[1:4])
        self.add("MIDB", "MIDB(%s,2,3)" % cell, w[1:4])
        self.add("UPPER", "UPPER(%s)" % cell, w.upper())
        self.add("LOWER", 'LOWER("%s")' % w.upper(), w)
        self.add("PROPER", 'PROPER("%s %s")' % (w, words[0]), "%s %s" % (w.capitalize(), words[0].capitalize()))
        self.add("TRIM", 'TRIM("  %s   %s ")' % (w, w), "%s %s" % (w, w))
        self.add("REPT", 'REPT("%s",3)' % w[:2], w[:2] * 3)
        self.add("REPLACE", 'REPLACE("%s",2,2,"XY")' % w, w[0] + "XY" + w[3:])
        self.add("REPLACEB", 'REPLACEB("%s",2,2,"XY")' % w, w[0] + "XY" + w[3:])
        self.add("SUBSTITUTE", 'SUBSTITUTE("%s","a","@")' % w, w.replace("a", "@"))
        self.add("CONCATENATE", 'CONCATENATE(%s,"-",FnData!C1)' % cell, w + "-alpha")
        self.add("CONCAT", "CONCAT(FnData!C1:C3)", "alphabetagamma")
        self.add("TEXTJOIN", 'TEXTJOIN("-",TRUE,FnData!C1:C3,"")', "alpha-beta-gamma")
        self.add("EXACT", 'EXACT(%s,"%s")' % (cell, w), True)
        self.add("FIND", 'FIND("a",%s)' % cell, w.find("a") + 1)
        self.add("FINDB", 'FINDB("a",%s)' % cell, w.find("a") + 1)
        self.add("SEARCH", 'SEARCH("A",%s)' % cell, w.find("a") + 1)
        self.add("SEARCHB", 'SEARCHB("A",%s)' % cell, w.find("a") + 1)
        self.add("CHAR", "CHAR(65)", "A")
        self.add("CODE", 'CODE("a")', 97)
        self.add("UNICHAR", "UNICHAR(9731)", "☃")
        self.add("UNICODE", 'UNICODE("☃")', 9731)
        self.add("CLEAN", 'CLEAN(CHAR(7)&"%s")' % w, w)
        self.add("T", 'T("%s")&T(5)' % w, w)
        self.add("VALUE", 'VALUE("12.5")', 12.5)
        self.add("NUMBERVALUE", 'NUMBERVALUE("1.234,5",",",".")', 1234.5)
        self.add("TEXT", 'TEXT(0.256,"0.0%")', "25.6%")
        self.add("FIXED", "FIXED(1234.567,1)", "1,234.6")
        self.add("DOLLAR", "DOLLAR(1234.567,2)", "$1,234.57")
        self.add("TEXTAFTER", 'TEXTAFTER("a-b-c","-")', "b-c")
        self.add("TEXTBEFORE", 'TEXTBEFORE("a-b-c","-")', "a")
        self.add("TEXTSPLIT", 'COLUMNS(TEXTSPLIT("a,b,c,d",","))', 4)
        self.add("ASC", 'ASC("ＡＢＣ")', "ABC")
        self.add("JIS", 'JIS("ABC")', "ＡＢＣ")
        self.add("BAHTTEXT", "BAHTTEXT(100)", "หนึ่งร้อยบาทถ้วน")
        self.add("ENCODEURL", 'ENCODEURL("a b&c")', "a%20b%26c")
        self.add("REGEX", 'REGEX("abc123","[0-9]+")', "123")
        self.add("ARRAYTOTEXT", "ARRAYTOTEXT(FnData!V1:V3)", "3, 3, 5")
        self.add("HYPERLINK", 'HYPERLINK("https://example.com/","site")', "site")

    def date(self):
        self.family = "Date"
        r = self.rng
        d = datetime.date(r.randint(1995, 2035), r.randint(1, 12), r.randint(1, 27))
        e = d + datetime.timedelta(days=r.randint(40, 900))
        D = "DATE(%d,%d,%d)" % (d.year, d.month, d.day)
        E = "DATE(%d,%d,%d)" % (e.year, e.month, e.day)
        self.add("DATE", D, serial(d))
        self.add("YEAR", "YEAR(%s)" % D, d.year)
        self.add("MONTH", "MONTH(%s)" % D, d.month)
        self.add("DAY", "DAY(%s)" % D, d.day)
        self.add("WEEKDAY", "WEEKDAY(%s,2)" % D, d.isoweekday())
        jan1 = datetime.date(d.year, 1, 1)
        self.add("WEEKNUM", "WEEKNUM(%s)" % D, ((d - jan1).days + (jan1.isoweekday() % 7)) // 7 + 1)
        self.add("ISOWEEKNUM", "ISOWEEKNUM(%s)" % D, d.isocalendar()[1])
        self.add("WEEKNUM_OOO", "WEEKNUM_OOO(%s,2)" % D, d.isocalendar()[1])
        self.add("DAYS", "DAYS(%s,%s)" % (E, D), (e - d).days)
        self.add("DAYS360", "DAYS360(%s,%s)" % (D, E), st.days360(d, e))
        months = (e.year - d.year) * 12 + e.month - d.month - (1 if e.day < d.day else 0)
        self.add("DATEDIF", 'DATEDIF(%s,%s,"m")' % (D, E), months)
        self.add("DATEVALUE", 'DATEVALUE("%s")' % d.isoformat(), serial(d))
        h, mi, s = r.randint(0, 23), r.randint(0, 59), r.randint(0, 59)
        T = "TIME(%d,%d,%d)" % (h, mi, s)
        self.add("TIME", T, (h * 3600 + mi * 60 + s) / 86400)
        self.add("TIMEVALUE", 'TIMEVALUE("%02d:%02d:%02d")' % (h, mi, s), (h * 3600 + mi * 60 + s) / 86400)
        self.add("HOUR", "HOUR(%s)" % T, h)
        self.add("MINUTE", "MINUTE(%s)" % T, mi)
        self.add("SECOND", "SECOND(%s)" % T, s)
        wd = sum(1 for k in range((e - d).days + 1) if (d + datetime.timedelta(days=k)).isoweekday() < 6)
        self.add("NETWORKDAYS", "NETWORKDAYS(%s,%s)" % (D, E), wd)
        wd7 = sum(1 for k in range((e - d).days + 1) if (d + datetime.timedelta(days=k)).isoweekday() != 7)
        self.add("NETWORKDAYS.INTL", "NETWORKDAYS.INTL(%s,%s,11)" % (D, E), wd7)
        n = r.randint(5, 40)
        cur, left = d, n
        while left:
            cur += datetime.timedelta(days=1)
            if cur.isoweekday() < 6:
                left -= 1
        self.add("WORKDAY.INTL", "WORKDAY.INTL(%s,%d,1)" % (D, n), serial(cur))
        y = r.randint(1990, 2040)
        self.add("EASTERSUNDAY", "EASTERSUNDAY(%d)" % y, serial(datetime.date(*st.easter(y))))
        self.prop("TODAY", "TODAY()=INT(NOW())")
        self.prop("NOW", "NOW()>=TODAY()")

    def lookup(self, xs, ys):
        self.family = "Lookup"
        r = self.rng
        i = r.randrange(10)
        self.add("VLOOKUP", "VLOOKUP(%d,FnData!A1:B10,2,FALSE)" % xs[i], ys[i])
        self.add("HLOOKUP", "HLOOKUP(\"Units\",FnData!L1:N11,%d,FALSE)" % 3, float(self.data[(2, 12)]))
        self.add("LOOKUP", "LOOKUP(%d,FnData!AA1:AA12,FnData!AB1:AB12)" % (i + 1), 10 + 2 * (i + 1) + (3 if i % 4 == 0 else 0))
        self.add("MATCH", "MATCH(%d,FnData!A1:A10,0)" % xs[i], i + 1)
        self.add("XMATCH", "XMATCH(%d,FnData!A1:A10)" % xs[i], i + 1)
        self.add("XLOOKUP", "XLOOKUP(%d,FnData!A1:A10,FnData!B1:B10)" % xs[i], ys[i])
        self.add("INDEX", "INDEX(FnData!A1:B10,%d,2)" % (i + 1), ys[i])
        self.add("CHOOSE", 'CHOOSE(2,"a","b","c")', "b")
        self.add("OFFSET", "SUM(OFFSET(FnData!A1,1,0,3,1))", xs[1] + xs[2] + xs[3])
        self.add("INDIRECT", 'INDIRECT("FnData!A%d")' % (i + 1), xs[i])
        self.add("ADDRESS", "ADDRESS(2,3)", "$C$2")
        self.add("AREAS", "AREAS(FnData!A1:B3)", 1)
        self.add("COLUMN", "COLUMN(FnData!C5)", 3)
        self.add("COLUMNS", "COLUMNS(FnData!A1:C2)", 3)
        self.add("ROW", "ROW(FnData!B7)", 7)
        self.add("ROWS", "ROWS(FnData!A1:C4)", 4)
        self.add("TRANSPOSE", "INDEX(TRANSPOSE(FnData!W1:X2),1,2)", 4)
        self.add("SHEET", "SHEET(FnData!A1)", self.sheet_index)
        self.add("SHEETS", "SHEETS()", self.sheet_count)
        self.add("FORMULA", "FORMULA(FnData!R1)", "=1+2")
        self.add("MULTIPLE.OPERATIONS", "MULTIPLE.OPERATIONS(FnData!U1,FnData!U2,4)", 8)
        self.add("GOALSEEK", "GOALSEEK(FnData!U1,FnData!U2,10)", 5, tolerance=1e-6)

    def logic(self):
        self.family = "Logical"
        self.add("IF", 'IF(FnData!A1>FnData!A2,"gt","le")', "gt" if self.xs[0] > self.xs[1] else "le")
        self.add("IFERROR", 'IFERROR(1/0,"err")', "err")
        self.add("IFNA", 'IFNA(NA(),"na")', "na")
        self.add("IFS", 'IFS(FnData!A1>100,"big",TRUE,"small")', "small")
        self.add("SWITCH", 'SWITCH(2,1,"one",2,"two","other")', "two")
        self.add("AND", "AND(TRUE,FnData!A1>0)", True)
        self.add("OR", "OR(FALSE,FnData!A1<0)", False)
        self.add("NOT", "NOT(FALSE)", True)
        self.add("XOR", "XOR(TRUE,FALSE)", True)
        self.add("TRUE", "TRUE()", True)
        self.add("FALSE", "FALSE()", False)
        self.add("LET", "LET(~x,2,~x*21)", 42)
        self.add("LAMBDA", "LAMBDA(~v,~v*2)(21)", 42)
        self.add("ISOMITTED", "LAMBDA(~a,~b,ISOMITTED(~b))(1,)", True)

    def financial(self):
        self.family = "Financial"
        r = self.rng
        rate = r.choice([0.03, 0.05, 0.07])
        n = r.randint(5, 24)
        pv = r.randint(1000, 20000)
        payment = st.pmt(rate, n, pv)
        self.add("PMT", "PMT(%s,%d,%d)" % (rate, n, pv), payment)
        self.add("FV", "FV(%s,%d,-100)" % (rate, n), st.fv(rate, n, -100))
        self.add("PV", "PV(%s,%d,-100)" % (rate, n), 100 * (1 - (1 + rate) ** -n) / rate)
        self.add("NPER", "NPER(%s,%r,%d)" % (rate, payment, pv), n, tolerance=1e-6)
        self.loose("RATE", "RATE(%d,%r,%d)" % (n, payment, pv), rate)
        per = r.randint(1, n)
        self.add("IPMT", "IPMT(%s,%d,%d,%d)" % (rate, per, n, pv), st.ipmt(rate, per, n, pv))
        self.add("PPMT", "PPMT(%s,%d,%d,%d)" % (rate, per, n, pv), st.ppmt(rate, per, n, pv))
        first, last = 1, min(n, 3)
        cum_i = sum(st.ipmt(rate, k, n, pv) for k in range(first, last + 1))
        cum_p = sum(st.ppmt(rate, k, n, pv) for k in range(first, last + 1))
        self.add("CUMIPMT", "CUMIPMT(%s,%d,%d,%d,%d,0)" % (rate, n, pv, first, last), cum_i)
        self.add("CUMPRINC", "CUMPRINC(%s,%d,%d,%d,%d,0)" % (rate, n, pv, first, last), cum_p)
        self.add("ISPMT", "ISPMT(%s,%d,%d,%d)" % (rate, per, n, pv), pv * rate * (per / n - 1))
        flows = [-1000] + [r.randint(200, 500) for _ in range(4)]
        self.add("NPV", "NPV(%s,%s)" % (rate, ",".join(str(f) for f in flows[1:])), sum(f / (1 + rate) ** (k + 1) for k, f in enumerate(flows[1:])))
        irr = r.choice([0.04, 0.06, 0.09])
        a = round(1000 * irr / (1 - (1 + irr) ** -4), 10)
        self.put("AD", 1, -1000)
        for k in range(4):
            self.put("AD", k + 2, a)
        self.loose("IRR", "IRR(FnData!AD1:AD5)", irr)
        mflows = [-1000, 300, -200, 600, 700]
        fr, rr = 0.05, 0.08
        positive = sum(v * (1 + rr) ** (4 - k) for k, v in enumerate(mflows) if v > 0)
        negative = sum(v / (1 + fr) ** k for k, v in enumerate(mflows) if v < 0)
        self.add("MIRR", "MIRR(FnData!AE1:AE5,%s,%s)" % (fr, rr), (-positive / negative) ** (1 / 4) - 1)
        for k, v in enumerate(mflows):
            self.put("AE", k + 1, v)
        self.add("EFFECT", "EFFECT(0.1,4)", (1 + 0.1 / 4) ** 4 - 1)
        self.add("NOMINAL", "NOMINAL(0.1,4)", 4 * ((1.1) ** 0.25 - 1))
        self.add("PDURATION", "PDURATION(0.05,1000,2000)", math.log(2) / math.log(1.05))
        self.add("RRI", "RRI(10,1000,2000)", 2 ** 0.1 - 1)
        cost, salvage, life = 10000, 1000, 5
        self.add("SLN", "SLN(%d,%d,%d)" % (cost, salvage, life), (cost - salvage) / life)
        self.add("SYD", "SYD(%d,%d,%d,2)" % (cost, salvage, life), (cost - salvage) * (life - 1) * 2 / (life * (life + 1)))
        self.add("DDB", "DDB(%d,%d,%d,1)" % (cost, salvage, life), cost * 2 / life)
        self.add("VDB", "VDB(%d,%d,%d,0,1)" % (cost, salvage, life), cost * 2 / life)
        db_rate = round(1 - (salvage / cost) ** (1 / life), 3)
        first_year = cost * db_rate
        self.add("DB", "DB(%d,%d,%d,2)" % (cost, salvage, life), (cost - first_year) * db_rate)
        self.add("EUROCONVERT", 'EUROCONVERT(100,"DEM","EUR")', round(100 / 1.95583, 2))
        self.add("CONVERT_OOO", 'CONVERT_OOO(100,"EUR","DEM")', 195.583)

    def information(self):
        self.family = "Information"
        self.add("ISBLANK", "ISBLANK(FnData!A12)", True)
        self.add("ISERR", "ISERR(NA())", False)
        self.add("ISERROR", "ISERROR(1/0)", True)
        self.add("ISNA", "ISNA(NA())", True)
        self.add("NA", "ISNA(NA())", True)
        self.add("ISEVEN", "ISEVEN(%d)" % self.xs[0], self.xs[0] % 2 == 0)
        self.add("ISODD", "ISODD(%d)" % self.xs[0], self.xs[0] % 2 == 1)
        self.add("ISLOGICAL", "ISLOGICAL(TRUE)", True)
        self.add("ISNONTEXT", "ISNONTEXT(FnData!A1)", True)
        self.add("ISNUMBER", "ISNUMBER(FnData!A1)", True)
        self.add("ISTEXT", "ISTEXT(FnData!C1)", True)
        self.add("ISREF", "ISREF(FnData!A1)", True)
        self.add("ISFORMULA", "ISFORMULA(FnData!R1)", True)
        self.add("N", "N(FnData!A1)", self.xs[0])
        self.add("TYPE", 'TYPE("a")', 2)
        self.add("ERROR.TYPE", "ERROR.TYPE(1/0)", 2)
        self.add("ERRORTYPE", "ERRORTYPE(1/0)", 532)
        self.add("CELL", 'CELL("row",FnData!B5)', 5)
        self.prop("INFO", 'ISTEXT(INFO("system"))')
        self.prop("DDE", 'ISERROR(DDE("none","none","none"))')
        self.prop("WEBSERVICE", 'ISERROR(WEBSERVICE(""))')
        self.add("FILTERXML", 'SUM(FILTERXML("<a><b>1</b><b>2</b></a>","//b"))', 3)
        self.add("CURRENT", "2+CURRENT()", 4)
        self.add("STYLE", '1+STYLE("Default")', 1)
        self.add("COLOR", "COLOR(255,0,0)", 16711680)

    def engineering(self):
        self.family = "Engineering"
        r = self.rng
        a, b = r.randint(1, 255), r.randint(1, 255)
        self.add("BITAND", "BITAND(%d,%d)" % (a, b), a & b)
        self.add("BITOR", "BITOR(%d,%d)" % (a, b), a | b)
        self.add("BITXOR", "BITXOR(%d,%d)" % (a, b), a ^ b)
        self.add("BITLSHIFT", "BITLSHIFT(%d,2)" % a, a << 2)
        self.add("BITRSHIFT", "BITRSHIFT(%d,2)" % a, a >> 2)
        self.add("BASE", "BASE(%d,2,10)" % a, format(a, "010b"))
        self.add("DECIMAL", 'DECIMAL("%s",16)' % format(b, "X"), b)

    def database(self, db, region, key):
        self.family = "Database"
        D, C, K = "FnData!L1:N11", "FnData!P1:P2", "FnData!Q1:Q2"
        rows = [x for x in db if x[0] == region]
        units = [x[1] for x in rows]
        prices = [x[2] for x in rows]
        self.add("DSUM", '%s(%s,"Units",%s)' % ("DSUM", D, C), sum(units))
        self.add("DAVERAGE", 'DAVERAGE(%s,"Units",%s)' % (D, C), st.mean(units))
        self.add("DCOUNT", 'DCOUNT(%s,"Units",%s)' % (D, C), len(units))
        self.add("DCOUNTA", 'DCOUNTA(%s,"Region",%s)' % (D, C), len(units))
        self.add("DMAX", 'DMAX(%s,"Price",%s)' % (D, C), max(prices))
        self.add("DMIN", 'DMIN(%s,"Price",%s)' % (D, C), min(prices))
        self.add("DPRODUCT", 'DPRODUCT(%s,"Units",%s)' % (D, C), math.prod(units))
        self.add("DSTDEV", 'DSTDEV(%s,"Units",%s)' % (D, C), math.sqrt(st.var_s(units)))
        self.add("DSTDEVP", 'DSTDEVP(%s,"Units",%s)' % (D, C), math.sqrt(st.var_p(units)))
        self.add("DVAR", 'DVAR(%s,"Units",%s)' % (D, C), st.var_s(units))
        self.add("DVARP", 'DVARP(%s,"Units",%s)' % (D, C), st.var_p(units))
        self.add("DGET", 'DGET(%s,"Price",%s)' % (D, K), next(x[2] for x in db if x[1] == key))

    def arrays(self, xs, ys):
        self.family = "Arrays"
        X, AB = "FnData!A1:A10", "FnData!A1:B10"
        t = sorted(xs)[4]
        self.add("SEQUENCE", "SUM(SEQUENCE(4))", 10)
        self.add("FILTER", "SUM(FILTER(%s,%s>%d))" % (X, X, t), sum(x for x in xs if x > t))
        self.add("SORT", "INDEX(SORT(%s),1)" % X, min(xs))
        self.add("SORTBY", "INDEX(SORTBY(%s,FnData!B1:B10),1)" % X, xs[ys.index(min(ys))])
        self.add("UNIQUE", "ROWS(UNIQUE(FnData!V1:V5))", 3)
        self.add("TAKE", "SUM(TAKE(%s,3))" % X, sum(xs[:3]))
        self.add("DROP", "SUM(DROP(%s,8))" % X, sum(xs[8:]))
        self.add("EXPAND", "SUM(EXPAND(FnData!A1:A2,3,1,0))", xs[0] + xs[1])
        self.add("HSTACK", "SUM(HSTACK(FnData!A1:A2,FnData!B1:B2))", xs[0] + xs[1] + ys[0] + ys[1])
        self.add("VSTACK", "ROWS(VSTACK(FnData!A1:A2,FnData!B1:B3))", 5)
        self.add("TOCOL", "ROWS(TOCOL(FnData!A1:B3))", 6)
        self.add("TOROW", "COLUMNS(TOROW(FnData!A1:B3))", 6)
        self.add("WRAPCOLS", "COLUMNS(WRAPCOLS(FnData!A1:A6,2))", 3)
        self.add("WRAPROWS", "ROWS(WRAPROWS(FnData!A1:A6,4))", 2)
        self.add("CHOOSECOLS", "SUM(CHOOSECOLS(%s,2))" % AB, sum(ys))
        self.add("CHOOSEROWS", "SUM(CHOOSEROWS(%s,1))" % AB, xs[0] + ys[0])
        self.add("BYCOL", "SUM(BYCOL(%s,LAMBDA(~c,MAX(~c))))" % AB, max(xs) + max(ys))
        self.add("BYROW", "SUM(BYROW(%s,LAMBDA(~w,SUM(~w))))" % AB, sum(xs) + sum(ys))
        self.add("MAP", "SUM(MAP(FnData!A1:A3,LAMBDA(~v,~v*2)))", 2 * sum(xs[:3]))
        self.add("REDUCE", "REDUCE(0,FnData!A1:A3,LAMBDA(~a,~v,~a+~v))", sum(xs[:3]))
        self.add("SCAN", "SUM(SCAN(0,FnData!A1:A3,LAMBDA(~a,~v,~a+~v)))", xs[0] * 3 + xs[1] * 2 + xs[2])
        self.add("MAKEARRAY", "SUM(MAKEARRAY(2,3,LAMBDA(~i,~j,~i*~j)))", 18)
        self.add("MULTIRANGE", "SUM(MULTIRANGE(FnData!A1:A2,FnData!B1:B2))", xs[0] + xs[1] + ys[0] + ys[1])
        self.add("FOURIER", "INDEX(FOURIER(FnData!A1:A4,TRUE),1,1)", sum(xs[:4]))
        self.prop("FORECAST.ETS.ADD", "ABS(FORECAST.ETS.ADD(13,FnData!AB1:AB12,FnData!AA1:AA12)-36)<10")
        self.prop("FORECAST.ETS.MULT", "ISNUMBER(FORECAST.ETS.MULT(13,FnData!AB1:AB12,FnData!AA1:AA12))")
        self.prop("FORECAST.ETS.PI.ADD", "FORECAST.ETS.PI.ADD(13,FnData!AB1:AB12,FnData!AA1:AA12)>=0")
        self.prop("FORECAST.ETS.PI.MULT", "ISNUMBER(FORECAST.ETS.PI.MULT(13,FnData!AB1:AB12,FnData!AA1:AA12))")
        self.prop("FORECAST.ETS.SEASONALITY", "FORECAST.ETS.SEASONALITY(FnData!AB1:AB12,FnData!AA1:AA12)>=0")
        self.prop("FORECAST.ETS.STAT.ADD", "ISNUMBER(FORECAST.ETS.STAT.ADD(FnData!AB1:AB12,FnData!AA1:AA12,1))")
        self.prop("FORECAST.ETS.STAT.MULT", "ISNUMBER(FORECAST.ETS.STAT.MULT(FnData!AB1:AB12,FnData!AA1:AA12,1))")

    def compat(self, xs):
        self.family = "Compatibility"
        self.add("NEG", "NEG(%d)" % xs[0], -xs[0])
        self.add("RAWSUBTRACT", "RAWSUBTRACT(10,3,2)", 5)
        self.add("ROUNDSIG", "ROUNDSIG(123.456,2)", 120)
        self.add("MVALUE", "MVALUE(%d)" % xs[0], xs[0])
        self.prop("RAND.NV", "AND(RAND.NV()>=0,RAND.NV()<1)")
        self.add("RANDBETWEEN.NV", "RANDBETWEEN.NV(5,5)", 5)


def st_round(value, digits):
    from decimal import Decimal, ROUND_HALF_UP
    return Decimal(repr(value)).quantize(Decimal(1).scaleb(-digits), rounding=ROUND_HALF_UP)


NOT_IN_FUNCTIONS_SHEETS = {"GETPIVOTDATA": "exercised in the pivot category, which carries a real pivot table"}


def all_names():
    from pathlib import Path
    text = (Path(__file__).resolve().parents[2] / "docs" / "ledger-functions.md").read_text(encoding="utf-8")
    table = text.split("## Beyond")[0]
    return [cell.strip() for line in table.splitlines() if line.startswith("| ") and "---" not in line
            for cell in line.strip("|").split("|") if cell.strip()]
