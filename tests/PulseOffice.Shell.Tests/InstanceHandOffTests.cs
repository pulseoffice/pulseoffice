using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class InstanceHandOffTests
{
    [Fact]
    public void Forwarded_paths_reach_the_listener_as_absolute_paths()
    {
        var transport = new LoopbackTransport();
        using var first = new InstanceHandOff(transport);
        var received = new List<IReadOnlyList<string>>();
        first.Listen().Attach(received.Add);
        using var second = new InstanceHandOff(transport);

        Assert.True(second.TryForward(["report.odt", "--flag"]));

        var arguments = Assert.Single(received);
        Assert.Equal(Path.GetFullPath("report.odt"), arguments[0]);
        Assert.Equal("--flag", arguments[1]);
    }

    [Fact]
    public void Arrivals_before_the_app_attaches_are_replayed()
    {
        var transport = new LoopbackTransport();
        using var first = new InstanceHandOff(transport);
        var sink = first.Listen();
        using var second = new InstanceHandOff(transport);
        second.TryForward([Path.GetFullPath("a.ods")]);

        var received = new List<IReadOnlyList<string>>();
        sink.Attach(received.Add);

        Assert.Single(received);
    }

    [Fact]
    public void Without_a_running_instance_nothing_is_forwarded()
    {
        using var alone = new InstanceHandOff(new LoopbackTransport());

        Assert.False(alone.TryForward(["a.odp"]));
    }

    [Fact]
    public void Malformed_messages_are_not_acknowledged()
    {
        var transport = new LoopbackTransport();
        using var first = new InstanceHandOff(transport);
        first.Listen();

        Assert.False(transport.TrySend("not json"u8.ToArray(), TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void A_real_local_socket_carries_the_arguments()
    {
        var folder = Path.Combine(PulseOffice.Testing.TestTemp.Root, "po-" + Guid.NewGuid().ToString("N")[..8]);
        var socket = Path.Combine(folder, "i.sock");
        var files = new PrivateFilesFactory().Create();
        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        using var first = new InstanceHandOff(new LocalSocketInstanceTransport(socket, files, logger));
        using var arrived = new ManualResetEventSlim();
        IReadOnlyList<string>? received = null;
        first.Listen().Attach(arguments =>
        {
            received = arguments;
            arrived.Set();
        });
        var second = new InstanceHandOff(new LocalSocketInstanceTransport(socket, files, logger));

        Assert.True(second.TryForward([Path.Combine(folder, "x.docx")]));
        Assert.True(arrived.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(Path.Combine(folder, "x.docx"), Assert.Single(received!));
    }

    private sealed class LoopbackTransport : IInstanceTransport
    {
        private Func<byte[], bool>? _receive;

        public bool TrySend(byte[] payload, TimeSpan timeout) => _receive?.Invoke(payload) ?? false;

        public IDisposable? Serve(Func<byte[], bool> receive)
        {
            _receive = receive;
            return null;
        }
    }
}
