using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Text;

public interface ITextBoxPrimarySelection
{
    void Attach(TextBox box);

    Task PasteAsync(TextBox box, int? at);
}

public sealed class TextBoxPrimarySelection(ISelectionClipboard primary) : ITextBoxPrimarySelection
{
    private readonly HashSet<TextBox> _pasting = [];

    public void Attach(TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);
        if (!primary.IsAvailable) return;
        string? offered = null;
        var pending = false;
        box.PropertyChanged += (_, change) =>
        {
            if (_pasting.Contains(box) || change.Property != TextBox.SelectionStartProperty && change.Property != TextBox.SelectionEndProperty) return;
            if (pending) return;
            pending = true;
            Dispatcher.UIThread.Post(() =>
            {
                pending = false;
                if (_pasting.Contains(box) || box.SelectedText is not { Length: > 0 } text || text == offered && primary.Owns) return;
                offered = text;
                primary.Offer(text);
            }, DispatcherPriority.Background);
        };
        box.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(box).Properties.IsMiddleButtonPressed || box.IsReadOnly) return;
            e.Handled = true;
            int? at = null;
            if (box.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is { } presenter)
            {
                presenter.MoveCaretToPoint(e.GetPosition(presenter));
                at = presenter.CaretIndex;
            }
            _ = PasteAsync(box, at);
        }, RoutingStrategies.Tunnel);
    }

    public async Task PasteAsync(TextBox box, int? at)
    {
        ArgumentNullException.ThrowIfNull(box);
        if (await primary.ReadAsync().ConfigureAwait(true) is not { Length: > 0 } text || box.IsReadOnly) return;
        box.Focus();
        _pasting.Add(box);
        try
        {
            if (at is { } index)
            {
                var caret = Math.Clamp(index, 0, box.Text?.Length ?? 0);
                box.SelectionStart = caret;
                box.SelectionEnd = caret;
            }
            box.SelectedText = text;
            box.SelectionStart = box.SelectionEnd = box.CaretIndex;
        }
        finally
        {
            _pasting.Remove(box);
        }
    }
}
