#!/usr/bin/env python3
"""Manual direct tests: open the generated documents in PulseOffice, the reference suite and OnlyOffice.

Every document under tmp/test-documents (written by tools/direct-tests/generate.py) is opened on a virtual display in
each selected app. PulseOffice's verdict decides: its content is read through its built-in MCP agent and compared with
the document's manifest, and its screens are captured and checked. The other two apps are recorded for information.

Without --all or --group the script asks for the group and then, optionally, the category. When standard input is not
a terminal, --all or --group is required. --failed reruns only the documents that failed in an earlier run (the most
recent results JSON, or the one given) and never asks; --list prints the selection and exits.

Results: tmp/direct-test-runs/<timestamp>/ (screenshots, logs, per-document JSON) and
docs/direct-tests/<YYYY-MM-DD-HHMM>-<selection>.md, with one line appended to docs/direct-test-worklog.md.
See docs/direct-tests.md.
"""
import argparse
import datetime
import json
import os
import re
import shutil
import subprocess
import sys
from collections import defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
DOCUMENTS = REPO / "tmp" / "test-documents"
RUNS = REPO / "tmp" / "direct-test-runs"
RESULTS_DOCS = REPO / "docs" / "direct-tests"
WORKLOG = REPO / "docs" / "direct-test-worklog.md"
DESKTOP = REPO / "src" / "PulseOffice.Desktop"
PROJECT = REPO / "tests" / "PulseOffice.DirectTests"
ASSEMBLY = PROJECT / "bin" / "Debug" / "net10.0" / "PulseOffice.DirectTests.dll"
GROUP_ORDER = ["folio", "ledger", "deck", "cross"]
APPS = ["pulseoffice", "reference", "onlyoffice"]
APP_ALIASES = {"libreoffice": "reference", "pulse": "pulseoffice"}
APP_LABELS = {"pulseoffice": "PulseOffice", "reference": "the reference suite", "onlyoffice": "OnlyOffice"}
FLATPAKS = {"reference": "org.libreoffice.LibreOffice", "onlyoffice": "org.onlyoffice.desktopeditors"}
REQUIRED_TOOLS = ["Xvfb", "xdotool", "import", "magick", "dbus-run-session", "dotnet"]


class Catalog:
    def __init__(self, root):
        self.root = root
        self.manifests = []
        if root.exists():
            for path in sorted(root.rglob("*.json")):
                if path.name == "index.json" and path.parent == root:
                    continue
                try:
                    manifest = json.loads(path.read_text())
                except (OSError, json.JSONDecodeError):
                    continue
                if isinstance(manifest, dict) and {"file", "group", "category", "format"} <= manifest.keys():
                    self.manifests.append(manifest)

    def groups(self):
        found = {manifest["group"] for manifest in self.manifests}
        return sorted(found, key=lambda group: (GROUP_ORDER.index(group) if group in GROUP_ORDER else 99, group))

    def categories(self, groups):
        return sorted({manifest["category"] for manifest in self.manifests if manifest["group"] in groups})

    def resolve(self, given, documents):
        by_file = {manifest["file"]: manifest for manifest in self.manifests}
        found = {}
        for item in given:
            for text in item.split(","):
                text = text.strip()
                if not text:
                    continue
                path = Path(text)
                if path.suffix == ".json":
                    path = path.with_suffix("")
                candidates = [path] if path.is_absolute() else [Path.cwd() / path, documents / path]
                key = None
                for candidate in candidates:
                    try:
                        key = candidate.resolve().relative_to(documents).as_posix()
                    except ValueError:
                        continue
                    if key in by_file:
                        break
                if key not in by_file:
                    key = text if text in by_file else None
                if key is None:
                    raise SystemExit(f"run.py: {text} is not a generated document under {documents}")
                found[key] = by_file[key]
        return found

    def select(self, groups, categories, formats, limit):
        chosen = [manifest for manifest in self.manifests
                  if manifest["group"] in groups
                  and (categories is None or manifest["category"] in categories)
                  and (formats is None or manifest["format"] in formats)]
        if limit is None:
            return chosen
        per_group = defaultdict(int)
        limited = []
        for manifest in chosen:
            if per_group[manifest["group"]] < limit:
                per_group[manifest["group"]] += 1
                limited.append(manifest)
        return limited


