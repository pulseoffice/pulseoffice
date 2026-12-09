using Avalonia.Input;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Zoom;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Prompts;
using PulseOffice.UI.Controls.Rulers;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Controls.Zoom;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class SharedObjectViewTests
{
    private readonly IParagraphRuler _ruler = new ParagraphRuler();
    private readonly IObjectNudgeKeys _nudges = new ObjectNudgeKeys();

    [Fact]
    public void IMarcatoriDelParagrafoSeguonoRientriETabulazioni()
    {
        var markers = _ruler.Markers(new ParagraphRulerFrame(72, 500, -18, 36, [new TabStop(100) { Alignment = TabAlignment.Center }], 72));

        Assert.Equal([54.0, 72, 464, 172], markers.Select(marker => marker.Position));
        Assert.Equal(RulerMarkerKind.TabCenter, markers[3].Kind);
        Assert.Equal(ParagraphRulerHandle.FirstLine, _ruler.HandleOf(markers[0]));
        Assert.Equal(ParagraphRulerHandle.Tab, _ruler.HandleOf(markers[3]));
    }

    [Fact]
    public void LeTabulazioniRestanoOrdinate()
    {
        IReadOnlyList<TabStop> tabs = [new TabStop(50), new TabStop(100)];
        var marker = _ruler.Markers(new ParagraphRulerFrame(0, 400, null, null, tabs, 0))[3];

        var moved = _ruler.MoveTab(tabs, marker, 150);
        var added = _ruler.AddTab(tabs, 75);

        Assert.Equal([100.0, 150], moved.Select(tab => tab.Position));
        Assert.Equal([50.0, 75, 100], added.Select(tab => tab.Position));
        Assert.Same(tabs, _ruler.AddTab(tabs, -3));
        Assert.Equal([100.0], _ruler.RemoveTab(tabs, marker).Select(tab => tab.Position));
    }

    [Fact]
    public void ArrowsMoveCtrlArrowsMoveFinelyAndShiftArrowsResizeAsInOffice()
    {
        var steps = new NudgeSteps(5, 1);

        var move = _nudges.Read(ModuleKind.Presentations, Key.Left, KeyModifiers.None)!.Value;
        Assert.Equal((-5.0, 0.0), move.Distance(steps));
        Assert.False(move.Resizes);
        Assert.Equal((0.0, 1.0), _nudges.Read(ModuleKind.Presentations, Key.Down, KeyModifiers.Control)!.Value.Distance(steps));
        var grow = _nudges.Read(ModuleKind.Presentations, Key.Right, KeyModifiers.Shift)!.Value;
        Assert.True(grow.Resizes);
        Assert.Equal((10.0, 20.0, 35.0, 40.0), grow.Apply(10, 20, 30, 40, steps, 1));
        Assert.Equal((10.0, 20.0, 30.0, 39.0), _nudges.Read(ModuleKind.Presentations, Key.Up, KeyModifiers.Shift | KeyModifiers.Control)!.Value.Apply(10, 20, 30, 40, steps, 1));
        Assert.Equal((0.0, 0.0, 1.0, 2.0), _nudges.Read(ModuleKind.Presentations, Key.Left, KeyModifiers.Shift)!.Value.Apply(0, 0, 2, 2, steps, 1));
        Assert.True(_nudges.Read(ModuleKind.Presentations, Key.Left, KeyModifiers.Meta)!.Value.Fine);
        Assert.Null(_nudges.Read(ModuleKind.Presentations, Key.Left, KeyModifiers.Control | KeyModifiers.Alt));
        Assert.Null(_nudges.Read(ModuleKind.Presentations, Key.A, KeyModifiers.None));
    }

    [Fact]
    public async Task LaSceltaDelloZoomRispettaILimitiDelModulo()
    {
        var current = ViewZoom.Whole;
        var subject = new ZoomSubject(() => current, () => 1, zoom => current = zoom, ZoomLimits.Slides);
        var choice = new ZoomChoice(new ZoomLadder());

        await choice.ChooseAsync(subject, new FixedZoomPrompt(ZoomAnswer.At(900)), CancellationToken.None);
        Assert.Equal(ZoomLimits.Slides.Maximum, current.Factor);

        await choice.ChooseAsync(subject, new FixedZoomPrompt(ZoomAnswer.Fitting(ZoomFit.Width)), CancellationToken.None);
        Assert.Equal(ViewZoomMode.FitWidth, current.Mode);
        Assert.True(choice.CanStepIn(subject));
        Assert.True(choice.StepIn(subject).Factor > 1);
    }

    [Fact]
    public async Task A_slide_subject_asks_for_a_slide_preview()
    {
        var current = ViewZoom.Whole;
        var subject = new ZoomSubject(() => current, () => 1, zoom => current = zoom, ZoomLimits.Slides) { Slides = true };
        var prompt = new FixedZoomPrompt(ZoomAnswer.At(100));

        await new ZoomChoice(new ZoomLadder()).ChooseAsync(subject, prompt, TestContext.Current.CancellationToken);

        Assert.True(prompt.Asked?.Slides);
    }

    private sealed class FixedZoomPrompt(ZoomAnswer answer) : IZoomPrompt
    {
        public ZoomRequest? Asked { get; private set; }

        public Task<ZoomAnswer?> AskAsync(ZoomRequest request, CancellationToken ct)
        {
            Asked = request;
            return Task.FromResult<ZoomAnswer?>(answer);
        }
    }
}
