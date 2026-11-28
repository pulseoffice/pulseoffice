using PulseOffice.DirectTests.Apps;
using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests;

public interface IDocumentBattery
{
    Task<DocumentResult> RunAsync(DocumentManifest manifest, CancellationToken ct);
}

public sealed class DocumentBattery(DirectTestSettings settings, IEnumerable<IAppRunner> runners, IResultWriter writer) : IDocumentBattery
{
    public async Task<DocumentResult> RunAsync(DocumentManifest manifest, CancellationToken ct)
    {
        var document = Path.GetFullPath(Path.Combine(settings.DocumentsRoot, manifest.File));
        var runs = new List<AppRun>();
        foreach (var runner in runners.Where(runner => settings.Apps.Contains(runner.App)))
        {
            var run = new AppRun(runner.App);
            runs.Add(run);
            var shots = Path.Combine(settings.RunFolder, runner.App, manifest.Id.Replace("/", "__", StringComparison.Ordinal));
            Directory.CreateDirectory(shots);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(settings.DocumentSeconds));
            try
            {
                await runner.RunAsync(manifest, document, shots, run, limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                run.Opened = false;
                run.Check("finished within the time limit", false, $"{settings.DocumentSeconds} s", "killed at the limit");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                run.Check("run completed", false, "no exception", exception.GetType().Name + ": " + exception.Message);
            }
            run.Seconds = Math.Round(watch.Elapsed.TotalSeconds, 1);
        }
        var result = new DocumentResult(manifest.Id, manifest.Group, manifest.Category, manifest.Format, manifest.Producer, runs);
        writer.Write(result);
        return result;
    }
}