class FailedRun:
    def __init__(self, results_folder):
        self.results_folder = results_folder

    def latest(self):
        stamped = re.compile(r"^\d{4}-\d{2}-\d{2}-\d{4}-.+\.json$")
        found = sorted(path for path in self.results_folder.glob("*.json") if stamped.match(path.name) and "-analysis-" not in path.name)
        if not found:
            raise SystemExit(f"run.py: no results of a run under {self.results_folder}")
        return found[-1]

    def load(self, given, default_documents):
        path = self.latest() if given == "latest" else Path(given).resolve()
        try:
            record = json.loads(path.read_text())
        except (OSError, json.JSONDecodeError) as error:
            raise SystemExit(f"run.py: cannot read {path}: {error}")
        recorded = record.get("documents_folder")
        documents = (REPO / recorded).resolve() if recorded else default_documents
        files = []
        for failure in record.get("failures", []):
            document = (REPO / failure["document"]).resolve()
            try:
                key = document.relative_to(documents).as_posix()
            except ValueError:
                key = failure["document"]
            if key not in files:
                files.append(key)
        return path, documents, files


class Prompter:
    def choose(self, title, options, default_label):
        print(f"\n{title}")
        for index, option in enumerate(options, 1):
            print(f"  {index}. {option}")
        while True:
            answer = input(f"Choice [{default_label}]: ").strip()
            if not answer:
                return None
            if answer.isdigit() and 1 <= int(answer) <= len(options):
                return options[int(answer) - 1]
            if answer in options:
                return answer
            print("  not a choice; type its number or name, or press Enter")


class Selection:
    def __init__(self, arguments, catalog, prompter, documents):
        self.groups = None
        self.categories = None
        self.formats = set(arguments.format.split(",")) if arguments.format else None
        available = catalog.groups()
        self.files = catalog.resolve(arguments.document, documents) if arguments.document else None
        if self.files is not None and arguments.failed is not None:
            groups = set(arguments.group.split(",")) if arguments.group else None
            categories = set(arguments.category.split(",")) if arguments.category else None
            self.files = {key: manifest for key, manifest in self.files.items()
                          if (groups is None or manifest["group"] in groups)
                          and (categories is None or manifest["category"] in categories)
                          and (self.formats is None or manifest["format"] in self.formats)}
        if self.files is not None:
            self.groups = [group for group in available if any(manifest["group"] == group for manifest in self.files.values())]
            return
        if arguments.all:
            self.groups = available
        elif arguments.group:
            self.groups = [group for group in arguments.group.split(",") if group]
        elif sys.stdin.isatty():
            picked = prompter.choose("Group to test:", available + ["all"], "all")
            self.groups = available if picked in (None, "all") else [picked]
        else:
            raise SystemExit("run.py: standard input is not a terminal: pass --all, or --group G (and optionally --category C)")
        unknown = [group for group in self.groups if group not in available]
        if unknown:
            raise SystemExit(f"run.py: no documents for group(s) {', '.join(unknown)} under {documents}")
        if arguments.category:
            self.categories = set(arguments.category.split(","))
        elif not arguments.all and not arguments.group and sys.stdin.isatty():
            picked = prompter.choose("Category (optional):", catalog.categories(self.groups) + ["all / none"], "all")
            self.categories = None if picked in (None, "all / none") else {picked}

    def label(self):
        if self.files is not None:
            first = Path(next(iter(self.files))).stem
            return re.sub(r"[^A-Za-z0-9._-]+", "-", first + ("-and-%d-more" % (len(self.files) - 1) if len(self.files) > 1 else ""))
        parts = ["-".join(self.groups) if self.groups else "none"]
        if self.categories:
            parts.append("-".join(sorted(self.categories)))
        if self.formats:
            parts.append("-".join(sorted(self.formats)))
        return re.sub(r"[^A-Za-z0-9._-]+", "-", "_".join(parts))


