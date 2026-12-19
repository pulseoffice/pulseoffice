namespace PulseOffice.Sheets.UI;

public interface ISheetFormatBrush
{
    bool IsArmed { get; }

    bool IsSticky { get; }

    void Arm(Action apply, Action cancelled, bool sticky = false);

    void Disarm();

    void SelectionEnded();
}

public sealed class SheetFormatBrush : ISheetFormatBrush
{
    private (Action Apply, Action Cancelled)? _armed;

    public bool IsArmed => _armed is not null;

    public bool IsSticky { get; private set; }

    public void Arm(Action apply, Action cancelled, bool sticky = false)
    {
        IsSticky = sticky;
        ArgumentNullException.ThrowIfNull(apply);
        ArgumentNullException.ThrowIfNull(cancelled);
        _armed = (apply, cancelled);
    }

    public void Disarm()
    {
        if (_armed is not { } armed) return;
        _armed = null;
        IsSticky = false;
        armed.Cancelled();
    }

    public void SelectionEnded()
    {
        if (_armed is not { } armed) return;
        if (!IsSticky) _armed = null;
        armed.Apply();
    }
}
