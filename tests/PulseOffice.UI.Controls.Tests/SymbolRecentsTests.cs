using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class SymbolRecentsTests
{
    private sealed class Memory : IRibbonMemory
    {
        private readonly Dictionary<string, string?> _values = [];

        public string? Recall(string key, string? fallback) => _values.TryGetValue(key, out var value) ? value : fallback;

        public void Remember(string key, string? value) => _values[key] = value;
    }

    [Fact]
    public void Recent_symbols_outlive_the_session()
    {
        var memory = new Memory();
        var first = new SymbolRecents(memory);
        first.Remember("€");
        first.Remember("👍🏽");
        first.Remember("€");

        Assert.Equal(["€", "👍🏽"], new SymbolRecents(memory).All);
    }
}
