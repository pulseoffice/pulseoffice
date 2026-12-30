<p align="center">
  <img src="packaging/icon.png" alt="PulseOffice" width="128" height="128">
</p>

<h1 align="center">PulseOffice</h1>

<p align="center">A cross-platform office suite for macOS, Windows and Linux.<br>
Developed with the help of AI (<a href="https://claude.com/claude-code">Claude Code</a>).<br>
<a href="https://pulseoffice.github.io/">Website</a> · <a href="https://github.com/pulseoffice/pulseoffice/releases/latest">Download</a></p>

---

> **Work in progress.** Expect missing pieces and breaking changes, and keep backups of important documents.

## The suite

| Module | For | Formats |
|---|---|---|
| **Folio** | word processing | ODT, DOCX, RTF, HTML, text, PDF export |
| **Ledger** | spreadsheets | ODS, XLSX, CSV; all 432 spreadsheet functions, pivot tables, charts, external data |
| **Deck** | presentations | ODP, PPTX; layouts, transitions and animations, video export |

- **ODF first, OOXML aligned**: every feature crosses both formats, or the loss is declared when saving.
- **One exchange layer**: charts, images, shapes and tables move between the three modules.
- **Macros** in JavaScript and Python, sandboxed by default.
- **AI agent ready**: a built-in MCP server lets an AI agent read and edit open documents; off by default, every
  change undoable ([docs/agent-plan.md](docs/agent-plan.md)).
- **Security**: digital signatures, password and OpenPGP encryption, sheet and document protection.
- **Signed automatic updates** on all three systems.
- **Many interface languages**: English, Italian, German, Spanish, French, Brazilian Portuguese, Arabic, Russian, Japanese, Simplified Chinese, Hindi, Polish, Korean, Ukrainian, Traditional Chinese, Hebrew, European Portuguese, Persian, Belarusian, Thai, Dutch, Czech, Swedish, Slovak, Norwegian Bokmål, Turkish, Danish, Norwegian Nynorsk, Romanian, Hungarian, Greek, Bulgarian, Croatian, Finnish, Serbian (Latin and Cyrillic), Bosnian, Estonian, Lithuanian, Slovenian, Latvian, Macedonian, Catalan, Galician, Basque, Afrikaans, Icelandic, Faroese, Luxembourgish, Albanian, Maltese, Irish, Welsh, Scottish Gaelic, Breton, Azerbaijani, Kazakh, Armenian, Esperanto, Georgian, Bengali, Indonesian, Vietnamese, Telugu, Malay, Marathi, Tamil, Gujarati, Nepali, Malayalam, Kannada, Punjabi, Assamese, Odia, Sanskrit, Urdu, Filipino, Central Kurdish, Swahili, with more being added.

Built with .NET 10 and Avalonia 12.

## Build and run

Requires the .NET 10 SDK.

```bash
dotnet build PulseOffice.slnx
dotnet run --project src/PulseOffice.Desktop
```

Tests run with `tools/run-tests.py`, which keeps memory use bounded (see [CLAUDE.md](CLAUDE.md)).

## Packages

`pulse-cmd.py` bumps the version and builds the packages; run it without arguments for a menu, or with `--help`.
It builds signed and notarized dmg images (macOS), an NSIS installer (Windows) and AppImages (Linux, in Docker),
signs the update checksums and publishes GitHub releases. A `vX.Y.Z` tag makes GitHub Actions
(`.github/workflows/packages.yml`) build the same packages and draft a release.

## Documentation

- [CLAUDE.md](CLAUDE.md): decisions, working rules and open points
- [docs/architecture.md](docs/architecture.md): solution structure
- [docs/worklog.md](docs/worklog.md): history of the work

## License

[GPL-3.0-only](LICENSE). Bundled autocorrect lists, spelling dictionaries and thesauri keep their own compatible licences (see
their `NOTICE` files).
