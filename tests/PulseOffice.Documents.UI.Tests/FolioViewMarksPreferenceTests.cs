using PulseOffice.Documents.UI.Rendering;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioViewMarksPreferenceTests
{
    [Fact]
    public void FormattingMarksFollowTheSharedPreference()
    {
        var preference = new SessionFormattingMarksPreference();
        var first = new FolioViewMarks(preference);
        var second = new FolioViewMarks(preference);
        var raised = 0;
        second.Changed += (_, _) => raised++;

        first.FormattingMarks = true;

        Assert.True(second.Current.FormattingMarks);
        Assert.Equal(1, raised);
    }
}
