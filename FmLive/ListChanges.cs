namespace FmLive;

// Only support FM27 lists of pointers. Do not infer capacity from adjacent bytes.
internal sealed record GameList(ulong Address, byte[] Header, ulong[] Items)
{
    public ulong Begin => BitConverter.ToUInt64(Header);
    public ulong End => BitConverter.ToUInt64(Header, 8);
    public ulong Capacity => BitConverter.ToUInt64(Header, 16);
    public static byte[] Bytes(ulong[] items)
    {
        var bytes = new byte[items.Length * 8];
        Buffer.BlockCopy(items, 0, bytes, 0, bytes.Length);
        return bytes;
    }
}

internal sealed partial class GameReader
{
    public GameList ListAt(ulong address, int max = 512)
    {
        var header = new byte[24];
        Require(address, header);
        ulong begin = Ptr(header), end = Ptr(header, 8), cap = Ptr(header, 16);
        if (begin == 0 && end == 0 && cap == 0) return new(address, header, []);
        if (!Valid(begin) || !Valid(cap) || begin > end || end > cap || (begin | end | cap) % 8 != 0 ||
            cap - begin > 4096 || (end - begin) / 8 > (uint)max)
            throw new InvalidDataException("列表容量或长度异常，不能修改。");
        var data = new byte[end - begin];
        if (data.Length != 0) Require(begin, data);
        var items = new ulong[data.Length / 8];
        Buffer.BlockCopy(data, 0, items, 0, data.Length);
        if (items.Any(a => !Valid(a)) || items.Distinct().Count() != items.Length)
            throw new InvalidDataException("列表含空记录或重复项，不能修改。");
        return new(address, header, items);
    }
}

// Planning never changes an existing game object. Check both the original list and
// the expected new contents, and restore only bytes still matching our own writes.
internal sealed class ListChanges(IGameMemory memory, GameReader reader, World world)
{
    sealed record Patch(ulong Address, byte[] Before, byte[] After);
    readonly List<Patch> edits = [];
    readonly List<(ulong Address, byte[] Expected)> guards = [];
    readonly List<(GameList List, ulong[] Expected)> lists = [];
    public bool Uncertain { get; private set; }

    public void Replace(ulong address, byte[] before, byte[] after)
    {
        if (before.AsSpan().SequenceEqual(after)) return;
        if (before.Length != after.Length || before.Length is 0 or > 4096 ||
            edits.Any(x => address < x.Address + (uint)x.After.Length && x.Address < address + (uint)after.Length))
            throw new InvalidDataException("待修改的记录重叠或长度异常。");
        edits.Add(new(address, before, after));
    }

    public void Link(ulong address, ulong before, ulong after) =>
        Replace(address, BitConverter.GetBytes(before), BitConverter.GetBytes(after));

    public void GuardLink(ulong address, ulong expected) => guards.Add((address, BitConverter.GetBytes(expected)));
    public void GuardInt(ulong address, int expected) => guards.Add((address, BitConverter.GetBytes(expected)));

    public void Remove(GameList list, ulong item)
    {
        if (!list.Items.Contains(item)) throw new InvalidOperationException("原名单里没有此人。");
        var result = list.Items.Where(v => v != item).ToArray();
        lists.Add((list, result));
        Replace(list.Begin, GameList.Bytes(list.Items), GameList.Bytes([.. result, 0]));
        Link(list.Address + 8, list.End, list.End - 8);
    }

    public void Append(GameList list, ulong item)
    {
        if (list.Items.Contains(item) || list.Items.Length >= 512)
            throw new InvalidOperationException("目标列表已满或存在重复记录。");
        ulong[] result = [.. list.Items, item];
        lists.Add((list, result));
        if (list.End < list.Capacity)
        {
            Link(list.End, reader.Pointer(list.End), item);
            Link(list.Address + 8, list.End, list.End + 8);
            return;
        }
        int capacity = Math.Max(4, Math.Min(512, result.Length * 2));
        var bytes = new byte[capacity * 8];
        GameList.Bytes(result).CopyTo(bytes, 0);
        ulong start = memory.CreateListData(bytes);
        Replace(list.Address, list.Header, GameList.Bytes([start, start + (uint)result.Length * 8, start + (uint)bytes.Length]));
    }

    bool Same(ulong address, byte[] expected)
    {
        var current = new byte[expected.Length];
        return memory.Read(address, current) && current.AsSpan().SequenceEqual(expected);
    }

    public void Commit(Action verify)
    {
        bool Stable() => guards.All(g => Same(g.Address, g.Expected));
        foreach (var (list, _) in lists)
            if (!Same(list.Address, list.Header) || list.Items.Length > 0 && !Same(list.Begin, GameList.Bytes(list.Items)))
                throw new InvalidOperationException("名单已经变化，请刷新。");
        if (edits.Count == 0 || !Stable() || edits.Any(e => !Same(e.Address, e.Before)))
            throw new InvalidOperationException("原始记录不一致，已取消修改。");
        var attempted = new Stack<Patch>();
        try
        {
            foreach (var patch in edits)
            {
                if (reader.CurrentWorld() != world || !Stable() || !Same(patch.Address, patch.Before))
                    throw new InvalidOperationException("游戏已发生变化。");
                attempted.Push(patch);
                memory.Write(patch.Address, patch.After);
                if (!Same(patch.Address, patch.After)) throw new IOException("游戏记录回读不一致。");
            }
            foreach (var (list, expected) in lists)
                if (!reader.ListAt(list.Address).Items.SequenceEqual(expected))
                    throw new IOException("目标名单核对失败。");
            if (!Stable() || edits.Any(e => !Same(e.Address, e.After)) || reader.CurrentWorld() != world)
                throw new IOException("写入过程中游戏发生变化。");
            verify();
        }
        catch (Exception ex)
        {
            foreach (var patch in attempted)
            {
                try
                {
                    if (reader.CurrentWorld() != world || !Stable()) { Uncertain = true; break; }
                    if (Same(patch.Address, patch.Before)) continue;
                    if (!Same(patch.Address, patch.After)) { Uncertain = true; continue; }
                    memory.Write(patch.Address, patch.Before);
                    if (!Same(patch.Address, patch.Before)) Uncertain = true;
                }
                catch { Uncertain = true; }
            }
            throw new IOException(ex.Message + (Uncertain ? " 无法确认回退，请勿保存，请重载备份。" : " 已核对并恢复原有记录。"), ex);
        }
    }
}