class Builder:
    def build(self):
        environment = dict(os.environ, MSBUILDDISABLENODEREUSE="1")
        for project in (DESKTOP, PROJECT):
            print(f"==> building {project.relative_to(REPO)} (Debug)", flush=True)
            result = subprocess.run(["dotnet", "build", str(project), "-c", "Debug", "-m:2", "-nodeReuse:false",
                                     "-p:UseSharedCompilation=false", "-v", "q", "-nologo"], cwd=REPO, env=environment)
            if result.returncode != 0:
                subprocess.run(["dotnet", "build-server", "shutdown"], cwd=REPO, capture_output=True)
                raise SystemExit(f"run.py: the build of {project.name} failed")
        subprocess.run(["dotnet", "build-server", "shutdown"], cwd=REPO, capture_output=True)


class Battery:
    def __init__(self, run_folder, apps, document_seconds, limit, documents):
        self.documents = documents
        self.limit = limit
        self.run_folder = run_folder
        self.apps = apps
        self.document_seconds = document_seconds

    def run(self, selection, manifests):
        by_group = defaultdict(list)
        for manifest in manifests:
            by_group[manifest["group"]].append(manifest)
        outcome = 0
        for group in selection.groups:
            documents = by_group.get(group, [])
            if not documents:
                continue
            environment = dict(os.environ,
                               DIRECT_TESTS_RUN=str(self.run_folder),
                               DIRECT_TESTS_DOCUMENTS=str(self.documents),
                               DIRECT_TESTS_APPS=",".join(self.apps),
                               DIRECT_TESTS_CATEGORY=",".join(sorted(selection.categories)) if selection.categories else "all",
                               DIRECT_TESTS_FORMAT=",".join(sorted(selection.formats)) if selection.formats else "all",
                               DIRECT_TESTS_DOCUMENT_SECONDS=str(self.document_seconds),
                               DOTNET_gcServer="0", DOTNET_GCConserveMemory="7", DOTNET_TieredPGO="0")
            if selection.files is not None:
                environment["DIRECT_TESTS_FILES"] = ",".join(manifest["file"] for manifest in documents)
            else:
                environment.pop("DIRECT_TESTS_FILES", None)
            if self.limit is not None:
                environment["DIRECT_TESTS_LIMIT"] = str(self.limit)
            else:
                environment.pop("DIRECT_TESTS_LIMIT", None)
            limit = len(documents) * len(self.apps) * self.document_seconds + 120
            print(f"\n==> {group}: {len(documents)} document(s), apps {', '.join(self.apps)}, at most {limit} s", flush=True)
            command = ["dotnet", "exec", str(ASSEMBLY), "-trait", f"Group={group}", "-xml",
                       str(self.run_folder / f"xunit-{group}.xml"), "-longRunning", str(self.document_seconds)]
            try:
                result = subprocess.run(command, cwd=REPO, env=environment, timeout=limit)
                outcome = outcome or result.returncode
            except subprocess.TimeoutExpired:
                print(f"run.py: the {group} battery ran over {limit} s and was stopped", file=sys.stderr)
                outcome = 1
        return outcome


AREAS = [
    (r"\.(pages|layout)\b", "layout"),
    (r"\.(screen|blank|navigation)", "rendering"),
    (r"^app\.", "app start-up and window handling"),
    (r"^ledger\.cells\.value$", "calculation engine"),
    (r"^ledger\.cells\.formula$", "reader/format (formula import)"),
    (r"^ledger\.(charts|images|shapes|objects)", "reader/format (drawing objects)"),
    (r"^ledger\.pivot", "reader/format (pivot tables)"),
    (r"^ledger\.", "reader/format"),
    (r"^(folio|deck|cross)\.", "reader/format"),
]
NO_READER = ("gives no ", "has no tool", "no reader", "has no reader")


