using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Sheets.Styling;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal readonly record struct CellEditorDirection(FlowDirection Direction, TextAlignment Alignment);

internal interface ICellEditorFacing
{
    CellEditorDirection Of(string text, CellStyle style);

    void Turn(TextBox editor, CellStyle style, bool mirrored);
}

internal sealed class CellEditorFacing : ICellEditorFacing
{
    public CellEditorDirection Of(string text, CellStyle style)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(style);

        var formula = text.StartsWith('=');
        var rightToLeft = !formula && style.ReadsRightToLeft(text);
        if (style.Horizontal == CellHorizontalAlignment.Center) return new(Flow(rightToLeft), TextAlignment.Center);

        var atRight = style.Horizontal switch
        {
            CellHorizontalAlignment.Right => true,
            CellHorizontalAlignment.General => !formula && (rightToLeft || !text.Any(char.IsLetter)),
            _ => false,
        };
        return new(Flow(rightToLeft), atRight == rightToLeft ? TextAlignment.Start : TextAlignment.End);
    }

    public void Turn(TextBox editor, CellStyle style, bool mirrored)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (!mirrored)
        {
            editor.ClearValue(Visual.FlowDirectionProperty);
            editor.ClearValue(TextBox.TextAlignmentProperty);
            return;
        }

        (editor.FlowDirection, editor.TextAlignment) = Of(editor.Text ?? string.Empty, style);
    }

    private FlowDirection Flow(bool rightToLeft) => rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}
