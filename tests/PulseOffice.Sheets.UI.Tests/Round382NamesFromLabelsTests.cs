using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round382NamesFromLabelsTests
{
    public sealed class GuessedSides(bool replaces = true) : INameLabelPrompt
    {
        public int Questions { get; private set; }

        public Task<LabelSides?> SidesAsync(LabelSides guess, CancellationToken ct) => Task.FromResult<LabelSides?>(guess);

        public Task<bool> ReplacesAsync(IReadOnlyList<DefinedName> replacing, CancellationToken ct)
        {
            Questions++;
            return Task.FromResult(replaces);
        }
    }

    private readonly NamesFromLabels _labels = new(new DefinedNameRules());

    private static Worksheet Sheet()
    {
        var sheet = new Worksheet("S");
        string[] months = ["Jan", "Feb"];
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Sales"));
        sheet.SetValue(new CellAddress(0, 2), CellValue.Text("Costs"));
        for (var row = 0; row < 2; row++)
        {
            sheet.SetValue(new CellAddress(row + 1, 0), CellValue.Text(months[row]));
            sheet.SetValue(new CellAddress(row + 1, 1), CellValue.Number(10 + row));
            sheet.SetValue(new CellAddress(row + 1, 2), CellValue.Number(4 + row));
        }
        return sheet;
    }

    [Fact]
    public void Labels_in_the_left_column_name_the_rows()
    {
        var sheet = Sheet();
        var selection = new CellRange(new CellAddress(1, 0), new CellAddress(2, 2));

        var guess = _labels.Guess(sheet, selection);
        var planned = _labels.Plan(sheet, selection, guess);

        Assert.Equal(new LabelSides(false, true, false, false), guess);
        Assert.Equal(["Jan", "Feb"], planned.Select(name => name.Name));
        Assert.EndsWith("$B$2:$C$2", planned[0].Expression, StringComparison.Ordinal);
    }

    [Fact]
    public void Both_edges_of_a_table_are_guessed_and_a_single_row_gives_nothing()
    {
        var sheet = Sheet();
        var whole = new CellRange(CellAddress.First, new CellAddress(2, 2));

        Assert.Equal(new LabelSides(true, true, false, false), _labels.Guess(sheet, whole));
        Assert.Empty(_labels.Plan(sheet, new CellRange(new CellAddress(1, 1), new CellAddress(1, 2)), new LabelSides(true, false, false, false)));
    }
}
