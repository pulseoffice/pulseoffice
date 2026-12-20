using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Assets.Filters;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public sealed record PictureFormatServices(
    ITextCatalog Texts, IBitmapPixels Pixels, IRasterRecolor Recolor, IColorCorrectionPresets Presets, IPictureCropSession Crop,
    IScreenColourPicker? Screen = null);

public sealed class PictureFormatSections(PictureFormatServices services, InterfaceDensity density = InterfaceDensity.Compact, IFormatFields? fields = null) : IFormatSectionProvider
{
    private static readonly ImageColorMode[] Modes = [ImageColorMode.Standard, ImageColorMode.BlackWhite, ImageColorMode.Watermark];

    private readonly DesignTokens.Metrics _metrics = DesignTokens.For(density);
    private readonly ReplaceColoursMemory _colourMemory = new();
    private readonly IFormatFields _fields = fields ?? new FormatFields(services.Texts, DesignTokens.For(density));

    public IEnumerable<FormatSection> Sections(IFormatTarget target)
    {
        if (target.Content is not RasterImageObject) yield break;
        yield return new FormatSection("picture", () => Picture(target));
        yield return new FormatSection("crop", () => Crop(target));
        yield return new FormatSection("replaceColours", () => new ReplaceColoursSection(target, services, _metrics, _colourMemory));
    }

    private RasterImageObject? Raster(IFormatTarget target) => target.Content as RasterImageObject;

    private void Change(IFormatTarget target, string field, Func<RasterImageObject, RasterImageObject> change) =>
        target.ChangeContent(field, content => content is RasterImageObject image ? change(image) : content);

    private Control Crop(IFormatTarget target)
    {
        var panel = _fields.Section();
        var crop = Raster(target)?.Crop ?? default;
        void Set(string field, Func<PictureCrop, PictureCrop> change) =>
            Change(target, field, image => image with { Crop = change(new PictureCrop(image.Crop)).Values });
        double Percent(double fraction) => Math.Round(fraction * 100, 1);
        double Fraction(double percent) => Math.Clamp(percent / 100, 0, PictureCrop.Maximum);
        var maximum = PictureCrop.Maximum * 100;

        if (target is IPlacedOnScreenFormatTarget)
        {
            panel.Children.Add(new DialogParts(_metrics, null).Framed(services.Texts["format.crop.onPicture"], () => services.Crop.Begin(target)));
            panel.Children.Add(new TextBlock { Text = services.Texts["format.crop.hint"], TextWrapping = TextWrapping.Wrap, FontSize = _metrics.FontSizeSmall }
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        }
        panel.Children.Add(_fields.Number("dialog.crop.left", Percent(crop.Left), 0, maximum, value => Set("cropLeft", current => current with { Left = Fraction(value) }), "%"));
        panel.Children.Add(_fields.Number("dialog.crop.right", Percent(crop.Right), 0, maximum, value => Set("cropRight", current => current with { Right = Fraction(value) }), "%"));
        panel.Children.Add(_fields.Number("dialog.crop.top", Percent(crop.Top), 0, maximum, value => Set("cropTop", current => current with { Top = Fraction(value) }), "%"));
        panel.Children.Add(_fields.Number("dialog.crop.bottom", Percent(crop.Bottom), 0, maximum, value => Set("cropBottom", current => current with { Bottom = Fraction(value) }), "%"));
        return panel;
    }

    private Control Picture(IFormatTarget target)
    {
        var panel = _fields.Section();
        if (Raster(target) is not { } original) return panel;
        var tone = original.Tone;
        var balance = new ColorAdjustment();
        void Tone(string field, Func<ImageTone, ImageTone> change) =>
            Change(target, field, image =>
            {
                var next = change(image.Tone);
                return image with { Tone = next.IsNeutral ? ImageTone.Neutral : next };
            });
        void Balance(string field, Func<ColorAdjustment, ColorAdjustment> change)
        {
            balance = change(balance);
            var chosen = balance;
            Change(target, field, image => Baked(original, image, chosen));
        }

        panel.Children.Add(_fields.Choice("imageColor.presets", [.. services.Presets.All.Select(preset => $"imageColor.preset.{preset.Key}")], -1, index =>
        {
            var adjustment = services.Presets.All[index].Adjustment;
            balance = adjustment with { Brightness = 0, Contrast = 0 };
            var chosen = balance;
            Change(target, "preset", image =>
            {
                var baked = Baked(original, image, chosen);
                var next = baked.Tone with { Brightness = adjustment.Brightness, Contrast = adjustment.Contrast };
                return baked with { Tone = next.IsNeutral ? ImageTone.Neutral : next };
            });
        }));
        panel.Children.Add(_fields.Number("imageColor.brightness", tone.Brightness, -100, 100, value => Tone("brightness", current => current with { Brightness = value }), "%"));
        panel.Children.Add(_fields.Number("imageColor.contrast", tone.Contrast, -100, 100, value => Tone("contrast", current => current with { Contrast = value }), "%"));
        panel.Children.Add(_fields.Number("imageTone.transparency", tone.Transparency, 0, 100, value => Tone("transparency", current => current with { Transparency = value }), "%"));
        panel.Children.Add(_fields.Choice("imageTone.mode", [.. Modes.Select(mode => $"imageTone.mode.{mode}")], Math.Max(0, Array.IndexOf(Modes, tone.Mode)),
            index => Tone("mode", current => current with { Mode = Modes[index] })));
        panel.Children.Add(_fields.Check("format.picture.greyscale", original.Filter == ImageFilter.Grayscale,
            value => Change(target, "greyscale", image => image with { Filter = value ? ImageFilter.Grayscale : ImageFilter.None })));
        panel.Children.Add(_fields.Number("imageColor.red", 0, -100, 100, value => Balance("red", current => current with { Red = value }), "%"));
        panel.Children.Add(_fields.Number("imageColor.green", 0, -100, 100, value => Balance("green", current => current with { Green = value }), "%"));
        panel.Children.Add(_fields.Number("imageColor.blue", 0, -100, 100, value => Balance("blue", current => current with { Blue = value }), "%"));
        panel.Children.Add(_fields.Number("imageColor.gamma", 1, 0.1, 10, value => Balance("gamma", current => current with { Gamma = value })));
        panel.Children.Add(new DialogParts(_metrics, null).Framed(services.Texts["imageColor.reset"], () =>
        {
            balance = new ColorAdjustment();
            Change(target, "reset", image => image with
            {
                Data = original.Data, MediaType = original.MediaType, Tone = ImageTone.Neutral, Filter = ImageFilter.None,
            });
        }));
        return panel;
    }

    private RasterImageObject Baked(RasterImageObject original, RasterImageObject current, ColorAdjustment balance)
    {
        if (balance.IsIdentity) return current with { Data = original.Data, MediaType = original.MediaType };
        using var decoded = services.Pixels.Decode(original.Data.ToArray());
        if (decoded is null) return current;
        using var edited = services.Pixels.Edit(decoded, new ColorAdjustmentFilter(balance).Apply);
        return current with { Data = services.Pixels.EncodePng(edited), MediaType = "image/png" };
    }
}
