# Macro API reference

Generated from `ScriptApiCatalog` by `MacroApiReference`; `ScriptApiCatalogTests` fails when this file and the catalog differ. Rerun the test with `PULSEOFFICE_WRITE_MACRO_API=1` to rewrite it. Every member is available to JavaScript and Python macros with the same name and arguments, and to the MCP agent as a generated tool.

Markers: **reads** (no change to the document), **destructive** (asks for confirmation from the agent), **outside history** (not an undo step). Diagnostic members are inspection readers that may return large JSON; they are listed in their own section of each family.

## Shared (every module)

### `app` (Application)

The application: log, status bar and clipboard. The same in every module of the suite.

- `Name: string`: The name of the suite.
  - Example: `app.Name`

- `Module: string`: The module the script runs in.
  - Example: `app.Module`

- `Version: string`: The application version.
  - Example: `app.Version`

- `Language: string`: The interface language, as two letters.
  - Example: `app.Language`

- `Log(message): void`: Writes into the editor's output pane.
  - `message`: Any value: it is rendered as text
  - Example: `app.Log(message)`

- `Status(message): void`: Shows a message in the status bar.
  - `message`: Any value: it is rendered as text
  - Example: `app.Status(message)`

- `HasClipboard: boolean`: Whether the internal clipboard holds anything.
  - Example: `app.HasClipboard`

- `Copy(): void`: Copies the selection to the clipboard.
  - Example: `app.Copy()`

- `Cut(): void`: Cuts the selection.
  - Example: `app.Cut()`

- `Paste(): void`: Pastes everything: values, formulas and formats.
  - Example: `app.Paste()`

- `PasteValues(): void`: Pastes the values only.
  - Example: `app.PasteValues()`

- `Run(command): boolean`: Runs an application command by identifier; returns true if it ran.
  - `command`: Command identifier, for example "deck.slide.add".
  - Example: `app.Run(command)`

### `files` (Files)

Text files in the macro folder. Works only if you granted the macro file writing from the editor.

- `Folder: string`: The path of the macro folder.
  - Example: `files.Folder`

- `WriteText(name, text): string`: Writes (or replaces) a text file in the macro folder and returns its path.
  - `name`: File name, sub-folders allowed, inside the macro folder (e.g. report/totals.csv)
  - `text`: The text to write
  - Example: `files.WriteText(name, text)`

- `AppendText(name, text): string`: Appends text to a file in the macro folder, creating it if missing.
  - `name`: File name, sub-folders allowed, inside the macro folder (e.g. report/totals.csv)
  - `text`: The text to write
  - Example: `files.AppendText(name, text)`

- `Exists(name): boolean`: True if the file exists in the macro folder.
  - `name`: File name, sub-folders allowed, inside the macro folder (e.g. report/totals.csv)
  - Example: `files.Exists(name)`

## Ledger

### `doc` (Document)

The open document: sheets, properties, defined names and history.

- `Name: string`: The document's file name, empty if it has not been saved yet.
  - Example: `doc.Name`

- `Path: string`: The file path, empty when it has never been saved.
  - Example: `doc.Path`

- `IsModified: boolean`: Whether there are unsaved changes.
  - Example: `doc.IsModified`

- `SheetCount: number`: How many sheets the document holds.
  - Example: `doc.SheetCount`

- `SheetNames: string[]`: The sheet names, in the order they appear.
  - Example: `doc.SheetNames`

- `ActiveSheet: string`: The name of the active sheet.
  - Example: `doc.ActiveSheet`

- `Title: string`: The title among the document properties.
  - Example: `doc.Title`

- `Author: string`: The author among the document properties.
  - Example: `doc.Author`

- `Subject: string`: The subject among the document properties.
  - Example: `doc.Subject`

- `Keywords: string`: The keywords, separated by commas.
  - Example: `doc.Keywords`

- `AddSheet(name): boolean`: Adds a sheet; false when the name is taken.
  - `name`: The name
  - Example: `doc.AddSheet(name)`

- `RemoveSheet(name): boolean` (destructive): Deletes a sheet; the last one cannot be deleted.
  - `name`: The name
  - Example: `doc.RemoveSheet(name)`

- `RenameSheet(name, newName): boolean`: Renames a sheet; false when the new name is taken.
  - `name`: The name
  - `newName`: The new name
  - Example: `doc.RenameSheet(name, newName)`

- `Activate(name): boolean`: Makes the named sheet the active one.
  - `name`: The name
  - Example: `doc.Activate(name)`

- `Undo(): boolean`: Undoes the last operation.
  - Example: `doc.Undo()`

- `Redo(): boolean`: Redoes the undone operation.
  - Example: `doc.Redo()`

- `Recalculate(): void`: Recalculates the whole document.
  - Example: `doc.Recalculate()`

- `Names: string[]`: The names defined in the document.
  - Example: `doc.Names`

- `DefineName(name, reference): boolean`: Defines a name for a range or an expression.
  - `name`: The name
  - `reference`: The reference
  - Example: `doc.DefineName(name, reference)`

- `MacroCount: number`: How many macros the document keeps.
  - Example: `doc.MacroCount`

### `sheet` (Sheet)

The active sheet: cells, formats, structure, data and objects.

- `Name: string`: The name of the active sheet.
  - Example: `sheet.Name`

- `Index: number`: The sheet's position, counted from zero.
  - Example: `sheet.Index`

- `Selection: string`: The range currently selected.
  - Example: `sheet.Selection`

- `UsedRange: string`: The range enclosing everything written so far.
  - Example: `sheet.UsedRange`

- `ObjectCount: number`: How many objects — charts, shapes, images — sit on the sheet.
  - Example: `sheet.ObjectCount`

- `Read(reference): string`: A cell's content as text, exactly as it is shown.
  - `reference`: A cell reference, for example B2
  - Example: `sheet.Read(reference)`

- `Number(reference): number`: A cell's numeric value; NaN when it holds no number.
  - `reference`: A cell reference, for example B2
  - Example: `sheet.Number(reference)`

- `Formula(reference): string`: The cell's formula, or nothing when the cell holds a plain value.
  - `reference`: A cell reference, for example B2
  - Example: `sheet.Formula(reference)`

- `IsEmpty(reference): boolean`: Whether the cell holds neither value nor formula.
  - `reference`: A cell reference, for example B2
  - Example: `sheet.IsEmpty(reference)`

- `Write(reference, value): void`: Writes into the cell through the calculation engine: dependent cells follow and the change enters the history.
  - `reference`: A cell reference, for example B2
  - `value`: Number, text or boolean; text starting with = becomes a formula
  - Example: `sheet.Write(reference, value)`

- `SetFormula(reference, formula): void`: Writes a formula, adding the equals sign when missing.
  - `reference`: A cell reference, for example B2
  - `formula`: The formula, with or without the leading equals sign
  - Example: `sheet.SetFormula(reference, formula)`

- `FormulaLocal(reference): string`: The cell's formula written as the interface language shows it (function names and separators), or nothing for a plain value.
  - `reference`: A cell reference, for example B2
  - Example: `sheet.FormulaLocal(reference)`

- `SetFormulaLocal(reference, formula): void`: Writes a formula typed in the interface language, with its function names and separators.
  - `reference`: A cell reference, for example B2
  - `formula`: The formula, with or without the leading equals sign
  - Example: `sheet.SetFormulaLocal(reference, formula)`

- `Range(reference): string[][]`: Reads a range as an array of text rows, each cell as it is shown (like Read).
  - `reference`: A range reference, for example A1:C10
  - Example: `sheet.Range(reference)`

- `Numbers(reference): number[][]`: Reads a range as an array of numbers; NaN where there is none.
  - `reference`: A range reference, for example A1:C10
  - Example: `sheet.Numbers(reference)`

- `WriteRange(reference, values): void`: Writes an array of values starting at the range's corner.
  - `reference`: A range reference, for example A1:C10
  - `values`: An array of rows, each holding the column values
  - Example: `sheet.WriteRange(reference, values)`

- `Clear(reference): void` (destructive): Empties the cells of the range.
  - `reference`: A range reference, for example A1:C10
  - Example: `sheet.Clear(reference)`

- `Select(reference): void`: Moves the selection onto the given range.
  - `reference`: A range reference, for example A1:C10
  - Example: `sheet.Select(reference)`

- `Recalculate(): void`: Recalculates the document.
  - Example: `sheet.Recalculate()`

- `Log(message): void`: Writes a message into the output pane.
  - `message`: Any value: it is rendered as text
  - Example: `sheet.Log(message)`

- `Bold(reference, on): void`: Switches bold on or off over the range.
  - `reference`: A range reference, for example A1:C10
  - `on`: True to switch on, false to switch off
  - Example: `sheet.Bold(reference, on)`

- `Italic(reference, on): void`: Switches italic on or off.
  - `reference`: A range reference, for example A1:C10
  - `on`: True to switch on, false to switch off
  - Example: `sheet.Italic(reference, on)`

- `Underline(reference, on): void`: Switches the underline on or off.
  - `reference`: A range reference, for example A1:C10
  - `on`: True to switch on, false to switch off
  - Example: `sheet.Underline(reference, on)`

- `FontSize(reference, points): void`: Changes the font size.
  - `reference`: A range reference, for example A1:C10
  - `points`: Font size in points
  - Example: `sheet.FontSize(reference, points)`

- `FontName(reference, family): void`: Changes the font.
  - `reference`: A range reference, for example A1:C10
  - `family`: Font name, for example Helvetica
  - Example: `sheet.FontName(reference, family)`

- `Color(reference, hex): void`: Changes the text colour.
  - `reference`: A range reference, for example A1:C10
  - `hex`: Colour in hexadecimal, for example #16A34A
  - Example: `sheet.Color(reference, hex)`

- `Background(reference, hex): void`: Changes the background; without a colour it removes it.
  - `reference`: A range reference, for example A1:C10
  - `hex`: Colour in hexadecimal, for example #16A34A
  - Example: `sheet.Background(reference, hex)`

- `Align(reference, alignment): void`: Changes the horizontal alignment.
  - `reference`: A range reference, for example A1:C10
  - `alignment`: left, center, right or justify
  - Example: `sheet.Align(reference, alignment)`

- `NumberFormat(reference, formatId): void`: Applies a number format.
  - `reference`: A range reference, for example A1:C10
  - `formatId`: Format number: 0 general, 2 two decimals, 14 date, 9 percentage
  - Example: `sheet.NumberFormat(reference, formatId)`

- `Wrap(reference, on): void`: Wraps the text inside the cell.
  - `reference`: A range reference, for example A1:C10
  - `on`: True to switch on, false to switch off
  - Example: `sheet.Wrap(reference, on)`

- `StyleName(reference, name): void`: Applies a cell style of the document.
  - `reference`: A range reference, for example A1:C10
  - `name`: The name of a cell style of the document
  - Example: `sheet.StyleName(reference, name)`

- `InsertRows(row, count): void`: Inserts rows, rewriting the formulas that cross them.
  - `row`: Row number, starting at 1
  - `count`: How many rows or columns
  - Example: `sheet.InsertRows(row, count)`

- `DeleteRows(row, count): void` (destructive): Deletes rows, rewriting the formulas that cross them.
  - `row`: Row number, starting at 1
  - `count`: How many rows or columns
  - Example: `sheet.DeleteRows(row, count)`

- `InsertColumns(column, count): void`: Inserts columns, rewriting the formulas.
  - `column`: Column number, starting at 1
  - `count`: How many rows or columns
  - Example: `sheet.InsertColumns(column, count)`

- `DeleteColumns(column, count): void` (destructive): Deletes columns, rewriting the formulas.
  - `column`: Column number, starting at 1
  - `count`: How many rows or columns
  - Example: `sheet.DeleteColumns(column, count)`

- `RowHeight(row, millimetres): void`: Sets a row's height.
  - `row`: Row number, starting at 1
  - `millimetres`: A measure in millimetres
  - Example: `sheet.RowHeight(row, millimetres)`

