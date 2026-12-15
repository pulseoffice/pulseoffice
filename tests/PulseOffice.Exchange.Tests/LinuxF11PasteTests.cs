using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using PulseOffice.Foundation.Modules;

namespace PulseOffice.Exchange.Tests;

public sealed class LinuxF11PasteTests
{
    [Fact]
    public async Task A_foreign_clipboard_without_usable_formats_never_pastes_the_last_own_copy()
    {
        var clipboard = new MemoryExchangeClipboard();
        var participant = new Receiver();
        var notices = new Notices();
        var exchange = new ObjectExchange([participant], clipboard,
            new JsonExchangeSerializer(new LoadedExchangeTypeCatalog(), new ExchangeContentGuard()),
            NullLogger<ObjectExchange>.Instance, notices);
        var ct = TestContext.Current.CancellationToken;
        await exchange.PublishAsync(new ExchangePackage { Id = "own", Representations = [ExchangeRepresentation.OfText(ExchangeFlavor.Text, "stale")] }, ct);

        await clipboard.WriteAsync([], ct);

        Assert.False(await exchange.PasteAsync(ModuleKind.Documents, ct: ct));
        Assert.Equal(0, participant.Received);
        Assert.Equal([ModuleKind.Documents], notices.Modules);
    }

    private sealed class Receiver : IExchangeParticipant
    {
        public int Received { get; private set; }

        public ModuleKind Module => ModuleKind.Documents;

        public bool CanCapture => false;

        public bool CanReceive => true;

        public ExchangePackage? Capture(string id, bool cut) => null;

        public IReadOnlyList<ExchangePasteMode> Modes(ExchangePackage package) =>
            package.Find(ExchangeFlavor.Text) is null ? [] : [ExchangePasteMode.UnformattedText];

        public bool Receive(ExchangePackage package, ExchangePasteMode mode)
        {
            Received++;
            return true;
        }
    }

    private sealed class Notices : IExchangePasteNotices
    {
        public List<ModuleKind> Modules { get; } = [];

        public void NothingToPaste(ModuleKind module) => Modules.Add(module);
    }
}
