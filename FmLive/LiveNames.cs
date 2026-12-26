using FmSave;

namespace FmLive;

// A name key is local to one roster. Only reuse an existing name record in the same category.
// Never edit the text, which may be shared by any number of people.
public sealed record LiveNameField : Field
{
    internal LiveNameField(string label, int index) : base("档案", label, index, 1, 1, int.MaxValue) { }
    readonly Dictionary<ulong, int> keys = [];
    readonly List<(ulong Address, string Name)> records = [];
    internal bool Contains(ulong pointer) => keys.ContainsKey(pointer);
    internal int Key(ulong pointer) => keys.GetValueOrDefault(pointer);
    internal void Add(ulong pointer, string name)
    {
        if (name.Length != 0 && keys.TryAdd(pointer, records.Count + 1)) records.Add((pointer, name));
    }
    internal ulong Address(int key) => records[key - 1].Address;
    public override string Format(int value) => records[value - 1].Name;
    public int Count => records.Count;
    public IEnumerable<int> Find(string query) => Enumerable.Range(1, Count)
        .Where(i => Format(i).Contains(query, StringComparison.OrdinalIgnoreCase))
        .DistinctBy(Format).Take(150);
}

internal sealed partial class GameReader
{
    readonly LiveNameField[] parts = [new("名字", 150), new("姓氏", 151), new("常用名", 152)];

    void AddNames(Identity identity)
    {
        foreach (var part in parts)
        {
            ulong ptr = Record(identity, part);
            if (Valid(ptr) && !part.Contains(ptr)) part.Add(ptr, Name(ptr, true));
        }
    }

    static ulong Record(Identity id, LiveNameField part) => part.Index switch
    {
        150 => id.First, 151 => id.Last, 152 => id.Common, _ => throw new ArgumentException()
    };

    void ReadNames(Dictionary<Field, Detail> fields, ulong person, Identity id)
    {
        foreach (var part in parts)
        {
            int key = part.Key(Record(id, part));
            if (key != 0) fields.Add(part, new(person + 0x50 + 8 * (uint)(part.Index - 150), 8, key));
        }
    }

    public (ulong Address, Identity Identity) Rename(Identity id, LiveNameField part, int oldKey, int newKey)
    {
        if (!parts.Any(candidate => ReferenceEquals(part, candidate)) || newKey < 1 || newKey > part.Count ||
            Record(id, part) != part.Address(oldKey))
            throw new InvalidOperationException("姓名记录已变化，请刷新后重试。");
        names.Clear();
        if (Name(part.Address(oldKey), true) != part.Format(oldKey) ||
            Name(part.Address(newKey), true) != part.Format(newKey))
            throw new InvalidOperationException("姓名库已变化，请重新连接。");
        var pointer = part.Address(newKey);
        return (pointer, part.Index switch
        {
            150 => id with { First = pointer }, 151 => id with { Last = pointer },
            152 => id with { Common = pointer }, _ => throw new ArgumentException()
        });
    }

    public void UpdateName(Person p, Identity id, LiveNameField field, int key)
    {
        names.Clear();
        if (Name(Record(id, field), true) != field.Format(key))
            throw new IOException("姓名回读不一致。");
        string full = Name(id.Full), display = Name(id.Common, true);
        if (display.Length == 0) display = (Name(id.First, true) + " " + Name(id.Last, true)).Trim();
        if (display.Length == 0) throw new IOException("无法识别新姓名。");
        p.Name = display;
        p.FullName = full.Length == 0 ? display : full;
    }
}
