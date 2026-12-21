using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;
using PulseOffice.Updates;

namespace PulseOffice.Shell.Updates;

public enum UpdateChoice
{
    Later,
    Skip,
    Installed,
    OpenPage,
}

public sealed record UpdateOffer(string Version, string CurrentVersion, IReadOnlyList<ReleaseNotesBlock> Notes, bool Installable);

public delegate Task<string?> UpdateInstallation(IProgress<double> progress, CancellationToken ct);

public sealed class UpdateOfferView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly ITextCatalog _texts;
    private readonly UpdateInstallation _install;
    private readonly ProgressBar _progress;
    private readonly TextBlock _status;
    private readonly CancellationTokenSource _cancel = new();
    private Button? _primary;
    private bool _busy;

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public bool CanClose => !_busy;

    public UpdateOfferView(UpdateOffer offer, ITextCatalog texts, UpdateInstallation install)
    {
        ArgumentNullException.ThrowIfNull(offer);
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _install = install ?? throw new ArgumentNullException(nameof(install));

        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);

        layout.Children.Add(new TextBlock
        {
            Text = texts.Format("updates.offer.headline", offer.Version),
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize * 1.5).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));

        layout.Children.Add(Line(texts.Format("updates.offer.current", offer.CurrentVersion), Palette.Keys.TextSecondary));

        if (offer.Notes.Count > 0)
            layout.Children.Add(new Border
            {
                Child = new ScrollViewer
                {
                    MaxHeight = 260,
                    Content = Notes(offer.Notes),
                },
            }
                .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
                .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
                .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken));

        layout.Children.Add(Line(texts[offer.Installable ? "updates.offer.installNote" : "updates.offer.manualNote"], Palette.Keys.TextSecondary));

        _progress = new ProgressBar { Minimum = 0, Maximum = 1, Height = 6, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch };
        _status = Line(string.Empty, Palette.Keys.TextSecondary);
        _status.IsVisible = false;
        layout.Children.Add(_progress);
        layout.Children.Add(_status);

        Content = layout;

        var footer = new DialogFooter()
            .WithCancel(texts["updates.offer.skip"], () => Finish(UpdateChoice.Skip))
            .WithAction(texts["updates.offer.later"], () => Finish(UpdateChoice.Later));
        Footer = offer.Installable
            ? footer.WithAction(texts["updates.offer.install"], () => _ = InstallAsync(), out _primary, primary: true)
            : footer.WithAction(texts["updates.offer.download"], () => Finish(UpdateChoice.OpenPage), primary: true);
    }

    private async Task InstallAsync()
    {
        if (_busy) return;
        _busy = true;
        if (_primary is not null) _primary.IsEnabled = false;
        _progress.IsVisible = true;
        _status.IsVisible = true;
        _status.Text = _texts["updates.offer.downloading"];

        var progress = new Progress<double>(value => Dispatcher.UIThread.Post(() => _progress.Value = Math.Clamp(value, 0, 1)));
        string? problem;
        try
        {
            problem = await _install(progress, _cancel.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            problem = _texts["updates.offer.cancelled"];
        }

        _busy = false;
        if (problem is null)
        {
            Finish(UpdateChoice.Installed);
            return;
        }

        _progress.IsVisible = false;
        _status.Text = _texts.Format("updates.offer.failed", problem);
        if (_primary is not null) _primary.IsEnabled = true;
    }

    private void Finish(UpdateChoice choice)
    {
        if (_busy) return;
        Completed?.Invoke(this, choice);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _cancel.Cancel();
        base.OnDetachedFromVisualTree(e);
    }

    private static StackPanel Notes(IReadOnlyList<ReleaseNotesBlock> blocks)
    {
        var panel = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        foreach (var block in blocks)
        {
            var text = new SelectableTextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontWeight = block.Kind == ReleaseNotesBlockKind.Heading ? FontWeight.SemiBold : FontWeight.Normal,
                Inlines = [],
            }
                .Sized(SelectableTextBlock.FontSizeProperty, m => block.Kind == ReleaseNotesBlockKind.Heading ? m.FontSize * 1.15 : m.FontSize)
                .Sized(SelectableTextBlock.MarginProperty, m => block.Kind == ReleaseNotesBlockKind.Bullet ? new Thickness(m.SpacingMedium, 0, 0, 0) : default)
                .Themed(SelectableTextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
            if (block.Kind == ReleaseNotesBlockKind.Bullet) text.Inlines!.Add(new Avalonia.Controls.Documents.Run("• "));
            foreach (var span in block.Spans)
                text.Inlines!.Add(new Avalonia.Controls.Documents.Run(span.Text) { FontWeight = span.Bold ? FontWeight.Bold : text.FontWeight });
            panel.Children.Add(text);
        }

        return panel;
    }

    private static TextBlock Line(string text, string brush) =>
        new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, brush);
}
