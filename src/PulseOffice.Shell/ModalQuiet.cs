using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public interface IModalQuiet
{
    Task WaitAsync(CancellationToken ct);
}

public sealed class DialogModalQuiet(IDialogService dialogs, TimeProvider time) : IModalQuiet
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(150);

    public async Task WaitAsync(CancellationToken ct)
    {
        while (dialogs.IsDialogOpen) await Task.Delay(Poll, time, ct).ConfigureAwait(true);
    }
}
