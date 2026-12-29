using System.Buffers.Binary;
using System.Text;
using ZstdSharp;
using ZstdSharp.Unsafe;

namespace FmSave;

internal sealed class Archive
{
    internal record Entry(string Name, int Slot, int Offset, int Size, int Length);
    private readonly byte[] file, index;
    private readonly List<Entry> entries;
    private readonly Entry database;
    internal readonly byte[] Db;
    internal readonly string Version, Manager, Club;
    internal readonly DateOnly? Date;
    internal int Count => entries.Count;

    static void Check(bool ok)
    {
        if (!ok) throw new InvalidDataException("存档目录、数据长度或文件格式不符合预期。");
    }

    static byte[] ReadFrame(Stream input, int limit)
    {
        using var stream = new DecompressionStream(input, leaveOpen: true);
        using var output = new MemoryStream(Math.Min(limit, 8 << 20));
        byte[] buf = new byte[65536];
        int n;
        while ((n = stream.Read(buf)) != 0)
        {
            Check(output.Length + n <= limit);
            output.Write(buf, 0, n);
        }
        return output.ToArray();
    }

    static string Text(BinaryReader reader)
    {
        int n = reader.ReadInt32();
        Check(n is >= 0 and <= 16384);
        var data = reader.ReadBytes(n);
        Check(data.Length == n);
        return Encoding.UTF8.GetString(data);
    }

    // FMF offsets are relative to the header, including in an embedded archive.
    internal static (byte[] Index, List<Entry> Entries) ReadIndex(Stream source, int limit = 32 << 20)
    {
        long origin = source.Position, size = source.Length - origin;
        Span<byte> header = stackalloc byte[26];
        Check(size > 36);
        source.ReadExactly(header);
        ReadOnlySpan<byte> magic = [2, 1, 102, 109, 102, 46, 8, 0, 0];
        Check(header.StartsWith(magic) && BitConverter.ToInt64(header[17..]) == 17 && header[25] == 3);
        int end = checked((int)BitConverter.ToInt64(header[9..]) + 9);
        Check(end >= 26 && end <= size - 9);
        source.Position = origin + end;
        source.ReadExactly(header[..9]);
        Check(header.StartsWith(magic));
        var index = ReadFrame(source, limit);
        List<Entry> entries = [];
        using var r = new BinaryReader(new MemoryStream(index));
        void Folder(int depth)
        {
            Check(depth < 16);
            Text(r);
            int count = r.ReadInt32();
            Check(count >= 0 && count <= 200000 - entries.Count);
            for (int i = 0; i < count; i++)
            {
                string name = Text(r) + Text(r);
                int at = (int)r.BaseStream.Position;
                int Number() => checked((int)r.ReadInt64());
                entries.Add(new(name, at, Number(), Number(), Number()));
                r.ReadInt64(); r.ReadInt64();
            }
            int dirs = r.ReadInt32();
            Check(dirs is >= 0 and <= 10000);
            for (int j = 0; j < dirs; j++) Folder(depth + 1);
        }
        Folder(0);
        Check(r.BaseStream.Position == index.Length);
        entries.Sort((a, b) => a.Offset.CompareTo(b.Offset));
        int cursor = 0;
        foreach (var e in entries)
        {
            Check(e.Offset == cursor && e.Size > 0 && e.Length is >= 0 and <= 768 * 1024 * 1024);
            cursor = checked(cursor + e.Size);
        }
        Check(cursor == end - 26);
        return (index, entries);
    }

    internal Archive(byte[] bytes)
    {
        file = bytes;
        using var stream = new MemoryStream(file, false);
        (index, entries) = ReadIndex(stream);
        database = entries.Single(x => x.Name == "game_db.dat");
        using var summary = new BinaryReader(new MemoryStream(Extract(entries.Single(x => x.Name == "save_game_summary.dat"))));
        summary.BaseStream.Position = 8;
        Text(summary);
        Version = Text(summary);
        if (!Version.StartsWith("27.2.1+")) throw new NotSupportedException($"尚未适配 FM {Version}。当前支持 27.2.1。");
        // The summary contains one length-prefixed name for each loaded league.
        int leagueCount = summary.ReadInt32();
        Check(leagueCount >= 0 && leagueCount <= (summary.BaseStream.Length - summary.BaseStream.Position - 16) / 4);
        for (int i = 0; i < leagueCount; i++) Text(summary);
        summary.ReadInt64();
        Manager = Text(summary); Club = Text(summary);
        if (summary.BaseStream.Length - summary.BaseStream.Position >= 8)
        {
            summary.ReadInt32();
            Date = FootballDate.Decode(summary.ReadUInt16(), summary.ReadUInt16());
        }
        Db = Extract(database);
    }

    byte[] Extract(Entry e)
    {
        using var input = new MemoryStream(file, 26 + e.Offset, e.Size, false);
        var data = ReadFrame(input, e.Length);
        Check(data.Length == e.Length);
        return data;
    }

    internal void Write(Stream output, byte[] edited)
    {
        using var codec = new Compressor(3);
        codec.SetParameter(ZSTD_cParameter.ZSTD_c_checksumFlag, 1);
        codec.SetParameter(ZSTD_cParameter.ZSTD_c_contentSizeFlag, 0);
        var header = file[..26];
        var toc = index.ToArray();
        output.Write(header);
        foreach (var e in entries)
        {
            long start = output.Position;
            if (e == database) output.Write(codec.Wrap(edited));
            else output.Write(file, 26 + e.Offset, e.Size);
            if (e == database) BinaryPrimitives.WriteInt64LittleEndian(toc.AsSpan(e.Slot + 16), edited.Length);
            BinaryPrimitives.WriteInt64LittleEndian(toc.AsSpan(e.Slot), start - 26);
            BinaryPrimitives.WriteInt64LittleEndian(toc.AsSpan(e.Slot + 8), output.Position - start);
        }
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(9), output.Position - 9);
        output.Write(header, 0, 9);
        output.Write(codec.Wrap(toc));
        output.Position = 0;
        output.Write(header);
    }

    internal void Verify(Archive other, byte[] expected)
    {
        Check(other.Db.AsSpan().SequenceEqual(expected) && other.Count == Count);
        for (int i = 0; i < Count; i++)
        {
            var x = entries[i]; var y = other.entries[i];
            Check(x.Name == y.Name && (x == database ? expected.Length : x.Length) == y.Length);
            if (x != database) Check(file.AsSpan(x.Offset + 26, x.Size).SequenceEqual(other.file.AsSpan(y.Offset + 26, y.Size)));
        }
    }
}
