using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PulseOffice.Drawing.Assets.Filters;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round413PatternTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private static ShapeFill Preset(string token) => ShapeFill.Default with
    {
        Kind = ShapeFillKind.Hatch,
        Hatch = new DrawingPatternPresets().Read(token, new ShapeHatch { ColorHex = "#000000", BackgroundHex = "#FFFFFF" }),
    };

    private sealed class RecordingPixels : IBitmapPixels
    {
        private readonly BitmapPixels _real = new();

        public List<BgraImage> Created { get; } = [];

        public WriteableBitmap Create(BgraImage image)
        {
            Created.Add(image);
            return _real.Create(image);
        }

        public WriteableBitmap Edit(Bitmap source, Action<BgraImage> edit) => _real.Edit(source, edit);

        public Bitmap? Decode(byte[] data) => _real.Decode(data);

        public Bitmap? Decode(byte[] data, int widestPixels) => _real.Decode(data, widestPixels);

        public (int Width, int Height)? Dimensions(byte[] data) => _real.Dimensions(data);

        public byte[] EncodePng(Bitmap bitmap) => _real.EncodePng(bitmap);

        public byte[] EncodeJpeg(Bitmap bitmap, int quality) => _real.EncodeJpeg(bitmap, quality);

        public BgraImage Read(Bitmap bitmap) => _real.Read(bitmap);
    }

    [Fact]
    public void Every_preset_has_its_eight_by_eight_pattern()
    {
        var bits = new DrawingPatternBits();
        Assert.All(new DrawingPatternPresets().All, preset => Assert.Equal(8, bits.Rows(preset.Token)!.Count));
        Assert.NotEqual(bits.Rows("wave"), bits.Rows("horz"));
    }

    [Fact]
    public Task A_preset_pattern_is_drawn_from_its_cells_and_an_edited_one_from_lines() => Session.Dispatch(() =>
    {
        var pixels = new RecordingPixels();
        var brushes = new ShapeBrushes(pixels);
        var bits = new DrawingPatternBits();
        var rows = bits.Rows("dkUpDiag")!;

        var brush = Assert.IsType<ImageBrush>(brushes.Fill(Preset("dkUpDiag"), new Rect(0, 0, 50, 50)));
        Assert.Equal(TileMode.Tile, brush.TileMode);
        var image = Assert.Single(pixels.Created);
        for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
                Assert.Equal(bits.IsSet(rows, x, y) ? 0 : 255, image.Pixels[((y * 4 + 1) * image.Width + x * 4 + 2) * 4]);

        var edited = Preset("dkUpDiag");
        edited = edited with { Hatch = edited.Hatch with { Distance = PulseOffice.Foundation.Units.Twip.FromPoints(9) } };
        Assert.IsType<DrawingBrush>(brushes.Fill(edited, new Rect(0, 0, 50, 50)));
    }, CancellationToken.None);
}
