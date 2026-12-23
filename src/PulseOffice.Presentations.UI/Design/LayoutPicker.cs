using Avalonia;
using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Galleries;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI.Design;

public interface ILayoutPicker
{
    Task<LayoutChoice?> AskAsync(Presentation deck, Slide current, CancellationToken ct);
}

public sealed class LayoutPicker(ILayoutChoices layouts, ILayoutPreviews previews, IDialogService dialogs, IGalleryNavigator navigator, ITextCatalog texts) : ILayoutPicker
{
    public async Task<LayoutChoice?> AskAsync(Presentation deck, Slide current, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(current);
        var choices = layouts.For(deck, current);
        var currentKey = layouts.KeyOf(deck, current);
        var picker = new GalleryPickerView<LayoutChoice>(
            texts["deck.layouts.chooseExplanation"],
            [.. choices.Select(choice => new ThumbnailGalleryItem<LayoutChoice>(choice, choice.Title, choice.Section))],
            new LayoutChoicePainter(previews, deck),
            navigator,
            new ThumbnailGalleryOptions { TileWidth = 150, ThumbnailHeight = 150 * 9.0 / 16.0, Columns = 4, Scrolls = true, BandHeight = 360, AccessibleName = texts["command.deck.layouts.choose.title"] },
            texts,
            choices.FirstOrDefault(choice => string.Equals(choice.Key, currentKey, StringComparison.Ordinal)));
        return await dialogs.ShowAsync<LayoutChoice>(picker,
            new DialogOptions { TitleKey = "command.deck.layouts.choose.title", PreferredWidth = 720 }, ct).ConfigureAwait(true);
    }
}

public sealed class LayoutChoicePainter(ILayoutPreviews previews, Presentation deck) : IThumbnailPainter<LayoutChoice>
{
    public Control Create(LayoutChoice item, Size size)
    {
        ArgumentNullException.ThrowIfNull(item);
        var theme = ReferenceEquals(item.Master, deck.Master) ? deck.Theme : item.Master.Theme;
        return previews.Create(new LayoutThumbnail(theme, item.Master, item.Layout, deck.Size) { HeaderFooter = deck.HeaderFooter, Language = deck.TextLanguage },
            size.Width, size.Height);
    }

    public void Repaint(Control thumbnail, LayoutChoice item)
    {
    }
}
