using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.UI.Canvas;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioDarkCommentCardTests
{
    [Fact]
    public Task A_margin_comment_card_in_the_dark_theme_is_dark_with_light_text() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Commented");
        scene.Editor.SelectAll();
        scene.Editor.Apply((documents, range) => documents.AddComment(scene.Document, scene.History, range, "Carla", DateTimeOffset.Now, "Readable in the dark"), scene.Editor.Selection);
        var margin = scene.Services.GetRequiredService<IFolioCommentMargin>();
        var page = scene.Editor.Layout.Pages[0];
        var balloon = Assert.Single(margin.Place(scene.Document, margin.Sheet(scene.Document), page));
        var colors = Palette.Colors(dark: true);
        var inks = new CommentInks(colors[Palette.Keys.SurfaceRaised], colors[Palette.Keys.SurfaceSunken], new SolidColorBrush(colors[Palette.Keys.TextPrimary]));
        var width = (int)Math.Ceiling(balloon.Bounds.Right + 4);
        var height = (int)Math.Ceiling(balloon.Bounds.Bottom + 4);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(new SolidColorBrush(colors[Palette.Keys.SurfaceRaised]), new Rect(0, 0, width, height));
            margin.Paint(context, page, [balloon], null, 1, inks);
        }
        var pixels = scene.Services.GetRequiredService<IBitmapPixels>().Read(bitmap);
        int Luma(int x, int y)
        {
            var at = (y * pixels.Width + x) * 4;
            return (pixels.Pixels[at] + pixels.Pixels[at + 1] + pixels.Pixels[at + 2]) / 3;
        }
        var bounds = balloon.Bounds;
        Assert.True(Luma((int)(bounds.Right - 5), (int)(bounds.Bottom - 4)) < 90, "card background is not dark");
        var brightest = Enumerable.Range((int)bounds.X + 6, (int)bounds.Width - 12)
            .SelectMany(x => Enumerable.Range((int)bounds.Y + 4, (int)bounds.Height - 8).Select(y => Luma(x, y))).Max();
        Assert.True(brightest > 170, $"no light text on the card ({brightest})");
    }, CancellationToken.None);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task The_author_line_of_a_resolved_comment_stays_readable(bool dark) => FolioScene.Session.Dispatch(() =>
    {
        var margin = new FolioScene().Services.GetRequiredService<IFolioCommentMargin>();
        var colors = Palette.Colors(dark);
        var inks = new CommentInks(colors[Palette.Keys.SurfaceRaised], colors[Palette.Keys.SurfaceSunken], new SolidColorBrush(colors[Palette.Keys.TextPrimary]));
        foreach (var author in new uint[] { 0xFF2563EB, 0xFF16A34A, 0xFFDC2626 })
            foreach (var faded in new[] { true, false })
            {
                var (back, header) = margin.Look(Color.FromUInt32(author), faded, inks);
                Assert.True(new WcagColorContrast().Ratio(header, back) >= 4.5);
            }
    }, CancellationToken.None);
}
