namespace PulseOffice.UI.Controls.Ribbon;

public interface INarrowingSlot
{
    bool Narrow();

    void Widen();

    bool WidenOne();

    bool Stretch(double extra);
}
