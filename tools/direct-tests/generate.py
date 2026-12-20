#!/usr/bin/env python3
import argparse
import os
import shutil
import subprocess
import sys
import time
import zlib
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
VENV = REPO / "tmp" / ".venv"
REQUIREMENTS = ["openpyxl", "python-docx", "python-pptx", "odfpy", "Pillow", "lxml"]


def venv_python():
    return VENV / ("Scripts/python.exe" if os.name == "nt" else "bin/python")


def bootstrap():
    if Path(sys.prefix).resolve() == VENV.resolve():
        return
    python = venv_python()
    if not python.exists():
        print("Creating virtual environment in %s" % VENV)
        subprocess.check_call([sys.executable, "-m", "venv", str(VENV)])
        subprocess.check_call([str(python), "-m", "pip", "install", "--quiet", "--upgrade", "pip"])
        subprocess.check_call([str(python), "-m", "pip", "install", "--quiet"] + REQUIREMENTS)
    os.execv(str(python), [str(python), str(Path(__file__).resolve())] + sys.argv[1:])


GROUPS = {
    "folio": (["odt", "docx"], ["text-formatting", "styles", "lists", "tables", "images-shapes", "notes-comments",
                                "tracked-changes", "sections-columns", "headers-footers", "fields-toc",
                                "paragraph-formatting", "links-bookmarks", "page-setup", "document-properties",
                                "content-controls"]),
    "ledger": (["ods", "xlsx"], ["formulas", "charts", "conditional-formatting", "validation", "pivot",
                                 "filters-sorting", "multi-sheet-names", "large-data", "macros-scripts",
                                 "functions", "cell-formatting", "comments-links", "sheet-settings", "objects",
                                 "data-tools", "drawings", "view-settings"]),
    "deck": (["odp", "pptx"], ["layouts-masters", "shapes-text", "tables", "charts", "images",
                               "transitions-animations", "speaker-notes", "text-formatting", "sections-hidden",
                               "backgrounds", "media-show"]),
    "cross": (["odt", "docx", "ods", "xlsx", "odp", "pptx"], ["embedded-objects", "edge-cases"]),
}


class Context:
    def __init__(self, out, group, category, fmt, index, seed):
        import random
        self.group, self.category, self.format, self.index, self.seed = group, category, fmt, index, seed
        self.rng = random.Random(seed)
        self.name = "%s-%03d.%s" % (category, index + 1, fmt)
        self.rel = "%s/%s/%s/%s" % (group, category, fmt, self.name)
        self.path = str(out / self.rel)
        self.out = out

    def staging(self, ext):
        folder = self.out / ".staging" / self.group / self.category / self.format
        folder.mkdir(parents=True, exist_ok=True)
        return str(folder / ("%s-%03d.%s" % (self.category, self.index + 1, ext)))


def office_command(out):
    profile = (out / ".staging" / "profile").resolve().as_uri()
    for exe in ("soffice", "libreoffice"):
        if shutil.which(exe):
            return [exe, "-env:UserInstallation=" + profile]
    if shutil.which("flatpak"):
        return ["flatpak", "run", "--no-documents-portal", "--filesystem=%s" % out.resolve(),
                "--command=libreoffice", "org.libreoffice.LibreOffice",
                "-env:UserInstallation=" + profile]
    return None


FILTERS = {"odt": "odt", "ods": "ods", "odp": "odp", "xlsx": "xlsx:Calc MS Excel 2007 XML",
           "docx": "docx:MS Word 2007 XML", "pptx": "pptx:Impress MS PowerPoint 2007 XML"}


def convert(out, jobs):
    if not jobs:
        return set()
    cmd = office_command(out)
    if cmd is None:
        print("No office suite found for conversion: %d converted documents skipped" % len(jobs))
        return set()
    groups = {}
    for ctx, result in jobs:
        groups.setdefault((str(Path(ctx.path).parent), ctx.format), []).append((ctx, result))
    done = set()
    for (folder, fmt), items in groups.items():
        for start in range(0, len(items), 40):
            chunk = items[start:start + 40]
            for ctx, _ in chunk:
                lock = Path(ctx.path).with_name(".~lock.%s#" % Path(ctx.path).name)
                if lock.exists():
                    lock.unlink()
            args = cmd + ["--headless", "--norestore", "--convert-to", FILTERS[fmt], "--outdir", folder] + [
                r.source for _, r in chunk]
            subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=900)
            for ctx, result in chunk:
                if not Path(ctx.path).exists():
                    retry = cmd + ["--headless", "--norestore", "--convert-to", FILTERS[fmt], "--outdir", folder, result.source]
                    subprocess.run(retry, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=300)
                if Path(ctx.path).exists():
                    done.add(ctx.rel)
    return done


