using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Document.Commands;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerImageCommands(
    IActiveSheetContext context,
    IRasterImageFiles images,
    IStatusBarService status,
    PulseOffice.UI.Controls.Formatting.IFormatPanelOpener format,
    PulseOffice.UI.Controls.Formatting.IPictureTools pictures,
    ITextCatalog texts,
    IPictureCompression compression) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.object.format") with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => ObjectsEditable && Context.SelectedObject is not null,
            Execute = (_, _) => OpenFormat(null),
        },

        Prototype("ledger.object.positionSize") with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject is not null,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject is not null) ? null : "palette.unavailable.needsObject",
            Execute = (_, _) => OpenFormat("size"),
        },

        Command("ledger.image.originalSize", (_, placed, raster) =>
            placed with { Size = NaturalSize(raster) }),

        Command("ledger.image.fitToCell", (sheet, placed, _) =>
            placed with { Size = CellSize(sheet, placed), OffsetX = Twip.Zero, OffsetY = Twip.Zero }),

        Command("ledger.image.resetCrop", (_, placed, raster) =>
            placed with { Content = raster with { Crop = default } }),

        .. Enum.GetValues<ImageFilter>().Select(filter =>
            Command($"ledger.image.filter{filter}", (_, placed, raster) =>
                placed with { Content = raster with { Filter = filter } })),
    ];

    public IEnumerable<CommandDefinition> GetDialogCommands() =>
    [
        Prototype("ledger.image.save") with
        {
            ReachesOutsideDocument = true,
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            EnabledWhen = _ => Context.SelectedObject?.Content is RasterImageObject,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is RasterImageObject) ? null : "palette.unavailable.needsImage",
            Execute = (_, ct) => SaveAsync(ct),
        },

        Prototype("ledger.image.replace") with
        {
            ReachesOutsideDocument = true,
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is RasterImageObject,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is RasterImageObject) ? null : "palette.unavailable.needsImage",
            Execute = (_, ct) => ReplaceAsync(ct),
        },

        Prototype("ledger.image.color") with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is RasterImageObject,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is RasterImageObject) ? null : "palette.unavailable.needsImage",
            Execute = (_, _) => OpenFormat("picture"),
        },

        Prototype("ledger.image.tone") with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is RasterImageObject,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is RasterImageObject) ? null : "palette.unavailable.needsImage",
            Execute = (_, _) => OpenFormat("picture"),
        },

        Prototype("ledger.image.colorReplacer") with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is RasterImageObject,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is RasterImageObject) ? null : "palette.unavailable.needsImage",
            Execute = (_, _) => OpenFormat("replaceColours"),
        },

        Prototype("ledger.image.compress") with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is RasterImageObject,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is RasterImageObject) ? null : "palette.unavailable.needsImage",
            Execute = (_, ct) => CompressAsync(ct),
        },

        Prototype("ledger.image.altText") with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject is not null,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject is not null) ? null : "palette.unavailable.needsObject",
            Execute = (_, _) => OpenFormat("properties"),
        },

        Prototype("ledger.image.crop") with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is RasterImageObject,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is RasterImageObject) ? null : "palette.unavailable.needsImage",
            Execute = (_, _) =>
            {
                if (Context.SelectedObject is not null) pictures.Crop();
                return Task.CompletedTask;
            },
        },
    ];

    private Task OpenFormat(string? section)
    {
        if (Context.SelectedObject is not null) format.Open(section);
        return Task.CompletedTask;
    }

    private CommandDefinition Command(
        string id, Func<Worksheet, PlacedObject, RasterImageObject, PlacedObject> change) =>
        Prototype(id) with
        {
            MenuPath = "format/image",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is RasterImageObject,
            UnavailableReasonKeyWhen = _ => (Context.SelectedObject?.Content is RasterImageObject) ? null : "palette.unavailable.needsImage",
            Execute = (_, _) =>
            {
                Apply(id, change);
                return Task.CompletedTask;
            },
        };

    private void Apply(string id, Func<Worksheet, PlacedObject, RasterImageObject, PlacedObject> change)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.SelectedObject is not { Content: RasterImageObject raster } placed) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        var index = sheet.Objects.IndexOf(placed);
        if (index < 0) return;

        var updated = change(sheet, placed, raster);

        Replace(sheet, index, placed, updated, texts[$"command.{id}.title"]);
    }

    private void Replace(
        Worksheet sheet, int index, PlacedObject previous, PlacedObject updated, string description)
    {
        sheet.Objects[index] = updated;

        Context.History?.Push(new DelegateAction(
            description,
            redo: () => sheet.Objects[index] = updated,
            undo: () => sheet.Objects[index] = previous));

        Context.SelectObject(updated);
        Context.RequestRefresh();
    }

    private static DocumentSize NaturalSize(RasterImageObject raster) =>
        raster.PixelWidth > 0 && raster.PixelHeight > 0
            ? new DocumentSize(
                Twip.FromPoints(raster.PixelWidth * 72.0 / 96),
                Twip.FromPoints(raster.PixelHeight * 72.0 / 96))
            : raster.NaturalSize;

    private static DocumentSize CellSize(Worksheet sheet, PlacedObject placed) =>
        new(sheet.Layout.ColumnWidth(placed.Anchor.Column), sheet.Layout.RowHeight(placed.Anchor.Row));

    private async Task SaveAsync(CancellationToken ct)
    {
        if (Context.SelectedObject is not { Content: RasterImageObject raster } placed) return;

        if (await images.SaveAsync(raster, placed.Id, ct).ConfigureAwait(true) is { } name)
            status.Report(texts.Format("status.image.saved", name));
    }

    private async Task ReplaceAsync(CancellationToken ct)
    {
        if (await images.PickAsync(ct).ConfigureAwait(true) is not { } source) return;
        ApplyRaster("command.ledger.image.replace.title", raster => images.Replace(raster, source));
    }

    private async Task CompressAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook || Context.SelectedObject is not { Content: RasterImageObject raster } selected) return;
        var pictures = workbook.Sheets
            .SelectMany((sheet, sheetIndex) => sheet.Objects
                .Where(placed => placed.Content is RasterImageObject)
                .Select(placed => new CompressiblePicture(Key(sheetIndex, placed), (RasterImageObject)placed.Content, placed.Size)))
            .ToList();
        var chosen = new CompressiblePicture(Key(Context.SheetIndex, selected), raster, selected.Size);
        if (await compression.CompressAsync(chosen, pictures, ct).ConfigureAwait(true) is not { } changed) return;

        var edits = workbook.Sheets
            .SelectMany((sheet, sheetIndex) => sheet.Objects
                .Select((placed, index) => (Sheet: sheet, Index: index, Before: placed, Key: Key(sheetIndex, placed))))
            .Where(edit => changed.ContainsKey(edit.Key))
            .Select(edit => (edit.Sheet, edit.Index, edit.Before, After: edit.Before with { Content = changed[edit.Key] }))
            .ToList();
        if (edits.Count == 0) return;
        foreach (var edit in edits) edit.Sheet.Objects[edit.Index] = edit.After;
        Context.History?.Push(new DelegateAction(
            texts["command.ledger.image.compress.title"],
            redo: () => { foreach (var edit in edits) edit.Sheet.Objects[edit.Index] = edit.After; },
            undo: () => { foreach (var edit in edits) edit.Sheet.Objects[edit.Index] = edit.Before; }));
        if (edits.FirstOrDefault(edit => ReferenceEquals(edit.Before, selected)) is { After: { } after }) Context.SelectObject(after);
        Context.RequestRefresh();
    }

    private static string Key(int sheetIndex, PulseOffice.Sheets.PlacedObject placed) => sheetIndex + "/" + placed.Id;

    private void ApplyRaster(string titleKey, Func<RasterImageObject, RasterImageObject> change)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.SelectedObject is not { Content: RasterImageObject raster } placed) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        var index = sheet.Objects.IndexOf(placed);
        if (index < 0) return;

        Replace(sheet, index, placed, placed with { Content = change(raster) }, texts[titleKey]);
    }
}
