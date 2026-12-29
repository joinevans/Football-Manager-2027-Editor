using FmSave;
using System.Text;

namespace FmLive;

public sealed record PersonNames(string First, string Last, string Common, string Full)
{
    public string Display => Common.Length != 0 ? Common :
        First.Length + Last.Length != 0 ? (First + " " + Last).Trim() : Full;
    public string Profile => Full.Length == 0 ? Display : Full;
    public PersonNames Trimmed() => new(First.Trim(), Last.Trim(), Common.Trim(), Full.Trim());

    public bool ValidChange(PersonNames old)
    {
        static bool Valid(string value, string previous)
        {
            if (value == previous) return true;
            if (value.Any(char.IsControl)) return false;
            try { return new UTF8Encoding(false, true).GetByteCount(value) <= 80; }
            catch (EncoderFallbackException) { return false; }
        }
        return Display.Length != 0 && (First.Length == 0) == (old.First.Length == 0) &&
            (Last.Length == 0) == (old.Last.Length == 0) &&
            (old.Common.Length > 0 || Last.Length > 0 || Common.Length == 0) &&
            Valid(First, old.First) && Valid(Last, old.Last) && Valid(Common, old.Common) && Valid(Full, old.Full);
    }
}

internal sealed record NameState(PersonNames Text, ulong First, ulong Last, ulong Common, ulong Full)
{
    public Identity Bind(Identity id) => id with { First = First, Last = Last, Common = Common, Full = Full };
}

// One dialog submission, including all changed parts, is one undoable operation.
internal sealed record NameEdit(NameState Old, NameState Next) : Field("档案", "修改姓名", 150, 1, 1, 2)
{
    public override string Format(int value)
    {
        var n = value == 1 ? Old.Text : Next.Text;
        return string.Join(" / ", new[] {
            Old.Text.First != Next.Text.First ? n.First : null, Old.Text.Last != Next.Text.Last ? n.Last : null,
            Old.Text.Common != Next.Text.Common ? n.Common : null, Old.Text.Full != Next.Text.Full ? n.Full : null
        }.Where(x => x != null).Select(x => x == "" ? "—" : x));
    }
}

internal sealed partial class GameReader
{
    readonly Dictionary<(int Part, string Text), ulong> knownNames = [];
    PersonNames AddNames(Identity id)
    {
        string Add(int part, ulong pointer)
        {
            string text = Name(pointer, true);
            if (text.Length > 0) knownNames.TryAdd((part, text), pointer);
            return text;
        }
        return new(Add(0, id.First), Add(1, id.Last), Add(2, id.Common), Name(id.Full));
    }

    public NameState NamesOf(Identity id)
    {
        names.Clear();
        string Read(ulong pointer, bool indirect = true)
        {
            if (pointer == 0) return "";
            string text = Name(pointer, indirect);
            return text.Length > 0 ? text : throw new InvalidOperationException("姓名记录已变化，请刷新后重试。");
        }
        var text = new PersonNames(Read(id.First), Read(id.Last), Read(id.Common), Read(id.Full, false));
        return new(text, id.First, id.Last, id.Common, id.Full);
    }

    // FM strings store a byte length followed by UTF-8 and a terminator. Never overwrite
    // a shared string. Keep the allocated text alive for the duration of this game.
    ulong NewText(string value)
    {
        var bytes = Utf8.GetBytes(value);
        var block = new byte[(bytes.Length + 17 + 7) & ~7];
        BitConverter.TryWriteBytes(block.AsSpan(), bytes.Length + 9);
        BitConverter.TryWriteBytes(block.AsSpan(8), 0x40000000);
        BitConverter.TryWriteBytes(block.AsSpan(12), bytes.Length);
        bytes.CopyTo(block, 16);
        return memory.CreateListData(block) + 12;
    }

    // First, last and common names are serialized by their index in separate tables.
    // Append only to verified spare capacity. Leave all existing entries intact.
    (ulong Header, ulong Start, ulong End, ulong Capacity) NameTable(ListChanges plan, int part, ulong model, out byte[] entry)
    {
        ulong location = memory.Module + layout.Players - 0x38 + (uint)part * 8;
        ulong header = Pointer(location);
        var data = new byte[24];
        Require(header, data);
        ulong start = Ptr(data), end = Ptr(data, 8), capacity = Ptr(data, 16);
        const string error = "无法核对姓名表，未修改姓名。";
        if (!Valid(start) || !Valid(capacity) || start > end || end > capacity ||
            (start | end | capacity) % 8 != 0 || end - start is < 800 or > 160000000 || capacity - start > 160000000)
            throw new InvalidDataException(error);
        plan.GuardLink(location, header);
        plan.GuardLink(header, start);
        plan.GuardLink(header + 16, capacity);
        foreach (ulong slot in new[] { start, start + (end - start) / 16 * 8, end - 8 })
        {
            ulong item = Pointer(slot);
            Require(item, data);
            if (BitConverter.ToUInt32(data, 8) != (slot - start) / 8 || Name(Ptr(data)).Length == 0)
                throw new InvalidDataException(error);
        }
        entry = new byte[24];
        if (model == 0) return (header, start, end, capacity);
        Require(model, entry);
        ulong index = BitConverter.ToUInt32(entry, 8);
        if (index >= (end - start) / 8 || Pointer(start + 8 * index) != model)
            throw new InvalidDataException(error);
        plan.GuardLink(start + 8 * index, model);
        return (header, start, end, capacity);
    }

