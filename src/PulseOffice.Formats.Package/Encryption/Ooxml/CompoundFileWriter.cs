using System.Buffers.Binary;
using System.Text;

namespace PulseOffice.Formats.Packaging.Encryption.Ooxml;

internal sealed class CompoundFileWriter
{
    private const int SectorSize = 512;
    private const int MiniSectorSize = 64;
    private const int Cutoff = 4096;
    private const int IdsPerSector = SectorSize / 4;
    private const int HeaderFatSlots = 109;
    private const uint EndOfChain = 0xFFFFFFFE;
    private const uint Free = 0xFFFFFFFF;
    private const uint FatSector = 0xFFFFFFFD;
    private const uint DifatSector = 0xFFFFFFFC;
    private const uint NoStream = 0xFFFFFFFF;

    public void Write(CompoundNode root, Stream destination)
    {
        var entries = new List<Slot> { new(root, 5) };
        Place(entries, 0);

        var mini = new MemoryStream();
        var miniFat = new List<uint>();
        var big = new List<Slot>();
        foreach (var slot in entries.Where(slot => slot.Type == 2))
        {
            var content = slot.Node.Content!;
            if (content.Length == 0) slot.Start = EndOfChain;
            else if (content.Length < Cutoff)
            {
                slot.Start = (uint)miniFat.Count;
                var count = Sectors(content.Length, MiniSectorSize);
                for (var i = 0; i < count; i++) miniFat.Add(i == count - 1 ? EndOfChain : (uint)(miniFat.Count + 1));
                mini.Write(content);
                mini.SetLength(miniFat.Count * MiniSectorSize);
                mini.Position = mini.Length;
            }
            else big.Add(slot);
        }

        var directorySectors = Sectors(entries.Count * 128, SectorSize);
        var miniFatSectors = Sectors(miniFat.Count * 4, SectorSize);
        var miniStreamSectors = Sectors(mini.Length, SectorSize);
        var dataSectors = directorySectors + miniFatSectors + miniStreamSectors + big.Sum(slot => Sectors(slot.Node.Content!.Length, SectorSize));
        int fatSectors = 0, difatSectors = 0;
        while (true)
        {
            var fat = Sectors((long)(dataSectors + fatSectors + difatSectors) * 4, SectorSize);
            var difat = fat > HeaderFatSlots ? Sectors(fat - HeaderFatSlots, IdsPerSector - 1) : 0;
            if (fat == fatSectors && difat == difatSectors) break;
            (fatSectors, difatSectors) = (fat, difat);
        }

        var table = new uint[fatSectors * IdsPerSector];
        Array.Fill(table, Free);
        var next = 0;
        int Chain(long sectors, uint marker = 0)
        {
            var first = next;
            for (var i = 0; i < sectors; i++, next++) table[next] = marker != 0 ? marker : i == sectors - 1 ? EndOfChain : (uint)(next + 1);
            return sectors == 0 ? -1 : first;
        }

        var difatStart = Chain(difatSectors, DifatSector);
        var fatStart = Chain(fatSectors, FatSector);
        var directoryStart = Chain(directorySectors);
        var miniFatStart = Chain(miniFatSectors);
        var miniStreamStart = Chain(miniStreamSectors);
        foreach (var slot in big) slot.Start = (uint)Chain(Sectors(slot.Node.Content!.Length, SectorSize));
        entries[0].Start = miniStreamStart < 0 ? EndOfChain : (uint)miniStreamStart;

        var header = new byte[SectorSize];
        CompoundFile.Signature.CopyTo(header);
        U16(header, 0x18, 0x3E);
        U16(header, 0x1A, 3);
        U16(header, 0x1C, 0xFFFE);
        U16(header, 0x1E, 9);
        U16(header, 0x20, 6);
        U32(header, 0x2C, (uint)fatSectors);
        U32(header, 0x30, (uint)directoryStart);
        U32(header, 0x38, Cutoff);
        U32(header, 0x3C, miniFatStart < 0 ? EndOfChain : (uint)miniFatStart);
        U32(header, 0x40, (uint)miniFatSectors);
        U32(header, 0x44, difatStart < 0 ? EndOfChain : (uint)difatStart);
        U32(header, 0x48, (uint)difatSectors);
        for (var i = 0; i < HeaderFatSlots; i++) U32(header, 0x4C + i * 4, i < fatSectors ? (uint)(fatStart + i) : Free);
        destination.Write(header);

        var sector = new byte[SectorSize];
        for (var d = 0; d < difatSectors; d++)
        {
            for (var i = 0; i < IdsPerSector - 1; i++)
            {
                var index = HeaderFatSlots + d * (IdsPerSector - 1) + i;
                U32(sector, i * 4, index < fatSectors ? (uint)(fatStart + index) : Free);
            }
            U32(sector, SectorSize - 4, d == difatSectors - 1 ? EndOfChain : (uint)(difatStart + d + 1));
            destination.Write(sector);
        }

        var tableBytes = new byte[table.Length * 4];
        for (var i = 0; i < table.Length; i++) U32(tableBytes, i * 4, table[i]);
        destination.Write(tableBytes);

        var directory = new byte[directorySectors * SectorSize];
        for (var i = 0; i < directorySectors * 4; i++)
            WriteEntry(i < entries.Count ? entries[i] : null, directory.AsSpan(i * 128, 128), i == 0 ? mini.Length : 0);
        destination.Write(directory);

        var miniFatBytes = new byte[miniFatSectors * SectorSize];
        miniFatBytes.AsSpan().Fill(0xFF);
        for (var i = 0; i < miniFat.Count; i++) U32(miniFatBytes, i * 4, miniFat[i]);
        destination.Write(miniFatBytes);

        WritePadded(destination, mini.GetBuffer().AsSpan(0, (int)mini.Length));
        foreach (var slot in big) WritePadded(destination, slot.Node.Content);
    }

