using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PulseOffice.Platform;

public interface IInstanceTransport
{
    bool TrySend(byte[] payload, TimeSpan timeout);

    IDisposable? Serve(Func<byte[], bool> receive);
}

public interface IInstanceArrivalSink
{
    void Attach(Action<IReadOnlyList<string>> receive);
}

public interface IInstanceHandOff
{
    bool TryForward(IReadOnlyList<string> arguments);

    IInstanceArrivalSink Listen();
}

public sealed class InstanceHandOff(IInstanceTransport transport, ILogger logger) : IInstanceHandOff, IDisposable
{
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(3);

    private const int MaximumArguments = 256;

    private readonly BufferedArrivals _arrivals = new();

    private IDisposable? _server;

    public InstanceHandOff(IInstanceTransport transport)
        : this(transport, NullLogger.Instance)
    {
    }

    public bool TryForward(IReadOnlyList<string> arguments)
    {
        var absolute = arguments.Select(Absolute).ToArray();
        var forwarded = transport.TrySend(JsonSerializer.SerializeToUtf8Bytes(absolute), SendTimeout);
        if (forwarded) logger.LogInformation("Handed {Count} argument(s) to the running instance", absolute.Length);
        return forwarded;
    }

    public IInstanceArrivalSink Listen()
    {
        _server ??= transport.Serve(Receive);
        if (_server is null) logger.LogWarning("Could not listen for other instances; documents opened later start a new process");
        return _arrivals;
    }

    public void Dispose() => _server?.Dispose();

    private bool Receive(byte[] payload)
    {
        string[]? arguments;
        try
        {
            arguments = JsonSerializer.Deserialize<string[]>(payload);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Ignored a malformed message from another instance");
            return false;
        }

        if (arguments is null || arguments.Length > MaximumArguments || arguments.Any(argument => argument is null)) return false;
        logger.LogInformation("Received {Count} argument(s) from another instance", arguments.Length);
        _arrivals.Deliver(arguments);
        return true;
    }

    private static string Absolute(string argument) =>
        argument.StartsWith('-') || Uri.TryCreate(argument, UriKind.Absolute, out var uri) && !uri.IsFile
            ? argument
            : Path.GetFullPath(argument);

    private sealed class BufferedArrivals : IInstanceArrivalSink
    {
        private readonly Lock _gate = new();

        private readonly List<IReadOnlyList<string>> _pending = [];

        private Action<IReadOnlyList<string>>? _receive;

        public void Attach(Action<IReadOnlyList<string>> receive)
        {
            IReadOnlyList<string>[] pending;
            lock (_gate)
            {
                _receive = receive;
                pending = [.. _pending];
                _pending.Clear();
            }

            foreach (var arguments in pending) receive(arguments);
        }

        public void Deliver(IReadOnlyList<string> arguments)
        {
            Action<IReadOnlyList<string>>? receive;
            lock (_gate)
            {
                receive = _receive;
                if (receive is null) _pending.Add(arguments);
            }

            receive?.Invoke(arguments);
        }
    }
}

public sealed class LocalSocketInstanceTransport(string socketPath, IPrivateFiles privateFiles, ILogger logger) : IInstanceTransport
{
    private const int MaximumPayload = 1 << 20;

    private const byte Acknowledged = 1;

    public bool TrySend(byte[] payload, TimeSpan timeout)
    {
        if (!File.Exists(socketPath)) return false;
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.SendTimeout = (int)timeout.TotalMilliseconds;
            socket.ReceiveTimeout = (int)timeout.TotalMilliseconds;
            socket.Connect(new UnixDomainSocketEndPoint(socketPath));
            socket.Send(payload);
            socket.Shutdown(SocketShutdown.Send);
            var answer = new byte[1];
            return socket.Receive(answer) == 1 && answer[0] == Acknowledged;
        }
        catch (SocketException ex)
        {
            logger.LogInformation("No running instance answered at {Path}: {Error}", socketPath, ex.SocketErrorCode);
            return false;
        }
    }

    public IDisposable? Serve(Func<byte[], bool> receive)
    {
        try
        {
            var folder = Path.GetDirectoryName(socketPath);
            if (!string.IsNullOrEmpty(folder)) privateFiles.CreateFolder(folder);
            if (File.Exists(socketPath)) File.Delete(socketPath);
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Bind(new UnixDomainSocketEndPoint(socketPath));
            TryRestrict();
            socket.Listen(8);
            var server = new Server(socket, socketPath, receive, logger);
            server.Start();
            return server;
        }
        catch (Exception ex) when (ex is SocketException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not open the instance socket at {Path}", socketPath);
            return null;
        }
    }

    private void TryRestrict()
    {
        try
        {
            privateFiles.Restrict(socketPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            logger.LogDebug(ex, "Could not restrict the instance socket");
        }
    }

    private sealed class Server(Socket socket, string path, Func<byte[], bool> receive, ILogger logger) : IDisposable
    {
        private readonly CancellationTokenSource _stop = new();

        public void Start() => _ = Task.Run(AcceptAsync);

        public void Dispose()
        {
            _stop.Cancel();
            socket.Dispose();
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogDebug(ex, "Could not remove the instance socket");
            }
        }

        private async Task AcceptAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                Socket client;
                try
                {
                    client = await socket.AcceptAsync(_stop.Token);
                }
                catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
                {
                    return;
                }

                _ = Task.Run(() => HandleAsync(client));
            }
        }

        private async Task HandleAsync(Socket client)
        {
            using (client)
            {
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(5));
                    using var buffer = new MemoryStream();
                    var chunk = new byte[8192];
                    while (true)
                    {
                        var read = await client.ReceiveAsync(chunk, SocketFlags.None, timeout.Token);
                        if (read == 0) break;
                        buffer.Write(chunk, 0, read);
                        if (buffer.Length > MaximumPayload) return;
                    }

                    if (receive(buffer.ToArray())) await client.SendAsync(new[] { Acknowledged }, SocketFlags.None, timeout.Token);
                }
                catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
                {
                    logger.LogDebug(ex, "Instance hand-off connection dropped");
                }
            }
        }
    }
}
