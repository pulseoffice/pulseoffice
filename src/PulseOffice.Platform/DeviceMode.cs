using System.Buffers.Binary;

namespace PulseOffice.Platform;

public sealed class DeviceMode
{
    public const int LeastLength = 102;

    private const int DriverVersionOffset = 66;
    private const int SizeOffset = 68;
    private const int DriverExtraOffset = 70;
    private const int FieldsOffset = 72;
    private const int OrientationOffset = 76;
    private const int PaperSizeOffset = 78;
    private const int PaperLengthOffset = 80;
    private const int PaperWidthOffset = 82;
    private const int CopiesOffset = 86;
    private const int SourceOffset = 88;
    private const int QualityOffset = 90;
    private const int ColorOffset = 92;
    private const int DuplexOffset = 94;
    private const int VerticalResolutionOffset = 96;
    private const int CollateOffset = 100;

    private const uint OrientationField = 0x1;
    private const uint PaperSizeField = 0x2;
    private const uint PaperLengthField = 0x4;
    private const uint PaperWidthField = 0x8;
    private const uint CopiesField = 0x100;
    private const uint SourceField = 0x200;
    private const uint QualityField = 0x400;
    private const uint ColorField = 0x800;
    private const uint DuplexField = 0x1000;
    private const uint VerticalResolutionField = 0x2000;
    private const uint CollateField = 0x8000;

    private readonly byte[] _bytes;

    private DeviceMode(byte[] bytes) => _bytes = bytes;

    public static DeviceMode? From(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < LeastLength) return null;
        var declared = BinaryPrimitives.ReadUInt16LittleEndian(bytes[SizeOffset..]) + BinaryPrimitives.ReadUInt16LittleEndian(bytes[DriverExtraOffset..]);
        return declared < LeastLength || declared > bytes.Length ? null : new DeviceMode(bytes.ToArray());
    }

    public ReadOnlyMemory<byte> Bytes => _bytes;

    public bool SameDriver(DeviceMode other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Word(DriverVersionOffset) == other.Word(DriverVersionOffset)
            && Word(SizeOffset) == other.Word(SizeOffset)
            && Word(DriverExtraOffset) == other.Word(DriverExtraOffset);
    }

    public PrintOrientation? Orientation => Field(OrientationField, OrientationOffset) is { } value && Enum.IsDefined((PrintOrientation)value) ? (PrintOrientation)value : null;

    public short? Source => Field(SourceField, SourceOffset);

    public short? Quality => Field(QualityField, QualityOffset);

    public short? VerticalResolution => Field(VerticalResolutionField, VerticalResolutionOffset);

    public short? Color => Field(ColorField, ColorOffset);

    public short? Duplex => Field(DuplexField, DuplexOffset);

    public short? Copies => Field(CopiesField, CopiesOffset);

    public DeviceMode WithPaper(PrintPaper paper)
    {
        ArgumentNullException.ThrowIfNull(paper);
        return With(OrientationField, OrientationOffset, (short)paper.Orientation)
            .With(PaperSizeField, PaperSizeOffset, paper.PaperSize)
            .With(PaperLengthField, PaperLengthOffset, paper.LengthTenthsOfMillimetre)
            .With(PaperWidthField, PaperWidthOffset, paper.WidthTenthsOfMillimetre);
    }

    public DeviceMode WithSource(short source) => With(SourceField, SourceOffset, source);

    public DeviceMode WithColor(short color) => With(ColorField, ColorOffset, color);

    public DeviceMode WithDuplex(short duplex) => With(DuplexField, DuplexOffset, duplex);

    public DeviceMode WithQuality(short quality) => With(QualityField, QualityOffset, quality).Without(VerticalResolutionField);

    public DeviceMode WithResolution(short horizontal, short vertical) =>
        With(QualityField, QualityOffset, horizontal).With(VerticalResolutionField, VerticalResolutionOffset, vertical);

    public DeviceMode WithSingleCopy()
    {
        var mode = Copies is null ? this : With(CopiesField, CopiesOffset, 1);
        return mode.Field(CollateField, CollateOffset) is null ? mode : mode.With(CollateField, CollateOffset, 0);
    }

    private uint Fields => BinaryPrimitives.ReadUInt32LittleEndian(_bytes.AsSpan(FieldsOffset));

    private short Word(int offset) => BinaryPrimitives.ReadInt16LittleEndian(_bytes.AsSpan(offset));

    private short? Field(uint field, int offset) => (Fields & field) == 0 ? null : Word(offset);

    private DeviceMode With(uint field, int offset, short value)
    {
        var bytes = (byte[])_bytes.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(FieldsOffset), Fields | field);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(offset), value);
        return new DeviceMode(bytes);
    }

    private DeviceMode Without(uint field)
    {
        var bytes = (byte[])_bytes.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(FieldsOffset), Fields & ~field);
        return new DeviceMode(bytes);
    }
}