class Findings:
    def __init__(self, run_folder, documents, manifests, apps):
        self.run_folder = run_folder
        self.documents = documents
        self.manifests = {manifest["file"]: manifest for manifest in manifests}
        self.apps = apps

    def check_id(self, module, check):
        if check.get("id"):
            return check["id"]
        name = re.sub(r"\"[^\"]*\"", "", check["name"].lower())
        name = re.sub(r"\b(on|at|in) [^ ]+$", "", name)
        name = re.sub(r"[^a-z]+", ".", name).strip(".")
        if any(word in name for word in ("window", "agent", "running", "time.limit", "run.completed", "app.log")):
            return "app." + name
        return f"{module}.{name or 'check'}"

    def area(self, check_id, check):
        if any(marker in (check.get("actual") or "") for marker in NO_READER):
            return "agent reader"
        if "not blank" in check["name"]:
            return "rendering"
        for pattern, area in AREAS:
            if re.search(pattern, check_id):
                return area
        return "reader/format"

    def module(self, result):
        return {"ods": "ledger", "xlsx": "ledger", "odt": "folio", "docx": "folio", "odp": "deck", "pptx": "deck"}.get(result["format"], result["group"])

    def records(self, results):
        out = []
        for result in results:
            run = next((item for item in result["apps"] if item["app"] == "pulseoffice"), None)
            if run is None:
                continue
            manifest = self.manifests.get(result["file"], {})
            folder = self.run_folder / "pulseoffice" / result["file"].replace("/", "__")
            logs = sorted(str(path.relative_to(REPO)) for path in folder.glob("app-pulseoffice-*.log")) if folder.exists() else []
            output = folder / "app-output.log"
            document = self.documents / result["file"]
            for check in run["checks"]:
                if check["status"] == "Pass":
                    continue
                check_id = self.check_id(self.module(result), check)
                out.append({
                    "status": check["status"].lower(),
                    "check_id": check_id,
                    "check": check["name"],
                    "expected": check["expected"],
                    "actual": check["actual"],
                    "location": check.get("location") or "",
                    "likely_area": self.area(check_id, check),
                    "document": self.relative(document),
                    "manifest": self.relative(Path(str(document) + ".json")),
                    "group": result["group"], "category": result["category"], "format": result["format"],
                    "seed": manifest.get("seed"),
                    "regenerate": manifest.get("regenerate") or self.regenerate(result),
                    "rerun": f"./pulse-cmd.py direct run --apps pulseoffice --document {result['file']}"
                             f"{'' if self.documents == DOCUMENTS else ' --documents ' + self.relative(self.documents)}",
                    "screenshots": [self.relative(Path(shot)) for shot in run.get("screenshots", [])],
                    "screenshot_folder": self.relative(folder),
                    "pulseoffice_log": logs,
                    "app_output": self.relative(output) if output.exists() else "",
                })
        return out

    def regenerate(self, result):
        number = re.search(r"-(\d+)\.[a-z]+$", result["file"])
        index = int(number.group(1)) if number else 1
        return (f"./pulse-cmd.py direct generate --seed <base seed> --group {result['group']} --category {result['category']} "
                f"--format {result['format']} --count {index} --index {index}"
                f"{'' if self.documents == DOCUMENTS else ' --out ' + self.relative(self.documents)}")

    def relative(self, path):
        try:
            return str(Path(path).resolve().relative_to(REPO))
        except ValueError:
            return str(path)


