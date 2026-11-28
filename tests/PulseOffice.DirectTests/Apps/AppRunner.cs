using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public interface IAppRunner
{
    string App { get; }

    int DisplayNumber { get; }

    bool Decides { get; }

    Task RunAsync(DocumentManifest manifest, string document, string shots, AppRun run, CancellationToken ct);
}
