using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.UI.Controls.Services;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI.Scripting;

public sealed class DeckScriptHost(PulseOffice.Exchange.IObjectExchange exchange, IScriptClipboardOperations operations) : IScriptHost
{
    public string ModuleName => "Deck";

    public bool HasClipboard => exchange.CanPaste(ModuleKind.Presentations);

    public Task Copy() => operations.RunAsync("command.deck.clipboard.copy.title", () => exchange.CopyAsync(ModuleKind.Presentations));

    public Task Cut() => operations.RunAsync("command.deck.clipboard.cut.title", () => exchange.CutAsync(ModuleKind.Presentations));

    public Task Paste() => operations.RunAsync("command.deck.clipboard.paste.title", () => exchange.PasteAsync(ModuleKind.Presentations));

    public Task PasteValues() => operations.RunAsync("command.deck.clipboard.paste.title", () => exchange.PasteAsync(ModuleKind.Presentations, PulseOffice.Exchange.ExchangePasteMode.UnformattedText));
}

public sealed partial class DeckFacade(IScriptDispatcher dispatcher, IActiveDeckContext context, PulseOffice.Exchange.Description.IContentDescriber describer, PulseOffice.Foundation.Identity.IUserIdentity identity,
    IDeckScriptArguments arguments,
    IDeckMasterEditing masters,
    IDeckTableEditing tables,
    IDeckScriptInsertion insertions,
    IMediaStarts mediaStarts,
    IDeckRangeLinks rangeLinks,
    PulseOffice.Exchange.Description.IRangeLinkDescriber rangeLinkText,
    ISlideSections sections,
    IAnimationParagraphGrouping grouping,
    IDeckElementDescription elements,
    IDeckOverviewDescription overview) : ScriptFacade(dispatcher)
{
    public string Name => Read(() => Target()?.Deck.FileName ?? string.Empty);

    public int SlideCount => Read(() => Target()?.Deck.Slides.Count ?? 0);

    public int CurrentSlide => Read(() => Target() is { } t ? t.CurrentIndex() + 1 : 0);

    public int MacroCount => Read(() => Target()?.Deck.Macros.All.Count ?? 0);

    public bool GoTo(double number)
    {
        Show(() =>
        {
            var target = Open();
            Existing(number);
            target.GoToSlide(Index(number));
        });
        return true;
    }

    public int AddSlide()
    {
        var added = 0;
        Change(() =>
        {
            var target = Writable();
            var before = target.Deck.Slides.Count;
            if (target.Actions.AddSlide(SlideLayout.TitleAndContent, before - 1) is not { } slide)
                throw new InvalidOperationException("The slide could not be added.");
            added = target.Deck.IndexOf(slide) + 1;
        });
        return added;
    }

    public bool DeleteSlide(double number)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            if (target.Deck.Slides.Count <= 1)
                throw new InvalidOperationException("A presentation keeps at least one slide: the only slide cannot be deleted.");
            target.Actions.DeleteSlide(slide);
        });
        return true;
    }

    public string Title(double number) => Text(number, _ => PlaceholderRole.Title);

    public bool SetTitle(double number, string text) => SetText(number, _ => PlaceholderRole.Title, text);

    public string Body(double number) => Text(number, BodyRole);

    public bool SetBody(double number, string text) => SetText(number, BodyRole, text);

    public string Notes(double number) => Read(() => Existing(number).Notes ?? string.Empty);

    public bool SetNotes(double number, string text)
    {
        Change(() =>
        {
            var target = Writable();
            target.Actions.SetNotes(Existing(number), text ?? string.Empty);
        });
        return true;
    }

    public bool Hide(double number, bool hidden)
    {
        Change(() =>
        {
            var target = Writable();
            target.Actions.SetHidden(Existing(number), hidden);
        });
        return true;
    }

    private DeckTarget? Target() => context.Target;

    private DeckTarget Open() => Target() ?? throw new InvalidOperationException("No presentation is open.");

    private DeckTarget Writable()
    {
        var target = Open();
        if (target.Actions.IsReadOnly) throw new InvalidOperationException("The presentation is read-only.");
        return target;
    }

    private int Index(double number) =>
        double.IsFinite(number)
            ? (int)Math.Round(number) - 1
            : throw new ArgumentException($"The slide must be a number, not {Number(number)}.", "slide");

    private Slide Existing(double number)
    {
        var target = Open();
        var index = Index(number);
        var count = target.Deck.Slides.Count;
        return index >= 0 && index < count
            ? target.Deck.Slides[index]
            : throw new ArgumentOutOfRangeException("slide",
                $"There is no slide {Number(number)}: the presentation has {count} {(count == 1 ? "slide" : "slides")}, numbered from 1.");
    }

    private string Number(double value) => arguments.Number(value);

    private string Text(double number, Func<Slide, PlaceholderRole> role) =>
        Read(() => Existing(number) is var slide && slide.Placeholder(role(slide)) is { } placeholder ? placeholder.Text.PlainText : string.Empty);

    private bool SetText(double number, Func<Slide, PlaceholderRole> role, string text)
    {
        var done = false;
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            if (slide.Placeholder(role(slide)) is null) return;
            target.Actions.SetSlideText(slide, role(slide), text ?? string.Empty);
            done = true;
        });
        return done;
    }

    private PlaceholderRole BodyRole(Slide slide) =>
        slide.Placeholder(PlaceholderRole.Body) is null && slide.Placeholder(PlaceholderRole.Subtitle) is not null
            ? PlaceholderRole.Subtitle
            : PlaceholderRole.Body;
}

