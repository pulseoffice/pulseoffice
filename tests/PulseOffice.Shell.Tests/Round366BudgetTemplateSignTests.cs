using System.Xml.Linq;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round366BudgetTemplateSignTests
{
    private static readonly XNamespace Number = "urn:oasis:names:tc:opendocument:xmlns:datastyle:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";

    public static TheoryData<string> Budgets() =>
        new(Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "templates"), "*.fods", SearchOption.AllDirectories));

    [Theory]
    [MemberData(nameof(Budgets))]
    public void The_difference_style_maps_both_signs_and_leaves_zero_unsigned(string path)
    {
        var difference = XDocument.Load(path).Descendants(Number + "currency-style")
            .Single(style => (string?)style.Attribute(Style + "name") == "N3");

        Assert.DoesNotContain(difference.Elements(Number + "text"), text => text.Value.Contains('-'));
        Assert.Equal(["value()>0", "value()<0"], difference.Elements(Style + "map").Select(map => (string)map.Attribute(Style + "condition")!));
    }
}