def main():
    parser = argparse.ArgumentParser(description="Generate random ODF and OOXML documents for direct tests.")
    parser.add_argument("--count", type=int, help="files per category per format (default 20)")
    parser.add_argument("--seed", type=int, help="base seed (default 1)")
    parser.add_argument("--group", action="append", choices=list(GROUPS))
    parser.add_argument("--category", action="append")
    parser.add_argument("--index", type=int, help="generate only the document with this 1-based number in each category and format")
    parser.add_argument("--format", action="append", help="restrict to these formats")
    parser.add_argument("--out", default=str(REPO / "tmp" / "test-documents"))
    parser.add_argument("--clear", "--clean", dest="clear", action="store_true",
                        help="delete everything inside the output folder; alone it only clears, with other options it clears first")
    args = parser.parse_args()
    out = Path(args.out).resolve()
    if args.clear:
        if not out.is_relative_to((REPO / "tmp").resolve()) or out == (REPO / "tmp").resolve():
            parser.error("--clear refuses %s: the output folder must be inside %s" % (out, REPO / "tmp"))
        if out.exists():
            for child in out.iterdir():
                if child.is_dir() and not child.is_symlink():
                    shutil.rmtree(child)
                else:
                    child.unlink()
        print("Cleared %s" % out)
        if args.count is None and args.seed is None and not args.group and not args.category:
            return 0
    args.count = 20 if args.count is None else args.count
    args.seed = 1 if args.seed is None else args.seed
    bootstrap()
    sys.path.insert(0, str(HERE))
    import json
    import cross
    import deck
    import folio
    import ledger
    modules = {"folio": folio, "ledger": ledger, "deck": deck, "cross": cross}
    out.mkdir(parents=True, exist_ok=True)
    started = time.time()
    produced, jobs, failures = [], [], []
    for group, (formats, categories) in GROUPS.items():
        if args.group and group not in args.group:
            continue
        for category in categories:
            if args.category and category not in args.category:
                continue
            for fmt in formats:
                if args.format and fmt not in args.format:
                    continue
                (out / group / category / fmt).mkdir(parents=True, exist_ok=True)
                for index in range(args.count):
                    if args.index is not None and index != args.index - 1:
                        continue
                    seed = zlib.crc32(("%d/%s/%s/%s/%d" % (args.seed, group, category, fmt, index)).encode())
                    ctx = Context(out, group, category, fmt, index, seed)
                    try:
                        result = modules[group].generate(ctx)
                    except Exception as error:
                        failures.append((ctx.rel, repr(error)))
                        continue
                    if result.producer == "converted":
                        jobs.append((ctx, result))
                    else:
                        produced.append((ctx, result))
    converted = convert(out, jobs)
    for ctx, result in jobs:
        if ctx.rel in converted:
            produced.append((ctx, result))
        else:
            failures.append((ctx.rel, "conversion failed"))
    default_out = (REPO / "tmp" / "test-documents").resolve()
    out_option = "" if out == default_out else " --out %s" % (out.relative_to(REPO) if out.is_relative_to(REPO) else out)
    index = []
    for ctx, result in sorted(produced, key=lambda x: x[0].rel):
        manifest = {"file": ctx.rel, "group": ctx.group, "category": ctx.category, "format": ctx.format,
                    "producer": result.producer, "seed": ctx.seed, "base_seed": args.seed, "index": ctx.index + 1,
                    "regenerate": "./pulse-cmd.py direct generate --seed %d --group %s --category %s --format %s --count %d --index %d" % (
                        args.seed, ctx.group, ctx.category, ctx.format, ctx.index + 1, ctx.index + 1) + out_option,
                    "expect": result.expect, "notes": result.notes}
        Path(ctx.path + ".json").write_text(json.dumps(manifest, ensure_ascii=False, indent=1), encoding="utf-8")
        index.append({"file": ctx.rel, "manifest": ctx.rel + ".json", "group": ctx.group, "category": ctx.category,
                      "format": ctx.format, "producer": result.producer})
    everything = []
    for group in GROUPS:
        for path in sorted((out / group).glob("*/*/*.json")):
            m = json.loads(path.read_text(encoding="utf-8"))
            if (out / m["file"]).exists():
                everything.append({"file": m["file"], "manifest": m["file"] + ".json", "group": m["group"],
                                   "category": m["category"], "format": m["format"], "producer": m["producer"]})
    (out / "index.json").write_text(json.dumps({"documents": everything}, ensure_ascii=False, indent=1), encoding="utf-8")
    summary = {}
    for item in index:
        summary.setdefault((item["group"], item["category"]), {}).setdefault(item["format"], 0)
        summary[(item["group"], item["category"])][item["format"]] += 1
    for (group, category), formats in sorted(summary.items()):
        print("%-7s %-24s %s" % (group, category, "  ".join("%s=%d" % kv for kv in sorted(formats.items()))))
    for rel, error in failures:
        print("FAILED %s: %s" % (rel, error))
    print("%d documents (%d converted), %d failures, %.1f s, in %s" % (
        len(index), sum(1 for i in index if i["producer"] == "converted"), len(failures), time.time() - started, out))
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
