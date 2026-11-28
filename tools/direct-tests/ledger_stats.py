import math
from statistics import NormalDist

NORMAL = NormalDist()


def gamma_p(a, x):
    if x <= 0:
        return 0.0
    if x < a + 1:
        term = total = 1.0 / a
        n = a
        for _ in range(1000):
            n += 1
            term *= x / n
            total += term
            if abs(term) < abs(total) * 1e-16:
                break
        return total * math.exp(-x + a * math.log(x) - math.lgamma(a))
    return 1.0 - gamma_q_fraction(a, x)


def gamma_q_fraction(a, x):
    tiny = 1e-300
    b = x + 1 - a
    c = 1 / tiny
    d = 1 / b
    h = d
    for i in range(1, 1000):
        an = -i * (i - a)
        b += 2
        d = an * d + b
        d = tiny if abs(d) < tiny else d
        c = b + an / c
        c = tiny if abs(c) < tiny else c
        d = 1 / d
        delta = d * c
        h *= delta
        if abs(delta - 1) < 1e-16:
            break
    return math.exp(-x + a * math.log(x) - math.lgamma(a)) * h


def beta_fraction(a, b, x):
    tiny = 1e-300
    qab, qap, qam = a + b, a + 1, a - 1
    c = 1.0
    d = 1 - qab * x / qap
    d = tiny if abs(d) < tiny else d
    d = 1 / d
    h = d
    for m in range(1, 1000):
        m2 = 2 * m
        aa = m * (b - m) * x / ((qam + m2) * (a + m2))
        d = 1 + aa * d
        d = tiny if abs(d) < tiny else d
        c = 1 + aa / c
        c = tiny if abs(c) < tiny else c
        d = 1 / d
        h *= d * c
        aa = -(a + m) * (qab + m) * x / ((a + m2) * (qap + m2))
        d = 1 + aa * d
        d = tiny if abs(d) < tiny else d
        c = 1 + aa / c
        c = tiny if abs(c) < tiny else c
        d = 1 / d
        delta = d * c
        h *= delta
        if abs(delta - 1) < 1e-16:
            break
    return h


def beta_i(x, a, b):
    if x <= 0:
        return 0.0
    if x >= 1:
        return 1.0
    front = math.exp(math.lgamma(a + b) - math.lgamma(a) - math.lgamma(b) + a * math.log(x) + b * math.log(1 - x))
    if x < (a + 1) / (a + b + 2):
        return front * beta_fraction(a, b, x) / a
    return 1 - front * beta_fraction(b, a, 1 - x) / b


def t_cdf(t, df):
    tail = 0.5 * beta_i(df / (df + t * t), df / 2, 0.5)
    return 1 - tail if t > 0 else tail


def chi2_cdf(x, df):
    return gamma_p(df / 2, x / 2)


def f_cdf(x, d1, d2):
    return beta_i(d1 * x / (d1 * x + d2), d1 / 2, d2 / 2)


def invert(cdf, p, lo, hi):
    for _ in range(300):
        mid = (lo + hi) / 2
        if cdf(mid) < p:
            lo = mid
        else:
            hi = mid
    return (lo + hi) / 2


def t_inv(p, df):
    return invert(lambda t: t_cdf(t, df), p, -1e3, 1e3)


def mean(values):
    return sum(values) / len(values)


def var_s(values):
    m = mean(values)
    return sum((v - m) ** 2 for v in values) / (len(values) - 1)


def var_p(values):
    m = mean(values)
    return sum((v - m) ** 2 for v in values) / len(values)


def percentile_inc(values, k):
    s = sorted(values)
    h = (len(s) - 1) * k
    lo = math.floor(h)
    return s[lo] + (h - lo) * (s[min(lo + 1, len(s) - 1)] - s[lo])


def percentile_exc(values, k):
    s = sorted(values)
    h = (len(s) + 1) * k - 1
    lo = math.floor(h)
    return s[lo] + (h - lo) * (s[lo + 1] - s[lo])


def truncate(value, digits):
    factor = 10 ** digits
    return math.floor(value * factor + 1e-12) / factor


def regression(xs, ys):
    mx, my = mean(xs), mean(ys)
    sxx = sum((x - mx) ** 2 for x in xs)
    sxy = sum((x - mx) * (y - my) for x, y in zip(xs, ys))
    slope = sxy / sxx
    return slope, my - slope * mx


def correlation(xs, ys):
    mx, my = mean(xs), mean(ys)
    sxy = sum((x - mx) * (y - my) for x, y in zip(xs, ys))
    sxx = sum((x - mx) ** 2 for x in xs)
    syy = sum((y - my) ** 2 for y in ys)
    return sxy / math.sqrt(sxx * syy)


def skew_s(values):
    n, m, s = len(values), mean(values), math.sqrt(var_s(values))
    return n / ((n - 1) * (n - 2)) * sum(((v - m) / s) ** 3 for v in values)


def skew_p(values):
    m, s = mean(values), math.sqrt(var_p(values))
    return sum(((v - m) / s) ** 3 for v in values) / len(values)


def kurt(values):
    n, m, s = len(values), mean(values), math.sqrt(var_s(values))
    part = n * (n + 1) / ((n - 1) * (n - 2) * (n - 3)) * sum(((v - m) / s) ** 4 for v in values)
    return part - 3 * (n - 1) ** 2 / ((n - 2) * (n - 3))


def pmt(rate, nper, pv, fv=0.0, kind=0):
    g = (1 + rate) ** nper
    return -(pv * g + fv) * rate / ((g - 1) * (1 + rate * kind))


def fv(rate, nper, payment, pv=0.0, kind=0):
    g = (1 + rate) ** nper
    return -(pv * g + payment * (1 + rate * kind) * (g - 1) / rate)


def ipmt(rate, per, nper, pv):
    payment = pmt(rate, nper, pv)
    return fv(rate, per - 1, payment, pv) * rate


def ppmt(rate, per, nper, pv):
    return pmt(rate, nper, pv) - ipmt(rate, per, nper, pv)


def days360(start, end):
    d1, d2 = start.day, end.day
    if d1 == 31:
        d1 = 30
    if d2 == 31 and d1 >= 30:
        d2 = 30
    return (end.year - start.year) * 360 + (end.month - start.month) * 30 + d2 - d1


def easter(year):
    a, b, c = year % 19, year // 100, year % 100
    d, e = b // 4, b % 4
    f = (b + 8) // 25
    g = (b - f + 1) // 3
    h = (19 * a + b - d - g + 15) % 30
    i, k = c // 4, c % 4
    l = (32 + 2 * e + 2 * i - h - k) % 7
    m = (a + 11 * h + 22 * l) // 451
    return year, (h + l - 7 * m + 114) // 31, (h + l - 7 * m + 114) % 31 + 1
