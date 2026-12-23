using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PulseOffice.UI.Controls.Text;

public sealed class WholeTextOnClick
{
    private bool _arrivedByClick;

    public WholeTextOnClick(TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);
        box.AddHandler(InputElement.PointerPressedEvent, (_, _) => _arrivedByClick = !box.IsFocused, RoutingStrategies.Tunnel, handledEventsToo: true);
        box.AddHandler(InputElement.PointerReleasedEvent, (_, _) =>
        {
            if (!_arrivedByClick) return;
            _arrivedByClick = false;
            if (box.SelectionStart == box.SelectionEnd) box.SelectAll();
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        box.LostFocus += (_, _) => _arrivedByClick = false;
    }
}
