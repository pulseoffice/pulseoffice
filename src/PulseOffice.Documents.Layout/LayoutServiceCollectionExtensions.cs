using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Inline;
using PulseOffice.Documents.Layout.Lines;
using PulseOffice.Documents.Layout.Measurement;
using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Layout;

public static class LayoutServiceCollectionExtensions
{
    public static IServiceCollection AddDocumentsLayout(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(new LayoutOptions());
        services.TryAddSingleton<PulseOffice.Drawing.Shapes.IShapeTextInk, PulseOffice.Drawing.Shapes.ShapeTextInk>();
        services.TryAddSingleton<IParagraphFillInk, ParagraphFillInk>();
        services.TryAddSingleton<PulseOffice.Drawing.Shapes.IShapeTextArea, PulseOffice.Drawing.Shapes.ShapeTextArea>();
        services.TryAddSingleton<IHyphenationPoints, NoHyphenation>();
        services.TryAddSingleton<IParagraphFlowSettings, ModelFlowSettings>();
        services.TryAddSingleton<IListLabels>(new ListLabels([new NumberMarker(), new BulletMarker()]));
        services.AddSingleton<INumberFormatter, ArabicNumbers>();
        services.AddSingleton<IFieldLayoutFactsFactory, FieldLayoutFactsFactory>();
        services.AddSingleton<INumberFormatter>(new LetterNumbers(false));
        services.AddSingleton<INumberFormatter>(new LetterNumbers(true));
        services.AddSingleton<INumberFormatter>(new RomanNumbers(false));
        services.AddSingleton<INumberFormatter>(new RomanNumbers(true));
        var systems = new NumberSystems();
        foreach (var system in Enum.GetValues<NumberSystem>())
            services.AddSingleton<INumberFormatter>(new SystemNumbers(Enum.Parse<PulseOffice.Documents.Styles.NumberFormat>(system.ToString()), system, systems));
        services.TryAddSingleton<IBulletGlyphs, BulletGlyphs>();
        services.AddSingleton<IListLabeling, ListLabeling>();
        services.AddSingleton<IRunFonts, RunFonts>();
        services.TryAddSingleton<ILineSpacingRules, LineSpacingRules>();
        services.AddSingleton<IHyphenationLimits, HyphenationLimits>();
        services.AddSingleton<ITextCaseMapping, TextCaseMapping>();
        services.AddSingleton<IAsianScriptRanges, AsianScriptRanges>();
        services.TryAddSingleton<IGlyphCoverage, FullGlyphCoverage>();
        services.TryAddSingleton<IFontFallback, NoFontFallback>();
        services.AddSingleton<IRunTypesetter, RunTypesetter>();
        services.AddSingleton<IDropCapShaper, DropCapShaper>();
        services.AddSingleton<IParagraphShaper, ParagraphShaper>();
        services.AddSingleton<IBulletPictureSizing, BulletPictureSizing>();
        services.AddSingleton<ITabResolver, TabResolver>();
        services.TryAddSingleton<PulseOffice.Foundation.Text.ISyllableClusters, PulseOffice.Foundation.Text.SyllableClusters>();
        services.TryAddSingleton<PulseOffice.Foundation.Text.IUnspacedWords, PulseOffice.Foundation.Text.UnspacedWords>();
        services.TryAddSingleton<ILineBreakOpportunities, IdeographicBreaks>();
        services.AddSingleton<ILineBreaker, LineBreaker>();
        services.TryAddSingleton<PulseOffice.Text.Rich.Bidi.IBidiClasses, PulseOffice.Text.Rich.Bidi.UnicodeBidiClasses>();
        services.TryAddSingleton<PulseOffice.Text.Rich.Bidi.IBidiMirroring, PulseOffice.Text.Rich.Bidi.BidiMirroring>();
        services.TryAddSingleton<PulseOffice.Text.Rich.Bidi.IBidiAlgorithm, PulseOffice.Text.Rich.Bidi.BidiAlgorithm>();
        services.TryAddSingleton<PulseOffice.Text.Rich.Bidi.IBidiReordering, PulseOffice.Text.Rich.Bidi.BidiReordering>();
        services.AddSingleton<ILineBidi, LineBidi>();
        services.AddSingleton<ILineComposer, LineComposer>();
        services.AddSingleton<IParagraphComposition, ParagraphComposition>();
        services.AddSingleton<PageGeometries>();
        services.AddSingleton<IContinuousLayout, ContinuousLayout>();
        services.AddSingleton<IPageGeometries, ViewPageGeometries>();
        services.TryAddSingleton<PulseOffice.Documents.Fields.ISequenceNumerals, PulseOffice.Documents.Fields.SequenceNumerals>();
        services.AddSingleton<IPageFieldText, PageFieldText>();
        services.AddSingleton<IPageNumberText, PageNumberText>();
        services.AddSingleton<IPageCountFields, PageCountFields>();
        services.AddSingleton<ISectionPageRuns, SectionPageRuns>();
        services.AddSingleton<IPageChapterRuns, PageChapterRuns>();
        services.TryAddSingleton(new PageFlowOptions());
        services.AddSingleton<IInlineInserter, InlineInserter>();
        services.AddSingleton<IBorderStrokes, BorderStrokes>();
        services.AddSingleton<IPageBackdrops, PageBackdrops>();
        services.AddSingleton<IParagraphDecorator, ParagraphDecorator>();
        services.AddSingleton<BlockStacker>();
        services.AddSingleton<IStoryComposer>(provider => provider.GetRequiredService<BlockStacker>());
        services.AddSingleton<ITableComposer>(provider => provider.GetRequiredService<BlockStacker>());
        services.AddSingleton<IObjectPlacement, ObjectPlacement>();
        services.AddSingleton<IWrapSegments, WrapSegments>();
        services.AddSingleton<IObjectOutlines, ObjectOutlines>();
        services.AddSingleton<IObjectObstacles, ObjectObstacles>();
        services.AddSingleton<IWrappedRows, WrappedRows>();
        services.AddSingleton<IStoryFloats, StoryFloats>();
        services.AddSingleton<IObjectBoxes, ObjectBoxes>();
        services.AddSingleton<IObjectStoriesFactory, ObjectStoriesFactory>();
        services.AddSingleton<IColumnBalancer, ColumnBalancer>();
        services.AddTransient<IParagraphEntries, ParagraphEntries>();
        services.AddSingleton<IChangeSpans, ChangeSpans>();
        services.TryAddSingleton<IMoveDisplayOptions, StandardMoveDisplayOptions>();
        services.AddTransient<IChangeMarkup, ChangeMarkup>();
        services.AddTransient<IPlaceholderMarkup, PlaceholderMarkup>();
        services.AddSingleton<IHiddenParagraphs, HiddenParagraphs>();
        services.TryAddSingleton<PulseOffice.Documents.Annotations.ISectionNoteCollection, PulseOffice.Documents.Annotations.SectionNoteCollection>();
        services.AddTransient<IFlowBuilder, FlowBuilder>();
        services.TryAddSingleton<PulseOffice.Formulas.IFormulaParser, PulseOffice.Formulas.FormulaParser>();
        services.TryAddSingleton<PulseOffice.Formulas.IFormulaLayout>(_ => new PulseOffice.Formulas.FormulaLayout());
        services.TryAddSingleton<PulseOffice.Formulas.IFormulaBaseline, PulseOffice.Formulas.FormulaBaseline>();
        services.TryAddSingleton<IInlineObjectBaseline, FormulaInlineBaseline>();
        services.AddTransient<ITableMeasure, TableMeasure>();
        services.AddTransient<IPageFrames, PageFrames>();
        services.AddSingleton<IPaginator, Paginator>();
        services.TryAddSingleton<ITextClusters, TextClusters>();
        services.AddSingleton<ILineOffsets, LineOffsets>();
        services.TryAddSingleton<ILayoutReadOnlyText, LayoutReadOnlyText>();
        services.AddSingleton<ILayoutQueries, LayoutQueries>();
        services.AddSingleton<ILineNumbers, LineNumbers>();
        services.AddSingleton<IStoryPlaces, StoryPlaces>();
        services.AddTransient<IDocumentLayoutEngine, DocumentLayoutEngine>();
        services.TryAddSingleton<IShapeStorySizes, ShapeStorySizes>();
        services.TryAddSingleton<PulseOffice.Drawing.Shapes.IConnectorRouter, PulseOffice.Drawing.Shapes.ConnectorRouter>();
        services.TryAddSingleton<PulseOffice.Drawing.Shapes.IConnectorFramer, PulseOffice.Drawing.Shapes.ConnectorFramer>();
        services.TryAddSingleton<IConnectorGlue, ConnectorGlue>();
        services.TryAddSingleton<Func<IDocumentLayoutEngine>>(provider => provider.GetRequiredService<IDocumentLayoutEngine>);
        services.AddSingleton<IPrintLayouts, PrintLayouts>();
        services.AddSingleton<INotePageRecord, NotePageRecord>();
        services.AddSingleton<IPagedLayoutEngines>(provider => new PagedLayoutEngines(paged =>
            ActivatorUtilities.CreateInstance<DocumentLayoutEngine>(provider, provider.GetRequiredService<PageGeometries>(), ActivatorUtilities.CreateInstance<PageFrames>(provider, paged), paged)));
        services.AddSingleton<PulseOffice.Documents.Annotations.INotePages, LaidOutNotePages>();

        return services;
    }
}
