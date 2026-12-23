using PulseOffice.UI.Controls.Search;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round371FindSpecialLabelTests
{
    [Fact]
    public void A_special_item_names_what_it_inserts_in_the_current_mode()
    {
        var tab = new FindSpecial("folio.find.special.tab", "^t", QueryForm: new FindSpecialForm("regex", "\\t"));
        var regex = tab.QueryCode(new HashSet<string> { "regex" });

        Assert.Equal("Tab (\\t)", tab.Label("Tab", regex));
        Assert.Equal("Tab (^t)", tab.Label("Tab", tab.QueryCode(new HashSet<string>())));
    }
}
