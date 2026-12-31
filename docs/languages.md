# Interface languages

How PulseOffice knows its languages, and the steps to add one.

## Where things live

| What | Where |
|---|---|
| The language table: tag, native and English name, default region, script, direction, plural rule, aliases, fallback, installer language | `src/PulseOffice.Foundation/Languages/languages.json`, read through `ILanguageTable` |
| Interface texts, one file per language | `src/PulseOffice.Localization/Resources/<tag>.json` (gzip-compressed into the assembly by the build) |
| Function names, one `CANONICAL\|LOCAL` line each | `src/PulseOffice.Sheets.Engine/Localization/FunctionNames/<tag>.txt` |
| Function descriptions and argument names | `src/PulseOffice.Sheets.Engine/Evaluation/Functions/FunctionDescriptions/<tag>.txt`, `.../FunctionArgumentNames/<tag>.txt` |
| TRUE and FALSE, error constants, "General", colours, date letters and day-month formats | `src/PulseOffice.Sheets/Formatting/Vocabulary/<tag>.json` |
| Interface fonts per script and system | `src/PulseOffice.UI.Controls/Fonts/InterfaceFonts.json` |
| Quotation marks and apostrophes | `src/PulseOffice.Text.Spelling/Data/quotation-marks.json` |
| Corrections to the long date of the culture data | `src/PulseOffice.Foundation/Languages/date-patterns.json` |
| Word lists of Thai, Lao, Khmer and Burmese for line breaking | `src/PulseOffice.Foundation/Text/WordBreaks/` |
| Document templates | `src/PulseOffice.Shell/Templates/<tag>/` |
| Installer sentences | `packaging/installer-texts.json` |

Only the catalog is required. A language is offered (settings, first start, installer, macOS bundle) as soon as its
catalog exists; every other file is optional and falls back to English, entry by entry. Tags are BCP 47, with the region
or the script only where it separates two languages of the table (`pt-BR`, `pt-PT`, `zh-Hans`, `zh-Hant`, `sr-Cyrl`, `sr-Latn`).

Rules that need no file:

- **Formula punctuation** follows the decimal separator of the language's region: decimal comma, `;` between arguments;
  decimal point, `,` between arguments. The sheet separator is `!` in every language; a typed dot is read too, and files keep the dot.
- **Numbers and dates** in cells, fields and the interface always use Latin digits, a plain `-`, `.` or `,` as decimal
  separator and the Gregorian calendar (`IPlainCultures`), whatever the system's data say. Files stay invariant.
  Where numbers are grouped 12,34,567 so are currencies, and in India the short date writes the day first (corrects Odia).
- **Grouping on entry**: `IDigitGrouping` accepts 1,234,567 everywhere and 12,34,567 too where the culture or the region (India) writes it.
- **Same word, other case**: `IWordMatching.For(tag)` compares the words of the vocabulary files (function names, TRUE and FALSE, errors,
  "General") in the typed text. In a language with a dotted capital İ (Turkish, Azerbaijani) i, İ, ı and I count as one letter;
  In Greek accents and the final sigma do not count. `WordTable` first tries the exact word and never guesses between two words that differ only there. Never compare
  such words with `OrdinalIgnoreCase` alone. Names of sheets and tables keep the ordinal comparison, the same in every language.
- **Capitals**: headings go through `HeadingCase` (product names, names with a capital inside and its short list of Latin names keep
  the Latin I; the Armenian ligature և becomes ԵՎ, or Եվ at the start of a sentence; Georgian stays in Mkhedruli), text of a document through
  `IDocumentCapitals` with the culture of its language (`ILanguageCultures`), never of the interface and never with a plain `ToUpper` or `ToTitleCase`:
  Georgian takes its capital letters only where the user asks for all capitals.
- **Capitals that are two letters**: the formats "all capitals" and "small capitals" draw և as ԵՎ and ß as SS (`ICapitalLigatures`) while the document keeps one character; anything that turns a
  position of the drawn text into one of the document goes through `LineOffsets` (Folio) or `TypesetLine.ContentOf` and `PositionOf` (Deck, shapes).