    public NameState PrepareNames(ListChanges plan, NameState old, PersonNames text)
    {
        ulong Part(int part, string value, string prior, ulong pointer)
        {
            if (value == prior) return pointer;
            if (value.Length == 0) return 0;
            if (knownNames.TryGetValue((part, value), out ulong known) && Name(known, true) == value) return known;
            // A new common name inherits the surname's nationality, never its index.
            var table = NameTable(plan, part, pointer, out var entry);
            if (pointer == 0) NameTable(plan, 1, old.Last, out entry);
            if (table.End == table.Capacity) throw new InvalidOperationException("姓名表已满，请在游戏中另存并重载后重试。");
            var slot = Pointer(table.End);
            BitConverter.TryWriteBytes(entry.AsSpan(), NewText(value));
            BitConverter.TryWriteBytes(entry.AsSpan(8), (uint)((table.End - table.Start) / 8));
            entry.AsSpan(14, 2).Clear();
            ulong result = memory.CreateListData(entry);
            plan.Link(table.End, slot, result);
            plan.Link(table.Header + 8, table.End, table.End + 8);
            return result;
        }
        var first = Part(0, text.First, old.Text.First, old.First);
        var last = Part(1, text.Last, old.Text.Last, old.Last);
        var common = Part(2, text.Common, old.Text.Common, old.Common);
        ulong full = text.Full == old.Text.Full ? old.Full : text.Full.Length == 0 ? 0 : NewText(text.Full);
        return new(text, first, last, common, full);
    }

    public static void LinkNames(ListChanges plan, Entry entry, Role role, NameState before, NameState after)
    {
        ulong person = entry.Address + (role == Role.Player ? 0x288UL : role == Role.Manager ? 0x440UL : 0x100UL);
        plan.Link(person + 0x50, before.First, after.First);
        plan.Link(person + 0x58, before.Last, after.Last);
        plan.Link(person + 0x60, before.Common, after.Common);
        plan.Link(person + 0x40, before.Full, after.Full);
    }
}

public sealed partial class LiveSession
{
    public PersonNames GetNames(Person p) => reader.NamesOf(CheckOriginal(p).Identity).Text;

    public void Rename(Person p, PersonNames original, PersonNames input)
    {
        var text = input.Trimmed();
        if (text == original) return;
        if (!text.ValidChange(original) || new[] { input.First, input.Last, input.Common, input.Full }.Any(x => x.Any(char.IsControl)))
            throw new ArgumentException("请检查姓名，单项最多 80 个 UTF-8 字节。");
        var entry = CheckOriginal(p);
        var old = reader.NamesOf(entry.Identity);
        if (old.Text != original) throw new InvalidOperationException("姓名记录已变化，请刷新后重试。");
        var plan = new ListChanges(memory, reader, world);
        var next = reader.PrepareNames(plan, old, text);
        var field = new NameEdit(old, next);
        CommitNames(p, field, 1, "修改", plan);
        undo.Push(new(p, field, 1, 2, null));
        redo.Clear();
    }

    void CommitNames(Person p, NameEdit field, int from, string action, ListChanges? plan = null)
    {
        var current = CheckOriginal(p);
        var before = from == 1 ? field.Old : field.Next;
        var after = from == 1 ? field.Next : field.Old;
        var expected = after.Bind(current.Identity);
        if (reader.NamesOf(current.Identity) != before || reader.NamesOf(expected) != after)
            throw new InvalidOperationException("姓名记录已变化，请刷新后重试。");
        plan ??= new ListChanges(memory, reader, world);
        GameReader.LinkNames(plan, current, p.Role, before, after);
        string label = $"{world.Date:yyyy-MM-dd}  {DateTime.Now:HH:mm:ss}  {action}  {p.Name} ({p.Id})  {field.Name}  {field.Format(from)} → {field.Format(3 - from)}";
        try
        {
            plan.Commit(() =>
            {
                if (reader.Pointer(current.Slot) != current.Address ||
                    reader.ReadEntry(current.Slot, current.Address, p.Role == Role.Player) is not { } result ||
                    result.Identity != expected || reader.NamesOf(result.Identity) != after ||
                    !result.Ratings.SequenceEqual(current.Ratings))
                    throw new IOException("姓名回读不一致。");
            });
        }
        catch (Exception ex)
        {
            history.Add(label + "  操作失败  " + ex.Message);
            if (plan.Uncertain) failedWrite = "无法确认回退，请勿保存，请重载备份。";
            throw;
        }
        entries[p] = entries[p] with { Identity = expected };
        p.Name = after.Text.Display;
        p.FullName = after.Text.Profile;
        LastChecked = DateTime.Now;
        history.Add(label + "  回读一致");
    }
}
