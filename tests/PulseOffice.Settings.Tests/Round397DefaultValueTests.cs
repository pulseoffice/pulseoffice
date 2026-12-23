using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Localization;
using PulseOffice.Settings.Navigation;
using Xunit;

namespace PulseOffice.Settings.Tests;

public sealed class Round397DefaultValueTests
{
    private sealed class Provider(SettingDefinition definition) : ISettingsProvider
    {
        public IEnumerable<SettingDefinition> GetSettings() => [definition];
    }

    private sealed class Catalog : ITextCatalog
    {
        public UiLanguage Language => UiLanguage.English;

        public event EventHandler? LanguageChanged;

        public string this[string key] => key;

        public bool Contains(string key) => false;

        public string Format(string key, params object?[] arguments) => key;

        public void Use(UiLanguage language) => LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private static readonly SettingDefinition Mode = new()
    {
        Key = "interface.mode",
        Kind = SettingKind.Text,
        DefaultValue = "ribbon",
        Category = "appearance",
    };

    private static (SettingsService Service, InMemorySettingsStore User) Compose()
    {
        var user = new InMemorySettingsStore(SettingScope.User);
        var service = new SettingsService([new Provider(Mode)], [user], new Catalog(), NullLogger<SettingsService>.Instance);
        return (service, user);
    }

    [Fact]
    public void Choosing_the_default_again_leaves_no_user_value()
    {
        var (service, user) = Compose();

        service.Set(Mode.Key, "compact");
        service.Set(Mode.Key, "ribbon");

        Assert.False(user.TryGet(Mode.Key, out _));
        Assert.Equal("ribbon", service.Get<string>(Mode.Key));
    }

    [Fact]
    public void Reset_all_removes_a_stored_value_equal_to_the_default()
    {
        var (service, user) = Compose();
        user.Set(Mode.Key, "ribbon");
        var states = new SettingStates(service, new SettingValueComparer());

        Assert.True(states.AnyResettable([Mode]));
        Assert.Equal(1, states.ResetAll([Mode]));
        Assert.False(user.TryGet(Mode.Key, out _));
        Assert.False(states.AnyResettable([Mode]));
    }
}