public sealed class DeckScriptApi : IScriptApiSection
{
    public IEnumerable<ApiRootSpec> Roots { get; } =
    [
        new(ModuleKind.Presentations, "deck", "Presentation",
        [
            new("Name", "string", "Name: string", []),
            new("SlideCount", "number", "SlideCount: number", []),
            new("CurrentSlide", "number", "CurrentSlide: number", []),
            new("MacroCount", "number", "MacroCount: number", []),
            new("GoTo", "boolean", "GoTo(slide)", ["slide:slideNumber"]),
            new("AddSlide", "number", "AddSlide()", []),
            new("DeleteSlide", "boolean", "DeleteSlide(slide)", ["slide:slideNumber"]),
            new("Title", "string", "Title(slide)", ["slide:slideNumber"]),
            new("SetTitle", "boolean", "SetTitle(slide, text)", ["slide:slideNumber", "text:slideTitle"]),
            new("Body", "string", "Body(slide)", ["slide:slideNumber"]),
            new("SetBody", "boolean", "SetBody(slide, text)", ["slide:slideNumber", "text:slideBody"]),
            new("Notes", "string", "Notes(slide)", ["slide:slideNumber"]),
            new("SetNotes", "boolean", "SetNotes(slide, text)", ["slide:slideNumber", "text:slideNotes"]),
            new("Hide", "boolean", "Hide(slide, hidden)", ["slide:slideNumber", "hidden:flag"]),
            new("SlideInfo", "string", "SlideInfo(slide)", ["slide:slideNumber"], Reads: true, Diagnostic: true),
            new("Shapes", "string", "Shapes(slide)", ["slide:slideNumber"], Reads: true),
            new("Transition", "string", "Transition(slide)", ["slide:slideNumber"], Reads: true),
            new("Background", "string", "Background(slide)", ["slide:slideNumber"], Reads: true),
            new("RangeLinks", "string", "RangeLinks()", [], Reads: true),
            new("SetRangeLinkRefresh", "boolean", "SetRangeLinkRefresh(link, refresh)", ["link:rangeLinkNumber", "refresh:rangeLinkRefresh"]),
            new("Animations", "string", "Animations(slide)", ["slide:slideNumber"], Reads: true),
            new("Comments", "string", "Comments(slide)", ["slide:slideNumber"], Reads: true),
            new("Groups", "string", "Groups(slide)", ["slide:slideNumber"], Reads: true),
            new("Masters", "string", "Masters()", [], Reads: true),
            new("Sections", "string", "Sections()", [], Reads: true),
            new("ShowSettings", "string", "ShowSettings()", [], Reads: true),
            new("Sounds", "string", "Sounds()", [], Reads: true),
            new("MoveSlide", "boolean", "MoveSlide(slide, to)", ["slide:slideNumber", "to:slideNumber"]),
            new("DuplicateSlide", "number", "DuplicateSlide(slide)", ["slide:slideNumber"]),
            new("SetLayout", "boolean", "SetLayout(slide, layout)", ["slide:slideNumber", "layout:slideLayout"]),
            new("RenameSlide", "boolean", "RenameSlide(slide, name)", ["slide:slideNumber", "name:slideName"]),
            new("SetSection", "boolean", "SetSection(slide, name)", ["slide:slideNumber", "name:sectionName"]),
            new("SetShapeText", "boolean", "SetShapeText(slide, shape, text)", ["slide:slideNumber", "shape:shapeNumber", "text:shapeText"]),
            new("PlaceShape", "boolean", "PlaceShape(slide, shape, xCm, yCm, widthCm, heightCm)", ["slide:slideNumber", "shape:shapeNumber", "xCm:centimetres", "yCm:centimetres", "widthCm:centimetres", "heightCm:centimetres"]),
            new("SelectShape", "boolean", "SelectShape(slide, shape)", ["slide:slideNumber", "shape:shapeNumber"]),
            new("DeleteShape", "boolean", "DeleteShape(slide, shape)", ["slide:slideNumber", "shape:shapeNumber"]),
            new("SetTableCell", "boolean", "SetTableCell(slide, shape, row, column, text)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "column:columnNumber", "text:cellText"]),
            new("SetTransition", "boolean", "SetTransition(slide, kind, direction, durationMs)", ["slide:slideNumber", "kind:transitionKind", "direction:transitionDirection", "durationMs:milliseconds"]),
            new("SetBackgroundColor", "boolean", "SetBackgroundColor(slide, hex)", ["slide:slideNumber", "hex:optionalHex"]),
            new("SetAdvance", "boolean", "SetAdvance(slide, mode, afterMs)", ["slide:slideNumber", "mode:advanceMode", "afterMs:milliseconds"]),
            new("AddAnimation", "number", "AddAnimation(slide, shape, category, preset, trigger, delayMs, durationMs)", ["slide:slideNumber", "shape:shapeNumber", "category:animationCategory", "preset:animationPreset", "trigger:animationTrigger", "delayMs:milliseconds", "durationMs:milliseconds"]),
            new("SetAnimationTrigger", "boolean", "SetAnimationTrigger(slide, animation, shape)", ["slide:slideNumber", "animation:animationNumber", "shape:triggerShapeNumber"]),
            new("GroupAnimationText", "boolean", "GroupAnimationText(slide, animation, level)", ["slide:slideNumber", "animation:animationNumber", "level:textGroupLevel"]),
            new("SetAnimationTiming", "boolean", "SetAnimationTiming(slide, animation, delayMs, durationMs, repeat, repeatUntil, rewind)", ["slide:slideNumber", "animation:animationNumber", "delayMs:milliseconds", "durationMs:milliseconds", "repeat:animationRepeat", "repeatUntil:animationRepeatEnd", "rewind:flag"]),
            new("SetAnimationOptions", "boolean", "SetAnimationOptions(slide, animation, subtype, textBy, sound)", ["slide:slideNumber", "animation:animationNumber", "subtype:animationSubtype", "textBy:textIteration", "sound:deckSound"]),
            new("SetMotionPath", "boolean", "SetMotionPath(slide, animation, route)", ["slide:slideNumber", "animation:animationNumber", "route:motionPathData"]),
            new("MoveAnimation", "boolean", "MoveAnimation(slide, animation, to)", ["slide:slideNumber", "animation:animationNumber", "to:animationNumber"]),
            new("SetTransitionSound", "boolean", "SetTransitionSound(slide, sound, loop, stopPrevious)", ["slide:slideNumber", "sound:deckSound", "loop:flag", "stopPrevious:flag"]),
            new("SetMediaStart", "boolean", "SetMediaStart(slide, shape, start, delayMs)", ["slide:slideNumber", "shape:shapeNumber", "start:mediaStart", "delayMs:milliseconds"]),
            new("SetMediaPlayback", "boolean", "SetMediaPlayback(slide, shape, loop, stopAfterSlides, hideWhenStopped, rewind, fullScreen)", ["slide:slideNumber", "shape:shapeNumber", "loop:flag", "stopAfterSlides:slideSpan", "hideWhenStopped:flag", "rewind:flag", "fullScreen:flag"]),
            new("RemoveAnimation", "boolean", "RemoveAnimation(slide, animation)", ["slide:slideNumber", "animation:animationNumber"]),
            new("ClearAnimations", "number", "ClearAnimations(slide)", ["slide:slideNumber"], Destructive: true),
            new("AddComment", "boolean", "AddComment(slide, text)", ["slide:slideNumber", "text:commentText"]),
            new("DeleteComment", "boolean", "DeleteComment(slide, comment)", ["slide:slideNumber", "comment:commentNumber"]),
            new("RenameMaster", "boolean", "RenameMaster(master, name)", ["master:masterName", "name:masterNewName"]),
            new("RenameLayout", "boolean", "RenameLayout(master, layout, name)", ["master:masterName", "layout:layoutName", "name:layoutNewName"]),
            new("DuplicateLayout", "string", "DuplicateLayout(master, layout, name)", ["master:masterName", "layout:layoutName", "name:layoutCopyName"]),
            new("DeleteLayout", "boolean", "DeleteLayout(master, layout)", ["master:masterName", "layout:layoutName"]),
            new("DeleteUnusedLayouts", "number", "DeleteUnusedLayouts()", [], Destructive: true),
            new("DeleteMaster", "boolean", "DeleteMaster(master)", ["master:masterName"]),
            new("DeleteUnusedMasters", "number", "DeleteUnusedMasters()", [], Destructive: true),
            new("ApplyLayout", "boolean", "ApplyLayout(slide, master, layout)", ["slide:slideNumber", "master:masterName", "layout:layoutName"]),
            new("SetPlaceholderText", "boolean", "SetPlaceholderText(master, layout, role, text)", ["master:masterName", "layout:layoutName", "role:placeholderRole", "text:placeholderText"]),
            new("SetPlaceholderFormat", "boolean", "SetPlaceholderFormat(master, layout, role, bold, italic, sizePt, hex, align)", ["master:masterName", "layout:layoutName", "role:placeholderRole", "bold:bold", "italic:italic", "sizePt:points", "hex:optionalHex", "align:textAlign"]),
            new("SetMasterBackground", "boolean", "SetMasterBackground(master, hex)", ["master:masterName", "hex:optionalHex"]),
            new("SetLayoutBackground", "boolean", "SetLayoutBackground(master, layout, role)", ["master:masterName", "layout:layoutName", "role:colorRole"]),
            new("InsertTableRows", "boolean", "InsertTableRows(slide, shape, row, count)", ["slide:slideNumber", "shape:shapeNumber", "row:tableInsertRow", "count:lineCount"]),
            new("DeleteTableRows", "boolean", "DeleteTableRows(slide, shape, row, count)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "count:lineCount"]),
            new("InsertTableColumns", "boolean", "InsertTableColumns(slide, shape, column, count)", ["slide:slideNumber", "shape:shapeNumber", "column:tableInsertColumn", "count:lineCount"]),
            new("DeleteTableColumns", "boolean", "DeleteTableColumns(slide, shape, column, count)", ["slide:slideNumber", "shape:shapeNumber", "column:columnNumber", "count:lineCount"]),
            new("MergeTableCells", "boolean", "MergeTableCells(slide, shape, row, column, lastRow, lastColumn)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "column:columnNumber", "lastRow:lastRow", "lastColumn:lastColumn"]),
            new("SplitTableCell", "boolean", "SplitTableCell(slide, shape, row, column)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "column:columnNumber"]),
            new("SetTableCellRuns", "boolean", "SetTableCellRuns(slide, shape, row, column, runs)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "column:columnNumber", "runs:tableRuns"]),
            new("SetTableCellFill", "boolean", "SetTableCellFill(slide, shape, row, column, lastRow, lastColumn, hex)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "column:columnNumber", "lastRow:lastRow", "lastColumn:lastColumn", "hex:optionalHex"]),
            new("SetTableCellBorders", "boolean", "SetTableCellBorders(slide, shape, row, column, lastRow, lastColumn, hex, widthPt)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "column:columnNumber", "lastRow:lastRow", "lastColumn:lastColumn", "hex:optionalHex", "widthPt:lineWidth"]),
            new("SetTableCellMargins", "boolean", "SetTableCellMargins(slide, shape, row, column, lastRow, lastColumn, leftPt, rightPt, topPt, bottomPt)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "column:columnNumber", "lastRow:lastRow", "lastColumn:lastColumn", "leftPt:cellMargin", "rightPt:cellMargin", "topPt:cellMargin", "bottomPt:cellMargin"]),
            new("SetTableCellDirection", "boolean", "SetTableCellDirection(slide, shape, row, column, lastRow, lastColumn, direction)", ["slide:slideNumber", "shape:shapeNumber", "row:rowNumber", "column:columnNumber", "lastRow:lastRow", "lastColumn:lastColumn", "direction:cellDirection"]),
            new("SetTableStyle", "boolean", "SetTableStyle(slide, shape, style)", ["slide:slideNumber", "shape:shapeNumber", "style:tableStyle"]),
            new("SetTableBanding", "boolean", "SetTableBanding(slide, shape, headerRow, bandedRows, bandedColumns, firstColumn, lastColumn, totalRow)", ["slide:slideNumber", "shape:shapeNumber", "headerRow:tableHeaderRow", "bandedRows:tableBandedRows", "bandedColumns:tableBandedColumns", "firstColumn:tableFirstColumn", "lastColumn:tableLastColumn", "totalRow:tableTotalRow"]),
            new("InsertImage", "number", "InsertImage(slide, path)", ["slide:slideNumber", "path:imagePath"], ReadsFiles: true),
            new("InsertChart", "number", "InsertChart(slide, path, kind)", ["slide:slideNumber", "path:chartDataPath", "kind:chartKind"], ReadsFiles: true),
            new("InsertMedia", "number", "InsertMedia(slide, path)", ["slide:slideNumber", "path:mediaPath"], ReadsFiles: true),
            new("InsertTable", "number", "InsertTable(slide, rows, columns)", ["slide:slideNumber", "rows:count", "columns:count"]),
            new("AddTextBox", "number", "AddTextBox(slide, text, leftCm, topCm, widthCm, heightCm)", ["slide:slideNumber", "text:shapeText", "leftCm:centimetres", "topCm:centimetres", "widthCm:centimetres", "heightCm:centimetres"]),
            new("AddShape", "number", "AddShape(slide, kind, leftCm, topCm, widthCm, heightCm)", ["slide:slideNumber", "kind:shapeKind", "leftCm:centimetres", "topCm:centimetres", "widthCm:centimetres", "heightCm:centimetres"]),
        ]),
    ];
}

public sealed class DeckScriptGlobals(
    IScriptDispatcher dispatcher,
    IScriptOutput output,
    IStatusBarService status,
    DeckScriptHost host,
    IScriptCommands commands,
    PulseOffice.Scripting.IScriptValueText values,
    DeckFacade deck,
    ScriptFilesFacade files) : IModuleScriptGlobals
{
    public ModuleKind Module => ModuleKind.Presentations;

    public IReadOnlyDictionary<string, object> Globals { get; } = new Dictionary<string, object>
    {
        ["app"] = new AppFacade(dispatcher, output, status, host, commands, ModuleKind.Presentations, values),
        ["deck"] = deck,
        ["files"] = files,
    };
}
