using PulseOffice.Foundation.Modules;

namespace PulseOffice.Shell.Tests;

internal sealed class RecordingLoadingSurfaces : IDocumentLoadingSurfaces
{
    public RecordingSurface? Last { get; private set; }

    public IDocumentLoadingSurface Create(ModuleKind module, string name) => Last = new RecordingSurface();

    internal sealed class RecordingSurface : IDocumentLoadingSurface
    {
        public Avalonia.Controls.Control View { get; } = new Avalonia.Controls.Panel();

        public string Stage { get; private set; } = string.Empty;

        public double Progress { get; private set; }

        public void Show(string stage, double progress)
        {
            Stage = stage;
            Progress = progress;
        }

        public void Cancel() => CancelRequested?.Invoke(this, EventArgs.Empty);

        public event EventHandler? CancelRequested;
    }
}
