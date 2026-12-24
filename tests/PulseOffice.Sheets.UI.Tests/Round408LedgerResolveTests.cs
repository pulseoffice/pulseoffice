using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round408LedgerResolveTests
{
    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider()
            .GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    [Fact]
    public void Resolving_a_comment_with_its_reply_selected_resolves_it_once_in_one_step()
    {
        var (context, workbook) = Round224SheetContext.Create(Engines);
        workbook.Sheets[0].Comments[CellAddress.First] = new CellComment { Text = "Question", Author = "Ada" };
        var review = new LedgerReviewSource(context, null!, new PulseOffice.Foundation.Review.AuthorPalette(),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), new Round224SheetContext.Identity(), new LedgerCommentProtection(null!, null!));
        var root = review.Comments[0].Id;
        review.Reply(root, "Answer");

        review.ToggleResolved([root, root + "#0"]);
        Assert.True(workbook.Sheets[0].Comments[CellAddress.First].IsResolved);

        context.History!.Undo();
        Assert.False(workbook.Sheets[0].Comments[CellAddress.First].IsResolved);
        Assert.Single(workbook.Sheets[0].Comments[CellAddress.First].Replies);
    }
}
