using Xunit;

namespace PulseOffice.Data.Tests;

public sealed class Round397DeferredProviderTests
{
    [Fact]
    public void A_registered_driver_is_built_only_when_first_asked_for()
    {
        var built = 0;
        var registry = new DatabaseProviderRegistry();
        registry.Register(DatabaseProviderKind.Sqlite, () =>
        {
            built++;
            throw new InvalidOperationException("built");
        });

        Assert.True(registry.IsAvailable(DatabaseProviderKind.Sqlite));
        Assert.False(registry.IsCreated(DatabaseProviderKind.Sqlite));
        Assert.Equal(0, built);
        Assert.Throws<InvalidOperationException>(() => registry.Get(DatabaseProviderKind.Sqlite));
        Assert.Equal(1, built);
    }
}
