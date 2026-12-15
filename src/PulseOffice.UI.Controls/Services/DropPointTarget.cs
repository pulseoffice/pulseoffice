using Avalonia;

namespace PulseOffice.UI.Controls.Services;

public interface IDropPointTarget
{
    void AimDrop(Point point);

    void EndDrop()
    {
    }
}
