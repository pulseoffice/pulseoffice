#!/usr/bin/env python3
import argparse
import collections
import json
import os
import re
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CATALOGS = ROOT / "src" / "PulseOffice.Localization" / "Resources"
LANGUAGES = ROOT / "src" / "PulseOffice.Foundation" / "Languages" / "languages.json"
SAME_TEXTS = Path(__file__).resolve().parent / "same-texts.json"
COUNTED = Path(__file__).resolve().parent / "counted-texts.json"
FORMS = ("zero", "one", "two", "few", "many")
OTHER = "other"
SAMPLE = range(0, 1000)
PLACEHOLDER = re.compile(r"\{(\d+)[^{}]*\}")
PLURAL_KEY = re.compile(r"^(?P<base>.+)\.(?P<form>zero|one|two|few|many)(?P<argument>\d{0,2})$")
CHORD = re.compile(r"\+(?:[A-Z0-9]\b|F\d+)")
SYMBOLS = "⌘⌥⌃⇧&#*<>|`"
SCRIPTS = {
    "Cyrl": "Ѐ-ӿ", "Grek": "Ͱ-Ͽἀ-῿", "Armn": "԰-֏", "Geor": "Ⴀ-ჿᲐ-Ჿ", "Arab": "؀-ۿݐ-ݿ", "Hebr": "֐-׿", "Thai": "฀-๿",
    "Jpan": "぀-ヿ㐀-鿿", "Kore": "가-힯", "Hans": "㐀-鿿", "Hant": "㐀-鿿", "Deva": "ऀ-ॿ", "Beng": "ঀ-৿", "Taml": "஀-௿",
    "Telu": "ఀ-౿", "Gujr": "઀-૿", "Knda": "ಀ-೿", "Mlym": "ഀ-ൿ", "Guru": "਀-੿", "Orya": "଀-୿",
}


class PluralRule:
    def __init__(self, conditions):
        self.conditions = [(form, self.parse(condition)) for form, condition in conditions.items()]
        self.values = collections.defaultdict(list)
        for number in SAMPLE:
            self.values[self.form_of(number)].append(number)
        self.forms = [form for form in FORMS if form in self.values]

    def parse(self, condition):
        return [[self.relation(relation) for relation in alternative.split(" and ")] for alternative in condition.split(" or ")]

    def relation(self, written):
        operand, modulus, operator, ranges = re.fullmatch(r"(\w)(?: % (\d+))? (=|!=) (\S+)", written.strip()).groups()
        bounds = [tuple(int(value) for value in (part.split("..") * 2)[:2]) for part in ranges.split(",")]
        return operand, int(modulus) if modulus else None, operator == "=", bounds

    def form_of(self, number):
        operands = collections.defaultdict(int, n=number, i=number)
        for form, alternatives in self.conditions:
            if any(all(self.holds(relation, operands) for relation in relations) for relations in alternatives):
                return form
        return OTHER

    def holds(self, relation, operands):
        operand, modulus, equal, bounds = relation
        value = operands[operand] % modulus if modulus else operands[operand]
        return equal == any(low <= value <= high for low, high in bounds)

    def names_one_number(self, form):
        return form in ("zero", "one", "two") and len([value for value in self.values[form] if value > 0 or form == "zero"]) == 1


class Language:
    def __init__(self, entry, rules):
        self.tag = entry["tag"]
        self.name = entry["english"]
        self.native = entry["native"]
        self.script = entry["script"]
        self.direction = entry["direction"]
        self.plural = PluralRule(rules[entry["plural"]])


class Languages:
    def __init__(self):
        table = json.loads(LANGUAGES.read_text(encoding="utf-8"))
        self.known = {entry["tag"]: Language(entry, table["pluralRules"]) for entry in table["languages"]}

    def get(self, tag):
        if tag not in self.known:
            sys.exit(f"Unknown language '{tag}': add it to {LANGUAGES.relative_to(ROOT)} first.")
        return self.known[tag]


