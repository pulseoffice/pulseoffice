using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Text;

public interface ITextBoxPrimarySelection
{
    void Attach(TextBox box);
}

public sealed class TextBoxPrimarySelection(ISelectionClipboard primary) : ITextBoxPrimarySelection
{
    public void Attach(TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);
        if (!primary.IsAvailable) return;
        string? offered = null;
        box.PropertyChanged += (_, change) =>
        {
            if (change.Property != TextBox.SelectionStartProperty && change.Property != TextBox.SelectionEndProperty) return;
            if (box.SelectedText is not { Length: > 0 } text || text == offered) return;
            offered = text;
            primary.Offer(text);
        };
        box.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(box).Properties.IsMiddleButtonPressed || box.IsReadOnly) return;
            e.Handled = true;
            _ = PasteAsync(box);
        }, RoutingStrategies.Tunnel);
    }

    private async Task PasteAsync(TextBox box)
    {
        if (await primary.ReadAsync().ConfigureAwait(true) is not { Length: > 0 } text || box.IsReadOnly) return;
        box.Focus();
        box.SelectedText = text;
    }
}
