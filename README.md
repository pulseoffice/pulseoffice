<p align="center">
  <img src="packaging/icon.png" alt="PulseOffice" width="128" height="128">
</p>

<h1 align="center">PulseOffice</h1>

<p align="center">A cross-platform office suite for macOS, Windows and Linux.<br>
Developed with the help of AI (<a href="https://claude.com/claude-code">Claude Code</a>).<br>
<a href="https://pulseoffice.github.io/">Website</a></p>

---

> **Work in progress.** PulseOffice is still under active development: expect missing pieces, rough edges and
> breaking changes, and keep backups of important documents.

## The suite

| Module | For | |
|---|---|---|
| **Folio** | word processing | ODT, DOCX, RTF, HTML, text, PDF export |
| **Ledger** | spreadsheets | ODS, XLSX, CSV; the full set of 432 spreadsheet functions, pivot tables, charts, external data |
| **Deck** | presentations | ODP, PPTX; layouts, transitions and animations of the major suites, video export |

- **ODF first, OOXML aligned**: every feature crosses both formats, or the loss is declared when saving.
- **Shared core**: charts, images, shapes and tables move between the three modules through one exchange layer.
- **Macros** in JavaScript and Python with an integrated editor, sandboxed by default.
- **AI agent ready**: a built-in MCP server (Model Context Protocol, an open standard) lets any MCP-compatible agent read
  and edit open documents, over local HTTP or through a stdio bridge (off by default, every change undoable). See
  [docs/agent-plan.md](docs/agent-plan.md).
- **Security**: digital signatures (ODF, OOXML, PDF), password and OpenPGP encryption, sheet and document protection.
- **Automatic updates**: checks GitHub once a day, downloads and verifies signed packages, installs on restart (macOS,
  Windows and Linux AppImage).
- **Linux desktop integration**: on first start in a desktop session the AppImage offers to add itself to the applications menu, with icon
  and file types, and to move into `~/Applications`; the menu entry still finds it if it is moved.
- **Five interface languages**: English, Italian, German, Spanish, French.

Built with .NET 10 and Avalonia 12.

## Build and run

Requires the .NET 10 SDK.

```bash
dotnet build PulseOffice.slnx
dotnet test PulseOffice.slnx
dotnet run --project src/PulseOffice.Desktop
```

## Packaging with `pulse-cmd.py`

`pulse-cmd.py` bumps the version and builds the installers. Run it without arguments for an interactive menu, or
with a command:

| Command | What it does |
|---|---|
| `version` | Shows the current version (`<Version>` in `Directory.Build.props`) |
| `bump [major\|minor\|patch]` | Bumps the version; `--set 1.2.0` sets it explicitly, `--git` commits and tags it, `--push` commits every pending change with it, tags it and pushes both, which starts the CI packages |
| `mac [--arch arm64\|x64\|all]` | Signed `.dmg` images, notarized by Apple unless `--no-notarize` |
| `windows [--arch x64\|arm64\|all]` | NSIS installer in the five languages, with the license page |
| `linux [--arch x86_64\|aarch64\|all]` | AppImage, built in Docker |
| `all [--release] [--force]` | All of the above; `--release` then publishes them; `--force` answers yes to every confirmation |
| `sign` | Writes and signs `SHA256SUMS` for the built packages of the current version, without publishing |
| `update-key` | Creates, once, the key that signs update checksums; the public key goes in `src/PulseOffice.Updates/Trust/` |
| `release [--notes FILE] [--draft] [--prerelease] [--force]` | Publishes a GitHub release `vX.Y.Z` with the packages of the current version attached |
| `direct generate [args]` | Manual direct tests: writes the test documents under `tmp/test-documents` (`tools/direct-tests/generate.py`) |
| `direct run [args]` | Manual direct tests: opens them in PulseOffice and two other office suites on virtual displays and writes the results under `docs/direct-tests/` (`tools/direct-tests/run.py`; asks for group and category unless `--all` or `--group` is given). See [docs/direct-tests.md](docs/direct-tests.md) |

Output goes to `artifacts/` (not versioned).

`release` and `all --release` run only from `main` and stop at once on any other branch. `release` also writes `SHA256SUMS` and signs it (`SHA256SUMS.sig`): the app installs updates only when this signature
and the package checksum match. It uses the GitHub CLI (`gh`, already logged in). If the tag is not on GitHub yet it offers to commit the
version, tag it and push; notes are generated from the commits unless a file is given. It lists the files and asks
for confirmation before publishing.

What each target needs:

- **macOS**: Xcode command-line tools and a *Developer ID Application* certificate in the keychain. The first
  notarization asks for your Apple ID, Team ID and an app-specific password and stores them in a keychain profile:
  no credential is ever written to the repository.
- **Windows**: `makensis` (NSIS) on the `PATH`; the installer is built from macOS or Linux too.
- **Linux**: Docker; the AppImage is built in a `debian:bookworm-slim` container with `appimagetool`. It needs the
  system's ICU library (`libicu`), present on desktop distributions. The AppDir carries AppStream metadata
  (`usr/share/metainfo/io.pulseoffice.PulseOffice.metainfo.xml`, from `packaging/linux/`, with the version and build
  date filled in) and the desktop entry in `usr/share/applications`; check the template with
  `appstreamcli validate --no-net`. The images are named `PulseOffice-<version>-x86_64.AppImage` and `-aarch64.AppImage`, carry
  GitHub-releases zsync update information and come with a `.zsync` file each; a copy under the old
  `-linux-<arch>` name is published for the updater of 0.13.0 and earlier.

The macOS disk image is laid out by `dmgbuild` (`pip install dmgbuild`), which writes the Finder layout without
driving Finder. Credentials can also come from the environment: `PULSE_MAC_IDENTITY`, `PULSE_NOTARY_KEY` (App Store
Connect API key `.p8`) with `PULSE_NOTARY_KEY_ID` and `PULSE_NOTARY_ISSUER`, `PULSE_UPDATE_KEY` with
`PULSE_UPDATE_KEY_PASSPHRASE`.

## Continuous packaging

`.github/workflows/packages.yml` builds every package on GitHub Actions: AppImage x86_64 and aarch64 on native Ubuntu
runners, the Windows installer, signed and notarized dmg images (arm64 and x64) on macOS. Pushing a tag `vX.Y.Z` that
matches `<Version>` also signs `SHA256SUMS` and creates a **draft** release to review and publish by hand; a manual run
only uploads the packages as workflow artifacts. Signing jobs run in the `release` environment, which holds the secrets
`MACOS_CERTIFICATE_P12` (base64), `MACOS_CERTIFICATE_PASSWORD`, `APPLE_API_KEY_P8` (base64), `APPLE_API_KEY_ID`,
`APPLE_API_ISSUER_ID`, `UPDATE_SIGNING_KEY` (PEM) and `UPDATE_SIGNING_KEY_PASSPHRASE`.

## Documentation

- [CLAUDE.md](CLAUDE.md): decisions, working rules and open points
- [docs/architecture.md](docs/architecture.md): solution structure and critical subsystems
- [docs/worklog.md](docs/worklog.md): history of the work, with defects and verifications

## License

[GPL-3.0-only](LICENSE). The bundled autocorrect lists are under MPL 2.0 (see their `NOTICE`).
