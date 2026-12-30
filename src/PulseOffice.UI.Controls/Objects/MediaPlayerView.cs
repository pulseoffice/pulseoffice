using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Objects;

public sealed record MediaItem(string Id, string Name, string MediaType, ReadOnlyMemory<byte> Data, bool FromFile = false);

public interface IMediaPlayer
{
    Task<MediaItem?> ShowAsync(IReadOnlyList<MediaItem> items, string titleKey, CancellationToken ct = default);
}

public sealed class MediaPlayer(IDialogService dialogs, IFileDialogService files, IEmbeddedFileLauncher launcher, IStatusBarService status, ITextCatalog texts, IDiagnosticTexts diagnostics) : IMediaPlayer
{
    public Task<MediaItem?> ShowAsync(IReadOnlyList<MediaItem> items, string titleKey, CancellationToken ct = default) =>
        dialogs.ShowAsync<MediaItem>(
            new MediaPlayerView(items, files, launcher, status, texts, diagnostics),
            new DialogOptions { TitleKey = titleKey, PreferredWidth = 560 },
            ct);
}

public sealed class MediaPlayerView : UserControl, IDialogContent, IDialogFooterOwner
{
    private static readonly string[] Playable = [".mp4", ".mov", ".m4v", ".webm", ".avi", ".mkv", ".mp3", ".wav", ".ogg", ".m4a", ".aac", ".flac"];

    private readonly List<MediaItem> _items;
    private readonly ListBox _list = new ListBox().Sized(ListBox.HeightProperty, m => m.Scaled(220));
    private readonly IEmbeddedFileLauncher _launcher;
    private readonly IStatusBarService _status;
    private readonly ITextCatalog _texts;
    private readonly IDiagnosticTexts _diagnostics;
    private readonly Button _play;
    private readonly DialogFooter _footer;

    public event EventHandler<object?>? Completed;

    public Control? Footer => _footer;

    public MediaPlayerView(IReadOnlyList<MediaItem> items, IFileDialogService files, IEmbeddedFileLauncher launcher, IStatusBarService status, ITextCatalog texts, IDiagnosticTexts diagnostics)
    {
        _items = [.. items];
        _launcher = launcher;
        _status = status;
        _texts = texts;
        _diagnostics = diagnostics;

        _play = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Glyph(InterfaceGlyphs.Play), new TextBlock { Text = texts["media.player.play"] } } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall) };
        Avalonia.Automation.AutomationProperties.SetName(_play, texts["media.player.play"]);
        _play.Click += async (_, _) => await PlayAsync().ConfigureAwait(true);

        var open = new Button { Content = texts["media.player.open"] };
        open.Click += async (_, _) => await OpenAsync(files, open).ConfigureAwait(true);

        _footer = new DialogFooter()
            .WithCancel(texts["document.close"], () => Completed?.Invoke(this, null))
            .WithAction(texts["media.player.insert"], () =>
            {
                if (Chosen() is { } item) Completed?.Invoke(this, item);
            }, primary: true);

        _list.SelectionChanged += (_, _) => _play.IsEnabled = Chosen() is not null;
        Refill(_items.Count > 0 ? 0 : -1);

        Content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = texts["media.player.explanation"], TextWrapping = TextWrapping.Wrap }
                    .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                new Panels.PanelListFrame(_list),
                new StackPanel { Orientation = Orientation.Horizontal, Children = { _play, open } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
    }

    private MediaItem? Chosen() => _list.SelectedIndex is var index && index >= 0 && index < _items.Count ? _items[index] : null;

    private void Refill(int selected)
    {
        _list.ItemsSource = _items.Select(Row).ToList();
        _list.SelectedIndex = selected;
        _play.IsEnabled = Chosen() is not null;
    }

    private IconView Glyph(IconGeometry glyph) =>
        new IconView(glyph, m => m.IconSize) { VerticalAlignment = VerticalAlignment.Center }.Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary);

    private Control Row(MediaItem item) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        Margin = new Thickness(4, 2),
        Children =
        {
            Glyph(item.MediaType.StartsWith("video", StringComparison.Ordinal) ? InterfaceGlyphs.Film : InterfaceGlyphs.Note),
            new TextBlock { Text = item.Name, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Text = $"{item.MediaType} · {Size(item.Data.Length)}", VerticalAlignment = VerticalAlignment.Center }
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
        },
    };

    private string Size(long bytes) => bytes >= 1024 * 1024
        ? _texts.Format("remote.size.megabytes", (bytes / 1024.0 / 1024.0).ToString("0.0", CultureInfo.CurrentCulture))
        : _texts.Format("remote.size.kilobytes", Kilobytes.Of(bytes).ToString(CultureInfo.CurrentCulture));

    private async Task OpenAsync(IFileDialogService files, Button open)
    {
        open.IsEnabled = false;
        string? name = null;
        try
        {
            var chosen = await files.OpenFileAsync(_texts["media.player.open"], [new FileFilter(_texts["media.player.files"], Playable)]).ConfigureAwait(true);
            if (chosen?.OpenRead is null) return;
            name = chosen.Name;
            await using var stream = await chosen.OpenRead(default).ConfigureAwait(true);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer).ConfigureAwait(true);
            _items.Add(new MediaItem(Guid.NewGuid().ToString("N"), chosen.Name, MediaTypes.Of(chosen.Name), buffer.ToArray(), FromFile: true));
            Refill(_items.Count - 1);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _status.Report(_texts.Format("status.open.failed", name ?? string.Empty), PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
        }
        finally
        {
            open.IsEnabled = true;
        }
    }

    private async Task PlayAsync()
    {
        if (Chosen() is not { } item) return;
        try
        {
            var opened = await _launcher.OpenAsync(item.Data, item.Name).ConfigureAwait(true);
            _status.Report(opened.Succeeded ? _texts.Format("media.player.playing", item.Name) : _diagnostics.Describe(opened.Diagnostics[0]));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _status.Report(_texts.Format("status.open.failed", item.Name), PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
        }
    }
}

public static class MediaTypes
{
    public static string Of(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".mp4" or ".m4v" => "video/mp4",
        ".mov" => "video/quicktime",
        ".webm" => "video/webm",
        ".avi" => "video/x-msvideo",
        ".mkv" => "video/x-matroska",
        ".mp3" => "audio/mpeg",
        ".wav" => "audio/wav",
        ".ogg" => "audio/ogg",
        ".m4a" or ".aac" => "audio/mp4",
        ".flac" => "audio/flac",
        _ => "application/octet-stream",
    };

    public static string ExtensionOf(string? mediaType) => mediaType?.ToLowerInvariant() switch
    {
        "video/mp4" => ".mp4",
        "video/quicktime" => ".mov",
        "video/webm" => ".webm",
        "video/x-msvideo" or "video/avi" => ".avi",
        "video/x-matroska" => ".mkv",
        "audio/mpeg" or "audio/mp3" => ".mp3",
        "audio/wav" or "audio/x-wav" or "audio/wave" => ".wav",
        "audio/ogg" => ".ogg",
        "audio/mp4" or "audio/x-m4a" => ".m4a",
        "audio/flac" => ".flac",
        _ => string.Empty,
    };

    public static string Named(string name, string? mediaType) =>
        Of(name) != "application/octet-stream" ? name : name + ExtensionOf(mediaType);
}
