using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class Round370AllowedRangeTests
{
    private static Worksheet Protected(string? passwordHash = null)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        Assert.True(CellRange.TryParseA1("D2:D25", out var range));
        sheet.Protection = new SheetProtection { IsEnabled = true, AllowedRanges = [new AllowedEditRange("Mengen", [range], passwordHash)] };
        return sheet;
    }

    [Fact]
    public void A_locked_cell_inside_an_allowed_range_is_editable_and_one_outside_is_not()
    {
        var sheet = Protected();
        var styles = sheet.Owner!.Styles;

        Assert.False(sheet.IsLockedUnderProtection(new CellAddress(3, 3), styles));
        Assert.True(sheet.IsLockedUnderProtection(new CellAddress(3, 4), styles));
        Assert.True(new SheetEditGuard().CanWrite(sheet.Owner, sheet, new CellRange(new CellAddress(1, 3), new CellAddress(5, 3))));
        Assert.False(new SheetEditGuard().CanWrite(sheet.Owner, sheet, new CellRange(new CellAddress(1, 3), new CellAddress(1, 4))));
    }

    [Fact]
    public void A_range_with_a_password_stays_locked_until_it_is_unlocked()
    {
        var sheet = Protected(new PortableProtectionKeys().Create("secret"));
        var address = new CellAddress(3, 3);

        Assert.True(sheet.IsLockedUnderProtection(address, sheet.Owner!.Styles));
        Assert.True(sheet.PasswordRangeAt(address)!.Accepts("secret"));
        sheet.UnlockedEditRanges.Add("Mengen");
        Assert.False(sheet.IsLockedUnderProtection(address, sheet.Owner.Styles));
    }
}
