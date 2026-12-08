namespace PulseOffice.Sheets.UI;

public interface ISheetFormatBrush
{
    bool IsArmed { get; }

    void Arm(Action apply, Action cancelled);

    void Disarm();

    void SelectionEnded();
}

public sealed class SheetFormatBrush : ISheetFormatBrush
{
    private (Action Apply, Action Cancelled)? _armed;

    public bool IsArmed => _armed is not null;

    public void Arm(Action apply, Action cancelled)
    {
        ArgumentNullException.ThrowIfNull(apply);
        ArgumentNullException.ThrowIfNull(cancelled);
        _armed = (apply, cancelled);
    }

    public void Disarm()
    {
        if (_armed is not { } armed) return;
        _armed = null;
        armed.Cancelled();
    }

    public void SelectionEnded()
    {
        if (_armed is not { } armed) return;
        _armed = null;
        armed.Apply();
    }
}
