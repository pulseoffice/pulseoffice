using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;

namespace PulseOffice.UI.Controls.Text;

public sealed class FittedTextTemplates
{
    public IDataTemplate Wrapped { get; } = new FuncDataTemplate<string>((text, _) => new TextBlock
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        TextAlignment = TextAlignment.Center,
    });

    public IDataTemplate Trimmed { get; } = new FuncDataTemplate<string>((text, _) =>
    {
        var block = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(block, text);
        return block;
    });

    public TextBlock Words(string text)
    {
        var block = new WordFittedTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(block, text);
        return block;
    }
}
