using PulseOffice.Platform.Windows;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class MapiOutcomeTests
{
    private readonly MapiOutcome _outcomes = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Success_and_user_abort_are_not_failures(int code) =>
        Assert.True(_outcomes.Interpret(code).Succeeded);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(26)]
    public void Missing_client_codes_say_no_client_is_set_up(int code) =>
        Assert.Equal("MAIL003", _outcomes.Interpret(code).Diagnostics[0].Code);

    [Fact]
    public void Other_codes_report_the_mapi_error() =>
        Assert.Equal("MAIL001", _outcomes.Interpret(11).Diagnostics[0].Code);
}
