namespace PulseOffice.Presentations.UI;

public enum DeckPen { None, Polygon, PolygonConstrained, Curve, Freehand }

public sealed record AnimationPainterSample(string SourceId, IReadOnlyList<AnimationEffect> Effects, bool Sticky);

public interface IDeckDrawingState
{
    AnimationPainterSample? Painter { get; }

    void ArmPainter(AnimationPainterSample? sample);

    string? MotionPathTarget { get; }

    void DrawMotionPath(string elementId, DeckPen pen = DeckPen.Polygon);

    DeckPen Pen { get; }

    bool Filled { get; }

    void Choose(DeckPen pen, bool filled);

    void Finish();

    bool Active { get; }

    void Leave();

    bool EditingPoints { get; }

    PulseOffice.Drawing.Freeform.PathHandle Handle { get; set; }

    void ToggleEditingPoints();

    bool GluePoints { get; }

    (string ObjectId, PulseOffice.Drawing.Shapes.ConnectorSite Site)? GlueStart { get; set; }

    void ToggleGluePoints();

    event EventHandler? Changed;
}

public sealed class DeckDrawingState : IDeckDrawingState
{
    public AnimationPainterSample? Painter { get; private set; }

    public void ArmPainter(AnimationPainterSample? sample)
    {
        Painter = sample;
        if (sample is not null)
        {
            Pen = DeckPen.None;
            MotionPathTarget = null;
            GluePoints = false;
            EditingPoints = false;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public string? MotionPathTarget { get; private set; }

    public void DrawMotionPath(string elementId, DeckPen pen = DeckPen.Polygon)
    {
        Painter = null;
        GluePoints = false;
        EditingPoints = false;
        Pen = pen;
        Filled = false;
        MotionPathTarget = elementId;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public DeckPen Pen { get; private set; } = DeckPen.None;

    public bool Filled { get; private set; }

    public event EventHandler? Changed;

    public void Choose(DeckPen pen, bool filled)
    {
        MotionPathTarget = null;
        Painter = null;
        Pen = pen;
        Filled = filled;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool EditingPoints { get; private set; }

    public PulseOffice.Drawing.Freeform.PathHandle Handle
    {
        get => _handle;
        set
        {
            if (_handle == value) return;
            _handle = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private PulseOffice.Drawing.Freeform.PathHandle _handle = PulseOffice.Drawing.Freeform.PathHandle.None;

    public bool GluePoints { get; private set; }

    public (string ObjectId, PulseOffice.Drawing.Shapes.ConnectorSite Site)? GlueStart { get; set; }

    public void ToggleGluePoints()
    {
        GluePoints = !GluePoints;
        GlueStart = null;
        if (GluePoints)
        {
            Pen = DeckPen.None;
            EditingPoints = false;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleEditingPoints()
    {
        EditingPoints = !EditingPoints;
        if (EditingPoints) GluePoints = false;
        _handle = PulseOffice.Drawing.Freeform.PathHandle.None;
        if (EditingPoints) Pen = DeckPen.None;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Active => Pen != DeckPen.None || GluePoints || EditingPoints || Painter is not null;

    public void Leave()
    {
        if (!Active) return;
        Pen = DeckPen.None;
        MotionPathTarget = null;
        Painter = null;
        GluePoints = false;
        GlueStart = null;
        EditingPoints = false;
        _handle = PulseOffice.Drawing.Freeform.PathHandle.None;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Finish()
    {
        if (Pen == DeckPen.None) return;
        Pen = DeckPen.None;
        MotionPathTarget = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
