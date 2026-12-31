using PulseOffice.Charts;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Links;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Controls.Tables.Insert;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed class DeckInsertCommands(
    IActiveDeckContext context, ITextCatalog texts,
    IDeckFileInsertion insertion,
    PulseOffice.UI.Controls.Prompts.IQrCodePrompt qrCodes,
    PulseOffice.UI.Controls.Charts.IEmbeddedChartPrompt charts,
    PulseOffice.UI.Controls.Objects.IPackagedFilePrompt packages,
    IFreeAreaPlacement placement,
    IContentSlots slots,
    ITableInsertPrompt tables,
    IDeckTableLooks tableLooks,
    IHyperlinkPrompt hyperlinks,
    PulseOffice.Foundation.Identity.IUserIdentity identity,
    IDimensionLineTemplate dimensions,
    PulseOffice.Text.Rich.ITextCultures cultures,
    IDeckDrawingState drawing,
    IShapeChooser shapes,
    PulseOffice.UI.Controls.Review.ICommentBalloon balloons,
    PulseOffice.Formulas.Editor.IFormulaPrompt formulas,
    IThemeColourFollower themeColours,
    IDeckCommentPlacement? commentPlacement = null,
    PulseOffice.Shell.ILinkedDocumentCreator<Presentation>? linkedDocuments = null,
    DeckActionButtonCommands? actionButtons = null,
    PulseOffice.UI.Controls.Formulas.IFormulaObjectRenderer? formulaSizes = null) : DeckCommandSet(context)
{
    private const double SlideFormulaPoints = 28;

    private static readonly (string Id, ShapeKind Kind)[] Shapes =
    [
        ("rectangle", ShapeKind.Rectangle),
        ("roundedRectangle", ShapeKind.RoundedRectangle),
        ("ellipse", ShapeKind.Ellipse),
        ("triangle", ShapeKind.Triangle),
        ("diamond", ShapeKind.Diamond),
        ("hexagon", ShapeKind.Hexagon),
        ("star5", ShapeKind.Star5),
        ("arrowRight", ShapeKind.ArrowRight),
        ("chevron", ShapeKind.Chevron),
        ("callout", ShapeKind.Callout),
        ("line", ShapeKind.Line),
    ];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        .. Shapes.Select(entry => Insert($"deck.insert.shape.{entry.Id}",
            _ => new ShapeObject { Id = NewId(), Shape = entry.Kind }, 8, 5) with { Surface = CommandSurface.Ribbon | CommandSurface.Palette }),
        Insert("deck.insert.shape.dimensionLine", _ => dimensions.Create(NewId()),
            dimensions.Size.Width.ToCentimeters(), dimensions.Size.Height.ToCentimeters()) with { Surface = CommandSurface.Ribbon | CommandSurface.Palette },

        Prototype("deck.insert.textBox") with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide) InsertTextBox(t, slide);
                return Task.CompletedTask;
            },
        },

        Prototype("deck.insert.shape.gallery") with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && (t.CurrentSlide() is not null || t.MasterSurface() is not null),
            Execute = (_, ct) => ChooseShapeAsync(ct),
        },
        Gallery("deck.insert.symbolShapes", ShapeSection.Symbols),
        Gallery("deck.insert.flowChartShapes", ShapeSection.FlowChart),

        Prototype("deck.insert.image") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && (t.CurrentSlide() is not null || t.MasterSurface() is not null),
            Execute = (_, ct) => insertion.InsertImageAsync(ct),
        },

        Prototype("deck.insert.formula") with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, ct) => FormulaAsync(ct),
        },

        Prototype("deck.insert.chart") with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, ct) => ChartAsync(ct),
        },

        Prototype("deck.insert.table") with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            RibbonControl = new TableGridSpec(TableLimits.MaxRows, TableLimits.MaxColumns),
            Execute = (command, ct) => TableAsync(command.Argument as RibbonTableSize, ct),
        },

        Prototype("deck.insert.qr") with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, ct) => QrAsync(ct),
        },

        Prototype("deck.insert.object") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, ct) => InsertObjectAsync(ct),
        },

        Prototype("deck.insert.hyperlink") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is not null,
            Execute = (_, ct) => HyperlinkAsync(ct),
        },

        Prototype("deck.insert.comment") with
        {
            DefaultGesture = "Ctrl+Alt+M",
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, _) => { Comment(); return Task.CompletedTask; },
        },

        Prototype("deck.object.delete") with
        {
            Irreversible = true,
            Surface = CommandSurface.Common,
            DefaultGesture = "Delete",
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t
                && (t.MotionPath() is not null || t.Selected() is ObjectElement or MediaElement),
            Execute = (_, _) =>
            {
                if (Context.Target?.MotionPath() is { } path) path.Delete();
                else if (Context.Target is { } t && t.CurrentSlide() is { } slide
                    && t.Selected() is { } element and (ObjectElement or MediaElement))
                    t.Actions.DeleteElements(slide,
                        [.. t.SelectedMany().Where(selected => selected is ObjectElement or MediaElement).DefaultIfEmpty(element).Distinct()],
                        "deck.action.deleteObject");
                return Task.CompletedTask;
            },
        },
    ];

    private string NewId() => Guid.NewGuid().ToString("N");

    private async Task InsertObjectAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t || t.CurrentSlide() is null) return;
        if (await packages.PickAsync(PackagedObjectKind.File, NewId(), ct).ConfigureAwait(true) is not { } packaged) return;
        if (Context.Target is { } target && target.CurrentSlide() is { } slide) InsertContent(target, slide, packaged, 6, 4);
    }

    private void Comment()
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide) return;
        var (x, y) = (commentPlacement ?? new DeckCommentPlacement()).Place(t.Deck.Size, t.CommentPoint(), t.Selected());
        if (t.CommentAnchor(x, y) is not { } anchor) return;
        balloons.Show(new PulseOffice.UI.Controls.Review.CommentBalloonRequest(anchor, PulseOffice.UI.Controls.Review.CommentBalloonKind.New), typed => AddComment(t, slide, typed, x, y));
    }

    private void AddComment(DeckTarget t, Slide slide, string typed, PulseOffice.Foundation.Units.Twip x, PulseOffice.Foundation.Units.Twip y)
    {
        if (typed.Trim() is not { Length: > 0 } text || Context.Target != t || !Holds(t, slide)) return;
        t.Actions.AddComment(slide, new PulseOffice.Presentations.SlideComment
        {
            Id = NewId(),
            Author = identity.Name,
            Text = text,
            X = x,
            Y = y,
        });
    }

    private readonly IReadOnlyList<(string Address, InteractionKind Kind, string Key)> _jumps =
    [
        ("deck:first", InteractionKind.FirstSlide, "first"),
        ("deck:previous", InteractionKind.PreviousSlide, "previous"),
        ("deck:next", InteractionKind.NextSlide, "next"),
        ("deck:last", InteractionKind.LastSlide, "last"),
    ];

    private async Task HyperlinkAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide || t.Selected() is not { } element) return;

        var current = slide.Interaction(element.Id);
        var request = new LinkRequest("command.deck.insert.hyperlink.title")
        {
            Address = Address(current),
            ShowsText = false,
            ShowsTip = true,
            Tip = current?.Tip,
            Places = Places(t.Deck),
            CanRemove = current is not null && current.Kind != InteractionKind.None,
            CreateDocument = linkedDocuments is null ? null : linkedDocuments.CreateAsync,
        };
        if (await hyperlinks.AskAsync(request, ct).ConfigureAwait(true) is not { } choice) return;
        t.Actions.SetInteraction(slide, element.Id, choice.Remove ? null : Interaction(element.Id, choice));
    }

    private string Address(InteractiveAction? action) => action switch
    {
        null => string.Empty,
        { Kind: InteractionKind.Hyperlink } => action.Reference ?? string.Empty,
        { Kind: InteractionKind.GoToSlide } => action.Reference ?? string.Empty,
        _ => _jumps.FirstOrDefault(jump => jump.Kind == action.Kind).Address ?? string.Empty,
    };

    private InteractiveAction Interaction(string elementId, LinkChoice choice) =>
        Untipped(elementId, choice) with { Tip = choice.Tip is { Length: > 0 } tip ? tip : null };

    private InteractiveAction Untipped(string elementId, LinkChoice choice)
    {
        if (choice.Kind != LinkKind.Place)
            return new InteractiveAction { TargetId = elementId, Kind = InteractionKind.Hyperlink, Reference = choice.Address };
        var jump = _jumps.FirstOrDefault(entry => entry.Address == choice.Address);
        return jump.Address is null
            ? new InteractiveAction { TargetId = elementId, Kind = InteractionKind.GoToSlide, Reference = choice.Address }
            : new InteractiveAction { TargetId = elementId, Kind = jump.Kind };
    }

    private IReadOnlyList<LinkPlace> Places(Presentation deck)
    {
        var slides = deck.Slides.Select((slide, index) => new LinkPlace(SlideTitle(slide, index), slide.Id, "link.place.slide")).ToList();
        return
        [
            .. _jumps.Select(jump => new LinkPlace(texts["link.place." + jump.Key], jump.Address, "link.place." + jump.Key)),
            new LinkPlace(texts["link.place.slides"], string.Empty, "link.place.slide") { Selectable = false, Children = slides },
        ];
    }

    private string SlideTitle(Slide slide, int index)
    {
        var number = (index + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
        return slide.Placeholder(PlaceholderRole.Title)?.Text.PlainText.Trim() is { Length: > 0 } title
            ? texts.Format("link.place.slide", number, title)
            : texts.Format("link.place.slide.untitled", number);
    }

    private CommandDefinition Gallery(string id, ShapeSection section) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Palette,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && (t.CurrentSlide() is not null || t.MasterSurface() is not null),
            Execute = (_, ct) => ChooseShapeAsync(ct, section),
        };

    private async Task QrAsync(CancellationToken ct)
    {
        if (await qrCodes.CreateAsync("command.deck.insert.qr.title", ct).ConfigureAwait(true) is not { } code) return;
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide) return;

        InsertContent(t, slide, code with { Id = NewId() }, 6, 6);
    }

    private async Task ChooseShapeAsync(CancellationToken ct, ShapeSection? section = null)
    {
        if (await shapes.ChooseAsync(ShapeTools(), section, ct).ConfigureAwait(true) is not { } kind) return;
        if (Context.Target is not { } t) return;
        if (t.CurrentSlide() is { } slide) InsertContent(t, slide, new ShapeObject { Id = NewId(), Shape = kind }, 8, 5);
        else if (t.MasterSurface() is { } surface) PlaceOnMaster(t, surface, new ShapeObject { Id = NewId(), Shape = kind }, 8, 5);
    }

    private IReadOnlyList<ShapeTool> ShapeTools() =>
    [
        new("deck.insert.shape.dimensionLine", "command.deck.insert.shape.dimensionLine.title", "deck.insert.shape.dimensionLine", () =>
        {
            if (Context.Target is { } t && t.CurrentSlide() is { } slide)
                InsertContent(t, slide, dimensions.Create(NewId()), dimensions.Size.Width.ToCentimeters(), dimensions.Size.Height.ToCentimeters());
        }),
        .. DeckDrawCommands.Pens.Select(pen => new ShapeTool($"deck.draw.{pen.Id}", $"command.deck.draw.{pen.Id}.title", pen.IconKey, () => drawing.Choose(pen.Pen, pen.Filled))),
        .. actionButtons?.ShapeTools() ?? [],
    ];

    private async Task ChartAsync(CancellationToken ct)
    {
        if (Context.Target is not { } deck) return;
        var colours = deck.CurrentSlide() is { } current ? deck.Deck.ThemeOf(current).Colors : deck.Deck.Theme.Colors;
        var palette = new PulseOffice.Charts.AccentChartPalette([colours.Accent1, colours.Accent2, colours.Accent3, colours.Accent4, colours.Accent5, colours.Accent6]);
        if (await charts.CreateAsync(NewId(), cultures.For(deck.Deck.TextLanguage), palette, ct).ConfigureAwait(true) is not { } chart) return;
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide) return;

        InsertContent(t, slide, chart, 14, 9, intoPlaceholder: true);
    }

    private TableInsertLimits TableLimits { get; } = new(100, 30);

    private async Task TableAsync(RibbonTableSize? quick, CancellationToken ct)
    {
        if (Context.Target?.CurrentSlide() is null) return;
        var choice = quick is { } size
            ? tables.Quick(size.Rows, size.Columns, TableLimits)
            : await tables.AskAsync(new TableInsertRequest("command.deck.insert.table.title") { Limits = TableLimits }, ct).ConfigureAwait(true);
        if (choice is null || Context.Target is not { } t || t.CurrentSlide() is not { } slide) return;
        var body = Math.Max(choice.HeaderRow ? choice.Rows - 1 : choice.Rows, 0);
        var table = new DataTableObject
        {
            Id = NewId(),
            Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
            Snapshot = new DataSnapshot
            {
                Columns = [.. Enumerable.Range(1, choice.Columns).Select(index => new DataColumn(string.Empty, DataValueKind.Text))],
                Rows = [.. Enumerable.Range(0, body).Select(_ => (IReadOnlyList<object?>)[.. Enumerable.Repeat<object?>(string.Empty, choice.Columns)])],
            },
            Layout = TableLayout.EvenColumns(choice.Columns),
        };
        InsertContent(t, slide, tableLooks.Apply(table, quick is null ? choice.Look : tableLooks.Themed(t.Deck.ThemeOf(slide)), choice.HeaderRow, choice.Banding), 16, 0, intoPlaceholder: true);
        t.EditTableCell();
    }

    private CommandDefinition Insert(string id, Func<DeckTarget, EmbeddedObject> build, double widthCm, double heightCm) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && (t.CurrentSlide() is not null || t.MasterSurface() is not null),
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide)
                    InsertContent(t, slide, build(t), widthCm, heightCm);
                else if (Context.Target is { } master && master.MasterSurface() is { } surface)
                    PlaceOnMaster(master, surface, build(master), widthCm, heightCm);
                return Task.CompletedTask;
            },
        };

    private void PlaceOnMaster(DeckTarget t, IDeckMasterSurface surface, EmbeddedObject content, double widthCm, double heightCm)
    {
        var w = Twip.FromCentimeters(widthCm);
        var h = Twip.FromCentimeters(heightCm);
        surface.Place(themeColours.New(new ObjectElement { Id = content.Id, Bounds = FreeArea(t, surface.Slide, w, h), Content = content }, t.Deck.ThemeOf(surface.Slide)));
    }

    private void InsertTextBox(DeckTarget t, Slide slide)
    {
        var width = Twip.FromCentimeters(10);
        var height = Twip.FromCentimeters(1.6);

        var element = new TextElement
        {
            Id = NewId(),
            Bounds = FreeArea(t, slide, width, height),
            ZOrder = slide.Elements.Count,
            Text = new RichText(PlaceholderRole.Free, [new TextParagraph(string.Empty) { FontSize = 18, Direction = texts.IsRightToLeft ? PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft : null }])
            {
                Frame = TextFrame.Default with { Autofit = TextAutofit.ResizeShape },
            },
        };

        t.Actions.InsertElement(slide, element);
        t.Select([element]);
        t.EditText(element.Id);
    }

    private DocumentRect FreeArea(DeckTarget t, Slide slide, Twip width, Twip height) =>
        placement.Place(
            new DocumentSize(t.Deck.Size.Width, t.Deck.Size.Height),
            new DocumentSize(width, height),
            slide.Elements.Select(element => element.Bounds));

    private async Task FormulaAsync(CancellationToken ct)
    {
        var existing = Context.Target?.Selected() as ObjectElement is { Content: FormulaObject chosen } ? chosen.Expression : string.Empty;
        if (await formulas.AskAsync(existing, "command.deck.insert.formula.title", ct).ConfigureAwait(true) is not { } expression) return;
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide) return;

        if (t.Selected() is ObjectElement { Content: FormulaObject formula } placed)
        {
            if (formula.Expression != expression)
                t.Actions.ReplaceElement(slide, placed with { Content = formula with { Expression = expression } }, "history.formula.edit");
            return;
        }

        var created = new FormulaObject { Id = NewId(), Expression = expression, FontSize = SlideFormulaPoints };
        var size = formulaSizes?.NaturalSize(created) ?? FormulaObject.StandardSize;
        InsertContent(t, slide, created with { NaturalSize = size }, size.Width.Value / Twip.PerCentimeter, size.Height.Value / Twip.PerCentimeter);
    }

    private void InsertContent(DeckTarget t, Slide slide, EmbeddedObject content, double widthCm, double heightCm, bool intoPlaceholder = false)
    {
        if (heightCm <= 0 && content is DataTableObject table)
            heightCm = TableMetrics.TotalHeight(table) / 72.0 * 2.54;
        var w = Twip.FromCentimeters(widthCm);
        var h = Twip.FromCentimeters(heightCm);

        if (intoPlaceholder && slots.For(slide, new DocumentSize(t.Deck.Size.Width, t.Deck.Size.Height), new DocumentSize(w, h)).Placeholder is { } placeholder)
        {
            var box = placeholder.Bounds;
            var height = content is DataTableObject ? new Twip(Math.Min(h.Value, box.Height.Value)) : box.Height;
            var taking = new ObjectElement
            {
                Id = content.Id,
                Bounds = new DocumentRect(box.Left, box.Top, box.Width, height),
                ZOrder = placeholder.ZOrder,
                Content = content,
            };
            t.Actions.ReplaceElementsWith(slide, [placeholder.Id], taking, content switch { DataTableObject => "deck.action.insertTable", PulseOffice.Charts.ChartDefinition => "deck.action.insertChart", PulseOffice.Drawing.Assets.RasterImageObject => "deck.action.insertPicture", _ => "deck.action.insertObject" });
            t.Select([taking]);
            return;
        }

        var element = new ObjectElement
        {
            Id = content.Id,
            Bounds = FreeArea(t, slide, w, h),
            ZOrder = slide.Elements.Count,
            Content = content,
        };

        t.Actions.InsertObject(slide, element);
        t.Select([element]);
    }
}