class Catalog:
    def __init__(self, texts, duplicates=()):
        self.texts = texts
        self.duplicates = list(duplicates)

    @staticmethod
    def path(tag):
        return CATALOGS / f"{tag}.json"

    @classmethod
    def read(cls, tag):
        duplicates = []

        def pairs(items):
            seen = {}
            for key, value in items:
                if key in seen:
                    duplicates.append(key)
                seen[key] = value
            return seen

        return cls(json.loads(cls.path(tag).read_text(encoding="utf-8"), object_pairs_hook=pairs), duplicates)

    def write(self, tag):
        self.path(tag).write_text(json.dumps(self.texts, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


Unit = collections.namedtuple("Unit", "text singular argument keys")


class Units:
    def __init__(self):
        self.english = Catalog.read("en").texts
        self.counted = dict(json.loads(COUNTED.read_text(encoding="utf-8")))
        self.singular = {}
        for key in self.english:
            match = PLURAL_KEY.match(key)
            if match and match["base"] in self.english:
                self.singular[match["base"]] = (key, int(match["argument"] or 0))
        self.plural_keys = {key for key, _ in self.singular.values()}
        self.base_keys_set = set(self.english) - self.plural_keys

    def argument_of(self, key):
        return self.singular[key][1] if key in self.singular else self.counted.get(key)

    def base_keys(self):
        return [key for key in self.english if key not in self.plural_keys]

    def all(self):
        groups = collections.OrderedDict()
        for key in self.base_keys():
            singular = self.english[self.singular[key][0]] if key in self.singular else None
            groups.setdefault((self.english[key], singular, self.argument_of(key)), []).append(key)
        return [Unit(text, singular, argument, keys) for (text, singular, argument), keys in groups.items()]


def form_key(base, form, argument):
    return f"{base}.{form}{argument or ''}"


class Exporter:
    def __init__(self, language, units):
        self.language = language
        self.units = units

    def export(self, folder, size, missing):
        units = self.units.all()
        if missing and Catalog.path(self.language.tag).exists():
            present = Catalog.read(self.language.tag).texts
            units = [unit._replace(keys=lacking) for unit in units if (lacking := [key for key in unit.keys if self.lacks(present, key, unit)])]
        folder.mkdir(parents=True, exist_ok=True)
        batches = [units[start:start + size] for start in range(0, len(units), size)]
        for number, batch in enumerate(batches, 1):
            document = {
                "language": self.language.tag,
                "name": self.language.name,
                "forms": self.forms_guide(),
                "entries": [self.entry(f"{number:03}-{index:03}", unit) for index, unit in enumerate(batch, 1)],
            }
            (folder / f"{number:03}.json").write_text(json.dumps(document, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
        print(f"{len(units)} texts in {len(batches)} batches under {folder}")

    def lacks(self, present, key, unit):
        needed = [key] + [form_key(key, form, unit.argument) for form in self.language.plural.forms if unit.argument is not None]
        return any(name not in present for name in needed)

    def forms_guide(self):
        examples = {form: self.examples(form) for form in self.language.plural.forms}
        return {**examples, OTHER: self.examples(OTHER) or "fractions"}

    def examples(self, form):
        values = self.language.plural.values[form]
        return ", ".join(str(value) for value in values[:6]) + (", …" if len(values) > 6 else "")

    def entry(self, identifier, unit):
        entry = {"id": identifier, "text": unit.text, "keys": unit.keys}
        if unit.argument is not None and self.language.plural.forms:
            entry["counts"] = f"{{{unit.argument}}}"
            entry["forms"] = [*self.language.plural.forms, OTHER]
            if unit.singular:
                entry["singular"] = unit.singular
        return entry


class Importer:
    def __init__(self, language, units):
        self.language = language
        self.units = units
        self.problems = []

    def run(self, batches, answers):
        texts = Catalog.read(self.language.tag).texts if Catalog.path(self.language.tag).exists() else {}
        for source in sorted(batches.glob("*.json")):
            answered = answers / source.name
            if not answered.exists():
                self.problems.append(f"{source.name}: no translation file")
                continue
            document = json.loads(source.read_text(encoding="utf-8"))
            if document["language"] != self.language.tag:
                sys.exit(f"{source} was exported for {document['language']}, not for {self.language.tag}.")
            try:
                translated = json.loads(answered.read_text(encoding="utf-8"))
            except json.JSONDecodeError as error:
                self.problems.append(f"{answered.name}: unreadable JSON ({error})")
                continue
            known = {entry["id"] for entry in document["entries"]}
            self.problems += [f"{answered.name}: unknown id {identifier}" for identifier in translated if identifier not in known]
            for entry in document["entries"]:
                self.take(entry, translated.get(entry["id"]), texts)
        if self.problems:
            return None
        return self.ordered(texts)

    def take(self, entry, answer, texts):
        if answer is None:
            self.problems.append(f"{entry['id']}: not translated: {entry['text'][:60]!r}")
            return
        answer = answer if isinstance(answer, dict) else {"text": answer}
        exceptions = answer.get("except", {})
        self.problems += [f"{entry['id']}: 'except' names a key of another entry: {key}" for key in exceptions if key not in entry["keys"]]
        for key in entry["keys"]:
            self.write(entry, key, exceptions.get(key, answer), texts)

    def write(self, entry, key, answer, texts):
        forms = entry.get("forms")
        if isinstance(answer, str):
            answer = {"text": answer}
        if not forms:
            if not isinstance(answer.get("text"), str):
                self.problems.append(f"{entry['id']}: a plain text is expected")
                return
            texts[key] = answer["text"]
            return
        missing = [form for form in forms if not isinstance(answer.get(form), str)]
        if missing:
            self.problems.append(f"{entry['id']}: missing plural forms: {', '.join(missing)}")
            return
        argument = int(entry["counts"].strip("{}"))
        texts[key] = answer[OTHER]
        for form in forms:
            if form != OTHER:
                texts[form_key(key, form, argument)] = answer[form]

    def ordered(self, texts):
        result = {}
        for key in self.units.base_keys():
            if key not in texts:
                self.problems.append(f"{key}: missing from the catalog and from the batches")
                continue
            result[key] = texts[key]
            for form in FORMS:
                for argument in range(10):
                    name = form_key(key, form, argument)
                    if name in texts and name not in self.units.base_keys_set:
                        result[name] = texts[name]
        return Catalog(result)


class Validator:
    def __init__(self, units):
        self.units = units
        self.same = json.loads(SAME_TEXTS.read_text(encoding="utf-8"))

    def check(self, language, catalog):
        errors, warnings = [f"{key}: written twice" for key in catalog.duplicates], []
        base = self.units.base_keys_set
        allowed = set(self.same["*"]) | set(self.same.get(language.tag, []))
        letters = re.compile(f"[{SCRIPTS[language.script]}]") if language.script in SCRIPTS else None
        for key in self.units.base_keys():
            if key not in catalog.texts:
                errors.append(f"{key}: missing")
        for key, text in catalog.texts.items():
            match = None if key in base else PLURAL_KEY.match(key)
            if key not in base and not (match and match["base"] in base):
                errors.append(f"{key}: not a key of the English catalog")
                continue
            if not isinstance(text, str) or not text.strip():
                errors.append(f"{key}: empty")
                continue
            source = match["base"] if match else key
            english = self.units.english.get(key, self.units.english[source])
            errors += [f"{key}: {problem}" for problem in self.form_problems(language, match, text)] if match else []
            errors += [f"{key}: {problem}" for problem in self.problems(english, text, self.units.english[source], match)]
            if language.tag == "en":
                continue
            if text == english and self.is_prose(english) and english not in allowed:
                errors.append(f"{key}: still in English: {text[:70]!r}")
            elif letters and self.is_prose(english) and english not in allowed and not letters.search(text):
                warnings.append(f"{key}: no letter of the {language.script} script: {text[:70]!r}")
            if len(text) > 2 * len(english) + 14:
                warnings.append(f"{key}: {len(text)} characters for {len(english)}: {text[:70]!r}")
        errors += self.missing_forms(language, catalog.texts)
        return errors, warnings

    def missing_forms(self, language, texts):
        for key in self.units.base_keys():
            argument = self.units.argument_of(key)
            if argument is None or (key not in self.units.singular and language.plural.forms in ([], ["one"])):
                continue
            for form in language.plural.forms:
                if form_key(key, form, argument) not in texts:
                    yield f"{key}: no '{form}' form ({form_key(key, form, argument)})"

    def form_problems(self, language, match, text):
        form, argument = match["form"], int(match["argument"] or 0)
        if form not in dict(language.plural.conditions):
            yield f"{language.name} has no '{form}' form"
        elif not language.plural.names_one_number(form) and str(argument) not in PLACEHOLDER.findall(text):
            yield f"the '{form}' form covers several numbers and must show {{{argument}}}"

    def problems(self, english, text, base, match):
        expected, found = self.placeholders(english), self.placeholders(text)
        if match:
            counted = {placeholder for placeholder in self.placeholders(base) | found if placeholder.strip("{}").split(":")[0].split(",")[0] == str(int(match["argument"] or 0))}
            expected = self.placeholders(base) - counted
            found = found - counted
        if expected != found:
            yield f"placeholders {sorted(found)} instead of {sorted(expected)}"
        if english.count("\n") != text.count("\n"):
            yield f"{text.count(chr(10))} line breaks instead of {english.count(chr(10))}"
        if english.endswith("…") != text.endswith("…"):
            yield "the final ellipsis differs"
        if english.rstrip().endswith(":") != text.rstrip().endswith((":", "：", "՝")):
            yield "the final colon differs"
        if (english != english.lstrip(), english != english.rstrip()) != (text != text.lstrip(), text != text.rstrip()):
            yield "the spaces at the ends differ"
        if sorted(CHORD.findall(english)) != sorted(CHORD.findall(text)):
            yield f"shortcuts {sorted(CHORD.findall(text))} instead of {sorted(CHORD.findall(english))}"
        lost = [symbol for symbol in SYMBOLS if english.count(symbol) != text.count(symbol) and not (symbol == "&" and " & " in f" {english} ")]
        if lost:
            yield f"markers differ: {' '.join(lost)}"

    @staticmethod
    def placeholders(text):
        return {match.group(0) for match in PLACEHOLDER.finditer(text)}

    @staticmethod
    def is_prose(text):
        return len(re.findall(r"[^\W\d_]", PLACEHOLDER.sub("", text))) > 2


def present(languages):
    return [tag for tag in languages.known if Catalog.path(tag).exists()]


def check_tags(tags):
    languages, validator = Languages(), Validator(Units())
    return [(tag, *validator.check(languages.get(tag), Catalog.read(tag))) for tag in tags]


def checked(tags):
    workers = min(len(tags) // 8, os.cpu_count() or 1, 8)
    if workers < 2:
        return check_tags(tags)
    with ProcessPoolExecutor(workers) as pool:
        found = {tag: (tag, errors, warnings) for part in pool.map(check_tags, [tags[start::workers] for start in range(workers)]) for tag, errors, warnings in part}
    return [found[tag] for tag in tags]


def validate(tags, quiet):
    failed = False
    for tag, errors, warnings in checked(tags):
        failed |= bool(errors)
        print(f"{tag}: {len(errors)} errors, {len(warnings)} warnings")
        for line in errors:
            print(f"  error   {line}")
        for line in [] if quiet else warnings:
            print(f"  warning {line}")
    return 1 if failed else 0


def main():
    parser = argparse.ArgumentParser(description="Exports, imports and validates the interface text catalogs.")
    commands = parser.add_subparsers(dest="command", required=True)
    export = commands.add_parser("export", help="write the English texts to translate in numbered batches")
    export.add_argument("tag")
    export.add_argument("folder", type=Path)
    export.add_argument("--size", type=int, default=150)
    export.add_argument("--missing", action="store_true", help="only the texts the present catalog lacks")
    bring = commands.add_parser("import", help="build the catalog from the translated batches")
    bring.add_argument("tag")
    bring.add_argument("batches", type=Path)
    bring.add_argument("answers", type=Path)
    check = commands.add_parser("validate", help="check catalogs against the English one")
    check.add_argument("tags", nargs="*")
    check.add_argument("--quiet", action="store_true", help="errors only")
    commands.add_parser("languages", help="list the known languages and their plural forms")
    arguments = parser.parse_args()

    languages, units = Languages(), Units()
    if arguments.command == "export":
        Exporter(languages.get(arguments.tag), units).export(arguments.folder, arguments.size, arguments.missing)
        return 0
    if arguments.command == "import":
        importer = Importer(languages.get(arguments.tag), units)
        catalog = importer.run(arguments.batches, arguments.answers)
        if importer.problems:
            print("\n".join(importer.problems))
            print(f"{len(importer.problems)} problems: nothing written")
            return 1
        catalog.write(arguments.tag)
        return validate([arguments.tag], quiet=False)
    if arguments.command == "validate":
        return validate(arguments.tags or present(languages), arguments.quiet)
    for tag, language in languages.known.items():
        state = "present" if Catalog.path(tag).exists() else "-"
        print(f"{tag:8} {language.name:26} {language.direction} {language.script} {state:8} {' '.join([*language.plural.forms, OTHER])}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
