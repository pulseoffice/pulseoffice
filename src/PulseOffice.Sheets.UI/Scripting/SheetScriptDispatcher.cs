using PulseOffice.Scripting.Editor.Facades;

namespace PulseOffice.Sheets.UI.Scripting;

public interface ISheetScriptDispatcher : IScriptDispatcher;

public sealed class SheetScriptDispatcher(IScriptDispatcher inner, IActiveSheetContext context) : ISheetScriptDispatcher
{
    public T Read<T>(Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return inner.Read(() =>
        {
            RequireWorkbook();
            return read();
        });
    }

    public void Change(Action change)
    {
        ArgumentNullException.ThrowIfNull(change);
        inner.Change(() =>
        {
            RequireWorkbook();
            change();
        });
    }

    public void Show(Action show)
    {
        ArgumentNullException.ThrowIfNull(show);
        inner.Show(() =>
        {
            RequireWorkbook();
            show();
        });
    }

    public T Write<T>(Func<T> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        return inner.Write(() =>
        {
            RequireWorkbook();
            return write();
        });
    }

    public void Complete(Func<Task> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        inner.Complete(() =>
        {
            RequireWorkbook();
            return change();
        });
    }

    private void RequireWorkbook()
    {
        if (context.Workbook is null || context.Engine is null)
            throw new InvalidOperationException("No spreadsheet is active: open or activate a Ledger document first.");
    }
}
