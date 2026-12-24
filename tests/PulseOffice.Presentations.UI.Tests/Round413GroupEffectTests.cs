using Avalonia;
using Avalonia.Media;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round413GroupEffectTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private static ObjectElement Box(string id, int left, int z) => new()
    {
        Id = id,
        ZOrder = z,
        Bounds = new DocumentRect(new Twip(left), Twip.Zero, new Twip(400), new Twip(400)),
        Content = new ShapeObject { Id = id, Shape = ShapeKind.Rectangle, Style = ShapeStyle.Default with { Fill = ShapeFill.Default with { ColorHex = "#FF0000", Opacity = 1 }, Line = ShapeLine.None } },
    };

    private static readonly ShapeStyle Shadowed = ShapeStyle.Default with
    {
        Shadow = new ShapeShadow { Enabled = true, ColorHex = "#000000", Opacity = 1, OffsetX = new Twip(400), OffsetY = new Twip(400), Blur = Twip.Zero },
    };

    [Fact]
    public void A_group_effect_is_planned_once_at_its_lowest_leaf_through_nested_groups()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(Box("a", 0, 2));
        slide.Add(Box("b", 500, 1));
        slide.ReplaceGroups([new SlideGroup("inner", ["a"]), new SlideGroup("outer", ["inner", "b"]) { Effects = Shadowed }]);

        var plan = Assert.Single(Assert.Single(new GroupEffectPainter().Plan(slide)));

        Assert.Equal(["b", "a"], plan.Leaves);
    }

    [Fact]
    public void Nested_groups_keep_their_own_effects_and_hidden_members_carry_none()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(Box("hidden", 0, 0) with { Hidden = true });
        slide.Add(Box("a", 0, 1));
        slide.Add(Box("b", 500, 2));
        slide.ReplaceGroups([new SlideGroup("inner", ["hidden", "a"]) { Effects = Shadowed }, new SlideGroup("outer", ["inner", "b"]) { Effects = Shadowed }]);

        var plans = new GroupEffectPainter().Plan(slide)["a"].ToList();

        Assert.Equal([["a", "b"], ["a"]], plans.Select(plan => plan.Leaves.ToArray()));
    }

    [Fact]
    public Task A_group_shadow_is_drawn_behind_its_members() => Session.Dispatch(() =>
    {
        var theme = new Theme { Name = "t" };
        var master = new MasterFactory().CreateStandard(theme);
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(Box("a", 0, 0));
        var glowing = Box("c", 0, 1);
        slide.Add(glowing with
        {
            Content = ((ShapeObject)glowing.Content) with
            {
                Text = "x",
                Style = Shadowed with { Glow = new ShapeGlow { Enabled = true, Radius = new Twip(40) }, Shadow = Shadowed.Shadow with { OffsetX = Twip.Zero, OffsetY = Twip.Zero, Blur = new Twip(40) } },
            },
        });
        slide.ReplaceGroups([new SlideGroup("g", ["a", "c"]) { Effects = Shadowed }]);
        var renderer = new SlideRenderer(new DrawingObjectRenderer(), new FakeTextCatalog());

        using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(72, 54), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext(true))
            renderer.Render(context, slide, new SlideSize(new Twip(1440), new Twip(1080)), new Rect(0, 0, 72, 54), theme, master, new SlidePalette(Colors.Transparent, Colors.Transparent));

        var pixel = new byte[4];
        var buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(4);
        try
        {
            bitmap.CopyPixels(new PixelRect(30, 30, 1, 1), buffer, 4, 4);
            System.Runtime.InteropServices.Marshal.Copy(buffer, pixel, 0, 4);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
        }
        Assert.True(pixel[0] < 60 && pixel[1] < 60 && pixel[2] < 60 && pixel[3] > 200, string.Join(",", pixel));
    }, CancellationToken.None);
}