class Report:
    def __init__(self, run_folder, selection, apps, started, findings):
        self.findings = findings
        self.run_folder = run_folder
        self.selection = selection
        self.apps = apps
        self.started = started
        self.results = [json.loads(path.read_text()) for path in sorted((run_folder / "results").glob("*.json"))] \
            if (run_folder / "results").exists() else []

    def app_run(self, result, app):
        return next((run for run in result["apps"] if run["app"] == app), None)

    def versions(self):
        lines = []
        props = (REPO / "Directory.Build.props").read_text()
        version = re.search(r"<Version>([^<]+)</Version>", props)
        commit = subprocess.run(["git", "rev-parse", "--short", "HEAD"], cwd=REPO, capture_output=True, text=True).stdout.strip()
        lines.append(f"- PulseOffice {version.group(1) if version else '?'} (Debug build, commit {commit or '?'})")
        for app, flatpak in FLATPAKS.items():
            if app not in self.apps:
                continue
            info = subprocess.run(["flatpak", "info", flatpak], capture_output=True, text=True)
            found = re.search(r"Version:\s*(\S+)", info.stdout)
            lines.append(f"- {APP_LABELS[app][0].upper() + APP_LABELS[app][1:]}: flatpak {found.group(1) if found else 'not installed'}")
        dotnet = subprocess.run(["dotnet", "--version"], capture_output=True, text=True).stdout.strip()
        lines.append(f"- .NET SDK {dotnet}; Xvfb 1600x1000x24, xdotool, ImageMagick")
        return lines

    def percent(self, passed, total):
        return f"{(100.0 * passed / total):.1f}%" if total else "n/a"

    def table_of(self, key):
        rows = defaultdict(lambda: [0, 0])
        for result in self.results:
            run = self.app_run(result, "pulseoffice")
            if run is None:
                continue
            rows[result[key]][1] += 1
            rows[result[key]][0] += 1 if run["passed"] else 0
        lines = [f"| {key.capitalize()} | Documents | Passed | Failed | Pass rate |", "|---|---|---|---|---|"]
        for name in sorted(rows):
            passed, total = rows[name]
            lines.append(f"| {name} | {total} | {passed} | {total - passed} | {self.percent(passed, total)} |")
        return lines

    def headline(self):
        runs = [self.app_run(result, "pulseoffice") for result in self.results]
        runs = [run for run in runs if run is not None]
        passed = sum(1 for run in runs if run["passed"])
        checks = [check for run in runs for check in run["checks"]]
        checks_passed = sum(1 for check in checks if check["status"] == "Pass")
        decided = sum(1 for check in checks if check["status"] != "Unverifiable")
        return passed, len(runs), checks_passed, decided, len(checks) - decided

    def write(self):
        RESULTS_DOCS.mkdir(parents=True, exist_ok=True)
        name = f"{self.started:%Y-%m-%d-%H%M}-{self.selection.label()}.md"
        path = RESULTS_DOCS / name
        passed, total, checks_passed, decided, unverifiable = self.headline()
        lines = [f"# Direct tests, {self.started:%Y-%m-%d %H:%M}", "",
                 f"- Selection: groups {', '.join(self.selection.groups)}; categories "
                 f"{', '.join(sorted(self.selection.categories)) if self.selection.categories else 'all'}; formats "
                 f"{', '.join(sorted(self.selection.formats)) if self.selection.formats else 'all'}",
                 f"- Apps: {', '.join(APP_LABELS[app] for app in self.apps)}",
                 f"- Run folder (screenshots, logs, per-document JSON): `{self.run_folder.relative_to(REPO)}`", "",
                 "## Environment", "", *self.versions(), "",
                 "## PulseOffice verdict (decides pass or fail)", "",
                 f"- Documents passed: {passed} of {total} ({self.percent(passed, total)}); failed: {total - passed} "
                 f"({self.percent(total - passed, total)})",
                 f"- Checks passed: {checks_passed} of {decided} decided checks ({self.percent(checks_passed, decided)}); "
                 f"{unverifiable} check(s) could not be verified through the agent and are listed below", "",
                 "### Per group", "", *self.table_of("group"), "",
                 "### Per category", "", *self.table_of("category"), "",
                 "### Per format", "", *self.table_of("format"), ""]
        lines += ["## Other apps (informational)", ""]
        for app in self.apps:
            if app == "pulseoffice":
                continue
            runs = [self.app_run(result, app) for result in self.results]
            runs = [run for run in runs if run is not None]
            opened = sum(1 for run in runs if run["opened"])
            lines.append(f"- {APP_LABELS[app][0].upper() + APP_LABELS[app][1:]}: opened {opened} of {len(runs)} "
                         f"({self.percent(opened, len(runs))})")
        lines.append("")
        lines += ["## Failed PulseOffice checks", ""]
        failures = [(result["file"], check) for result in self.results
                    for run in [self.app_run(result, "pulseoffice")] if run
                    for check in run["checks"] if check["status"] == "Fail"]
        records = self.findings.records(self.results)
        json_path = path.with_suffix(".json")
        if failures:
            lines += ["| Document | Check | Expected | Actual |", "|---|---|---|---|"]
            lines += [f"| `{file}` | {self.cell(check['name'])} | {self.cell(check['expected'])} | {self.cell(check['actual'])} |"
                      for file, check in failures]
        else:
            lines.append("None.")
        lines += ["", "## Failure details", "",
                  f"Every failed or unverifiable check, with the same fields as [{json_path.name}]({json_path.name}).", ""]
        for number, record in enumerate([r for r in records if r["status"] == "fail"] +
                                        [r for r in records if r["status"] != "fail"], 1):
            lines += [f"### {number}. {record['status']}: `{record['check_id']}` in `{record['document']}`", "",
                      f"- Check: {self.cell(record['check'])}",
                      f"- Expected: {self.cell(record['expected'])}",
                      f"- Actual: {self.cell(record['actual'])}",
                      f"- Location: {record['location'] or 'document'}",
                      f"- Likely area: {record['likely_area']}",
                      f"- Manifest: `{record['manifest']}`; seed {record['seed']}",
                      f"- Regenerate: `{record['regenerate']}`",
                      f"- Rerun only this document: `{record['rerun']}`",
                      f"- Screenshots: `{record['screenshot_folder']}`"
                      + (" (" + ", ".join(f"`{Path(shot).name}`" for shot in record["screenshots"]) + ")" if record["screenshots"] else ""),
                      f"- PulseOffice log: " + (", ".join(f"`{log}`" for log in record["pulseoffice_log"]) or "none copied"), ""]
        if not records:
            lines.append("None.")
        lines += ["", "## Bugs found in PulseOffice", ""]
        bugs = self.bugs(failures)
        lines += bugs if bugs else ["None in this run."]
        lines += ["", "## Checks that could not be verified", ""]
        unverified = defaultdict(set)
        for result in self.results:
            run = self.app_run(result, "pulseoffice")
            for check in (run or {}).get("checks", []):
                if check["status"] == "Unverifiable":
                    unverified[(check["name"] if not check["name"].startswith("text ") else "text in other shapes", check["actual"])].add(result["file"])
        if unverified:
            lines += [f"- {name}: {reason} ({len(files)} document(s))" for (name, reason), files in sorted(unverified.items())]
        else:
            lines.append("None.")
        lines += ["", "## Comparison notes", ""]
        lines += self.comparison()
        lines += ["", "## Documents", "", "| Document | PulseOffice | " +
                  " | ".join(APP_LABELS[app] for app in self.apps if app != "pulseoffice") + " | Screenshots |",
                  "|---|---|" + "---|" * (len(self.apps) - 1) + "---|"]
        for result in self.results:
            pulse = self.app_run(result, "pulseoffice")
            cells = [("pass" if pulse["passed"] else "FAIL") + f" ({pulse['seconds']} s)" if pulse else "not run"]
            for app in self.apps:
                if app == "pulseoffice":
                    continue
                run = self.app_run(result, app)
                cells.append(("opened" if run["opened"] else "not opened") + f" ({run['seconds']} s)" if run else "not run")
            folder = self.run_folder.relative_to(REPO) / "<app>" / result["file"].replace("/", "__")
            lines.append(f"| `{result['file']}` | " + " | ".join(cells) + f" | `{folder}` |")
        path.write_text("\n".join(lines) + "\n")
        json_path.write_text(json.dumps(self.document(records, passed, total, checks_passed, decided, unverifiable), ensure_ascii=False, indent=1) + "\n")
        return path, passed, total, checks_passed, decided

    def document(self, records, passed, total, checks_passed, decided, unverifiable):
        per = {}
        for key in ("group", "category", "format"):
            rows = defaultdict(lambda: {"documents": 0, "passed": 0})
            for result in self.results:
                run = self.app_run(result, "pulseoffice")
                if run is None:
                    continue
                rows[result[key]]["documents"] += 1
                rows[result[key]]["passed"] += 1 if run["passed"] else 0
            per[key] = dict(sorted(rows.items()))
        return {
            "run": f"{self.started:%Y-%m-%d %H:%M}",
            "run_folder": str(self.run_folder.relative_to(REPO)),
            "documents_folder": self.findings.relative(self.findings.documents),
            "selection": {"groups": self.selection.groups,
                          "categories": sorted(self.selection.categories) if self.selection.categories else None,
                          "formats": sorted(self.selection.formats) if self.selection.formats else None,
                          "documents": sorted(self.selection.files) if self.selection.files is not None else None},
            "apps": self.apps,
            "summary": {"documents": total, "documents_passed": passed, "checks_decided": decided,
                        "checks_passed": checks_passed, "checks_unverifiable": unverifiable,
                        "document_pass_rate": round(100.0 * passed / total, 1) if total else None,
                        "check_pass_rate": round(100.0 * checks_passed / decided, 1) if decided else None,
                        "per": per},
            "failures": [record for record in records if record["status"] == "fail"],
            "unverifiable": [record for record in records if record["status"] != "fail"],
            "documents": [{"file": result["file"], "group": result["group"], "category": result["category"],
                           "format": result["format"],
                           "apps": {run["app"]: {"opened": run["opened"], "passed": run["passed"], "seconds": run["seconds"]}
                                    for run in result["apps"]}} for result in self.results],
        }

    def bugs(self, failures):
        grouped = defaultdict(list)
        for file, check in failures:
            grouped[re.sub(r"\".*\"|\b[A-Z][A-Za-z0-9 ]*\.[A-Z]+[0-9]+", "…", check["name"])].append((file, check))
        lines = []
        for name, items in sorted(grouped.items()):
            example = items[0][1]
            lines.append(f"- {name}: {len(items)} failure(s), for example in `{items[0][0]}`: expected "
                         f"{example['expected'] or 'a pass'}, PulseOffice gave {example['actual'] or 'a failure'}.")
        return lines

    def comparison(self):
        lines = []
        for result in self.results:
            pulse = self.app_run(result, "pulseoffice")
            others = {app: self.app_run(result, app) for app in self.apps if app != "pulseoffice"}
            for app, run in others.items():
                if run is None:
                    continue
                if pulse and pulse["opened"] and not run["opened"]:
                    reasons = "; ".join(f"{check['name']}: {check['actual']}" for check in run["checks"] if check["status"] == "Fail")
                    lines.append(f"- `{result['file']}`: PulseOffice opened it, {APP_LABELS[app]} did not ({reasons}).")
                if pulse and not pulse["opened"] and run["opened"]:
                    lines.append(f"- `{result['file']}`: {APP_LABELS[app]} opened it, PulseOffice did not.")
        return lines or ["The three apps agreed on which documents open."]

    def cell(self, text):
        return str(text).replace("|", "\\|").replace("\n", " ")[:300]


