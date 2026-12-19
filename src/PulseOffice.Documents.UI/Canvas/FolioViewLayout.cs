using PulseOffice.Documents.UI.Editing;

namespace PulseOffice.Documents.UI.Canvas;

public enum FolioViewMode { Print, Web, Draft }

public interface IFolioViewLayout
{
    FolioViewMode Mode { get; set; }

    FolioViewMode ModeOf(FolioEditor editor);

    void SetMode(FolioEditor editor, FolioViewMode mode);

    DeskLayout Desk { get; set; }

    bool HorizontalRuler { get; set; }

    bool VerticalRuler { get; set; }

    bool HorizontalScrollBar { get; set; }

    bool VerticalScrollBar { get; set; }

    bool Grid { get; set; }

    bool Whitespace { get; set; }

    bool HeaderFooterMenu { get; set; }

    bool BlockSelection { get; set; }

    bool DirectCursor { get; set; }

    bool SnapToGrid { get; set; }

    bool Helplines { get; set; }

    bool BaselineGrid { get; set; }

    double GridSpacing { get; }

    event EventHandler? Changed;
}

public sealed class FolioViewLayout(IActiveFolioContext context) : IFolioViewLayout
{
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<FolioEditor, System.Runtime.CompilerServices.StrongBox<FolioViewMode>> _modes = [];

    public FolioViewMode Mode
    {
        get => context.Target is { } target ? ModeOf(target.Editor) : FolioViewMode.Print;
        set
        {
            if (context.Target is { } target) SetMode(target.Editor, value);
        }
    }

    public FolioViewMode ModeOf(FolioEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        return _modes.TryGetValue(editor, out var mode) ? mode.Value : FolioViewMode.Print;
    }

    public void SetMode(FolioEditor editor, FolioViewMode mode)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (ModeOf(editor) == mode) return;
        _modes.AddOrUpdate(editor, new System.Runtime.CompilerServices.StrongBox<FolioViewMode>(mode));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public DeskLayout Desk { get; set => Set(ref field, value); }

    public bool HorizontalRuler { get; set => Set(ref field, value); } = true;

    public bool VerticalRuler { get; set => Set(ref field, value); } = true;

    public bool HorizontalScrollBar { get; set => Set(ref field, value); } = true;

    public bool VerticalScrollBar { get; set => Set(ref field, value); } = true;

    public bool Grid { get; set => Set(ref field, value); }

    public bool Whitespace { get; set => Set(ref field, value); } = true;

    public bool HeaderFooterMenu { get; set => Set(ref field, value); } = true;

    public bool BlockSelection { get; set => Set(ref field, value); }

    public bool DirectCursor { get; set => Set(ref field, value); }

    public bool SnapToGrid { get; set => Set(ref field, value); }

    public bool Helplines { get; set => Set(ref field, value); }

    public bool BaselineGrid { get; set => Set(ref field, value); }

    public double GridSpacing => 0.5 * 72 / 2.54;

    public event EventHandler? Changed;

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