- `ColumnWidth(column, millimetres): void`: Sets a column's width.
  - `column`: Column number, starting at 1
  - `millimetres`: A measure in millimetres
  - Example: `sheet.ColumnWidth(column, millimetres)`

- `HideRows(row, count): void`: Hides rows, keeping their height.
  - `row`: Row number, starting at 1
  - `count`: How many rows or columns
  - Example: `sheet.HideRows(row, count)`

- `ShowRows(row, count): void`: Shows hidden rows again.
  - `row`: Row number, starting at 1
  - `count`: How many rows or columns
  - Example: `sheet.ShowRows(row, count)`

- `Freeze(rows, columns): void`: Freezes the first rows and columns; it is view state, like the Freeze Panes command, so it works on a read-only workbook and adds no undo step.
  - `rows`: How many rows stay frozen
  - `columns`: How many columns stay frozen
  - Example: `sheet.Freeze(rows, columns)`

- `Merge(reference): boolean`: Merges the cells of the range and centres the content.
  - `reference`: A range reference, for example A1:C10
  - Example: `sheet.Merge(reference)`

- `Unmerge(reference): boolean`: Splits the merged cells of the range.
  - `reference`: A range reference, for example A1:C10
  - Example: `sheet.Unmerge(reference)`

- `Sort(reference, column, ascending, hasHeader): void`: Sorts by moving whole rows and translating the formulas.
  - `reference`: A range reference, for example A1:C10
  - `column`: The column to sort on, counted from 1 inside the range
  - `ascending`: True for ascending order
  - `hasHeader`: True when the first row is a header
  - Example: `sheet.Sort(reference, column, ascending, hasHeader)`

- `DistinctValues(reference, column, hasHeader): string[]`: A column's distinct values, as the filter shows them.
  - `reference`: A range reference, for example A1:C10
  - `column`: The column to sort on, counted from 1 inside the range
  - `hasHeader`: True when the first row is a header
  - Example: `sheet.DistinctValues(reference, column, hasHeader)`

- `Find(text, inFormulas, matchCase): string[]`: The addresses of the cells holding the text, ignoring case unless matchCase is true.
  - `text`: The text to look for
  - `inFormulas`: True to search the formulas instead of the values
  - `matchCase`: True to tell capitals from lower case; false by default
  - Example: `sheet.Find(text, inFormulas, matchCase)`

- `Replace(text, replacement, matchCase): number` (destructive): Replaces the text in text cells, ignoring case unless matchCase is true, and says how many changed.
  - `text`: The text to look for
  - `replacement`: The text that takes its place
  - `matchCase`: True to tell capitals from lower case; false by default
  - Example: `sheet.Replace(text, replacement, matchCase)`

- `Comment(reference, text): void`: Writes a comment into the cell.
  - `reference`: A cell reference, for example B2
  - `text`: The comment; an empty string removes it
  - Example: `sheet.Comment(reference, text)`

- `AddChart(reference, kind, anchor): string`: Adds a chart anchored to a cell. A chart is a cross-app object: the same one will live in Folio and Deck.
  - `reference`: A range reference, for example A1:C10
  - `kind`: Chart type: Column, Bar, Line, Pie, Area, Scatter…
  - `anchor`: The cell the object stays anchored to
  - Example: `sheet.AddChart(reference, kind, anchor)`

- `AddShape(kind, anchor, widthMm, heightMm): string`: Adds a shape anchored to a cell. A shape is a cross-app object too.
  - `kind`: Shape type: Rectangle, Ellipse, Arrow, Star…
  - `anchor`: The cell the object stays anchored to
  - `widthMm`: A measure in millimetres
  - `heightMm`: A measure in millimetres
  - Example: `sheet.AddShape(kind, anchor, widthMm, heightMm)`

- `RemoveObject(id): boolean`: Removes the object with that identifier from the sheet.
  - `id`: The identifier returned by AddChart or AddShape
  - Example: `sheet.RemoveObject(id)`

### `pivot` (Pivot)

The document's pivot tables: create, refresh and remove them.

- `Names: string[]`: The names of the document's pivot tables.
  - Example: `pivot.Names`

- `Count: number`: How many pivot tables there are.
  - Example: `pivot.Count`

- `Create(name, sourceRange, destination, rowFields, columnFields, valueFields, aggregation): string`: Creates a pivot table, taking the field names from the range's header, and returns its identifier. Subtotals are computed from the data, not by adding the totals below.
  - `name`: The pivot table's name
  - `sourceRange`: A range reference, for example A1:C10
  - `destination`: The cell the object stays anchored to
  - `rowFields`: The source column names, as they appear in the header
  - `columnFields`: The source column names, as they appear in the header
  - `valueFields`: The source column names, as they appear in the header
  - `aggregation`: Sum, Count, Average, Max, Min, Median, DistinctCount…
  - Example: `pivot.Create(name, sourceRange, destination, rowFields, columnFields, valueFields, aggregation)`

- `Refresh(): number`: Recalculates every pivot table and says how many were refreshed.
  - Example: `pivot.Refresh()`

- `Remove(name): boolean`: Deletes a pivot table and clears the area it filled.
  - `name`: The pivot table's name
  - Example: `pivot.Remove(name)`

- `SetFieldArea(name, field, area, position): boolean`: Adds, moves or removes a field between rows, columns, values and filters, in one undo step.
  - `name`: The pivot table's name
  - `field`: A field of the pivot table: a source column header or a calculated field
  - `area`: Row, Column, Value, Filter, or Unused to remove the field
  - `position`: Position in the area, from 1; 0 puts it last
  - Example: `pivot.SetFieldArea(name, field, area, position)`

- `SetValueFunction(name, field, aggregation): boolean`: Changes how a value field is summarised: sum, count, average and the other functions.
  - `name`: The pivot table's name
  - `field`: A value field of the pivot table
  - `aggregation`: Sum, Count, Average, Max, Min, Median, DistinctCount…
  - Example: `pivot.SetValueFunction(name, field, aggregation)`

- `SetShowValuesAs(name, field, mode, baseField): boolean`: Shows a value field as a percentage, difference, running total, rank or index, with its base field when needed.
  - `name`: The pivot table's name
  - `field`: A value field of the pivot table
  - `mode`: Normal, PercentOfTotal, PercentOfRow, PercentOfColumn, DifferenceFrom, RunningTotal, RankAscending, Index…
  - `baseField`: The field the values are compared with; empty when the mode needs none
  - Example: `pivot.SetShowValuesAs(name, field, mode, baseField)`

- `AddCalculatedField(name, field, formula): boolean`: Adds a value field computed by a formula over the source fields.
  - `name`: The pivot table's name
  - `field`: The name of the new calculated field
  - `formula`: A formula over the source fields, such as =Amount*2
  - Example: `pivot.AddCalculatedField(name, field, formula)`

- `SetLayout(name, layout, repeatLabels): boolean`: Sets the report layout (compact, outline or tabular) and whether item labels repeat.
  - `name`: The pivot table's name
  - `layout`: Compact, Outline or Tabular
  - `repeatLabels`: True to repeat the item labels on every row
  - Example: `pivot.SetLayout(name, layout, repeatLabels)`

- `SetGrandTotals(name, rows, columns): boolean`: Shows or hides the grand totals of rows and columns.
  - `name`: The pivot table's name
  - `rows`: True to show the grand total of the rows
  - `columns`: True to show the grand total of the columns
  - Example: `pivot.SetGrandTotals(name, rows, columns)`

- `SetSubtotals(name, field, on): boolean`: Shows or hides the subtotals of a row or column field.
  - `name`: The pivot table's name
  - `field`: A row or column field of the pivot table
  - `on`: True to switch on, false to switch off
  - Example: `pivot.SetSubtotals(name, field, on)`

- `SortField(name, field, descending, byValueField): boolean`: Sorts a row or column field by its labels or by a value field, ascending or descending.
  - `name`: The pivot table's name
  - `field`: A row or column field of the pivot table
  - `descending`: True to sort from the highest to the lowest
  - `byValueField`: A value field to sort by; empty sorts by the labels
  - Example: `pivot.SortField(name, field, descending, byValueField)`

- `FilterField(name, field, hiddenItems): boolean`: Hides the listed items of a row, column or filter field.
  - `name`: The pivot table's name
  - `field`: A row, column or filter field of the pivot table
  - `hiddenItems`: The items to hide; an empty list shows them all
  - Example: `pivot.FilterField(name, field, hiddenItems)`

- `SetTopFilter(name, field, count, valueField, fromBottom): boolean`: Keeps only the top or bottom items of a field by a value field; a count of 0 removes the filter.
  - `name`: The pivot table's name
  - `field`: A row or column field of the pivot table
  - `count`: How many items to keep; 0 removes the filter
  - `valueField`: A value field of the pivot table
  - `fromBottom`: True to keep the lowest items instead of the highest
  - Example: `pivot.SetTopFilter(name, field, count, valueField, fromBottom)`

- `GroupItems(name, field, items): boolean`: Groups items of a row or column field under a new outer level.
  - `name`: The pivot table's name
  - `field`: A row or column field of the pivot table
  - `items`: The names of the items
  - Example: `pivot.GroupItems(name, field, items)`

- `UngroupItems(name, field, items): boolean`: Removes groups of a field, or all its date levels.
  - `name`: The pivot table's name
  - `field`: A row or column field of the pivot table
  - `items`: The names of the groups to remove; ignored for a date field
  - Example: `pivot.UngroupItems(name, field, items)`

- `GroupDates(name, field, dateLevels): boolean`: Groups a date field by one or more levels, each a field of its own; an empty list ungroups it.
  - `name`: The pivot table's name
  - `field`: A row or column field of the pivot table
  - `dateLevels`: Years, Quarters, Months, Days, Hours, Minutes or Seconds
  - Example: `pivot.GroupDates(name, field, dateLevels)`

- `SetItemsExpanded(name, field, items, on): boolean`: Shows or hides the inner levels of items of a field.
  - `name`: The pivot table's name
  - `field`: A row or column field of the pivot table
  - `items`: The names of the items
  - `on`: True to switch on, false to switch off
  - Example: `pivot.SetItemsExpanded(name, field, items, on)`

- `RefreshPivot(name): boolean`: Recomputes one pivot table from its source.
  - `name`: The pivot table's name
  - Example: `pivot.RefreshPivot(name)`

#### Diagnostic

- `Describe(name): json` (reads): A pivot table as JSON: source, row, column, page and data fields, functions, layout, filters, grouping and totals.
  - `name`: The pivot table's name
  - Example: `pivot.Describe(name)`

### `slicers` (Slicers)

Slicers and timelines: buttons on the sheet that filter pivot tables and tables.

- `Names: string[]`: The names of the slicers and timelines of the workbook.
  - Example: `slicers.Names`

- `Add(source, field, anchor): string`: Adds a slicer for a field of a pivot table or table on the current sheet and returns its name.
  - `source`: The name of a pivot table or of a table
  - `field`: A field of the pivot table: a source column header or a calculated field
  - `anchor`: The cell the object stays anchored to
  - Example: `slicers.Add(source, field, anchor)`

- `AddTimeline(source, field, anchor): string`: Adds a timeline for a date field of a pivot table on the current sheet and returns its name.
  - `source`: The name of a pivot table or of a table
  - `field`: A field of the pivot table: a source column header or a calculated field
  - `anchor`: The cell the object stays anchored to
  - Example: `slicers.AddTimeline(source, field, anchor)`

- `Select(name, items): boolean`: Shows only these items of a slicer; an empty list shows all of them.
  - `name`: The name of the slicer or timeline
  - `items`: The items to show; none shows all of them
  - Example: `slicers.Select(name, items)`

- `SelectPeriod(name, first, last): boolean`: Shows only the days from the first to the last in a timeline.
  - `name`: The name of the slicer or timeline
  - `first`: A date written as 2024-12-31
  - `last`: A date written as 2024-12-31
  - Example: `slicers.SelectPeriod(name, first, last)`

