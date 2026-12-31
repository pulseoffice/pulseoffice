using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Dialogs;

public enum DialogRowKind { Labelled, Indented, Wide }

public sealed class DialogRow : Grid
{
    public const string LabelColumnGroup = "PulseDialogLabel";

    private const double TallEditor = 1.8;
    private const int OptionsMeasured = 40;

    private readonly double _editorWidth;
    private bool? _stacked;

    public DialogRow(string? label, Control editor, DialogRowKind kind = DialogRowKind.Labelled,
        double editorWidth = DialogLayoutMeasures.EditorWidth, bool alignTop = false)
    {
        ArgumentNullException.ThrowIfNull(editor);

        Kind = kind;
        Editor = editor;
        _editorWidth = editorWidth;
        AlignTop = alignTop;

        ColumnDefinitions =
        [
            new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = LabelColumnGroup },
            new ColumnDefinition(GridLength.Star),
        ];
        RowDefinitions = new RowDefinitions("Auto,Auto");

        if (kind == DialogRowKind.Labelled && !string.IsNullOrEmpty(label))
        {
            Label = new TextBlock
            {
                Text = label,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = alignTop ? VerticalAlignment.Top : VerticalAlignment.Center,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Sized(TextBlock.MaxWidthProperty, m => DialogLayoutMeasures.LabelMaxWidth * m.DialogScale);
            DimLabel();
            editor.PropertyChanged += (_, change) =>
            {
                if (change.Property == IsEnabledProperty) DimLabel();
            };
            Children.Add(Label);
            if (!alignTop && !editor.IsSet(VerticalAlignmentProperty)) editor.VerticalAlignment = VerticalAlignment.Center;
            if (string.IsNullOrEmpty(AutomationProperties.GetName(editor))) AutomationProperties.SetName(editor, label);
            AutomationProperties.SetLabeledBy(editor, Label);
        }

        Children.Add(editor);
        Place(stacked: false);
    }

    private void DimLabel() =>
        Label?.Themed(TextBlock.ForegroundProperty, Editor.IsEnabled ? Palette.Keys.TextSecondary : Palette.Keys.TextDisabled);

    public const int EditorColumn = 1;

    public DialogRowKind Kind { get; }

    public TextBlock? Label { get; }

    public Control Editor { get; }

    public double EditorWidth => Editor switch
    {
        INaturalWidth { NaturalWidth: > 0 } natural => Math.Max(_editorWidth, Math.Min(natural.NaturalWidth, DialogLayoutMeasures.WidestEditor)),
        ComboBox choice => Math.Max(_editorWidth, Math.Min(WidthOfOptions(choice), DialogLayoutMeasures.WidestChoice)),
        _ => _editorWidth,
    };

    private static double WidthOfOptions(ComboBox choice)
    {
        var longest = choice.Items.Select(item => item switch { string text => text, DescribedChoice described => described.Label, _ => string.Empty })
            .Where(text => text.Length > 0).OrderByDescending(text => text.Length).Take(OptionsMeasured).ToList();
        return longest.Count == 0 ? 0 : Math.Ceiling(longest.Max(WidthOf)) + DialogLayoutMeasures.ChoiceFrame;
    }

    private static double WidthOf(string text) =>
        new Text.LabelWidth(new ThemeInterfaceFont()).Of(text, DesignTokens.For(InterfaceDensity.Compact).FontSize);

    public bool AlignTop { get; private set; }

    public bool IsStacked => _stacked == true;

    public double LabelWidth
    {
        get
        {
            if (Label is null) return 0;
            Label.Measure(Size.Infinity);
            var shown = Math.Min(Label.MaxWidth, Label.DesiredSize.Width - Label.Margin.Right);
            var onOneLine = Math.Min(DialogLayoutMeasures.LabelMaxWidth, Math.Ceiling(WidthOf(Label.Text ?? string.Empty)));
            return Math.Max(Math.Max(shown, onOneLine), LabelColumnMinimum - Label.Margin.Right);
        }
    }

    public double LabelColumnWidth
    {
        get
        {
            if (Label is null) return 0;
            Label.Measure(Size.Infinity);
            return Label.DesiredSize.Width;
        }
    }

    public double LabelColumnMinimum
    {
        get => ColumnDefinitions[0].MinWidth;
        set => ColumnDefinitions[0].MinWidth = value;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var stacked = Kind != DialogRowKind.Wide
            && !double.IsInfinity(availableSize.Width)
            && availableSize.Width < DialogLayoutMeasures.StackRowsUnder * InterfaceMetrics.GetCurrent(this).DialogScale;
        Place(stacked);
        var size = base.MeasureOverride(availableSize);
        if (AlignTop || Label is null || Editor.DesiredSize.Height < InterfaceMetrics.GetCurrent(this).ControlHeight * TallEditor) return size;

        AlignTop = true;
        Label.VerticalAlignment = VerticalAlignment.Top;
        _stacked = null;
        Place(stacked);
        return base.MeasureOverride(availableSize);
    }

    private void Place(bool stacked)
    {
        if (_stacked == stacked) return;
        _stacked = stacked;

        if (Label is not null)
        {
            SetRow(Label, 0);
            SetColumn(Label, 0);
            SetColumnSpan(Label, stacked ? EditorColumn + 1 : 1);
            Label.Sized(TextBlock.MarginProperty, m => stacked
                ? new Thickness(0, 0, 0, m.SpacingSmall / 2)
                : new Thickness(0, AlignTop ? m.SpacingSmall : 0, m.SpacingMedium, 0));
        }

        var spanning = stacked || Kind == DialogRowKind.Wide;
        SetRow(Editor, stacked && Label is not null ? 1 : 0);
        SetColumn(Editor, spanning ? 0 : EditorColumn);
        SetColumnSpan(Editor, spanning ? EditorColumn + 1 : 1);
    }
}
