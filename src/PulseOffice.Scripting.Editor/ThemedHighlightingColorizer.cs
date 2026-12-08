using Avalonia.Media;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Rendering;

namespace PulseOffice.Scripting.Editor;

public sealed class ThemedHighlightingColorizer(IHighlightingDefinition definition, Func<string, IBrush?> brushes)
    : HighlightingColorizer(definition)
{
    protected override void ApplyColorToElement(VisualLineElement element, HighlightingColor color)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(color);

        base.ApplyColorToElement(element, color);
        if (brushes(Role(color.Name)) is { } themed) element.TextRunProperties.SetForegroundBrush(themed);
    }

    private static string Role(string? name)
    {
        var lower = (name ?? string.Empty).ToLowerInvariant();
        if (lower.Contains("comment", StringComparison.Ordinal)) return "comment";
        if (lower.Contains("string", StringComparison.Ordinal) || lower.Contains("char", StringComparison.Ordinal) || lower.Contains("regex", StringComparison.Ordinal)) return "text";
        if (lower.Contains("digit", StringComparison.Ordinal) || lower.Contains("number", StringComparison.Ordinal)) return "number";
        if (lower.Contains("method", StringComparison.Ordinal) || lower.Contains("function", StringComparison.Ordinal)) return "function";
        return "keyword";
    }
}
