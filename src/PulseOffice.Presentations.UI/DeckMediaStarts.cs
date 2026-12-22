using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Shell;

namespace PulseOffice.Presentations.UI;

public interface IMediaLengths
{
    Task<int?> MeasureAsync(MediaElement media, Presentation? deck);
}

public sealed class MediaLengths(IShowMediaSessions sessions, IDocumentWorkspace workspace) : IMediaLengths
{
    private readonly TimeSpan _patience = TimeSpan.FromSeconds(3);

    public async Task<int?> MeasureAsync(MediaElement media, Presentation? deck)
    {
        ArgumentNullException.ThrowIfNull(media);
        var owner = deck is null ? workspace.Active : workspace.Documents.FirstOrDefault(document => ReferenceEquals(document.Model, deck));
        var opening = sessions.OpenAsync(media, owner?.Path);
        try
        {
            using var session = await opening.WaitAsync(_patience).ConfigureAwait(true);
            return session is null ? null : (int)Math.Clamp(session.Window.Length.TotalMilliseconds, 1, AnimationEffect.LongestTimingMs);
        }
        catch (TimeoutException)
        {
            _ = opening.ContinueWith(late => late.Result?.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
            return null;
        }
    }
}

public interface IDeckMediaStarts
{
    MediaStartChoice Of(Slide slide, string mediaId);

    Task ChooseAsync(DeckTarget target, Slide slide, string mediaId, MediaStartChoice choice, IUndoMergeKey? round = null);
}

public sealed class DeckMediaStarts(IMediaStarts starts, IMediaLengths lengths, ITextCatalog texts) : IDeckMediaStarts
{
    public MediaStartChoice Of(Slide slide, string mediaId)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return starts.Of(slide.Animations, mediaId);
    }

    public async Task ChooseAsync(DeckTarget target, Slide slide, string mediaId, MediaStartChoice choice, IUndoMergeKey? round = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(slide);
        if (Found(target, slide, mediaId) is not { } media || Of(slide, mediaId) == choice) return;
        var adds = starts.EffectOf(slide.Animations, mediaId) is null;
        var length = adds ? await lengths.MeasureAsync(media, target.Deck).ConfigureAwait(true) : null;
        if (Found(target, slide, mediaId) is null) return;
        using (target.Actions.History.BeginTransaction(texts["deck.action.mediaStart"], round))
            target.Actions.ReplaceAnimations(slide, starts.With(slide, mediaId, choice, length));
    }

    private MediaElement? Found(DeckTarget target, Slide slide, string mediaId) =>
        !target.Actions.IsReadOnly && target.Deck.IndexOf(slide) >= 0 ? slide.Find(mediaId) as MediaElement : null;
}
