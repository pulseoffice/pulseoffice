using Tmds.DBus.Protocol;

namespace PulseOffice.Platform.Linux;

public sealed class XdgPortalFileChooser(PortalRequestNaming naming, string? busAddress = null) : IPortalFileChooser
{
    private const string Service = "org.freedesktop.portal.Desktop";
    private const string ObjectPath = "/org/freedesktop/portal/desktop";
    private const string ChooserInterface = "org.freedesktop.portal.FileChooser";
    private const string RequestInterface = "org.freedesktop.portal.Request";

    private readonly Lock _gate = new();
    private Task<DBusConnection?>? _connection;

    private Task<DBusConnection?> Connection()
    {
        lock (_gate)
        {
            if (_connection is { IsFaulted: false, IsCanceled: false } kept) return kept;
            return _connection = Connect();
        }
    }

    private async Task<DBusConnection?> Connect()
    {
        if ((busAddress ?? DBusAddress.Session) is not { Length: > 0 } address) return null;
        var connection = new DBusConnection(address);
        try
        {
            await connection.ConnectAsync().ConfigureAwait(false);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public bool IsAvailable => !string.IsNullOrEmpty(busAddress ?? Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS"));

    public async Task<PortalOpenResult?> OpenFileAsync(PortalOpenRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await Connection().ConfigureAwait(false) is not { } connection) return null;
        var token = naming.Token(Guid.NewGuid());
        var answered = new TaskCompletionSource<PortalOpenResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var rule = new MatchRule
        {
            Type = MessageType.Signal,
            Interface = RequestInterface,
            Member = "Response",
            Path = naming.RequestPath(connection.UniqueName ?? string.Empty, token),
        };
        using var subscription = await connection.AddMatchAsync(rule,
            (message, _) =>
            {
                var reader = message.GetBodyReader();
                var response = reader.ReadUInt32();
                var results = reader.ReadDictionaryOfStringToVariantValue();
                IReadOnlyList<string> uris = results.TryGetValue("uris", out var found) ? found.GetArray<string>() : [];
                bool? writable = results.TryGetValue("writable", out var flag) ? flag.GetBool() : null;
                return naming.Answer(response, uris, writable);
            },
            notification => Settle(answered, notification),
            false, ObserverFlags.EmitOnReaderFailed | ObserverFlags.EmitOnConnectionClosed, null).ConfigureAwait(false);
        using var vanished = await connection.AddMatchAsync(new MatchRule
            {
                Type = MessageType.Signal,
                Sender = "org.freedesktop.DBus",
                Interface = "org.freedesktop.DBus",
                Member = "NameOwnerChanged",
                Arg0 = Service,
            },
            (message, _) =>
            {
                var reader = message.GetBodyReader();
                reader.ReadString();
                reader.ReadString();
                return reader.ReadString();
            },
            notification =>
            {
                if (notification is { HasValue: true, Value.Length: 0 }) answered.TrySetResult(null);
            },
            false, ObserverFlags.None, null).ConfigureAwait(false);
        using var cancelled = ct.Register(() => answered.TrySetCanceled(ct));
        await connection.CallMethodAsync(Call(connection, request, token), (message, _) => message.GetBodyReader().ReadObjectPath().ToString(), null).ConfigureAwait(false);
        return await answered.Task.ConfigureAwait(false);
    }

    private static void Settle(TaskCompletionSource<PortalOpenResult?> answered, Notification<PortalOpenResult?> notification)
    {
        if (notification.HasValue) answered.TrySetResult(notification.Value);
        else if (notification.IsCompletion && notification.Exception is { } exception) answered.TrySetException(exception);
        else if (notification.IsCompletion) answered.TrySetResult(null);
    }

    private MessageBuffer Call(DBusConnection connection, PortalOpenRequest request, string token)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Service, ObjectPath, ChooserInterface, "OpenFile", "ssa{sv}", MessageFlags.None);
        writer.WriteString(request.ParentWindow);
        writer.WriteString(request.Title);
        var options = writer.WriteDictionaryStart();
        writer.WriteDictionaryEntryStart();
        writer.WriteString("handle_token");
        writer.WriteVariantString(token);
        writer.WriteDictionaryEntryStart();
        writer.WriteString("multiple");
        writer.WriteVariantBool(request.Multiple);
        if (request.Filters.Count > 0)
        {
            writer.WriteDictionaryEntryStart();
            writer.WriteString("filters");
            writer.WriteSignature("a(sa(us))");
            var filters = writer.WriteArrayStart(DBusType.Struct);
            foreach (var filter in request.Filters)
            {
                writer.WriteStructureStart();
                writer.WriteString(filter.Name);
                var patterns = writer.WriteArrayStart(DBusType.Struct);
                foreach (var pattern in filter.Patterns)
                {
                    writer.WriteStructureStart();
                    writer.WriteUInt32(0);
                    writer.WriteString(pattern);
                }
                writer.WriteArrayEnd(patterns);
            }
            writer.WriteArrayEnd(filters);
        }
        writer.WriteDictionaryEnd(options);
        return writer.CreateMessage();
    }
}
