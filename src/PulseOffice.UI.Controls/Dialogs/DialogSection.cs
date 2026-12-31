using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using PulseOffice.Foundation.Text;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Dialogs;

public sealed class DialogSection : UserControl
{
    static DialogSection() => Avalonia.Automation.AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<DialogSection>(null);

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new PulseOffice.UI.Controls.Accessibility.FieldAutomationPeer(this, namedByField: false);

    private readonly StackPanel _rows;
    private readonly List<DialogRow> _all = [];

    private Func<DesignTokens.Metrics, double> _spacing = m => m.SpacingMedium;

    public DialogSection(string? title)
    {
        Title = string.IsNullOrWhiteSpace(title) ? null : title;

        _rows = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        if (Title is not null)
        {
            Caption = new TextBlock
            {
                Text = HeadingCase.Capitals(Title),
                FontWeight = Avalonia.Media.FontWeight.SemiBold,
            }.Spaced()
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall / 2))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
            AutomationProperties.SetName(this, Title);
            layout.Children.Add(Caption);
        }

        layout.Children.Add(_rows);
        Content = layout;
    }

    public string? Title { get; }

    public TextBlock? Caption { get; }

    public IReadOnlyList<DialogRow> Rows => _all;

    public double RowSpacing => _rows.Spacing;

    public void SpaceRows(Func<DesignTokens.Metrics, double> spacing)
    {
        _spacing = spacing ?? throw new ArgumentNullException(nameof(spacing));
        _rows.Sized(StackPanel.SpacingProperty, spacing);
        SpaceChecks();
    }

    public DialogRow Add(string? label, Control editor, DialogRowKind kind = DialogRowKind.Labelled,
        double editorWidth = DialogLayoutMeasures.EditorWidth, bool alignTop = false) =>
        Add(new DialogRow(label, editor, kind, editorWidth, alignTop));

    public DialogRow Add(DialogRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        _all.Add(row);
        _rows.Children.Add(row);
        SpaceChecks();
        return row;
    }

    private void SpaceChecks()
    {
        for (var index = 1; index < _all.Count; index++)
            if (_all[index].Editor is CheckBox && _all[index - 1].Editor is CheckBox)
                _all[index].Sized(DialogRow.MarginProperty, m => new Thickness(0, m.SpacingSmall / 2 - _spacing(m), 0, 0));
    }

    public double LabelWidth => _all.Count == 0 ? 0 : _all.Max(row => row.LabelWidth);

    public double SuggestedWidth(double labelWidth)
    {
        var widest = 0.0;
        foreach (var row in _all)
        {
            var width = row.Kind == DialogRowKind.Wide ? row.EditorWidth : labelWidth + InterfaceMetrics.GetCurrent(this).SpacingMedium + row.EditorWidth;
            widest = Math.Max(widest, width);
        }

        return widest;
    }
}
