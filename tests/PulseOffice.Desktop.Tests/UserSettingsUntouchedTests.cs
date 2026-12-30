using PulseOffice.Settings;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class UserSettingsUntouchedTests
{
    [Fact]
    public void Tests_keep_their_settings_in_their_own_temporary_folder() =>
        Assert.StartsWith(TestTemp.Root, new UserDataPaths().ConfigurationDirectory, StringComparison.Ordinal);
}
