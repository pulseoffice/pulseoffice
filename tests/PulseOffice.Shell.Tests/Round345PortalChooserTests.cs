using System.Diagnostics;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using Tmds.DBus.Protocol;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round345PortalChooserTests
{
    [Theory]
    [InlineData(0u, "/tmp/chosen.pptx")]
    [InlineData(1u, null)]
    [InlineData(2u, null)]
    public async Task The_open_response_with_empty_choices_and_a_current_filter_completes_the_request(uint code, string? expected)
    {
        await using var bus = await PrivateBus.StartAsync();
        using var portal = new DBusConnection(bus.Address);
        await portal.ConnectAsync();
        portal.AddMethodHandler(new FakeChooser(code));
        await portal.RequestNameAsync("org.freedesktop.portal.Desktop");

        var chooser = new XdgPortalFileChooser(new PortalRequestNaming(), bus.Address);
        var answer = await chooser.OpenFileAsync(new PortalOpenRequest(string.Empty, "Open",
            [new PortalFilter("Presentations", ["*.pptx"])], Multiple: false), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(expected, answer?.Paths.Single());
    }

    private sealed class FakeChooser(uint code) : IPathMethodHandler
    {
        public string Path => "/org/freedesktop/portal/desktop";

        public bool HandlesChildPaths => false;

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            var reader = context.Request.GetBodyReader();
            reader.ReadString();
            reader.ReadString();
            var token = reader.ReadDictionaryOfStringToVariantValue()["handle_token"].GetString();
            var sender = context.Request.SenderAsString!;
            var handle = new PortalRequestNaming().RequestPath(sender, token);
            using (var reply = context.CreateReplyWriter("o"))
            {
                reply.WriteObjectPath(handle);
                context.Reply(reply.CreateMessage());
            }
            using var signal = context.Connection.GetMessageWriter();
            signal.WriteSignalHeader(sender, handle, "org.freedesktop.portal.Request", "Response", "ua{sv}");
            signal.WriteUInt32(code);
            var results = signal.WriteDictionaryStart();
            signal.WriteDictionaryEntryStart();
            signal.WriteString("uris");
            signal.WriteSignature("as");
            var uris = signal.WriteArrayStart(DBusType.String);
            signal.WriteString("file:///tmp/chosen.pptx");
            signal.WriteArrayEnd(uris);
            signal.WriteDictionaryEntryStart();
            signal.WriteString("choices");
            signal.WriteSignature("a(ss)");
            signal.WriteArrayEnd(signal.WriteArrayStart(DBusType.Struct));
            signal.WriteDictionaryEntryStart();
            signal.WriteString("current_filter");
            signal.WriteSignature("(sa(us))");
            signal.WriteStructureStart();
            signal.WriteString("Presentations");
            var patterns = signal.WriteArrayStart(DBusType.Struct);
            signal.WriteStructureStart();
            signal.WriteUInt32(0);
            signal.WriteString("*.pptx");
            signal.WriteArrayEnd(patterns);
            signal.WriteDictionaryEnd(results);
            context.Connection.TrySendMessage(signal.CreateMessage());
            return ValueTask.CompletedTask;
        }
    }

    private sealed class PrivateBus(Process daemon, string address) : IAsyncDisposable
    {
        public string Address => address;

        public static async Task<PrivateBus> StartAsync()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux() && File.Exists("/usr/bin/dbus-daemon"), "A private D-Bus daemon is needed.");
            var daemon = Process.Start(new ProcessStartInfo("/usr/bin/dbus-daemon", "--session --nofork --print-address")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            })!;
            var address = await daemon.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken);
            return new PrivateBus(daemon, address!.Trim());
        }

        public async ValueTask DisposeAsync()
        {
            daemon.Kill();
            await daemon.WaitForExitAsync();
            daemon.Dispose();
        }
    }
}
