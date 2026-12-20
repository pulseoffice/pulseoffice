using System.Buffers.Binary;
using System.Text;

namespace PulseOffice.Formats.Packaging.Encryption.Ooxml;

internal sealed class CompoundFileReader
{
    private const uint MaxRegularSector = 0xFFFFFFFA;
    private const uint EndOfChain = 0xFFFFFFFE;
    private const uint NoStream = 0xFFFFFFFF;
    private const int EntrySize = 128;
    private const int MaxDepth = 64;

    public CompoundNode Read(byte[] data)
    {
        if (data.Length < 512 || !data.AsSpan(0, 8).SequenceEqual(CompoundFile.Signature)) throw Invalid("signature");
        var shift = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0x1E));
        if (shift is not (9 or 12)) throw Invalid("sector size");
        if (BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0x20)) != 6) throw Invalid("mini sector size");
        var file = new SectorFile(data, 1 << shift);

        var fatCount = U32(data, 0x2C);
        if (fatCount > file.SectorCount) throw Invalid("FAT size");
        var fatSectors = new List<uint>();
        for (var i = 0; i < 109 && fatSectors.Count < fatCount; i++)
        {
            var sector = U32(data, 0x4C + i * 4);
            if (sector < MaxRegularSector) fatSectors.Add(sector);
        }
        var difat = U32(data, 0x44);
        var difatGuard = 0;
        while (fatSectors.Count < fatCount && difat < MaxRegularSector)
        {
            if (++difatGuard > file.SectorCount) throw Invalid("DIFAT chain");
            var sector = file.Sector(difat);
            var ids = file.SectorSize / 4 - 1;
            for (var i = 0; i < ids && fatSectors.Count < fatCount; i++)
            {
                var id = U32(sector, i * 4);
                if (id < MaxRegularSector) fatSectors.Add(id);
            }
            difat = U32(sector, ids * 4);
        }

        var fat = new uint[fatSectors.Count * (file.SectorSize / 4)];
        for (var i = 0; i < fatSectors.Count; i++)
        {
            var sector = file.Sector(fatSectors[i]);
            for (var j = 0; j < file.SectorSize / 4; j++) fat[i * (file.SectorSize / 4) + j] = U32(sector, j * 4);
        }

        var directory = ReadChain(file.SectorSize, fat, U32(data, 0x30), null, file.Sector);
        if (directory.Length < EntrySize) throw Invalid("directory");
        var entries = Enumerable.Range(0, directory.Length / EntrySize).Select(i => Entry.Parse(directory.AsSpan(i * EntrySize, EntrySize), shift == 9)).ToArray();
        var root = entries[0];
        if (root.Type != 5) throw Invalid("root entry");

        var cutoff = U32(data, 0x38);
        var miniStream = root.Size == 0 ? [] : ReadChain(file.SectorSize, fat, root.Start, root.Size, file.Sector);
        var miniFatBytes = ReadChain(file.SectorSize, fat, U32(data, 0x3C), null, file.Sector);
        var miniFat = new uint[miniFatBytes.Length / 4];
        for (var i = 0; i < miniFat.Length; i++) miniFat[i] = U32(miniFatBytes, i * 4);
        var mini = new SectorFile(miniStream, 64, headerSectors: 0);

        byte[] Content(Entry entry) => entry.Size == 0
            ? []
            : entry.Size < cutoff
                ? ReadChain(64, miniFat, entry.Start, entry.Size, mini.Sector)
                : ReadChain(file.SectorSize, fat, entry.Start, entry.Size, file.Sector);

        var visited = new HashSet<uint>();
        IReadOnlyList<CompoundNode> Children(uint first, int depth)
        {
            if (depth > MaxDepth) throw Invalid("directory depth");
            var nodes = new List<CompoundNode>();
            var pending = new Stack<uint>();
            if (first != NoStream) pending.Push(first);
            while (pending.Count > 0)
            {
                var id = pending.Pop();
                if (id >= entries.Length || !visited.Add(id)) throw Invalid("directory tree");
                var entry = entries[id];
                if (entry.Left != NoStream) pending.Push(entry.Left);
                if (entry.Right != NoStream) pending.Push(entry.Right);
                switch (entry.Type)
                {
                    case 1:
                        nodes.Add(new CompoundNode(entry.Name, null, Children(entry.Child, depth + 1)));
                        break;
                    case 2:
                        nodes.Add(CompoundNode.Stream(entry.Name, Content(entry)));
                        break;
                }
            }
            return nodes;
        }

        visited.Add(0);
        return new CompoundNode(root.Name, null, Children(root.Child, 0));
    }

    private static byte[] ReadChain(int sectorSize, uint[] fat, uint start, long? size, Func<uint, ReadOnlySpan<byte>> sector)
    {
        using var output = new MemoryStream();
        var current = start;
        var steps = 0;
        while (current != EndOfChain && (size is null || output.Length < size))
        {
            if (current >= fat.Length || ++steps > fat.Length) throw Invalid("sector chain");
            output.Write(sector(current));
            current = fat[current];
        }
        if (size is { } length)
        {
            if (output.Length < length) throw Invalid("stream size");
            output.SetLength(length);
        }
        return output.ToArray();
    }

    private static uint U32(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);

    private static InvalidDataException Invalid(string what) => new($"Invalid compound file: {what}.");

    private sealed class SectorFile(byte[] data, int sectorSize, int headerSectors = 1)
    {
        public int SectorSize => sectorSize;

        public long SectorCount => data.Length / sectorSize;

        public ReadOnlySpan<byte> Sector(uint id)
        {
            var offset = ((long)id + headerSectors) * sectorSize;
            if (offset + sectorSize > data.Length) throw Invalid("sector out of range");
            return data.AsSpan((int)offset, sectorSize);
        }
    }

    private sealed record Entry(string Name, byte Type, uint Left, uint Right, uint Child, uint Start, long Size)
    {
        public static Entry Parse(ReadOnlySpan<byte> raw, bool version3)
        {
            var nameBytes = Math.Clamp((int)BinaryPrimitives.ReadUInt16LittleEndian(raw[64..]), 2, 64) - 2;
            var size = version3 ? BinaryPrimitives.ReadUInt32LittleEndian(raw[120..]) : (long)BinaryPrimitives.ReadUInt64LittleEndian(raw[120..]);
            if (size < 0) throw Invalid("stream size");
            return new Entry(Encoding.Unicode.GetString(raw[..(nameBytes & ~1)]), raw[66],
                U32(raw, 68), U32(raw, 72), U32(raw, 76), U32(raw, 116), size);
        }
    }
}
