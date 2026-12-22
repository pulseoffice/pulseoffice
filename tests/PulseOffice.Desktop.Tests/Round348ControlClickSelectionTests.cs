using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round348ControlClickSelectionTests(HeadlessDesktopSession headless)
{
    private sealed class BlankRenderer : ISlideRenderer
    {
        public void Render(DrawingContext context, Slide slide, SlideSize size, Rect target, Theme theme, SlideMaster master, SlidePalette palette,
            Func<string, ElementVisual>? visuals = null, SlideChrome chrome = default, TextFields fields = default)
        {
        }

        public IReadOnlyList<SlideLayer> Layers(Slide slide, SlideSize size, Rect target, Theme theme, SlideMaster master, SlidePalette palette,
            Func<string, ElementVisual>? visuals = null, SlideChrome chrome = default, TextFields fields = default) => [];
    }

    private static ObjectElement Shape(string id, double left, SlideSize size) => new()
    {
        Id = id,
        Bounds = new DocumentRect(new Twip((int)(size.Width.Value * left)), Twip.Zero, new Twip(size.Width.Value * 4 / 10), size.Height),
        Content = new ShapeObject { Id = id, Shape = ShapeKind.Rectangle },
    };

    [Fact]
    public Task Control_click_adds_a_shape_to_the_selection() => headless.Session.Dispatch(() =>
    {
        var size = SlideSize.Widescreen;
        var slide = new Slide("s1", SlideLayout.Blank);
        slide.Add(Shape("a", 0, size));
        slide.Add(Shape("b", 0.6, size));
        var view = new SlideView(new BlankRenderer()) { Editable = true, Size = size };
        view.Show(slide);
        var window = new Window { Width = 600, Height = 800, Content = view };
        window.Show();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        try
        {
            window.MouseDown(new Point(100, 400), MouseButton.Left);
            window.MouseUp(new Point(100, 400), MouseButton.Left);
            window.MouseDown(new Point(500, 400), MouseButton.Left, RawInputModifiers.Control);
            window.MouseUp(new Point(500, 400), MouseButton.Left, RawInputModifiers.Control);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(["a", "b"], view.Selection.Select(element => element.Id).Order());
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
