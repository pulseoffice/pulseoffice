using PulseOffice.Sheets.Styling;

namespace PulseOffice.Sheets.Formatting;

public interface ICellHashRule
{
    bool ShowsHashesWhenWide(FormattedCell presented, CellStyle style, bool alignRight);

    bool ShowsHashesWhenWide(FormattedCell presented, CellStyle style);

    int HashCount(double available, double hashWidth);
}

public sealed class CellHashRule : ICellHashRule
{
    public bool ShowsHashesWhenWide(FormattedCell presented, CellStyle style, bool alignRight)
    {
        ArgumentNullException.ThrowIfNull(presented);
        ArgumentNullException.ThrowIfNull(style);
        return presented.AlignRight && alignRight
            || presented.CentredInGeneral && style.Horizontal == CellHorizontalAlignment.General;
    }

    public bool ShowsHashesWhenWide(FormattedCell presented, CellStyle style)
    {
        ArgumentNullException.ThrowIfNull(presented);
        ArgumentNullException.ThrowIfNull(style);
        var alignRight = style.Horizontal switch
        {
            CellHorizontalAlignment.Right => true,
            CellHorizontalAlignment.General => style.GeneralAlignsRight(presented.AlignRight, presented.Text),
            _ => false,
        };
        return ShowsHashesWhenWide(presented, style, alignRight);
    }

    public int HashCount(double available, double hashWidth) =>
        hashWidth > 0 ? Math.Max((int)Math.Floor(available / hashWidth), 1) : 1;
}
