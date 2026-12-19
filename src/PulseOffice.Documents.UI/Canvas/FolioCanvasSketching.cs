using Avalonia;
using Avalonia.Media;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.UI.Controls.Drawing;

namespace PulseOffice.Documents.UI.Canvas;

internal sealed class FolioCanvasSketching(IFolioDrawingTools tools, IPathAuthoring authoring, Func<DeskArrangement> arrangement, Action<DrawnSketch> drawn)
{
    private FreeformSketch? _sketch;
    private int _page = -1;

    private double Scale => arrangement().Scale;

    private FreeformSketch Sketch => _sketch ??= new(authoring, 6 / Math.Max(0.1, Scale));

    public bool Drawing => tools.Tool is not (DrawingTool.None or DrawingTool.TextBox);

    public bool Active => Drawing && Sketch.Active;

    public void Cancel()
    {
        Sketch.Cancel();
        _page = -1;
        tools.Finish();
    }

    public bool Complete()
    {
        if (!Sketch.Active) return false;
        Deliver(Sketch.Complete(tools.Tool, tools.Filled, false));
        return true;
    }

    public bool Begin(Point point, int clickCount, out bool capture)
    {
        capture = false;
        var pages = arrangement().Pages;
        var page = Sketch.Active ? _page : pages.FirstOrDefault(slot => slot.Contains(point.X, point.Y))?.Index ?? -1;
        if (PagePoint(point, page) is not { } at) return false;
        _page = page;
        if (!Sketch.Begin(tools.Tool, at, clickCount, tools.Filled, out var done)) return false;
        capture = tools.Tool is DrawingTool.Freehand or DrawingTool.Frame or DrawingTool.Connector;
        if (done is not null || !Sketch.Active) Deliver(done);
        return true;
    }

    public bool Move(Point point, bool pressed)
    {
        if (!Active || PagePoint(point, _page) is not { } at) return false;
        Sketch.Move(tools.Tool, at, pressed);
        return true;
    }

    public bool Release()
    {
        if (!Active || Sketch.Release(tools.Tool, tools.Filled) is not { } released) return false;
        Deliver(released);
        return true;
    }

    public void Paint(DrawingContext context, IBrush ink)
    {
        var pages = arrangement().Pages;
        if (!Sketch.Active || _page < 0 || _page >= pages.Count) return;
        var slot = pages[_page];
        var scale = Scale;
        Sketch.Paint(context, point => new Point(slot.X + point.X * scale, slot.Y + point.Y * scale), ink);
    }

    private ShapePoint? PagePoint(Point point, int page)
    {
        var pages = arrangement().Pages;
        if (page < 0 || page >= pages.Count) return null;
        var slot = pages[page];
        return new ShapePoint((point.X - slot.X) / Scale, (point.Y - slot.Y) / Scale);
    }

    private void Deliver(SketchResult? result)
    {
        var page = _page;
        var tool = tools.Tool;
        var filled = tools.Filled;
        _page = -1;
        tools.Finish();
        if (result is not null && page >= 0) drawn(new DrawnSketch(page, tool, filled, result));
    }
}
