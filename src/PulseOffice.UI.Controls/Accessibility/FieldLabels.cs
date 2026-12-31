using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using PulseOffice.UI.Controls.Dialogs;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IFieldLabels
{
    TextBlock? LabelOf(Control field);
}

public sealed class FieldLabels : IFieldLabels
{
    private const int HighestAncestor = 8;

    public TextBlock? LabelOf(Control field)
    {
        ArgumentNullException.ThrowIfNull(field);
        Visual node = field;
        for (var step = 0; step < HighestAncestor && node.GetVisualParent() is { } parent; step++)
        {
            if (parent is TopLevel) return null;
            if (parent is Panel panel && node is Control child && Before(panel, child) is { } before) return Text(before);
            node = parent;
        }
        return null;
    }

    private static Control? Before(Panel panel, Control child)
    {
        var earlier = panel.Children.TakeWhile(other => !ReferenceEquals(other, child)).Where(other => other.IsVisible && other is not HelpTip).ToList();
        if (panel is not Grid) return earlier.LastOrDefault();
        var beside = earlier.Where(other => Grid.GetRow(other) == Grid.GetRow(child) && Grid.GetColumn(other) < Grid.GetColumn(child)).MaxBy(Grid.GetColumn);
        return beside ?? earlier.Where(other => Grid.GetRow(other) < Grid.GetRow(child) && Grid.GetColumn(other) == Grid.GetColumn(child)).MaxBy(Grid.GetRow);
    }

    private static TextBlock? Text(Control before)
    {
        var inside = before.GetSelfAndVisualDescendants().OfType<Control>().ToList();
        return inside.Any(part => part is InputElement { Focusable: true } and not ScrollViewer) ? null
            : inside.OfType<TextBlock>().FirstOrDefault(block => !string.IsNullOrWhiteSpace(block.Text));
    }
}
