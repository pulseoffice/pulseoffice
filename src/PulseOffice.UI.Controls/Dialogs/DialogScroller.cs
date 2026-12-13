using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace PulseOffice.UI.Controls.Dialogs;

public sealed class DialogScroller : ScrollViewer
{
    public const string GutterClass = "gutter";

    public DialogScroller(Control content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Classes.Add(GutterClass);
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Content = content;
    }

    protected override Type StyleKeyOverride => typeof(ScrollViewer);
}
