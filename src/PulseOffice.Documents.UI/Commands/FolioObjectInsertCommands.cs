using PulseOffice.Document.Embedding;
using PulseOffice.Document.Forms;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioObjectInsertCommands(
    IActiveFolioContext context,
    IFolioObjectEditing objects,
    IFolioCaretRoom room,
    IDialogService dialogs,
    ITextCatalog texts,
    IFontworkPrompt fontwork,
    PulseOffice.UI.Controls.Prompts.IQrCodePrompt qrCodes,
    PulseOffice.UI.Controls.Charts.IEmbeddedChartPrompt charts,
    PulseOffice.Formulas.Editor.IFormulaPrompt formulas,
    PulseOffice.UI.Controls.Objects.IPackagedFilePrompt packages,
    IFormControlCatalog controls,
    IFormControlNaming naming,
    IFormControlSizing sizing,
    IAssetLibrary assets,
    PulseOffice.UI.Controls.Forms.IFormDesignMode design,
    IDimensionLineTemplate dimensions,
    IFolioDrawingTools drawing,
    IShapeChooser shapes,
    IFolioObjectActivation activation,
    PulseOffice.UI.Controls.Formulas.IFormulaObjectRenderer formulaSizes,
    PulseOffice.Documents.Styles.ITextTheme themes,
    PulseOffice.Charts.IChartAccents accents) : FolioCommandSet(context)
{
    private readonly IReadOnlyList<(string Key, ShapeSection Section)> _families =
    [
        ("basicShapes", ShapeSection.Basic),
        ("arrowShapes", ShapeSection.Arrows),
        ("symbolShapes", ShapeSection.Symbols),
        ("starShapes", ShapeSection.Stars),
        ("calloutShapes", ShapeSection.Callouts),
        ("flowChartShapes", ShapeSection.FlowChart),
    ];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Action(Insertion("folio.insert.textFrame"), editor => objects.InsertTextFrame(editor, room.Fitted(editor, Size(8, 3)))),
        Asynchronous("folio.insert.shape", ChooseShapeAsync),
        .. _families.Select(family => Asynchronous($"folio.insert.{family.Key}", ct => ShapeAsync(family.Section, ct)) with { Surface = CommandSurface.Palette }),
        Action(Insertion("folio.insert.line") with { Surface = CommandSurface.Palette }, InsertLine),
        Action(Insertion("folio.insert.dimensionLine") with { Surface = CommandSurface.Palette }, InsertDimensionLine),
        Asynchronous("folio.insert.chart", ChartAsync),
        Asynchronous("folio.insert.formula", FormulaAsync),
        Asynchronous("folio.insert.fontwork", FontworkAsync),
        Editing("folio.object.editFormula") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && activation.CanEditFormula(editor),
            Execute = async (_, ct) =>
            {
                if (Editor is { } editor) await activation.EditFormulaAsync(editor, ct).ConfigureAwait(true);
            },
        },
        Editing("folio.object.editFontwork") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && activation.CanEditFontwork(editor),
            Execute = async (_, ct) =>
            {
                if (Editor is { } editor) await activation.EditFontworkAsync(editor, ct).ConfigureAwait(true);
            },
        },
        Asynchronous("folio.insert.qrCode", QrAsync) with { Surface = CommandSurface.Advanced },
        Asynchronous("folio.insert.media", ct => PackageAsync(PackagedObjectKind.Media, ct)) with { ReachesOutsideDocument = true },
        Asynchronous("folio.insert.object", ct => PackageAsync(PackagedObjectKind.File, ct)) with { ReachesOutsideDocument = true, Surface = CommandSurface.Advanced },
        Asynchronous("folio.insert.gallery", GalleryAsync) with { Surface = CommandSurface.Advanced },
        .. controls.All.Select(descriptor => Action(Insertion($"folio.form.insert.{Slug(descriptor.Kind)}") with
        {
            Surface = CommandSurface.Advanced,
            IconKey = $"ledger.form.insert.{Slug(descriptor.Kind)}",
        }, editor => Control(editor, descriptor))),
    ];

    private CommandDefinition Insertion(string id) => Structure(id) with { Surface = CommandSurface.Common };

    private CommandDefinition Asynchronous(string id, Func<CancellationToken, Task> run) => Insertion(id) with { Execute = (_, ct) => run(ct) };

    private DocumentSize Size(double widthCm, double heightCm) => new(Twip.FromCentimeters(widthCm), Twip.FromCentimeters(heightCm));

    private string Id(FolioEditor editor) => editor.Document.NextId("emb");

    private string Slug(FormControlKind kind) => char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString()[1..];

    private async Task ShapeAsync(ShapeSection section, CancellationToken ct)
    {
        if (await shapes.ChooseAsync(ShapeTools(), section, ct).ConfigureAwait(true) is { } kind) InsertShape(kind);
    }

    private async Task ChooseShapeAsync(CancellationToken ct)
    {
        if (await shapes.ChooseAsync(ShapeTools(), ct).ConfigureAwait(true) is { } kind) InsertShape(kind);
    }

    private IReadOnlyList<ShapeTool> ShapeTools() =>
    [
        Tool("folio.insert.dimensionLine", () => { if (Editor is { } editor) InsertDimensionLine(editor); }),
        .. FolioDrawCommands.Pens.Where(pen => pen.Id.StartsWith("folio.draw.", StringComparison.Ordinal))
            .Select(pen => Tool(pen.Id, () => drawing.Choose(pen.Tool, pen.Filled))),
        .. FolioDrawCommands.Connectors.Select(connector => Tool(connector.Id, () => drawing.ChooseConnector(connector.Kind))),
    ];

    private ShapeTool Tool(string id, Action run) => new(id, $"command.{id}.title", id, run);

    private void InsertShape(ShapeKind kind)
    {
        if (Editor is not { } editor) return;
        if (kind == ShapeKind.Line)
        {
            InsertLine(editor);
            return;
        }
        objects.Insert(editor, new ObjectInsertion(new ShapeObject { Id = Id(editor), Shape = kind }, room.Fitted(editor, Size(4, 3)), ObjectAnchorKind.Paragraph, WrapMode.Parallel));
    }

    private void InsertLine(FolioEditor editor) =>
        objects.Insert(editor, new ObjectInsertion(new ShapeObject { Id = Id(editor), Shape = ShapeKind.Line }, room.Fitted(editor, Size(6, 0.5)), ObjectAnchorKind.Paragraph, WrapMode.Through));

    private void InsertDimensionLine(FolioEditor editor) =>
        objects.Insert(editor, new ObjectInsertion(dimensions.Create(Id(editor)), room.Fitted(editor, dimensions.Size), ObjectAnchorKind.Paragraph, WrapMode.Through));

    private async Task ChartAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var palette = themes.Of(editor.Document) is { IsNeutral: false } theme ? new PulseOffice.Charts.ChartColourSet(theme.Accents) : null;
        if (await charts.CreateAsync(Id(editor), editor.Services.Cultures.For(editor.Document.Language), palette, ct).ConfigureAwait(true) is not { } chart) return;
        objects.Insert(editor, new ObjectInsertion(palette is null ? chart : accents.Coloured(chart, palette), room.Fitted(editor, Size(14, 9)), ObjectAnchorKind.Paragraph, WrapMode.None));
    }

    private async Task FormulaAsync(CancellationToken ct)
    {
        if (Editor is { } selected && activation.CanEditFormula(selected))
        {
            await activation.EditFormulaAsync(selected, ct).ConfigureAwait(true);
            return;
        }
        if (await formulas.AskAsync(string.Empty, "command.folio.insert.formula.title", ct).ConfigureAwait(true) is not { } expression || Editor is not { } editor) return;
        var formula = new FormulaObject { Id = Id(editor), Expression = expression, FontSize = editor.EffectiveRun().FontSize ?? 12 };
        var size = formulaSizes.NaturalSize(formula);
        objects.Insert(editor, new ObjectInsertion(formula with { NaturalSize = size }, size, ObjectAnchorKind.AsCharacter, WrapMode.None));
    }

    private async Task FontworkAsync(CancellationToken ct)
    {
        if (await fontwork.CreateAsync("command.folio.insert.fontwork.title", ct).ConfigureAwait(true) is not { } art || Editor is not { } editor) return;
        objects.Insert(editor, new ObjectInsertion(art with { Id = Id(editor) }, room.Fitted(editor, Size(12, 4)), ObjectAnchorKind.Paragraph, WrapMode.TopAndBottom));
    }

    private async Task QrAsync(CancellationToken ct)
    {
        if (await qrCodes.CreateAsync("command.folio.insert.qrCode.title", ct).ConfigureAwait(true) is not { } code || Editor is not { } editor) return;
        objects.Insert(editor, new ObjectInsertion(code with { Id = Id(editor) }, room.Fitted(editor, Size(4, 4)), ObjectAnchorKind.AsCharacter, WrapMode.None));
    }

    private async Task PackageAsync(PackagedObjectKind kind, CancellationToken ct)
    {
        if (Editor is not { } editor || await packages.PickAsync(kind, Id(editor), ct).ConfigureAwait(true) is not { } packaged) return;
        var size = room.Fitted(editor, kind == PackagedObjectKind.Media ? Size(8, 4.5) : Size(5, 2));
        objects.Insert(editor, new ObjectInsertion(packaged with { NaturalSize = size }, size, ObjectAnchorKind.AsCharacter, WrapMode.None));
    }

    private async Task GalleryAsync(CancellationToken ct)
    {
        var chosen = await dialogs.ShowAsync<VectorAsset>(
            new AssetPickerView(assets, texts),
            new DialogOptions { TitleKey = "command.folio.insert.gallery.title", PreferredWidth = 620 }, ct).ConfigureAwait(true);
        if (chosen is null || Editor is not { } editor) return;
        objects.Insert(editor, new ObjectInsertion(new VectorGraphicObject { Id = Id(editor), Asset = chosen, RecolorHex = chosen.IsRecolorable ? "#334155" : null },
            room.Fitted(editor, Size(3, 3)), ObjectAnchorKind.AsCharacter, WrapMode.None));
    }

    private void Control(FolioEditor editor, FormControlDescriptor descriptor)
    {
        var taken = editor.Document.Objects.All.Select(item => item.Content).OfType<EmbeddedContent>().Select(content => content.Value)
            .OfType<FormControlObject>().Select(control => control.Properties.Name);
        var name = naming.NextName(descriptor.Kind, taken);
        var properties = controls.Create(descriptor.Kind, name);
        var size = sizing.InitialSize(descriptor, properties);
        var control = new FormControlObject
        {
            Id = Id(editor),
            ControlKind = descriptor.Kind,
            NaturalSize = size,
            Properties = properties,
        };
        objects.Insert(editor, new ObjectInsertion(control, size, ObjectAnchorKind.AsCharacter, WrapMode.None));
        design.Set(true);
    }
}
