using PulseOffice.Drawing.Shapes;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerGalleryCommands(
    IActiveSheetContext context,
    IDialogService dialogs,
    ITextCatalog texts,
    PulseOffice.Formulas.Editor.IFormulaPrompt formulas,
    PulseOffice.UI.Controls.Shapes.IFontworkPrompt fontwork,
    PulseOffice.UI.Controls.Prompts.IQrCodePrompt qrCodes,
    IAssetLibrary assets,
    ISidePanelHost panel,
    ISheetImageInsertion insertion,
    IShapeChooser shapes,
    ISheetObjectSpot spot,
    PulseOffice.UI.Controls.Formulas.IFormulaObjectRenderer? formulaSizes = null) : LedgerCommandSet(context)
{
    private const double SheetFormulaPoints = 11;

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Gallery("ledger.gallery.symbolShapes", ShapeSection.Symbols),
        Gallery("ledger.gallery.calloutShapes", ShapeSection.Callouts),
        Gallery("ledger.gallery.flowChartShapes", ShapeSection.FlowChart),

        Insert("ledger.insert.textBox", _ => TextBox()),
        Insert("ledger.insert.fontwork", ct => FontworkAsync(ct)),
        Prototype("ledger.object.editFontwork") with
        {
            MenuPath = "insert/object",
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ObjectSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.SelectedObject?.Content is PulseOffice.Drawing.Fontwork.FontworkObject,
            Execute = (_, ct) => EditFontworkAsync(ct),
        },
        Insert("ledger.insert.qrCode", ct => QrAsync(ct)),
        Insert("ledger.insert.formula", ct => FormulaAsync(ct)),

        Prototype("ledger.view.gallery") with
        {
            MenuPath = "insert/gallery",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => GalleryPanelAsync(ct),
        },

        Prototype("ledger.view.navigator") with
        {
            MenuPath = "view/panels",
            DefaultGesture = "F5",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, _) =>
            {
                panel.Show("navigator");
                return Task.CompletedTask;
            },
        },
    ];

    private CommandDefinition Gallery(string id, ShapeSection section) => Prototype(id) with
    {
        IconKey = id,
        MenuPath = "insert/shape",
        Surface = CommandSurface.Palette,
        RequiredState = DocumentState.DocumentOpen,
        ForbiddenState = DocumentState.ReadOnly,
        EnabledWhen = _ => Context.HasTarget,
        Execute = async (_, ct) =>
        {
            if (await shapes.ChooseAsync([], section, ct).ConfigureAwait(true) is not { } kind) return;

            Place(new ShapeObject { Id = Guid.NewGuid().ToString("N"), Shape = kind }, 4, 3);
        },
    };

    private CommandDefinition Insert(string id, Func<CancellationToken, Task> run) => Prototype(id) with
    {
        IconKey = id,
        MenuPath = "insert/object",
        Surface = CommandSurface.Advanced,
        RequiredState = DocumentState.DocumentOpen,
        ForbiddenState = DocumentState.ReadOnly,
        EnabledWhen = _ => Context.HasTarget,
        Execute = (_, ct) => run(ct),
    };

    private Task TextBox()
    {
        var placed = Place(
            new ShapeObject
            {
                Id = Guid.NewGuid().ToString("N"),
                Shape = ShapeKind.Rectangle,
                Style = ShapeStyle.Unfilled with
                {
                    Line = ShapeStyle.Default.Line with { ColorHex = "#94A3B8" },
                    Text = ShapeStyle.Unfilled.Text with { Horizontal = TextHorizontalPlacement.Left, Vertical = TextVerticalPlacement.Top },
                },
            },
            5,
            1.5);

        if (placed is not null) Context.EditShapeText(new ShapeTextRequest(placed, null) { Placeholder = texts["textBox.placeholder"] });
        return Task.CompletedTask;
    }

    private async Task FontworkAsync(CancellationToken ct)
    {
        if (await fontwork.CreateAsync("command.ledger.insert.fontwork.title", ct).ConfigureAwait(true) is { } art)
            Place(art, 12, 4);
    }

    public bool TryEditSelectedFontwork()
    {
        if (Context.SelectedObject?.Content is not PulseOffice.Drawing.Fontwork.FontworkObject) return false;
        _ = EditFontworkAsync(CancellationToken.None);
        return true;
    }

    private async Task EditFontworkAsync(CancellationToken ct)
    {
        if (Context.SelectedObject is not { Content: PulseOffice.Drawing.Fontwork.FontworkObject art } placed) return;
        if (await fontwork.EditAsync("command.ledger.object.editFontwork.title", art, ct).ConfigureAwait(true) is not { } edited || edited == art) return;
        if (Context.Workbook is not { } book) return;
        var sheet = book.Sheets[Context.SheetIndex];
        var index = sheet.Objects.IndexOf(placed);
        if (index < 0) return;
        var replacement = placed with { Content = edited };
        sheet.Objects[index] = replacement;
        Context.History?.Push(new Document.Commands.DelegateAction(
            texts["command.ledger.object.editFontwork.title"],
            redo: () => sheet.Objects[index] = replacement,
            undo: () => sheet.Objects[index] = placed));
        Context.SelectObject(replacement);
        Context.RequestRefresh();
    }

    private async Task QrAsync(CancellationToken ct)
    {
        if (await qrCodes.CreateAsync("command.ledger.insert.qrCode.title", ct).ConfigureAwait(true) is { } code)
            Place(code, 4, 4);
    }

    private async Task FormulaAsync(CancellationToken ct)
    {
        var existing = Context.SelectedObject?.Content is Document.Embedding.FormulaObject chosen
            ? chosen.Expression
            : string.Empty;

        if (await formulas.AskAsync(existing, "command.ledger.insert.formula.title", ct).ConfigureAwait(true) is not { } trimmed) return;

        if (Context.SelectedObject is { Content: Document.Embedding.FormulaObject formula } placed
            && Context.Workbook is { } book)
        {
            var sheet = book.Sheets[Context.SheetIndex];
            var index = sheet.Objects.IndexOf(placed);

            if (index >= 0)
            {
                var replacement = placed with { Content = formula with { Expression = trimmed } };

                sheet.Objects[index] = replacement;

                Context.History?.Push(new Document.Commands.DelegateAction(
                    texts["history.formula.edit"],
                    redo: () => sheet.Objects[index] = replacement,
                    undo: () => sheet.Objects[index] = placed));

                Context.SelectObject(replacement);
                Context.RequestRefresh();

                return;
            }
        }

        var id = Guid.NewGuid().ToString("N");

        var created = new Document.Embedding.FormulaObject { Id = id, Expression = trimmed, FontSize = SheetFormulaPoints };
        var size = formulaSizes?.NaturalSize(created) ?? Document.Embedding.FormulaObject.StandardSize;
        Place(created with { NaturalSize = size }, size.Width.Value / Twip.PerCentimeter, size.Height.Value / Twip.PerCentimeter);
    }

    private async Task GalleryPanelAsync(CancellationToken ct)
    {
        var chosen = await dialogs.ShowAsync<VectorAsset>(
            new PulseOffice.UI.Controls.Shapes.AssetPickerView(assets, texts),
            new DialogOptions { TitleKey = "command.ledger.view.gallery.title", PreferredWidth = 620 }, ct).ConfigureAwait(true);
        if (chosen is null) return;

        Place(new VectorGraphicObject
        {
            Id = Guid.NewGuid().ToString("N"),
            Asset = chosen,
            RecolorHex = chosen.IsRecolorable ? "#334155" : null,
        }, 3, 3);
    }

    private PlacedObject? Place(Document.Embedding.EmbeddedObject content, double width, double height)
    {
        if (Context.Workbook is not { } book) return null;
        var size = new DocumentSize(Twip.FromCentimeters(width), Twip.FromCentimeters(height));
        return insertion.Insert(new PlacedObject
        {
            Id = content.Id,
            Content = content,
            Anchor = spot.For(book.Sheets[Context.SheetIndex], Context.Selection, Context.VisibleCells, size),
            Size = size,
        }, texts["history.shape.insert"]);
    }
}
