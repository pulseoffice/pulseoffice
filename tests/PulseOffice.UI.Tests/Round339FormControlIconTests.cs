using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Tests;

public sealed class Round339FormControlIconTests
{
    [Fact]
    public void Every_form_control_has_an_insert_icon()
    {
        string[] kinds =
        [
            "label", "textBox", "checkBox", "optionButton", "listBox", "comboBox", "pushButton", "imageButton", "formattedField", "dateField",
            "timeField", "numericField", "currencyField", "patternField", "groupBox", "imageControl", "fileSelection", "tableControl",
            "navigationBar", "spinButton", "scrollBar",
        ];
        var icons = new ToolIcons();

        Assert.All(kinds, kind => Assert.NotNull(icons.Find($"ledger.form.insert.{kind}")));
    }
}
