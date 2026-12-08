using PulseOffice.Drawing.Shapes;
using PulseOffice.Drawing.Fontwork;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes.Fontwork;
using PulseOffice.UI.Icons;

namespace PulseOffice.UI.Controls.Shapes;

public interface IFontworkPrompt
{
    Task<FontworkObject?> CreateAsync(string titleKey, CancellationToken ct = default);

    Task<FontworkWarp?> ChooseWarpAsync(string titleKey, FontworkObject current, CancellationToken ct = default);

    Task<FontworkObject?> EditAsync(string titleKey, FontworkObject current, CancellationToken ct = default);
}

public sealed class FontworkPrompt(
    IDialogService dialogs,
    Fonts.IFontPickerFactory fonts,
    IFontworkRenderer renderer,
    IFontworkLooks looks,
    IIconCatalog icons,
    ITextCatalog texts,
    Galleries.IGalleryNavigator navigator) : IFontworkPrompt
{
    private const string DefaultFont = "Inter";

    private FontworkGalleryServices Services => new(renderer, fonts, icons, texts, navigator);

    private FontworkDesigner Designer() => new(looks.All, texts["fontwork.sample"], DefaultFont);

    public async Task<FontworkObject?> CreateAsync(string titleKey, CancellationToken ct = default)
    {
        var designer = await dialogs.ShowAsync<FontworkDesigner>(
            new FontworkGalleryView(Designer(), Services),
            new DialogOptions { TitleKey = titleKey, PreferredWidth = 800, AccessibleDescription = texts["fontwork.gallery.explanation"] }, ct).ConfigureAwait(true);
        return designer is { CanConfirm: true } ? designer.Build(Guid.NewGuid().ToString("N")) : null;
    }

    public async Task<FontworkObject?> EditAsync(string titleKey, FontworkObject current, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(current);
        var start = Designer();
        start.Load(current);
        var designer = await dialogs.ShowAsync<FontworkDesigner>(
            new FontworkGalleryView(start, Services),
            new DialogOptions { TitleKey = titleKey, PreferredWidth = 800, AccessibleDescription = texts["fontwork.gallery.explanation"] }, ct).ConfigureAwait(true);
        if (designer is not { CanConfirm: true }) return null;
        var built = designer.Build(current.Id);
        return current with { Text = built.Text, Warp = built.Warp, FontFamily = built.FontFamily, Bold = built.Bold, Italic = built.Italic, Style = Restyled(current.Style, built.Style) };
    }

    public async Task<FontworkWarp?> ChooseWarpAsync(string titleKey, FontworkObject current, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(current);
        var start = Designer();
        start.Load(current);
        var designer = await dialogs.ShowAsync<FontworkDesigner>(
            new FontworkGalleryView(start, Services, FontworkGalleryMode.Warp),
            new DialogOptions { TitleKey = titleKey, PreferredWidth = 540 }, ct).ConfigureAwait(true);
        return designer?.Warp;
    }

    private static ShapeStyle Restyled(ShapeStyle current, ShapeStyle chosen) => current with
    {
        Fill = current.Fill with { ColorHex = chosen.Fill.ColorHex },
        Line = !chosen.Line.IsVisible ? ShapeLine.None
            : current.Line.IsVisible ? current.Line with { ColorHex = chosen.Line.ColorHex } : chosen.Line,
        Shadow = current.Shadow with { Enabled = chosen.Shadow.Enabled },
    };
}