- `Clear(name): boolean`: Removes the filter of a slicer or timeline.
  - `name`: The name of the slicer or timeline
  - Example: `slicers.Clear(name)`

- `Connect(name, pivots): boolean`: Sets which pivot tables a slicer or timeline filters.
  - `name`: The name of the slicer or timeline
  - `pivots`: The names of the pivot tables
  - Example: `slicers.Connect(name, pivots)`

- `SetCaption(name, caption): boolean`: Sets the caption of a slicer or timeline; an empty one hides it.
  - `name`: The name of the slicer or timeline
  - `caption`: The caption; empty hides it
  - Example: `slicers.SetCaption(name, caption)`

- `SetStyle(name, style): boolean`: Sets the style of a slicer or timeline by its name.
  - `name`: The name of the slicer or timeline
  - `style`: SlicerStyleLight1 to 6 or SlicerStyleDark1 to 6; TimeSlicerStyle… for timelines
  - Example: `slicers.SetStyle(name, style)`

- `SetColumns(name, columns): boolean`: Sets how many columns of buttons a slicer has.
  - `name`: The name of the slicer or timeline
  - `columns`: From 1 to 20
  - Example: `slicers.SetColumns(name, columns)`

- `SetLevel(name, level): boolean`: Sets the time level of a timeline.
  - `name`: The name of the slicer or timeline
  - `level`: Years, Quarters, Months or Days
  - Example: `slicers.SetLevel(name, level)`

#### Diagnostic

- `Describe(name): json` (reads): The field, connections, look and items of a slicer or timeline.
  - `name`: The name of the slicer or timeline
  - Example: `slicers.Describe(name)`

### `page` (Print)

Page and printing of the active sheet: paper, orientation, margins, headers, print area and PDF export.

- `Papers: string[]`: The available paper sizes.
  - Example: `page.Papers`

- `Paper: string`: The paper size, for example A4.
  - Example: `page.Paper`

- `Orientation: string`: Portrait or Landscape.
  - Example: `page.Orientation`

- `Margins(millimetres): void`: Sets the four margins to the same measure.
  - `millimetres`: A measure in millimetres
  - Example: `page.Margins(millimetres)`

- `Header(left, centre, right): void`: The page header, in three parts.
  - `left`: Left text; &P is the page number, &N the total, &D the date, &F the file name
  - `centre`: Centre text
  - `right`: Right text
  - Example: `page.Header(left, centre, right)`

- `Footer(left, centre, right): void`: The page footer, in three parts.
  - `left`: Left text; &P is the page number, &N the total, &D the date, &F the file name
  - `centre`: Centre text
  - `right`: Right text
  - Example: `page.Footer(left, centre, right)`

- `FirstHeader(left, centre, right): void`: The first page header, in three parts; turns on a different first page.
  - `left`: Left text; &P is the page number, &N the total, &D the date, &F the file name
  - `centre`: Centre text
  - `right`: Right text
  - Example: `page.FirstHeader(left, centre, right)`

- `FirstFooter(left, centre, right): void`: The first page footer, in three parts; turns on a different first page.
  - `left`: Left text; &P is the page number, &N the total, &D the date, &F the file name
  - `centre`: Centre text
  - `right`: Right text
  - Example: `page.FirstFooter(left, centre, right)`

- `EvenHeader(left, centre, right): void`: The even page header, in three parts; turns on different odd and even pages.
  - `left`: Left text; &P is the page number, &N the total, &D the date, &F the file name
  - `centre`: Centre text
  - `right`: Right text
  - Example: `page.EvenHeader(left, centre, right)`

- `EvenFooter(left, centre, right): void`: The even page footer, in three parts; turns on different odd and even pages.
  - `left`: Left text; &P is the page number, &N the total, &D the date, &F the file name
  - `centre`: Centre text
  - `right`: Right text
  - Example: `page.EvenFooter(left, centre, right)`

- `DifferentFirstPage: boolean`: Whether the first page has its own header and footer.
  - Example: `page.DifferentFirstPage`

- `DifferentOddEven: boolean`: Whether even pages have their own header and footer.
  - Example: `page.DifferentOddEven`

- `FirstPageNumber: number`: The number of the sheet's first page; 0 for automatic numbering.
  - Example: `page.FirstPageNumber`

- `GridLines: boolean`: Whether to print the grid lines.
  - Example: `page.GridLines`

- `Headings: boolean`: Whether to print the row and column headings.
  - Example: `page.Headings`

- `PrintArea(reference): void`: Limits printing to a range; without a reference it removes the limit.
  - `reference`: A range reference, for example A1:C10
  - Example: `page.PrintArea(reference)`

- `RepeatRows(count): void`: Repeats the first rows at the top of every page.
  - `count`: How many rows repeat at the top of every page
  - Example: `page.RepeatRows(count)`

- `RepeatColumns(count): void`: Repeats the first columns at the left of every page.
  - `count`: How many columns repeat at the left of every page
  - Example: `page.RepeatColumns(count)`

- `PrintTitles(rows, columns): void`: Sets which rows repeat at the top and which columns repeat at the left of every page.
  - `rows`: Rows that repeat at the top, for example $1:$2; empty for none
  - `columns`: Columns that repeat at the left, for example $A:$B; empty for none
  - Example: `page.PrintTitles(rows, columns)`

- `PageCount: number`: How many pages would be printed right now.
  - Example: `page.PageCount`

- `Printers: string[]`: The printers the system knows about.
  - Example: `page.Printers`

- `ExportPdf(path): boolean`: Writes the PDF to the given path and says whether it worked.
  - `path`: Path of the PDF file to write
  - Example: `page.ExportPdf(path)`

#### Diagnostic

- `Describe(): json` (reads): The sheet's print setup as JSON: page style (paper, margins, headers and footers, scaling), print ranges, repeated rows and columns and manual page breaks (1-based).
  - Example: `page.Describe()`

### `rules` (Rules)

The conditional formatting of the active sheet. Rules do not change the cells: they change only how they look.

- `Count: number`: How many conditional rules the sheet has.
  - Example: `rules.Count`

- `AddCondition(reference, comparison, value, backgroundHex, colorHex, bold): boolean`: Adds a rule on the cell's value: background colour, text colour and bold.
  - `reference`: A range reference, for example A1:C10
  - `comparison`: >, >=, <, <=, =, !=, between, contains, notContains, beginsWith, endsWith, isBlank, isNotBlank, isError, isNotError, duplicate, unique, top, bottom, topPercent, bottomPercent, aboveAverage, belowAverage, aboveOrEqualAverage, belowOrEqualAverage, date
  - `value`: The value to compare with; for «between», two values separated by a semicolon; for top, bottom, topPercent and bottomPercent how many items or which percentage; for «date» the period: today, yesterday, tomorrow, last7Days, thisWeek, lastWeek, nextWeek, thisMonth, lastMonth, nextMonth, thisYear, lastYear, nextYear; for the average comparisons the number of standard deviations, 0 to 3 (empty means the average itself)
  - `backgroundHex`: Colour in hexadecimal, for example #16A34A
  - `colorHex`: Colour in hexadecimal, for example #16A34A
  - `bold`: True to switch on, false to switch off
  - Example: `rules.AddCondition(reference, comparison, value, backgroundHex, colorHex, bold)`

- `AddDataBar(reference, colorHex, negativeColorHex, gradient): boolean`: Adds data bars measured over the whole range of the rule, with an optional colour for negative values and a gradient or solid fill.
  - `reference`: A range reference, for example A1:C10
  - `colorHex`: Colour in hexadecimal, for example #16A34A
  - `negativeColorHex`: Colour in hexadecimal, for example #16A34A
  - `gradient`: True for a gradient bar, false for a solid fill
  - Example: `rules.AddDataBar(reference, colorHex, negativeColorHex, gradient)`

- `AddColorScale(reference, colors): boolean`: Adds a colour scale over the range.
  - `reference`: A range reference, for example A1:C10
  - `colors`: Two or three hexadecimal colours, from lowest to highest
  - Example: `rules.AddColorScale(reference, colors)`

- `AddFormula(reference, formula, backgroundHex): boolean`: Adds a rule driven by a formula.
  - `reference`: A range reference, for example A1:C10
  - `formula`: The formula that must be true for the rule to apply
  - `backgroundHex`: Colour in hexadecimal, for example #16A34A
  - Example: `rules.AddFormula(reference, formula, backgroundHex)`

- `Clear(reference): number` (destructive): Removes the rules touching the range, or all of them when none is given.
  - `reference`: A range reference, for example A1:C10
  - Example: `rules.Clear(reference)`

- `List(): json` (reads): Every conditional format of the sheet as JSON, with its 1-based index: kind (cell value, formula, colour scale, data bar, icon set, top/bottom, duplicates, text), ranges, priority, operands and formats.
  - Example: `rules.List()`

- `Remove(index): boolean`: Deletes one conditional format by its 1-based index in List().
  - `index`: 1-based position of the rule in List()
  - Example: `rules.Remove(index)`

#### Diagnostic

- `Describe(): string[]` (reads): The rules in readable form.
  - Example: `rules.Describe()`

### `validation` (Validation)

The data validation of the active sheet. Only the «Stop» alert really blocks writing: the other two warn and let the user decide.

- `Count: number`: How many validations the sheet has.
  - Example: `validation.Count`

- `AddList(reference, values, allowBlank, alert): boolean`: Allows only the values of a list, with the dropdown in the cell.
  - `reference`: A range reference, for example A1:C10
  - `values`: The allowed values
  - `allowBlank`: True when the cell may stay empty
  - `alert`: Stop, Warning or Information
  - Example: `validation.AddList(reference, values, allowBlank, alert)`

- `AddWholeNumber(reference, minimum, maximum, alert): boolean`: Allows only whole numbers between a minimum and a maximum.
  - `reference`: A range reference, for example A1:C10
  - `minimum`: The smallest allowed value
  - `maximum`: The largest allowed value
  - `alert`: Stop, Warning or Information
  - Example: `validation.AddWholeNumber(reference, minimum, maximum, alert)`

- `AddDecimal(reference, minimum, maximum, alert): boolean`: Allows only decimal numbers between a minimum and a maximum.
  - `reference`: A range reference, for example A1:C10
  - `minimum`: The smallest allowed value
  - `maximum`: The largest allowed value
  - `alert`: Stop, Warning or Information
  - Example: `validation.AddDecimal(reference, minimum, maximum, alert)`

- `AddTextLength(reference, minimum, maximum, alert): boolean`: Limits the length of the text.
  - `reference`: A range reference, for example A1:C10
  - `minimum`: The smallest allowed value
  - `maximum`: The largest allowed value
  - `alert`: Stop, Warning or Information
  - Example: `validation.AddTextLength(reference, minimum, maximum, alert)`

- `AddDate(reference, first, second, alert): boolean`: Allows only dates between two bounds.
  - `reference`: A range reference, for example A1:C10
  - `first`: The first date
  - `second`: The last date
  - `alert`: Stop, Warning or Information
  - Example: `validation.AddDate(reference, first, second, alert)`

- `AddFormula(reference, formula, alert): boolean`: Allows the value only when the formula is true.
  - `reference`: A range reference, for example A1:C10
  - `formula`: The formula that must be true for the rule to apply
  - `alert`: Stop, Warning or Information
  - Example: `validation.AddFormula(reference, formula, alert)`

- `Message(reference, title, message): boolean`: Adds the message shown when entering the cell.
  - `reference`: A range reference, for example A1:C10
  - `title`: Title of the message shown when entering the cell
  - `message`: Text of the help message
  - Example: `validation.Message(reference, title, message)`

- `Clear(reference): number` (destructive): Removes the validations touching the range, or all of them when none is given.
  - `reference`: A range reference, for example A1:C10
  - Example: `validation.Clear(reference)`

- `List(): json` (reads): Every validation of the sheet as JSON, with its 1-based index: range, type, operator, criteria, list values, input message and error alert.
  - Example: `validation.List()`

