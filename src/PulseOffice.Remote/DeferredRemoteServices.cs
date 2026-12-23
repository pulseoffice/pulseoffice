using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Remote;

public sealed class DeferredRemoteStorage(RemoteProtocol protocol, Func<IRemoteStorage> create) : IRemoteStorage
{
    private readonly Lazy<IRemoteStorage> _storage = new(create ?? throw new ArgumentNullException(nameof(create)));

    public RemoteProtocol Protocol => protocol;

    public bool IsCreated => _storage.IsValueCreated;

    public bool SupportsCheckOut => _storage.Value.SupportsCheckOut;

    public Task<OperationResult<IReadOnlyList<RemoteEntry>>> ListAsync(RemoteConnection connection, string path, CancellationToken ct = default) =>
        _storage.Value.ListAsync(connection, path, ct);

    public Task<OperationResult<RemoteContent>> ReadAsync(RemoteConnection connection, string path, CancellationToken ct = default) =>
        _storage.Value.ReadAsync(connection, path, ct);

    public Task<OperationResult<RemoteWriteOutcome>> WriteAsync(
        RemoteConnection connection, string path, byte[] content, RemoteWriteConditions? conditions, CancellationToken ct = default) =>
        _storage.Value.WriteAsync(connection, path, content, conditions, ct);

    public Task<OperationResult<RemoteLock>> LockAsync(RemoteConnection connection, string path, CancellationToken ct = default) =>
        _storage.Value.LockAsync(connection, path, ct);

    public Task<OperationResult<bool>> UnlockAsync(RemoteConnection connection, RemoteLock held, CancellationToken ct = default) =>
        _storage.Value.UnlockAsync(connection, held, ct);
}

public sealed class DeferredRemoteSignIn(Func<RemoteProtocol, bool> handles, Func<IRemoteSignIn> create) : IRemoteSignIn
{
    private readonly Lazy<IRemoteSignIn> _signIn = new(create ?? throw new ArgumentNullException(nameof(create)));

    public bool IsCreated => _signIn.IsValueCreated;

    public bool Handles(RemoteProtocol protocol) => handles(protocol);

    public bool IsSignedIn(RemoteConnection connection) => _signIn.Value.IsSignedIn(connection);

    public Task<OperationResult<bool>> SignInAsync(RemoteConnection connection, CancellationToken ct = default) =>
        _signIn.Value.SignInAsync(connection, ct);

    public Task SignOutAsync(RemoteConnection connection, CancellationToken ct = default) => _signIn.Value.SignOutAsync(connection, ct);
}
