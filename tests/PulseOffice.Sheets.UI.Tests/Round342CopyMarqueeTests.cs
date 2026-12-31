using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342CopyMarqueeTests
{
    [Fact]
    public void A_paste_keeps_the_marquee_and_any_other_edit_clears_it()
    {
        var workbook = Workbook.CreateDefault();
        var history = new UndoStack();
        var marquee = new SheetCopyMarquee();
        marquee.Follow(history);
        marquee.Mark(workbook, workbook.Sheets[0], [new CellRange(CellAddress.First, new CellAddress(2, 0))]);

        using (marquee.Pasting()) history.Push(new DelegateAction("paste", () => { }, () => { }));
        Assert.True(marquee.IsShown);

        history.Push(new DelegateAction("edit", () => { }, () => { }));
        Assert.False(marquee.IsShown);
    }
}
