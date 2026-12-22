namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class ReferencePickMode(Action end) : IDisposable
{
    private bool _ended;

    public void Dispose()
    {
        if (_ended) return;
        _ended = true;
        end();
    }
}
