using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round411LedgerCommentProtectionTests
{
    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider()
            .GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    private static readonly PulseOffice.Localization.ITextCatalog Texts =
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

    private sealed class RecordingStatus : IStatusBarService
    {
        public List<string> Messages { get; } = [];
        public IReadOnlyList<StatusSegment> Segments => [];
        public IReadOnlyList<BackgroundActivity> Activities => [];
        public event EventHandler? Changed { add { } remove { } }
        public StatusSegment Register(string id, StatusSegmentKind kind) => new(id, kind);
        public void Remove(string id) { }
        public void Report(string message, TimeSpan? duration = null) => Messages.Add(message);
        public void DismissTransient() { }
        public void Report(Notification notification) => Messages.Add(notification.Message);
        public void Report(string message, NotificationSeverity severity, NotificationAction? action = null) => Messages.Add(message);
        public BackgroundActivity BeginActivity(string description, CancellationTokenSource? cancellation = null, string? cancelText = null) => new("a", description, cancellation);
        public void EndActivity(BackgroundActivity activity) { }
    }

    private static (LedgerReviewSource Review, Workbook Workbook, RecordingStatus Status) Scene(bool allowObjects)
    {
        var (context, workbook) = Round224SheetContext.Create(Engines);
        workbook.Sheets[0].Comments[CellAddress.First] = new CellComment { Text = "Question", Author = "Ada" };
        workbook.Sheets[0].Protection = new SheetProtection { IsEnabled = true, AllowEditObjects = allowObjects };
        var status = new RecordingStatus();
        var review = new LedgerReviewSource(context, null!, new PulseOffice.Foundation.Review.AuthorPalette(), Texts,
            new Round224SheetContext.Identity(), new LedgerCommentProtection(status, Texts));
        return (review, workbook, status);
    }

    [Fact]
    public void Notes_can_be_replied_to_when_the_protection_allows_objects()
    {
        var (review, workbook, status) = Scene(allowObjects: true);

        review.Reply(review.Comments[0].Id, "Answer");

        Assert.Single(workbook.Sheets[0].Comments[CellAddress.First].Replies);
        Assert.Empty(status.Messages);
    }

    [Fact]
    public void A_refused_review_action_says_why()
    {
        var (review, workbook, status) = Scene(allowObjects: false);

        review.ToggleResolved([review.Comments[0].Id]);

        Assert.False(workbook.Sheets[0].Comments[CellAddress.First].IsResolved);
        Assert.Equal(Texts["status.protection.objects"], Assert.Single(status.Messages));
    }

    [Fact]
    public void A_review_id_listed_for_another_workbook_acts_on_nothing()
    {
        var (first, _, _) = Scene(allowObjects: true);
        var (second, workbook, _) = Scene(allowObjects: true);

        second.Reply(first.Comments[0].Id.Replace("1/", "999/", StringComparison.Ordinal), "Answer");

        Assert.Empty(workbook.Sheets[0].Comments[CellAddress.First].Replies);
    }

    [Fact]
    public void Protection_hides_formulas_and_whole_content_by_one_rule()
    {
        var protection = new SheetProtection { IsEnabled = true };
        var hideAll = Styling.CellStyle.Default with { HideAll = true };

        Assert.True(protection.HidesFormulaOf(Styling.CellStyle.Default with { HideFormula = true }));
        Assert.True(protection.HidesFormulaOf(hideAll));
        Assert.True(protection.HidesContentOf(hideAll));
        Assert.False(SheetProtection.None.HidesFormulaOf(hideAll));
    }
}
