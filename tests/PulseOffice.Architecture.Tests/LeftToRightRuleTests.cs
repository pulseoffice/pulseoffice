using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed class LeftToRightRuleTests
{
    private static readonly string[] Pictures = ["PictureSurface", "ThemedPictureSurface", "SpectrumSurface"];

    private static readonly HashSet<string> Surfaces = new(StringComparer.Ordinal)
    {
        "DeckOutlineEditor", "DeckView", "FolioView", "FooterPlaceholderOverlay", "FormulaPreview", "FormulaSample", "HeaderFooterZonesEditor", "InlineTextEditor",
        "LedgerViewLayout", "MediaView", "PictureSurface", "PresentationWindow", "RichTextField", "SheetGridView", "SlideView",
        "ThemedPictureSurface", "TitleBar", "DirectedElement",
    };

    private static readonly HashSet<string> CodeHolders = new(StringComparer.Ordinal)
    {
        "AgentConnectionField", "AllowedRangesView", "CertificatePicker", "ChartEditorFields", "ChartSeriesRanges", "ColorPickerView",
        "ConditionalRuleEditorView", "ConnectionManagerView", "DataImportView", "DirectedElement", "Entry", "ExternalQueryConsentView", "FormPromptView", "FormulaEditorView",
        "FunctionWizardView", "GoalSeekView", "HyperlinkView", "KeyCapsView", "LedgerCellEditing", "LedgerDialogView", "MacroEditorView",
        "NumberFormatPage", "PdfExportView", "PivotFieldPanel", "PivotFormulaEditor", "PrintSurfaceView", "RangeFieldControl", "ReferencePickBar", "RemoteBrowserView", "RemoteView",
        "SeriesView", "ShortcutEditorView", "SolverOptionField", "SparklineBoundField", "StartView", "TitleBar", "ValidationCriteriaEditor",
        "WorkbookLinksView",
    };

    private static readonly HashSet<string> DrawnMirrored = new(StringComparer.Ordinal)
    {
        "IconView", "InterfaceModeSketch", "OutlineSlideMarks", "PulseHeaderBackdrop", "SplashBackdrop", "SplashProgressTrack", "SwitchToggle",
        "TableSizeGrid", "TabStrip", "TextRangeHighlight",
    };

    private static readonly HashSet<string> LeftToRightText = new(StringComparer.Ordinal)
    {
        "CellEditorFacing", "CellTextComposer", "ChartAnalysisPainter", "ChromePainter", "DirectedElement", "DrawingSurface", "FontFileRunPainter",
        "FontworkRenderer", "FormattedRunPainter", "FormulaPainter", "GridHeaderPainter", "GridScrollBars", "InterfaceDirection",
        "LabelWidth", "LineNumberSampleView", "ListSampleView", "OutlineGutterPainter", "OutlineSlideMarks", "PageThumbnail",
        "ParagraphTypesetter", "ReadingDirection", "RulerStrip", "ScenePainter", "ThemePaletteThumbnail", "TypefaceMetrics",
    };

    private static IEnumerable<string> Users(string word, Func<Microsoft.CodeAnalysis.SyntaxNode, bool> uses) =>
        ParsedSources.Containing(word).SelectMany(file => file.Root.DescendantNodes().Where(uses)
            .Select(node => node.Ancestors().OfType<TypeDeclarationSyntax>().First().Identifier.Text)).Distinct();

    private static bool Calls(Microsoft.CodeAnalysis.SyntaxNode node, string method) =>
        node is MemberAccessExpressionSyntax access && access.Name.Identifier.Text == method;

    [Fact]
    public void Only_listed_surfaces_keep_the_left_to_right_direction() =>
        Assert.Empty(Users("KeepsLeftToRight", node => Calls(node, "KeepsLeftToRight")).Except(Surfaces));

    [Fact]
    public void Only_listed_views_hold_left_to_right_code() =>
        Assert.Empty(Users("HoldsCode", node => Calls(node, "HoldsCode")).Except(CodeHolders));

    [Fact]
    public void Only_listed_types_name_the_left_to_right_direction() =>
        Assert.Empty(Users("LeftToRight", node => node is MemberAccessExpressionSyntax { Name.Identifier.Text: "LeftToRight" } access
            && access.Expression.ToString().EndsWith("FlowDirection", StringComparison.Ordinal)).Except(LeftToRightText));

    [Fact]
    public void A_control_that_draws_itself_says_how_it_behaves_in_a_mirrored_interface()
    {
        var drawn = ParsedSources.Containing("DrawingContext").SelectMany(file => file.Root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            .Where(method => method.Identifier.Text == "Render" && method.ParameterList.Parameters is [{ Type: { } type }] && type.ToString() == "DrawingContext"
                && method.Modifiers.Any(modifier => modifier.Text == "override"))
            .Select(method => method.Ancestors().OfType<TypeDeclarationSyntax>().First())
            .Where(type => !Bases(type).Any(name => Pictures.Contains(name)))
            .Select(type => type.Identifier.Text)
            .AsSequential()
            .Except(DrawnMirrored).Except(Surfaces);

        Assert.Empty(drawn);
    }

    private static IEnumerable<string> Bases(TypeDeclarationSyntax type) =>
        type.BaseList?.Types.Select(entry => entry.Type.ToString().Split('.')[^1]) ?? [];
}
