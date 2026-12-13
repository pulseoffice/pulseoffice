using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Lists;

public sealed record ChoiceListField(string Key, string Label, IReadOnlyList<string> Options, int Initial = 0) : CustomFormField(Key, Label)
{
    private const double ListHeight = 280;

    public override FormFieldEditor Create(ITextCatalog texts, DesignTokens.Metrics metrics)
    {
        var list = new ListBox { MaxHeight = ListHeight };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);
        foreach (var option in Options)
            list.Items.Add(new TextBlock { Text = option, FontSize = metrics.FontSize, TextWrapping = TextWrapping.Wrap });
        list.SelectedIndex = Options.Count == 0 ? -1 : Math.Clamp(Initial, 0, Options.Count - 1);
        AutomationProperties.SetName(list, Label);

        var layout = new StackPanel { Spacing = metrics.SpacingSmall };
        layout.Children.Add(new TextBlock { Text = Label, FontSize = metrics.FontSize }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        layout.Children.Add(new PanelListFrame(metrics, list));

        return new FormFieldEditor(layout, () => Math.Max(list.SelectedIndex, 0), Labelled: false)
        {
            Observe = changed => list.SelectionChanged += (_, _) => changed(),
        };
    }
}