- **Quotation marks**: `IQuotationMarks` gives the pair of the language of the text (CLDR, corrected where the established use differs: Spanish, Danish, Dutch,
  Croatian, Faroese, Arabic, Central Kurdish). A quotation closes with the pair it was opened with. `elided` lists the words that begin with an
  apostrophe ('s, 'n, 'tis), `spaced` asks for a narrow no-break space inside, `insideWords` keeps the marks of Hebrew acronyms. A language of the table
  without its line fails a test. Straight quotes in a search also find the typographic ones.
- **Dates in words**: `ILanguageDatePatterns` gives day, month and year in the order and with the particles of the language, from the culture data and the
  corrections file. Never write "d MMMM yyyy" as a default; a pattern stored in a document stays as it is.
- **Language tags in files** keep language, script, region and variants; OpenDocument goes through `IOdfLanguageAttributes`. A dictionary serves only the
  script it is written in.
- **Lines without spaces**: `IUnspacedWords` finds the words of Thai, Lao, Khmer and Burmese, `ISyllableClusters` says where a line may be cut at need.
- **Searches** fold with `ISearchFolding`: no marks, and letters that do not decompose count as their plain one (ı, ł, đ, ø, ß, æ...).
- **Percent**: a culture that writes it before the number also reads it there (`IPercentNotation`); `%50` gets the format `%0`
  and the percent commands give `%0.00` (`IPercentFormatCodes`). NUMBERVALUE reads the sign on both sides in every language.
- **Units**: number fields show `unit.mm`, `unit.cm`, `unit.pt`, `unit.in`, `unit.px`, `unit.s` and `unit.ms` of the catalog and read the local and the
  Latin form (`IMeasureUnits.Caption`, `TypedMeasure`). Code names a unit by its Latin symbol only. A label ending with a unit in brackets gives it to its field:
  write there the same form as in `unit.*`.
- **Sheet and defined names** may hold combining marks and joiners without quotes (`NameLetters`); files keep the quotes around such sheet names
  (`SheetReferenceText.Displayed` for what is shown, `Stored` for what is kept).
- **System language**: the most specific tag wins (`zh-TW` is `zh-Hant`, `sr-RS` is `sr-Cyrl`), then the `fallback` of
  the table, then English. A tag in another script (`az-Cyrl`) does not match.

## Plurals

`ITextCatalog.Format(key, ...)` chooses the CLDR form of the counted argument. The base key is the form `other`; the
others sit beside it: `key.zero`, `key.one`, `key.two`, `key.few`, `key.many`. The number after the form is the argument
counted when it is not the first: `key.few1` counts `{1}`. A missing form falls back to the base key of the same language,
never to English. A form may leave the number out only when it names one number ("a day"); it then serves only that number.
Code never chooses between a singular and a plural itself and passes counts as numbers, not as formatted text
(`{0:N0}` formats them). `tools/translations/counted-texts.json` lists the texts whose count is never one in
English, so that they have no `.one`, but which other languages must inflect.

No plain key may end in `.zero`, `.one`, `.two`, `.few` or `.many`: the validation reports it.

## Right-to-left languages

`direction` in the language table is the only switch. `IInterfaceDirection` publishes it as the resource
`PulseFlowDirection`; the theme sets it on every window and popup, the rest inherits it, and a language change applies at once.

- **Mirrored**: menus, ribbon, tabs, side panel, dialogs, status bar, lists, trees, menu drawer, notifications, palette, start
  page. The caption buttons and the system's own insets stay on their platform's side.
- **Not mirrored**: page, slide, sheet grid (it follows the sheet's own right-to-left property), rulers, previews, thumbnails,
  charts, colour fields, media controls. A control that draws a picture derives from `PictureSurface` or
  `ThemedPictureSurface`; a container that must stay as it is calls `KeepsLeftToRight()`.
- **Formulas, references, page ranges, paths, addresses, shortcuts, numbers in fields, code**: the field or label calls `HoldsCode()`. An example of them inside a
  translated text stands between U+2066 and U+2069.
- **Text put into a sentence** is isolated by `ITextCatalog.Format` (string arguments only). `FormatPlain` leaves the isolation
  marks out: use it for text that goes into a document, a file name or a script. `Isolated` is for a text shown alone.
- **Icons** are upright unless their key is in `MirroredIcons` (undo, redo, next, previous, indents, lists, navigators).
- **A control that draws itself and mirrors** writes text with `DrawLabel` and pictures under `PushUpright`; positions in the window
  come from `AreaIn(window)`, not from `TranslatePoint(default, ...)`, which gives the right corner of a mirrored control.
- An asymmetric margin belongs to the parent's direction: on an element kept left to right inside a mirrored one it lands on
  the other side.
- **Keys**: Left and Right follow what is seen (`IInterfaceArrowKeys`), so controls handle them as in a left-to-right interface.
- **Sheets**: a new workbook or sheet (command, chart sheet, pivot, solver report, macro) starts right to left; opened files, templates and
  copies keep their own direction. In a right-to-left sheet Left and Right mean the side that is seen, General puts numbers and right-to-left text
  at the right; borders, icons and data bars follow the columns; the arrow keys follow what is seen.
- **New documents** start with right-to-left paragraphs (Folio's base style, Deck's placeholders and text boxes), and so do a Deck
  master added later (`INewMasters`) and the text typed into an empty shape of Ledger and Deck. Date and slide number swap sides
  only in a master created that way.
- **Text layout**: `DirectedTextFormatter` stands before Avalonia's formatter in every control (`WithDirectedText` on the app builder).
  Avalonia counts the end of a paragraph as a Latin letter, which put a final mark on the wrong side of a Latin word, and lets
  the space at the end of a full wrapped line push its first letter out. Its isolates also leave a mark at their edge in
  the outer direction, so `Isolated` adds a directional mark inside.
- **Text drawn by hand** takes its direction from `ReadingDirection.Of(text)` (first strong letter), never a fixed one unless it
  is a number or code.

`LeftToRightRuleTests` fails when a type outside its lists keeps the left-to-right direction or draws itself without saying
how it behaves. To look for defects before a translation exists, run the density sweep with
`PULSEOFFICE_DENSITY_DIRECTION=rtl`; to look at the app, make a throwaway catalog with `tools/translations`.

## Adding a language

1. The language must be in `languages.json`. If not, add its line; the plural rule must be one of `pluralRules`, written as in
   CLDR.
2. Export the texts, in numbered batches (identical English texts appear once, with every key that uses them):
   `python3 tools/translations/translations.py export <tag> <folder>/batches [--size 150]`
3. For each `<folder>/batches/NNN.json` write `<folder>/answers/NNN.json`, one JSON object from id to translation:

   ```json
   {
     "001-001": "Plain translation",
     "001-002": { "one": "{0} plik", "few": "{0} pliki", "many": "{0} plików", "other": "{0} pliku" },
     "001-003": { "text": "Usual translation", "except": { "some.key": "Translation for that key only" } }
   }
   ```

   Entries with `forms` need every form listed; the header `forms` shows which numbers each form covers. `except` is for
   an English word used with two meanings; its values can hold plural forms too. The `keys` say where a text appears:
   `command.*.title` is a command, `history.*` a step in the undo list, `*.tooltip` a hint, `*.keywords` words the search accepts
   (synonyms, comma-separated), `api.*` the macro reference.
4. Keep the placeholders exactly (`{0}`, `{1:N0}`), line breaks, the final `…` or `:`, the final key of shortcuts
   (`Ctrl+K`; the modifier takes its local name) and markers such as `&P`, `#`, `*bold*`. Never translate product names, function
   names, code or file formats.
5. Build the catalog: `python3 tools/translations/translations.py import <tag> <folder>/batches <folder>/answers`. Nothing is
   written while an answer is missing or malformed; then the validation runs by itself.
6. Fix every error of `python3 tools/translations/translations.py validate <tag>` and read the warnings (length, letters of another
   script). A text that is rightly the same as in English goes under the tag in `tools/translations/same-texts.json`.
7. Add the optional files where the established suites have localized names: function names, vocabulary, templates, the
   installer sentence. The `installer` name in the language table must be one NSIS ships (`InstallerLanguagesTests`): an unknown one stops the build of the
   Windows package, as Swahili did.
8. Run `tools/run-tests.py --classes Localization.Tests InterfaceLanguageConvention` and the density sweep in the language
   (`PULSEOFFICE_DENSITY_LANGUAGE=<tag>`; a right-to-left language is mirrored by itself), then look at the ribbon, the settings and a few dialogs.

After English texts were added, `export <tag> <folder> --missing` writes only what the catalog lacks.

## Vocabulary file

All fields are optional:

```json
{
  "true": "VERO", "false": "FALSO", "general": "Standard",
  "errors": { "null": "#NULLO!", "divideByZero": "#DIV/0!", "value": "#VALORE!", "reference": "#RIF!", "name": "#NOME?",
              "number": "#NUM!", "notAvailable": "#N/D", "spill": "#ESPANDI!", "calc": "#CALC!" },
  "colors": { "BLACK": "NERO", "RED": "ROSSO" }, "colorAliases": { "GRUEN": "GREEN" },
  "dateLetters": { "day": "g", "month": "m", "year": "a", "hour": "h", "minute": "m", "second": "s" },
  "dayMonth": "dd-mmm", "dayMonthYear": "dd-mmm-yyyy"
}
```