- `Remove(index): boolean`: Deletes one validation by its 1-based index in List().
  - `index`: 1-based position of the validation in List()
  - Example: `validation.Remove(index)`

#### Diagnostic

- `Describe(): string[]` (reads): The validations in readable form.
  - Example: `validation.Describe()`

### `filter` (Filter)

The autofilter of the active sheet. The model says which rows fail, the view hides them.

- `IsActive: boolean`: Whether the autofilter is on.
  - Example: `filter.IsActive`

- `Range: string`: The range the filter works on.
  - Example: `filter.Range`

- `HiddenRows: number`: How many rows fail the current filters.
  - Example: `filter.HiddenRows`

- `Activate(reference, hasHeader): boolean`: Switches the autofilter on over a range.
  - `reference`: A range reference, for example A1:C10
  - `hasHeader`: True when the first row is a header
  - Example: `filter.Activate(reference, hasHeader)`

- `Deactivate(): void`: Switches the filter off and shows every row again.
  - Example: `filter.Deactivate()`

- `ByValues(column, values): number`: Lets only the given values through in that column.
  - `column`: The filter column, counted from 1 inside the range
  - `values`: The allowed values
  - Example: `filter.ByValues(column, values)`

- `ByCondition(column, criteria): number`: Filters the column with a free condition.
  - `column`: The filter column, counted from 1 inside the range
  - `criteria`: A free condition, for example >100 or <>Nord
  - Example: `filter.ByCondition(column, criteria)`

- `ByConditions(column, criteria, secondCriteria, join): number`: Filters the column with two conditions joined by and or or.
  - `column`: The filter column, counted from 1 inside the range
  - `criteria`: A free condition, for example >100 or <>Nord
  - `secondCriteria`: The second condition, for example <500
  - `join`: How the two conditions combine: "and" or "or"
  - Example: `filter.ByConditions(column, criteria, secondCriteria, join)`

- `ClearColumn(column): number`: Removes the filter from a single column.
  - `column`: The filter column, counted from 1 inside the range
  - Example: `filter.ClearColumn(column)`

- `ClearAll(): void`: Removes every filter while leaving the autofilter on.
  - Example: `filter.ClearAll()`

- `Values(column): string[]`: The column's distinct values, as the filter menu shows them.
  - `column`: The filter column, counted from 1 inside the range
  - Example: `filter.Values(column)`

- `State(): json` (reads): The sheet's filters as JSON: autofilter range, column criteria and sort, advanced filter and the filters of its tables.
  - Example: `filter.State()`

### `scenarios` (Scenarios)

The scenarios of the active sheet: named snapshots of a group of cells.

- `Names: string[]`: The names of the sheet's scenarios.
  - Example: `scenarios.Names`

- `Count: number`: How many scenarios there are.
  - Example: `scenarios.Count`

- `Capture(name, reference, comment): boolean`: Records the range's current values under a name.
  - `name`: The scenario's name
  - `reference`: A range reference, for example A1:C10
  - `comment`: A comment on the scenario
  - Example: `scenarios.Capture(name, reference, comment)`

- `Apply(name): boolean`: Puts the scenario's values back into the sheet, through the calculation engine.
  - `name`: The scenario's name
  - Example: `scenarios.Apply(name)`

- `Remove(name): boolean`: Deletes a scenario.
  - `name`: The scenario's name
  - Example: `scenarios.Remove(name)`

- `RangeOf(name): string`: The range a scenario covers.
  - `name`: The scenario's name
  - Example: `scenarios.RangeOf(name)`

- `List(): json` (reads): Returns JSON: every scenario of the sheet with its comment, range and the number of cells and formulas it stores.
  - Example: `scenarios.List()`

- `Rename(name, newName): boolean`: Gives a scenario a new name.
  - `name`: The scenario's name
  - `newName`: The scenario's new name
  - Example: `scenarios.Rename(name, newName)`

- `SetComment(name, comment): boolean`: Changes or removes a scenario's comment.
  - `name`: The scenario's name
  - `comment`: A comment on the scenario
  - Example: `scenarios.SetComment(name, comment)`

- `SetCell(name, reference, value): boolean`: Changes the value or formula a scenario stores for one cell of its range, without touching the sheet.
  - `name`: The scenario's name
  - `reference`: A cell reference, for example B2
  - `value`: The value to store: a number, TRUE or FALSE, text, or a formula starting with =
  - Example: `scenarios.SetCell(name, reference, value)`

- `Update(name): boolean`: Records the current values of the scenario's range again, keeping its name and comment.
  - `name`: The scenario's name
  - Example: `scenarios.Update(name)`

- `Cells(name): json` (reads): Returns JSON: every cell a scenario stores, with its value and formula.
  - `name`: The scenario's name
  - Example: `scenarios.Cells(name)`

### `solver` (Solver)

The solver of the active sheet: a model saved with the sheet and its solution.

- `Model(): json` (reads): Returns JSON: objective, goal, variable cells, constraints, method and options, or null when the sheet has no model.
  - Example: `solver.Model()`

- `SetObjective(reference, goal, target): boolean`: Chooses the formula cell to optimise and what to reach.
  - `reference`: A cell reference, for example B2
  - `goal`: Maximum, Minimum or Value
  - `target`: The value to reach when the goal is Value
  - Example: `solver.SetObjective(reference, goal, target)`

- `SetVariables(references): boolean`: Chooses the cells the solver may change.
  - `references`: Cells or ranges separated by semicolons, for example A1:A3;C1
  - Example: `solver.SetVariables(references)`

- `AddConstraint(reference, relation, value): boolean`: Adds a condition on a cell or range.
  - `reference`: A range reference, for example A1:C10
  - `relation`: <=, =, >=, integer, binary or allDifferent
  - `value`: A number, a cell or a range of the same shape; empty for integer, binary and allDifferent
  - Example: `solver.AddConstraint(reference, relation, value)`

- `ClearConstraints(): number`: Removes every constraint and returns how many there were.
  - Example: `solver.ClearConstraints()`

- `SetMethod(method): boolean`: Chooses the solving method.
  - `method`: Nonlinear, Linear or Evolutionary
  - Example: `solver.SetMethod(method)`

- `SetOption(name, value): boolean`: Changes one option of the solver.
  - `name`: maximumSeconds, maximumIterations, precision, convergence, integerTolerance, nonNegative, automaticScaling, centralDerivatives, multiStart, populationSize, mutationRate, randomSeed or stallSeconds
  - `value`: The value of the option; 1 and 0 for yes and no
  - Example: `solver.SetOption(name, value)`

- `Solve(): string`: Solves the model, writes the values found when every constraint is satisfied, and returns JSON with status, objective and variables.
  - Example: `solver.Solve()`

- `Clear(): boolean`: Removes the model from the sheet.
  - Example: `solver.Clear()`

### `book` (Book)

The whole workbook: sheets, protection, calculation, names, tables, connections and macros. Readers return JSON text (JSON.parse in macros).

- `Names(): json` (reads): The defined names with their expression and scope, as JSON.
  - Example: `book.Names()`

- `Tables(): json` (reads): The tables (database ranges) as JSON: name, sheet index (0-based), range, header and totals rows, style, filters and sort.
  - Example: `book.Tables()`

- `Connections(): json` (reads): External data links, streams and query bindings per sheet, as JSON; credentials are never included.
  - Example: `book.Connections()`

- `RemoveName(name): boolean`: Deletes a defined name; formulas that use it show #NAME?.
  - `name`: The defined name
  - Example: `book.RemoveName(name)`

- `SetSheetHidden(name, hidden): boolean`: Hides or shows a sheet; the last visible sheet cannot be hidden.
  - `name`: The sheet's name
  - `hidden`: True to switch on, false to switch off
  - Example: `book.SetSheetHidden(name, hidden)`

- `SetTabColor(name, hex): boolean`: Sets or removes a sheet's tab colour.
  - `name`: The sheet's name
  - `hex`: Colour as #RRGGBB, or empty to remove it
  - Example: `book.SetTabColor(name, hex)`

- `DefineTable(name, reference, hasHeader): boolean`: Creates or redefines a table (database range) on the active sheet.
  - `name`: The table (database range) name
  - `reference`: A range reference, for example A1:C10
  - `hasHeader`: True when the first row is a header
  - Example: `book.DefineTable(name, reference, hasHeader)`

- `RemoveTable(name): boolean`: Deletes a table definition; the cells keep their content.
  - `name`: The table (database range) name
  - Example: `book.RemoveTable(name)`

#### Diagnostic

- `Describe(): json` (reads): Everything about the workbook as JSON: sheets with visibility and tab colour, protection, calculation settings and date epoch, properties, names, tables, pivots, external data, macros (names only), tracked changes, page and named styles.
  - Example: `book.Describe()`

### `cells` (Cells)

Details of the active sheet: sheet view and protection, cell formats, row and column sizes, outline groups, hyperlinks and sparklines. Rows and columns are 1-based; sizes in millimetres; readers return JSON text.

- `Sheet(): json` (reads): The active sheet's properties as JSON: visibility, tab colour, zoom, grid lines, frozen panes, protection, merges, outline groups, scenarios, data bindings, events and counts.
  - Example: `cells.Sheet()`

- `Info(reference): json` (reads): One cell as JSON: value and kind, formula, number format code, full style (font, fill, borders, alignment, protection), merge, comment thread, hyperlink and validation.
  - `reference`: A cell reference, for example B2
  - Example: `cells.Info(reference)`

- `Rows(first, count): json` (reads): Height in millimetres, hidden and filtered state of up to 1000 rows from the given 1-based row, as JSON.
  - `first`: Row number, starting at 1
  - `count`: How many rows or columns
  - Example: `cells.Rows(first, count)`

- `Columns(first, count): json` (reads): Width in millimetres and hidden state of up to 1000 columns from the given 1-based column, as JSON.
  - `first`: Column number, starting at 1
  - `count`: How many rows or columns
  - Example: `cells.Columns(first, count)`

- `Sparklines(): json` (reads): The sparkline groups of the sheet as JSON: kind, style, cells and source ranges.
  - Example: `cells.Sparklines()`

