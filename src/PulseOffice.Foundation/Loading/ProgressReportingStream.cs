namespace PulseOffice.Foundation.Loading;

public sealed class ProgressReportingStream(Stream inner, long length, IProgress<double> progress, CancellationToken ct, bool leaveOpen = true) : Stream
{
    private const double Step = 0.01;

    private long _consumed;
    private double _reported = -1;

    public override bool CanRead => inner.CanRead;

    public override bool CanSeek => inner.CanSeek;

    public override bool CanWrite => false;

    public override long Length => inner.Length;

    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    public override int Read(byte[] buffer, int offset, int count) => Consumed(inner.Read(buffer, offset, count));

    public override int Read(Span<byte> buffer) => Consumed(inner.Read(buffer));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        Consumed(await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int ReadByte()
    {
        var value = inner.ReadByte();
        Consumed(value < 0 ? 0 : 1);
        return value;
    }

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !leaveOpen) inner.Dispose();
        base.Dispose(disposing);
    }

    private int Consumed(int read)
    {
        ct.ThrowIfCancellationRequested();
        _consumed += read;
        if (length <= 0) return read;
        var fraction = Math.Min(1, (double)_consumed / length);
        if (fraction - _reported < Step && !(fraction >= 1 && _reported < 1)) return read;
        _reported = fraction;
        progress.Report(fraction);
        return read;
    }
}