class Worklog:
    def append(self, path, selection, passed, total, checks_passed, decided, started):
        if not WORKLOG.exists():
            WORKLOG.write_text("# Direct test worklog\n\nOne line per run of the manual direct tests "
                               "(`./pulse-cmd.py direct run`, see [direct-tests.md](direct-tests.md)).\n\n")
        documents = f"{(100.0 * passed / total):.1f}%" if total else "n/a"
        checks = f"{(100.0 * checks_passed / decided):.1f}%" if decided else "n/a"
        with WORKLOG.open("a") as log:
            log.write(f"- {started:%Y-%m-%d %H:%M}, {selection.label()}: PulseOffice documents {passed}/{total} "
                      f"({documents}), checks {checks_passed}/{decided} ({checks}); "
                      f"[results](direct-tests/{path.name})\n")


def parse(argv):
    parser = argparse.ArgumentParser(prog="run.py", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--all", action="store_true", help="every group and category, without asking")
    parser.add_argument("--group", help="folio, ledger, deck or cross (comma separated for several)")
    parser.add_argument("--category", help="a category of the chosen group(s), comma separated for several")
    parser.add_argument("--format", help="odt, docx, ods, xlsx, odp, pptx… (comma separated)")
    parser.add_argument("--limit", type=int, help="at most N documents per group")
    parser.add_argument("--apps", default="pulseoffice,reference,onlyoffice",
                        help="apps to open the documents in: pulseoffice, reference (alias libreoffice), onlyoffice")
    parser.add_argument("--documents", type=Path, default=DOCUMENTS,
                        help="folder of the generated documents (default tmp/test-documents)")
    parser.add_argument("--document", action="append",
                        help="run only this generated document (path of the document or its manifest, absolute, relative "
                             "to the current folder or to the documents folder); repeat or separate with commas for several")
    parser.add_argument("--failed", nargs="?", const="latest", metavar="RESULTS_JSON",
                        help="rerun only the documents with at least one failed check in a run: the most recent "
                             "docs/direct-tests/<stamp>-<selection>.json, or the given one; combines with --group, "
                             "--category and --format, and never asks")
    parser.add_argument("--list", action="store_true", help="print the selected documents and exit without running")
    parser.add_argument("--no-build", action="store_true", help="use the existing Debug build")
    parser.add_argument("--document-seconds", type=int, default=180, help="hard time limit per document and app (default 180)")
    return parser.parse_args(argv)


def check_requirements(apps):
    missing = [tool for tool in REQUIRED_TOOLS if shutil.which(tool) is None]
    for app in apps:
        if app in FLATPAKS and subprocess.run(["flatpak", "info", FLATPAKS[app]], capture_output=True).returncode != 0:
            missing.append(f"flatpak {FLATPAKS[app]}")
    if missing:
        raise SystemExit("run.py: missing requirements: " + ", ".join(missing) + " (see docs/direct-tests.md)")


def main(argv):
    arguments = parse(argv)
    documents = arguments.documents.resolve()
    if arguments.failed is not None:
        if arguments.document:
            raise SystemExit("run.py: --failed and --document cannot be combined")
        source, documents, failed = FailedRun(RESULTS_DOCS).load(arguments.failed, documents)
        print(f"Failed documents of {source.relative_to(REPO) if source.is_relative_to(REPO) else source}: {len(failed)}")
        if not failed:
            print("Nothing failed in that run; nothing to rerun.")
            return 0
        arguments.document = [",".join(failed)]
    if not documents.exists():
        raise SystemExit(f"run.py: {documents} does not exist: run './pulse-cmd.py direct generate' first")
    apps = []
    for app in arguments.apps.split(","):
        app = APP_ALIASES.get(app.strip(), app.strip())
        if app not in APPS:
            raise SystemExit(f"run.py: unknown app {app}; choose among pulseoffice, reference, onlyoffice")
        if app not in apps:
            apps.append(app)
    catalog = Catalog(documents)
    if not catalog.manifests:
        raise SystemExit(f"run.py: no manifests under {documents}: run './pulse-cmd.py direct generate' first")
    selection = Selection(arguments, catalog, Prompter(), documents)
    if selection.files is not None:
        manifests = list(selection.files.values())
    else:
        manifests = catalog.select(selection.groups, selection.categories, selection.formats, arguments.limit)
    if not manifests:
        if arguments.failed is not None:
            print("No failed document matches the filters; nothing to rerun.")
            return 0
        raise SystemExit("run.py: the selection holds no documents")
    if arguments.list:
        for manifest in manifests:
            print(manifest["file"])
        print(f"{len(manifests)} document(s) under {documents}")
        return 0
    check_requirements(apps)
    started = datetime.datetime.now()
    run_folder = RUNS / f"{started:%Y-%m-%d-%H%M%S}"
    run_folder.mkdir(parents=True, exist_ok=True)
    print(f"Selection: {len(manifests)} document(s) in {', '.join(selection.groups)}; run folder {run_folder.relative_to(REPO)}")
    if not arguments.no_build:
        Builder().build()
    if not ASSEMBLY.exists():
        raise SystemExit(f"run.py: {ASSEMBLY.relative_to(REPO)} is missing; run without --no-build")
    outcome = Battery(run_folder, apps, arguments.document_seconds, arguments.limit, documents).run(selection, manifests)
    findings = Findings(run_folder, documents, manifests, apps)
    path, passed, total, checks_passed, decided = Report(run_folder, selection, apps, started, findings).write()
    Worklog().append(path, selection, passed, total, checks_passed, decided, started)
    print(f"\nPulseOffice: {passed}/{total} documents passed; checks {checks_passed}/{decided}")
    print(f"Results: {path.relative_to(REPO)}")
    return 0 if outcome == 0 and passed == total else 1


if __name__ == "__main__":
    try:
        sys.exit(main(sys.argv[1:]))
    except KeyboardInterrupt:
        print("\nInterrupted.")
        sys.exit(130)