    private static void Place(List<Slot> entries, int parent)
    {
        var children = entries[parent].Node.Children
            .OrderBy(child => child.Name.Length)
            .ThenBy(child => child.Name.ToUpperInvariant(), StringComparer.Ordinal)
            .Select(child => new Slot(child, child.IsStream ? (byte)2 : (byte)1))
            .ToList();
        var first = entries.Count;
        entries.AddRange(children);
        var height = (int)Math.Floor(Math.Log2(children.Count + 1));
        entries[parent].Child = Balance(entries, first, 0, children.Count - 1, 0, height);
        for (var i = 0; i < children.Count; i++)
            if (entries[first + i].Type == 1) Place(entries, first + i);
    }

    private static uint Balance(List<Slot> entries, int first, int low, int high, int depth, int height)
    {
        if (low > high) return NoStream;
        var middle = (low + high + 1) / 2;
        var slot = entries[first + middle];
        slot.Black = depth < height;
        slot.Left = Balance(entries, first, low, middle - 1, depth + 1, height);
        slot.Right = Balance(entries, first, middle + 1, high, depth + 1, height);
        return (uint)(first + middle);
    }

    private static int Sectors(long bytes, int size) => (int)((bytes + size - 1) / size);

    private static void WritePadded(Stream destination, ReadOnlySpan<byte> content)
    {
        destination.Write(content);
        var padding = (SectorSize - content.Length % SectorSize) % SectorSize;
        if (padding > 0) destination.Write(new byte[padding]);
    }

    private static void U16(Span<byte> target, int offset, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(target[offset..], value);

    private static void U32(Span<byte> target, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(target[offset..], value);

    private sealed class Slot(CompoundNode node, byte type)
    {
        public CompoundNode Node => node;

        public byte Type => type;

        public uint Left { get; set; } = NoStream;

        public uint Right { get; set; } = NoStream;

        public uint Child { get; set; } = NoStream;

        public uint Start { get; set; } = EndOfChain;

        public bool Black { get; set; } = true;
    }

    private static void WriteEntry(Slot? slot, Span<byte> target, long rootSize)
    {
        U32(target, 68, NoStream);
        U32(target, 72, NoStream);
        U32(target, 76, NoStream);
        if (slot is null) return;
        var name = slot.Node.Name.Length > 31 ? slot.Node.Name[..31] : slot.Node.Name;
        Encoding.Unicode.GetBytes(name, target);
        U16(target, 64, (ushort)((name.Length + 1) * 2));
        target[66] = slot.Type;
        target[67] = slot.Black ? (byte)1 : (byte)0;
        U32(target, 68, slot.Left);
        U32(target, 72, slot.Right);
        U32(target, 76, slot.Child);
        U32(target, 116, slot.Type == 1 ? 0 : slot.Start);
        U32(target, 120, (uint)(slot.Type == 5 ? rootSize : slot.Type == 2 ? slot.Node.Content!.Length : 0));
    }
}