- `SetHyperlink(reference, url, tip): boolean`: Sets or removes a cell's hyperlink; script links are refused.
  - `reference`: A cell reference, for example B2
  - `url`: Link target (URL or #Sheet.A1); empty removes the link
  - `tip`: Optional tooltip of the link
  - Example: `cells.SetHyperlink(reference, url, tip)`

- `HideColumns(column, count): boolean`: Hides columns from the given 1-based column.
  - `column`: Column number, starting at 1
  - `count`: How many rows or columns
  - Example: `cells.HideColumns(column, count)`

- `ShowColumns(column, count): boolean`: Shows hidden columns from the given 1-based column.
  - `column`: Column number, starting at 1
  - `count`: How many rows or columns
  - Example: `cells.ShowColumns(column, count)`

- `GroupRows(first, last): boolean`: Groups rows first to last (1-based, included) into an outline level.
  - `first`: Row number, starting at 1
  - `last`: Last row, 1-based, included
  - Example: `cells.GroupRows(first, last)`

- `GroupColumns(first, last): boolean`: Groups columns first to last (1-based, included) into an outline level.
  - `first`: Column number, starting at 1
  - `last`: Last column, 1-based, included
  - Example: `cells.GroupColumns(first, last)`

- `Ungroup(): number`: Removes every row and column outline group of the sheet and returns how many.
  - Example: `cells.Ungroup()`

- `AddSparkline(location, source, kind): boolean`: Draws a sparkline of the source range in a cell, replacing one already there.
  - `location`: A cell reference, for example B2
  - `source`: A range reference, for example A1:C10
  - `kind`: Line, Column or Stacked
  - Example: `cells.AddSparkline(location, source, kind)`

- `RemoveSparklines(reference): number` (destructive): Deletes the sparklines whose cell lies in the range and returns how many.
  - `reference`: A range reference, for example A1:C10
  - Example: `cells.RemoveSparklines(reference)`

### `objects` (Objects)

Charts, shapes, images and other objects placed on the active sheet. Identifiers come from List(); sizes in millimetres; readers return JSON text.

- `List(): json` (reads): The objects of the sheet as JSON: id, kind, name, anchor cell, size, and for charts type, title and series count, for shapes kind and text.
  - Example: `objects.List()`

- `Move(id, anchor): boolean`: Moves an object so its top-left corner sits on a cell.
  - `id`: The identifier returned by AddChart or AddShape
  - `anchor`: The cell the object stays anchored to
  - Example: `objects.Move(id, anchor)`

- `Resize(id, widthMm, heightMm): boolean`: Gives an object a new width and height in millimetres.
  - `id`: The identifier returned by AddChart or AddShape
  - `widthMm`: A measure in millimetres
  - `heightMm`: A measure in millimetres
  - Example: `objects.Resize(id, widthMm, heightMm)`

- `Rename(id, name): boolean`: Sets or removes an object's name.
  - `id`: The identifier returned by AddChart or AddShape
  - `name`: The object's name; empty removes it
  - Example: `objects.Rename(id, name)`

- `SetChartType(id, kind): boolean`: Changes the type of a chart.
  - `id`: The identifier returned by AddChart or AddShape
  - `kind`: Chart type: Column, Bar, Line, Pie, Area, Scatter…
  - Example: `objects.SetChartType(id, kind)`

- `SetChartTitle(id, title): boolean`: Sets or removes a chart's title.
  - `id`: The identifier returned by AddChart or AddShape
  - `title`: Title text; empty removes the title
  - Example: `objects.SetChartTitle(id, title)`

- `SetAxisTitles(id, categoryTitle, valueTitle): boolean`: Sets the category and value axis titles of a chart; empty removes one.
  - `id`: The identifier returned by AddChart or AddShape
  - `categoryTitle`: Title text; empty removes the title
  - `valueTitle`: Title text; empty removes the title
  - Example: `objects.SetAxisTitles(id, categoryTitle, valueTitle)`

- `SetLegend(id, position): boolean`: Places or hides a chart's legend.
  - `id`: The identifier returned by AddChart or AddShape
  - `position`: None, Right, Bottom, Top or Left
  - Example: `objects.SetLegend(id, position)`

- `SetDataLabels(id, on): boolean`: Shows or hides a chart's data labels.
  - `id`: The identifier returned by AddChart or AddShape
  - `on`: True to switch on, false to switch off
  - Example: `objects.SetDataLabels(id, on)`

- `SetGridLines(id, on): boolean`: Shows or hides a chart's grid lines.
  - `id`: The identifier returned by AddChart or AddShape
  - `on`: True to switch on, false to switch off
  - Example: `objects.SetGridLines(id, on)`

- `SetChartSource(id, reference): boolean`: Points a chart at a new data range of the active sheet, replacing per-series sources.
  - `id`: The identifier returned by AddChart or AddShape
  - `reference`: A range reference, for example A1:C10
  - Example: `objects.SetChartSource(id, reference)`

- `SetShapeText(id, text): boolean`: Replaces the whole text of a shape, dropping its text formatting.
  - `id`: The identifier returned by AddChart or AddShape
  - `text`: Text of the shape; lines separated by line breaks
  - Example: `objects.SetShapeText(id, text)`

- `SetShapeFill(id, hex): boolean`: Gives a shape a solid fill colour, or no fill when empty.
  - `id`: The identifier returned by AddChart or AddShape
  - `hex`: Colour as #RRGGBB, or empty to remove it
  - Example: `objects.SetShapeFill(id, hex)`

- `SetShapeLine(id, hex, widthPt): boolean`: Sets the colour and width in points of a shape's line.
  - `id`: The identifier returned by AddChart or AddShape
  - `hex`: Colour in hexadecimal, for example #16A34A
  - `widthPt`: Line width in points (0 to 100)
  - Example: `objects.SetShapeLine(id, hex, widthPt)`

- `SetShapeRotation(id, degrees): boolean`: Rotates a shape to an angle in degrees.
  - `id`: The identifier returned by AddChart or AddShape
  - `degrees`: Angle in degrees, clockwise
  - Example: `objects.SetShapeRotation(id, degrees)`

- `Remove(id): boolean`: Deletes an object from the sheet.
  - `id`: The identifier returned by AddChart or AddShape
  - Example: `objects.Remove(id)`

- `AddControl(kind, anchor): string`: Places a new form control at a cell and returns its identifier.
  - `kind`: CheckBox, OptionButton, ListBox, ComboBox, PushButton, Label, TextBox, SpinButton, ScrollBar…
  - `anchor`: The cell the object stays anchored to
  - Example: `objects.AddControl(kind, anchor)`

- `SetControlLabel(id, label): boolean`: Changes the text a form control shows.
  - `id`: The identifier returned by AddChart or AddShape
  - `label`: The text the control shows; empty removes it
  - Example: `objects.SetControlLabel(id, label)`

- `SetControlLink(id, linkedCell, sourceRange): boolean`: Sets the cell a form control writes to and the range its items come from.
  - `id`: The identifier returned by AddChart or AddShape
  - `linkedCell`: The cell that receives the control's value, such as B2 or Sheet2!B2; empty unlinks it
  - `sourceRange`: The range that lists the items, such as A1:A5; empty for none
  - Example: `objects.SetControlLink(id, linkedCell, sourceRange)`

- `SetControlItems(id, items): boolean`: Replaces the items of a list box or combo box and clears its selection.
  - `id`: The identifier returned by AddChart or AddShape
  - `items`: The items of a list or combo box
  - Example: `objects.SetControlItems(id, items)`

- `SetControlValue(id, value): boolean`: Sets a form control's value: a number within its range, a list item or text.
  - `id`: The identifier returned by AddChart or AddShape
  - `value`: The value: a number for spin buttons and scroll bars, an item for list boxes, text otherwise
  - Example: `objects.SetControlValue(id, value)`

- `SetControlChecked(id, state): boolean`: Checks or unchecks a check box or option button.
  - `id`: The identifier returned by AddChart or AddShape
  - `state`: Checked, Unchecked or Indeterminate
  - Example: `objects.SetControlChecked(id, state)`

- `SetControlEnabled(id, enabled): boolean`: Enables or disables a form control.
  - `id`: The identifier returned by AddChart or AddShape
  - `enabled`: True to switch on, false to switch off
  - Example: `objects.SetControlEnabled(id, enabled)`

- `SetBounds(id, anchor, widthMm, heightMm): boolean`: Moves an object to a cell and resizes it in one undo step.
  - `id`: The identifier returned by AddChart or AddShape
  - `anchor`: The cell the object stays anchored to
  - `widthMm`: A measure in millimetres
  - `heightMm`: A measure in millimetres
  - Example: `objects.SetBounds(id, anchor, widthMm, heightMm)`

- `InsertImage(path, anchor): string`: Inserts an image file at its natural size, anchored to a cell, and returns its identifier.
  - `path`: Absolute path of an image file (png, jpg, gif, bmp, tif, webp, svg)
  - `anchor`: The cell the object stays anchored to
  - Example: `objects.InsertImage(path, anchor)`

- `InsertMedia(path, anchor): string`: Embeds an audio or video file anchored to a cell and returns its identifier.
  - `path`: Absolute path of an audio or video file (mp3, wav, ogg, m4a, aac, flac, mp4, mov, m4v, webm, avi, mkv)
  - `anchor`: The cell the object stays anchored to
  - Example: `objects.InsertMedia(path, anchor)`

#### Diagnostic

- `Describe(id): json` (reads): Every property of one object as JSON (chart series, axes, legend, labels, per-series formats and resolved data; shape geometry, fill, line and text; image crop and tone; sizes in millimetres, image bytes only as a count).
  - `id`: The identifier returned by AddChart or AddShape
  - Example: `objects.Describe(id)`

### `comments` (Comments)

Comments and comment threads of the active sheet. Readers return JSON text.

- `Count: number`: How many cells have a comment.
  - Example: `comments.Count`

- `List(): json` (reads): Every comment as JSON: cell, text, author, date, replies, resolved and visible state.
  - Example: `comments.List()`

- `Thread(reference): json` (reads): The comment of one cell with its replies, as JSON (null when there is none).
  - `reference`: A cell reference, for example B2
  - Example: `comments.Thread(reference)`

- `Add(reference, text): boolean`: Puts a new comment on a cell, replacing the one already there.
  - `reference`: A cell reference, for example B2
  - `text`: The comment; an empty string removes it
  - Example: `comments.Add(reference, text)`

- `Reply(reference, text): boolean`: Adds a reply to a cell's comment.
  - `reference`: A cell reference, for example B2
  - `text`: The comment; an empty string removes it
  - Example: `comments.Reply(reference, text)`

- `Resolve(reference, resolved): boolean`: Marks a comment thread as resolved or reopens it.
  - `reference`: A cell reference, for example B2
  - `resolved`: True to switch on, false to switch off
  - Example: `comments.Resolve(reference, resolved)`

- `Show(reference, visible): boolean`: Keeps a comment always visible or shows it only on hover.
  - `reference`: A cell reference, for example B2
  - `visible`: True to switch on, false to switch off
  - Example: `comments.Show(reference, visible)`

- `Remove(reference): boolean`: Deletes a cell's comment with its replies.
  - `reference`: A cell reference, for example B2
  - Example: `comments.Remove(reference)`

- `RemoveAll(): number` (destructive): Deletes every comment of the sheet and returns how many.
  - Example: `comments.RemoveAll()`

## Folio

### `doc` (TextDocument)

The open text document: paragraphs, styles, tables, bookmarks, fields and tracked changes. Paragraphs, tables, rows and columns are counted from 1; a number, style, field or bookmark that does not exist is an error, and so is any change to a read-only document or to protected text.

- `Name: string`: The document's file name, empty if it has not been saved yet.
  - Example: `doc.Name`

- `Text: string`: The whole body text, one paragraph per line.
  - Example: `doc.Text`

- `ParagraphCount: number`: How many paragraphs the document body has, outside tables.
  - Example: `doc.ParagraphCount`

- `WordCount: number`: How many words the document body has.
  - Example: `doc.WordCount`

- `TableCount: number`: How many tables the document has.
  - Example: `doc.TableCount`

- `MacroCount: number`: How many macros the document has.
  - Example: `doc.MacroCount`

- `SelectedText: string`: The selected text, empty when nothing is selected.
  - Example: `doc.SelectedText`

- `TrackChanges: boolean`: True when change tracking is on.
  - Example: `doc.TrackChanges`

- `ChangeCount: number`: How many tracked changes the document has.
  - Example: `doc.ChangeCount`

- `Paragraph(paragraph): string`: The text of the given paragraph.
  - `paragraph`: The paragraph number, starting from 1.
  - Example: `doc.Paragraph(paragraph)`

- `SetParagraph(paragraph, text): boolean`: Replaces the paragraph's text.
  - `paragraph`: The paragraph number, starting from 1.
  - `text`: The paragraph's text
  - Example: `doc.SetParagraph(paragraph, text)`

- `AppendParagraph(text): number`: Adds a paragraph at the end and returns its number.
  - `text`: The paragraph's text
  - Example: `doc.AppendParagraph(text)`

- `InsertText(text): boolean`: Types the text at the cursor, replacing the selection.
  - `text`: The text to insert at the cursor
  - Example: `doc.InsertText(text)`

- `Style(paragraph): string`: The name of the paragraph style.
  - `paragraph`: The paragraph number, starting from 1.
  - Example: `doc.Style(paragraph)`

- `SetStyle(paragraph, style): boolean`: Applies an existing paragraph style; an error if the style does not exist (Styles() lists them).
  - `paragraph`: The paragraph number, starting from 1.
  - `style`: The name of a cell style of the document
  - Example: `doc.SetStyle(paragraph, style)`

- `Styles(): string[]`: The names of the document's paragraph styles.
  - Example: `doc.Styles()`

- `Bold(paragraph, on): boolean`: Turns bold on or off for the whole paragraph.
  - `paragraph`: The paragraph number, starting from 1.
  - `on`: True to switch on, false to switch off
  - Example: `doc.Bold(paragraph, on)`

- `Italic(paragraph, on): boolean`: Turns italic on or off for the whole paragraph.
  - `paragraph`: The paragraph number, starting from 1.
  - `on`: True to switch on, false to switch off
  - Example: `doc.Italic(paragraph, on)`

- `SelectParagraph(paragraph): boolean`: Selects the whole paragraph.
  - `paragraph`: The paragraph number, starting from 1.
  - Example: `doc.SelectParagraph(paragraph)`

- `Select(paragraph, start, end): boolean`: Selects the paragraph's characters from start to end (positions from 0).
  - `paragraph`: The paragraph number, starting from 1.
  - `start`: A position in the paragraph, starting from 0.
  - `end`: A position in the paragraph, starting from 0.
  - Example: `doc.Select(paragraph, start, end)`

- `Find(text, matchCase): number`: How many times the text occurs, ignoring case unless matchCase is true.
  - `text`: The text to look for
  - `matchCase`: True to tell capitals from lower case; false by default
  - Example: `doc.Find(text, matchCase)`

- `Replace(text, replacement, matchCase): number`: Replaces every occurrence outside protected text, ignoring case unless matchCase is true, and returns how many.
  - `text`: The text to look for
  - `replacement`: The text that takes its place
  - `matchCase`: True to tell capitals from lower case; false by default
  - Example: `doc.Replace(text, replacement, matchCase)`

- `InsertTable(rows, columns): boolean`: Inserts a table at the cursor.
  - `rows`: How many rows or columns
  - `columns`: How many rows or columns
  - Example: `doc.InsertTable(rows, columns)`

- `Cell(table, row, column): string`: The cell's text.
  - `table`: The table number, starting from 1.
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - Example: `doc.Cell(table, row, column)`

- `SetCell(table, row, column, text): boolean`: Writes the cell's text.
  - `table`: The table number, starting from 1.
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - `text`: The cell's text
  - Example: `doc.SetCell(table, row, column, text)`

- `Bookmarks(): string[]`: The names of the bookmarks.
  - Example: `doc.Bookmarks()`

- `AddBookmark(name): boolean`: Adds a bookmark on the selection; false if the name is taken.
  - `name`: The bookmark name.
  - Example: `doc.AddBookmark(name)`

- `GoToBookmark(name): boolean`: Moves the cursor to the bookmark; an error if it does not exist.
  - `name`: The bookmark name.
  - Example: `doc.GoToBookmark(name)`

- `InsertField(kind): boolean`: Inserts a field: date, time, page, pages, author, title, subject, filename, words, characters, paragraphs.
  - `kind`: The field kind, in English.
  - Example: `doc.InsertField(kind)`

- `UpdateFields(): boolean`: Updates fields and indexes.
  - Example: `doc.UpdateFields()`

- `SetTrackChanges(on): boolean` (outside history): Turns change tracking on or off; an error if it is protected by a password.
  - `on`: True to switch on, false to switch off
  - Example: `doc.SetTrackChanges(on)`

- `AcceptAll(): number` (destructive): Accepts all tracked changes and returns how many.
  - Example: `doc.AcceptAll()`

- `RejectAll(): number` (destructive): Rejects all tracked changes and returns how many.
  - Example: `doc.RejectAll()`

- `CommentCount: number`: Number of comments, replies included.
  - Example: `doc.CommentCount`

- `NoteCount: number`: Number of footnotes and endnotes.
  - Example: `doc.NoteCount`

- `ObjectCount: number`: Number of anchored objects: images, shapes, charts, text boxes.
  - Example: `doc.ObjectCount`

- `Objects(): string` (reads): Returns JSON: every image, shape, chart (type and series), text box and table frame with anchor, wrap, position and size (cm), crop and tone.
  - Example: `doc.Objects()`

- `Comments(): string` (reads): Returns JSON: every comment with id, author, date, text, the comment it replies to, resolved state and the paragraph range it covers.
  - Example: `doc.Comments()`

- `Notes(): string` (reads): Returns JSON: every note with kind, citation and text, and the numbering settings of footnotes and endnotes.
  - Example: `doc.Notes()`

- `Changes(): string` (reads): Returns JSON: every tracked change with kind, author, date, text and the insertion a deletion lies in.
  - Example: `doc.Changes()`

- `Fields(): string` (reads): Returns JSON: every field (page, date, sequence, cross-reference, merge field…) with argument, format and current result.
  - Example: `doc.Fields()`

- `Hyperlinks(): string` (reads): Returns JSON: every hyperlink with its text, target and tip.
  - Example: `doc.Hyperlinks()`

- `RangeLinks(): string` (reads): Returns JSON: every table or picture linked to a spreadsheet range, with its number, source, sheet, range, form and refresh.
  - Example: `doc.RangeLinks()`

- `ContentControls(): string` (reads): Returns JSON: every content control and form field with kind, title, tag, locks and choices.
  - Example: `doc.ContentControls()`

- `PageStyles(): string` (reads): Returns JSON: every page style with orientation, size and margins (cm), columns and separator, and first, odd and even headers and footers.
  - Example: `doc.PageStyles()`

- `Sections(): string` (reads): Returns JSON: every section with name, columns, gap (cm) and separator.
  - Example: `doc.Sections()`

- `SetRangeLinkRefresh(link, refresh): boolean`: Chooses when a linked spreadsheet range refreshes by itself; automatic refresh starts after the user has updated the links once.
  - `link`: Number of the link, from 1, as listed by RangeLinks()
  - `refresh`: "manual", "open" or the minutes between two refreshes (1 to 1440)
  - Example: `doc.SetRangeLinkRefresh(link, refresh)`

- `AddComment(paragraph, start, end, text): string`: Adds a comment on characters start to end (from 0) of a paragraph and returns its id.
  - `paragraph`: The paragraph number, starting from 1.
  - `start`: A position in the paragraph, starting from 0.
  - `end`: A position in the paragraph, starting from 0.
  - `text`: The comment; an empty string removes it
  - Example: `doc.AddComment(paragraph, start, end, text)`

- `ReplyComment(id, text): boolean`: Adds a reply to a comment.
  - `id`: Comment id, as listed by Comments()
  - `text`: The comment; an empty string removes it
  - Example: `doc.ReplyComment(id, text)`

- `EditComment(id, text): boolean`: Replaces the text of a comment.
  - `id`: Comment id, as listed by Comments()
  - `text`: The comment; an empty string removes it
  - Example: `doc.EditComment(id, text)`

- `ResolveComment(id, resolved): boolean`: Marks a comment as resolved or reopens it.
  - `id`: Comment id, as listed by Comments()
  - `resolved`: True to switch on, false to switch off
  - Example: `doc.ResolveComment(id, resolved)`

- `DeleteComment(id): boolean`: Deletes a comment and its replies.
  - `id`: Comment id, as listed by Comments()
  - Example: `doc.DeleteComment(id)`

- `InsertNote(kind, text): boolean`: Inserts a footnote or endnote at the cursor.
  - `kind`: footnote or endnote
  - `text`: Text of the note
  - Example: `doc.InsertNote(kind, text)`

- `InsertImage(path): boolean`: Inserts an image file at the cursor, in line with the text, at its natural size.
  - `path`: Absolute path of an image file (png, jpg, gif, bmp, tif, webp, svg)
  - Example: `doc.InsertImage(path)`

- `InsertMedia(path): boolean`: Embeds an audio or video file at the cursor.
  - `path`: Absolute path of an audio or video file (mp3, wav, ogg, m4a, aac, flac, mp4, mov, m4v, webm, avi, mkv)
  - Example: `doc.InsertMedia(path)`

- `InsertChart(path, kind): boolean`: Inserts a chart built from a csv file's categories and series below the cursor's paragraph.
  - `path`: Absolute path of a csv, tsv or txt file: a header line, categories in the first column, one column of numbers per series
  - `kind`: Chart type: Column, Bar, Line, Pie, Area, Scatter…
  - Example: `doc.InsertChart(path, kind)`

- `DeleteNote(note): boolean`: Deletes a footnote or endnote.
  - `note`: Note number, from 1, as listed by Notes()
  - Example: `doc.DeleteNote(note)`

- `AcceptChange(change): boolean`: Accepts one tracked change.
  - `change`: Tracked change number, from 1, as listed by Changes()
  - Example: `doc.AcceptChange(change)`

- `RejectChange(change): boolean`: Rejects one tracked change.
  - `change`: Tracked change number, from 1, as listed by Changes()
  - Example: `doc.RejectChange(change)`

- `DeleteObject(object): boolean`: Deletes an anchored object.
  - `object`: Object number, from 1, as listed by Objects()
  - Example: `doc.DeleteObject(object)`

- `PlaceObject(object, xCm, yCm, widthCm, heightCm): boolean`: Moves and resizes an anchored object; position relative to its anchor, all in centimetres.
  - `object`: Object number, from 1, as listed by Objects()
  - `xCm`: A length in centimetres
  - `yCm`: A length in centimetres
  - `widthCm`: A length in centimetres
  - `heightCm`: A length in centimetres
  - Example: `doc.PlaceObject(object, xCm, yCm, widthCm, heightCm)`

- `SetObjectWrap(object, wrap): boolean`: Sets how text wraps around an anchored object.
  - `object`: Object number, from 1, as listed by Objects()
  - `wrap`: Wrap: None, Parallel, Left, Right, Optimal, Through or TopAndBottom
  - Example: `doc.SetObjectWrap(object, wrap)`

#### Diagnostic

- `ParagraphInfo(paragraph): string` (reads): Returns JSON: style, alignment, spacing (pt), list level, breaks and every character run with its formatting.
  - `paragraph`: The paragraph number, starting from 1.
  - Example: `doc.ParagraphInfo(paragraph)`

- `TableInfo(table): string` (reads): Returns JSON: style, column widths (cm), header rows and every cell with text, spans, shading, borders and formula.
  - `table`: The table number, starting from 1.
  - Example: `doc.TableInfo(table)`

- `StyleInfo(family, name): string` (reads): Returns JSON: with an empty name, every style of the family with its parent; with a name, that style and its inheritance chain.
  - `family`: Style family: paragraph, character, list, table, page or frame
  - `name`: The name of a cell style of the document
  - Example: `doc.StyleInfo(family, name)`

- `DocumentInfo(): string` (reads): Returns JSON: properties, keywords, custom properties, protection, change tracking, macros and counts.
  - Example: `doc.DocumentInfo()`

## Deck

### `deck` (Presentation)

The open presentation: slides, titles, text and notes. Slides are counted from 1; a slide that does not exist is an error, and so is any change to a read-only presentation.

- `Name: string`: The presentation file name, empty if not saved yet.
  - Example: `deck.Name`

- `SlideCount: number`: How many slides the presentation has.
  - Example: `deck.SlideCount`

- `CurrentSlide: number`: The number of the slide open in the editor.
  - Example: `deck.CurrentSlide`

- `MacroCount: number`: How many macros the presentation has.
  - Example: `deck.MacroCount`

- `GoTo(slide): boolean`: Opens the given slide; an error if it does not exist.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.GoTo(slide)`

- `AddSlide(): number`: Adds a “Title and content” slide at the end and returns its number.
  - Example: `deck.AddSlide()`

- `DeleteSlide(slide): boolean`: Deletes the given slide; an error if it is the only one left.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.DeleteSlide(slide)`

- `Title(slide): string`: The slide title text.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Title(slide)`

- `SetTitle(slide, text): boolean`: Writes the slide title; false if the slide has no title.
  - `slide`: The slide number, starting from 1.
  - `text`: The slide's title
  - Example: `deck.SetTitle(slide, text)`

- `Body(slide): string`: The slide body text (the subtitle on a title slide), one paragraph per line.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Body(slide)`

- `SetBody(slide, text): boolean`: Writes the slide body (the subtitle on a title slide); each line becomes a paragraph. False if the slide has neither body nor subtitle.
  - `slide`: The slide number, starting from 1.
  - `text`: The text of the slide's body
  - Example: `deck.SetBody(slide, text)`

- `Notes(slide): string`: The slide speaker notes.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Notes(slide)`

- `SetNotes(slide, text): boolean`: Writes the slide speaker notes.
  - `slide`: The slide number, starting from 1.
  - `text`: The slide's speaker notes
  - Example: `deck.SetNotes(slide, text)`

- `Hide(slide, hidden): boolean`: Hides or shows the slide in the slide show.
  - `slide`: The slide number, starting from 1.
  - `hidden`: True to switch on, false to switch off
  - Example: `deck.Hide(slide, hidden)`

- `Shapes(slide): string` (reads): Returns JSON: every shape in z-order with position and size (cm), full text with paragraph and run formatting, and for objects the content: chart type and series, image crop and tone, table cells, media trim, loop and autoplay.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Shapes(slide)`

- `Transition(slide): string` (reads): Returns JSON: kind, direction, duration (ms), sound and advance mode and time.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Transition(slide)`

- `Background(slide): string` (reads): Returns JSON: fill kind, colour, opacity, gradient, whether an image fills it and its mode, and whether the master's background and objects show.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Background(slide)`

- `RangeLinks(): string` (reads): Returns JSON: every table or picture linked to a spreadsheet range, with its number, source, sheet, range, form and refresh.
  - Example: `deck.RangeLinks()`

- `SetRangeLinkRefresh(link, refresh): boolean`: Chooses when a linked spreadsheet range refreshes by itself; automatic refresh starts after the user has updated the links once.
  - `link`: Number of the link, from 1, as listed by RangeLinks()
  - `refresh`: "manual", "open" or the minutes between two refreshes (1 to 1440)
  - Example: `deck.SetRangeLinkRefresh(link, refresh)`

- `Animations(slide): string` (reads): Returns JSON: every animation in order with shape number, category, preset id, trigger, delay and duration (ms), repeat and native format.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Animations(slide)`

- `Comments(slide): string` (reads): Returns JSON: every comment with author, text, date and position (cm).
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Comments(slide)`

- `Groups(slide): string` (reads): Returns JSON: the groups of the slide with name, number of direct children, nested groups and the numbers of their shapes as Shapes() lists them.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.Groups(slide)`

- `Masters(): string` (reads): Returns JSON: every master with theme and layouts, and each layout's placeholders with position and size (cm).
  - Example: `deck.Masters()`

- `Sections(): string` (reads): Returns JSON: every section with the numbers of its slides.
  - Example: `deck.Sections()`

- `ShowSettings(): string` (reads): Returns JSON: show kind, loop, range, advance, custom shows, slide size (cm), first slide number and headers and footers.
  - Example: `deck.ShowSettings()`

- `Sounds(): string` (reads): Lists the sounds stored in the presentation, as JSON; transitions and animations can use them.
  - Example: `deck.Sounds()`

- `MoveSlide(slide, to): boolean`: Moves a slide to another position, numbered from 1.
  - `slide`: The slide number, starting from 1.
  - `to`: The slide number, starting from 1.
  - Example: `deck.MoveSlide(slide, to)`

- `DuplicateSlide(slide): number`: Duplicates a slide and returns the new slide's number.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.DuplicateSlide(slide)`

- `SetLayout(slide, layout): boolean`: Changes the layout of a slide.
  - `slide`: The slide number, starting from 1.
  - `layout`: Slide layout name, such as TitleSlide, TitleAndContent, TwoContent, TitleOnly or Blank
  - Example: `deck.SetLayout(slide, layout)`

- `RenameSlide(slide, name): boolean`: Sets or clears the name of a slide.
  - `slide`: The slide number, starting from 1.
  - `name`: Slide name; empty to clear it
  - Example: `deck.RenameSlide(slide, name)`

- `SetSection(slide, name): boolean`: Puts a slide in a section, by name.
  - `slide`: The slide number, starting from 1.
  - `name`: Section name; empty to leave sections
  - Example: `deck.SetSection(slide, name)`

- `SetShapeText(slide, shape, text): boolean`: Replaces the text of any text shape or drawn shape; formatting of the first paragraph is kept.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `text`: Text of the shape; lines separated by line breaks
  - Example: `deck.SetShapeText(slide, shape, text)`

- `PlaceShape(slide, shape, xCm, yCm, widthCm, heightCm): boolean`: Moves and resizes a shape; all in centimetres from the slide's top left corner.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `xCm`: A length in centimetres
  - `yCm`: A length in centimetres
  - `widthCm`: A length in centimetres
  - `heightCm`: A length in centimetres
  - Example: `deck.PlaceShape(slide, shape, xCm, yCm, widthCm, heightCm)`

- `SelectShape(slide, shape): boolean`: Opens the slide and selects one of its shapes.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - Example: `deck.SelectShape(slide, shape)`

- `DeleteShape(slide, shape): boolean`: Deletes a shape from a slide.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - Example: `deck.DeleteShape(slide, shape)`

- `SetTableCell(slide, shape, row, column, text): boolean`: Replaces the text of a table cell (row and column from 1) as plain text.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - `text`: The cell's text
  - Example: `deck.SetTableCell(slide, shape, row, column, text)`

- `SetTransition(slide, kind, direction, durationMs): boolean`: Sets the transition of a slide, with direction and duration in milliseconds.
  - `slide`: The slide number, starting from 1.
  - `kind`: Transition: None, Fade, Push, Wipe, Split, Reveal, Cover, Uncover, Cut, Dissolve, Morph, Zoom or another family of the transition gallery, such as Blinds, Vortex, Curtains or FlyThrough
  - `direction`: Direction, such as None, Left, Right, Up, Down, In or Out
  - `durationMs`: A time in milliseconds
  - Example: `deck.SetTransition(slide, kind, direction, durationMs)`

- `SetBackgroundColor(slide, hex): boolean`: Gives a slide a solid background colour (#RRGGBB), or removes its own background with an empty text.
  - `slide`: The slide number, starting from 1.
  - `hex`: Colour as #RRGGBB, or empty to remove it
  - Example: `deck.SetBackgroundColor(slide, hex)`

- `SetAdvance(slide, mode, afterMs): boolean`: Sets how the slide advances and after how many milliseconds.
  - `slide`: The slide number, starting from 1.
  - `mode`: Advance: OnClick, AfterTime, OnClickOrAfterTime or TriggerOnly
  - `afterMs`: A time in milliseconds
  - Example: `deck.SetAdvance(slide, mode, afterMs)`

- `AddAnimation(slide, shape, category, preset, trigger, delayMs, durationMs): number`: Adds an animation to a shape at the end of the slide's sequence and returns its number.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `category`: Entrance, Emphasis, Exit, MotionPath or Media
  - `preset`: Animation preset id, such as fade, fly-in or zoom
  - `trigger`: OnClick, WithPrevious or AfterPrevious
  - `delayMs`: A time in milliseconds
  - `durationMs`: A time in milliseconds
  - Example: `deck.AddAnimation(slide, shape, category, preset, trigger, delayMs, durationMs)`

- `SetAnimationTrigger(slide, animation, shape): boolean`: Makes a click on a shape start an animation, or puts it back in the click sequence.
  - `slide`: The slide number, starting from 1.
  - `animation`: Animation number on the slide, from 1, as listed by Animations()
  - `shape`: Number of the shape whose click starts the effect, or 0 for the click sequence
  - Example: `deck.SetAnimationTrigger(slide, animation, shape)`

- `GroupAnimationText(slide, animation, level): boolean`: Animates the text of an effect's shape as one object (level 0) or paragraph by paragraph down to an outline level, as the effect options do.
  - `slide`: The slide number, starting from 1.
  - `animation`: Animation number on the slide, from 1, as listed by Animations()
  - `level`: 0 to animate the text as one object, or the outline level (1 to 5) down to which paragraphs start on their own click
  - Example: `deck.GroupAnimationText(slide, animation, level)`

- `SetAnimationTiming(slide, animation, delayMs, durationMs, repeat, repeatUntil, rewind): boolean`: Sets delay, duration, repetitions and rewinding of an animation, as the effect options do.
  - `slide`: The slide number, starting from 1.
  - `animation`: Animation number on the slide, from 1, as listed by Animations()
  - `delayMs`: A time in milliseconds
  - `durationMs`: A time in milliseconds
  - `repeat`: How many times the effect plays, from 1
  - `repeatUntil`: Count, NextClick or EndOfSlide
  - `rewind`: True to switch on, false to switch off
  - Example: `deck.SetAnimationTiming(slide, animation, delayMs, durationMs, repeat, repeatUntil, rewind)`

- `SetAnimationOptions(slide, animation, subtype, textBy, sound): boolean`: Sets the effect option (direction), how text is animated and the sound of an animation.
  - `slide`: The slide number, starting from 1.
  - `animation`: Animation number on the slide, from 1, as listed by Animations()
  - `subtype`: Effect option, such as from-left or in, or empty for the default
  - `textBy`: Letter, Word or Paragraph, or empty to animate the text at once
  - `sound`: A sound listed by Sounds(), or empty for none
  - Example: `deck.SetAnimationOptions(slide, animation, subtype, textBy, sound)`

- `SetMotionPath(slide, animation, route): boolean`: Replaces the path a motion path animation follows.
  - `slide`: The slide number, starting from 1.
  - `animation`: Animation number on the slide, from 1, as listed by Animations()
  - `route`: SVG path in fractions of the slide size from the shape's centre, such as M 0 0 L 0.25 0.1 E
  - Example: `deck.SetMotionPath(slide, animation, route)`

- `MoveAnimation(slide, animation, to): boolean`: Moves an animation to another place in the slide's animation order.
  - `slide`: The slide number, starting from 1.
  - `animation`: Animation number on the slide, from 1, as listed by Animations()
  - `to`: Animation number on the slide, from 1, as listed by Animations()
  - Example: `deck.MoveAnimation(slide, animation, to)`

- `SetTransitionSound(slide, sound, loop, stopPrevious): boolean`: Sets the sound played when the slide arrives, whether it loops until the next sound, or stops the previous sound.
  - `slide`: The slide number, starting from 1.
  - `sound`: A sound listed by Sounds(), or empty for none
  - `loop`: True to switch on, false to switch off
  - `stopPrevious`: True to switch on, false to switch off
  - Example: `deck.SetTransitionSound(slide, sound, loop, stopPrevious)`

- `SetMediaStart(slide, shape, start, delayMs): boolean`: Chooses how an audio or video starts in the slide show, with a delay.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `start`: WhenClicked, InClickSequence, WithPrevious or AfterPrevious
  - `delayMs`: A time in milliseconds
  - Example: `deck.SetMediaStart(slide, shape, start, delayMs)`

- `SetMediaPlayback(slide, shape, loop, stopAfterSlides, hideWhenStopped, rewind, fullScreen): boolean`: Sets loop, slides to play across, hiding, rewinding and full screen of an audio or video.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `loop`: True to switch on, false to switch off
  - `stopAfterSlides`: Number of slides the media plays across, from 1 (its own slide only) to 999 (until the end)
  - `hideWhenStopped`: True to switch on, false to switch off
  - `rewind`: True to switch on, false to switch off
  - `fullScreen`: True to switch on, false to switch off
  - Example: `deck.SetMediaPlayback(slide, shape, loop, stopAfterSlides, hideWhenStopped, rewind, fullScreen)`

- `RemoveAnimation(slide, animation): boolean`: Removes one animation from a slide.
  - `slide`: The slide number, starting from 1.
  - `animation`: Animation number on the slide, from 1, as listed by Animations()
  - Example: `deck.RemoveAnimation(slide, animation)`

- `ClearAnimations(slide): number` (destructive): Removes every animation of a slide and returns how many.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.ClearAnimations(slide)`

- `AddComment(slide, text): boolean`: Adds a comment to a slide.
  - `slide`: The slide number, starting from 1.
  - `text`: The comment; an empty string removes it
  - Example: `deck.AddComment(slide, text)`

- `DeleteComment(slide, comment): boolean`: Deletes a comment from a slide.
  - `slide`: The slide number, starting from 1.
  - `comment`: Comment number on the slide, from 1, as listed by Comments()
  - Example: `deck.DeleteComment(slide, comment)`

- `RenameMaster(master, name): boolean`: Gives a slide master a new name.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `name`: The master's new name
  - Example: `deck.RenameMaster(master, name)`

- `RenameLayout(master, layout, name): boolean`: Gives a layout of a master a new name; standard layouts keep theirs.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `layout`: The layout's name, id or kind (TitleSlide, TitleAndContent…), as Masters() gives it
  - `name`: The layout's new name
  - Example: `deck.RenameLayout(master, layout, name)`

- `DuplicateLayout(master, layout, name): string`: Copies a layout inside its master and returns the copy's id.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `layout`: The layout's name, id or kind (TitleSlide, TitleAndContent…), as Masters() gives it
  - `name`: The name of the copy; empty keeps the original name
  - Example: `deck.DuplicateLayout(master, layout, name)`

- `DeleteLayout(master, layout): boolean`: Deletes a layout no slide uses; standard layouts cannot be deleted.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `layout`: The layout's name, id or kind (TitleSlide, TitleAndContent…), as Masters() gives it
  - Example: `deck.DeleteLayout(master, layout)`

- `DeleteUnusedLayouts(): number` (destructive): Deletes every non-standard layout no slide uses, in every master, and returns how many.
  - Example: `deck.DeleteUnusedLayouts()`

- `DeleteMaster(master): boolean`: Deletes a master no slide uses; the first master always stays.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - Example: `deck.DeleteMaster(master)`

- `DeleteUnusedMasters(): number` (destructive): Deletes every master no slide uses, except the first, and returns how many.
  - Example: `deck.DeleteUnusedMasters()`

- `ApplyLayout(slide, master, layout): boolean`: Applies a layout of any master to a slide.
  - `slide`: The slide number, starting from 1.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `layout`: The layout's name, id or kind (TitleSlide, TitleAndContent…), as Masters() gives it
  - Example: `deck.ApplyLayout(slide, master, layout)`

- `SetPlaceholderText(master, layout, role, text): boolean`: Changes the prompt text of a placeholder in a master's layout.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `layout`: The layout's name, id or kind (TitleSlide, TitleAndContent…), as Masters() gives it
  - `role`: The placeholder: Title, Subtitle, Body, Text, Picture or Free
  - `text`: The prompt text the placeholder shows on new slides
  - Example: `deck.SetPlaceholderText(master, layout, role, text)`

- `SetPlaceholderFormat(master, layout, role, bold, italic, sizePt, hex, align): boolean`: Sets bold, italic, size, colour and alignment of a placeholder in a master's layout.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `layout`: The layout's name, id or kind (TitleSlide, TitleAndContent…), as Masters() gives it
  - `role`: The placeholder: Title, Subtitle, Body, Text, Picture or Free
  - `bold`: True for bold text
  - `italic`: True for italic text
  - `sizePt`: Font size in points
  - `hex`: Colour as #RRGGBB, or empty to remove it
  - `align`: Left, Center, Right or Justify; empty keeps the alignment
  - Example: `deck.SetPlaceholderFormat(master, layout, role, bold, italic, sizePt, hex, align)`

- `SetMasterBackground(master, hex): boolean`: Gives a master a solid background colour, or removes it.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `hex`: Colour as #RRGGBB, or empty to remove it
  - Example: `deck.SetMasterBackground(master, hex)`

- `SetLayoutBackground(master, layout, role): boolean`: Gives a layout a theme colour as background, or makes it use the master's.
  - `master`: The master's name or id, as Masters() gives it; empty for the first master
  - `layout`: The layout's name, id or kind (TitleSlide, TitleAndContent…), as Masters() gives it
  - `role`: A theme colour: Background, Text, Background2, Text2, Accent1…; empty uses the master's background
  - Example: `deck.SetLayoutBackground(master, layout, role)`

- `InsertTableRows(slide, shape, row, count): boolean`: Inserts rows into a table before a row.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row the new rows go before, from 1; one more than the last row appends them
  - `count`: How many, from 1 to 100
  - Example: `deck.InsertTableRows(slide, shape, row, count)`

- `DeleteTableRows(slide, shape, row, count): boolean`: Deletes rows of a table, keeping at least one body row.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `count`: How many, from 1 to 100
  - Example: `deck.DeleteTableRows(slide, shape, row, count)`

- `InsertTableColumns(slide, shape, column, count): boolean`: Inserts columns into a table before a column.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `column`: The column the new columns go before, from 1; one more than the last column appends them
  - `count`: How many, from 1 to 100
  - Example: `deck.InsertTableColumns(slide, shape, column, count)`

- `DeleteTableColumns(slide, shape, column, count): boolean`: Deletes columns of a table, keeping at least one.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `column`: The column number, starting from 1.
  - `count`: How many, from 1 to 100
  - Example: `deck.DeleteTableColumns(slide, shape, column, count)`

- `MergeTableCells(slide, shape, row, column, lastRow, lastColumn): boolean`: Merges a rectangle of table cells into one, replacing the merges it overlaps.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - `lastRow`: Last row, 1-based, included
  - `lastColumn`: Last column, 1-based, included
  - Example: `deck.MergeTableCells(slide, shape, row, column, lastRow, lastColumn)`

- `SplitTableCell(slide, shape, row, column): boolean`: Splits the merged cell that covers a cell back into single cells.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - Example: `deck.SplitTableCell(slide, shape, row, column)`

- `SetTableCellRuns(slide, shape, row, column, runs): boolean`: Sets a table cell's text as runs with their own bold, italic, colour, font and size.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - `runs`: JSON array of runs, such as [{"text":"Total ","bold":true},{"text":"42","color":"#DC2626"}]; keys: text, bold, italic, underline, strikethrough, color, font, fontSize; a line break starts a new paragraph
  - Example: `deck.SetTableCellRuns(slide, shape, row, column, runs)`

- `SetTableCellFill(slide, shape, row, column, lastRow, lastColumn, hex): boolean`: Fills a range of table cells with a colour, or removes the fill.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - `lastRow`: Last row, 1-based, included
  - `lastColumn`: Last column, 1-based, included
  - `hex`: Colour as #RRGGBB, or empty to remove it
  - Example: `deck.SetTableCellFill(slide, shape, row, column, lastRow, lastColumn, hex)`

- `SetTableCellBorders(slide, shape, row, column, lastRow, lastColumn, hex, widthPt): boolean`: Sets the four borders of a range of table cells; empty colour or width 0 removes them.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - `lastRow`: Last row, 1-based, included
  - `lastColumn`: Last column, 1-based, included
  - `hex`: Colour as #RRGGBB, or empty to remove it
  - `widthPt`: Line width in points (0 to 100)
  - Example: `deck.SetTableCellBorders(slide, shape, row, column, lastRow, lastColumn, hex, widthPt)`

- `SetTableCellMargins(slide, shape, row, column, lastRow, lastColumn, leftPt, rightPt, topPt, bottomPt): boolean`: Sets the inner margins of a range of table cells, in points.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - `lastRow`: Last row, 1-based, included
  - `lastColumn`: Last column, 1-based, included
  - `leftPt`: Cell margin in points, from 0 to 144
  - `rightPt`: Cell margin in points, from 0 to 144
  - `topPt`: Cell margin in points, from 0 to 144
  - `bottomPt`: Cell margin in points, from 0 to 144
  - Example: `deck.SetTableCellMargins(slide, shape, row, column, lastRow, lastColumn, leftPt, rightPt, topPt, bottomPt)`

- `SetTableCellDirection(slide, shape, row, column, lastRow, lastColumn, direction): boolean`: Sets the text direction of a range of table cells.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `row`: The row number, starting from 1.
  - `column`: The column number, starting from 1.
  - `lastRow`: Last row, 1-based, included
  - `lastColumn`: Last column, 1-based, included
  - `direction`: Horizontal, Down, Up or Stacked
  - Example: `deck.SetTableCellDirection(slide, shape, row, column, lastRow, lastColumn, direction)`

- `SetTableStyle(slide, shape, style): boolean`: Applies a table style, keeping the header row and banding options.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `style`: A table style key or name, such as default, academic, boxListBlue, elegant, financial
  - Example: `deck.SetTableStyle(slide, shape, style)`

- `SetTableBanding(slide, shape, headerRow, bandedRows, bandedColumns, firstColumn, lastColumn, totalRow): boolean`: Sets header row, banded rows and columns, and emphasised first column, last column and total row.
  - `slide`: The slide number, starting from 1.
  - `shape`: Shape number on the slide, from 1, as listed by Shapes()
  - `headerRow`: True to show the header row
  - `bandedRows`: True to band the rows
  - `bandedColumns`: True to band the columns
  - `firstColumn`: True to emphasise the first column
  - `lastColumn`: True to emphasise the last column
  - `totalRow`: True to emphasise the last row as a total row
  - Example: `deck.SetTableBanding(slide, shape, headerRow, bandedRows, bandedColumns, firstColumn, lastColumn, totalRow)`

- `InsertImage(slide, path): number`: Inserts an image file on a slide at its natural size and returns its shape number.
  - `slide`: The slide number, starting from 1.
  - `path`: Absolute path of an image file (png, jpg, gif, bmp, tif, webp, svg)
  - Example: `deck.InsertImage(slide, path)`

- `InsertChart(slide, path, kind): number`: Inserts a chart built from a csv file's categories and series and returns its shape number.
  - `slide`: The slide number, starting from 1.
  - `path`: Absolute path of a csv, tsv or txt file: a header line, categories in the first column, one column of numbers per series
  - `kind`: Chart type: Column, Bar, Line, Pie, Area, Scatter…
  - Example: `deck.InsertChart(slide, path, kind)`

- `InsertMedia(slide, path): number`: Embeds an audio or video file on a slide and returns its shape number.
  - `slide`: The slide number, starting from 1.
  - `path`: Absolute path of an audio or video file (mp3, wav, ogg, m4a, aac, flac, mp4, mov, m4v, webm, avi, mkv)
  - Example: `deck.InsertMedia(slide, path)`

- `InsertTable(slide, rows, columns): number`: Inserts an empty table with the given rows and columns in a free area of the slide and returns its shape number.
  - `slide`: The slide number, starting from 1.
  - `rows`: How many rows or columns
  - `columns`: How many rows or columns
  - Example: `deck.InsertTable(slide, rows, columns)`

- `AddTextBox(slide, text, leftCm, topCm, widthCm, heightCm): number`: Adds a text box with the given text at the given position and size in centimetres and returns its shape number.
  - `slide`: The slide number, starting from 1.
  - `text`: Text of the shape; lines separated by line breaks
  - `leftCm`: A length in centimetres
  - `topCm`: A length in centimetres
  - `widthCm`: A length in centimetres
  - `heightCm`: A length in centimetres
  - Example: `deck.AddTextBox(slide, text, leftCm, topCm, widthCm, heightCm)`

- `AddShape(slide, kind, leftCm, topCm, widthCm, heightCm): number`: Adds a drawn shape of the given type at the given position and size in centimetres and returns its shape number.
  - `slide`: The slide number, starting from 1.
  - `kind`: Shape type: Rectangle, Ellipse, Arrow, Star…
  - `leftCm`: A length in centimetres
  - `topCm`: A length in centimetres
  - `widthCm`: A length in centimetres
  - `heightCm`: A length in centimetres
  - Example: `deck.AddShape(slide, kind, leftCm, topCm, widthCm, heightCm)`

#### Diagnostic

- `SlideInfo(slide): string` (reads): Returns JSON: name, layout, master, hidden state, section and counts of shapes, animations and comments.
  - `slide`: The slide number, starting from 1.
  - Example: `deck.SlideInfo(slide)`
