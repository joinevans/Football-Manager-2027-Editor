using System.Buffers.Binary;
using System.Globalization;

namespace FmSave;

public enum Storage { Byte, Word, Money, Date, Language }

public record Field(string Group, string Name, int Index, int Scale = 5, int Min = 1, int Limit = 20, Storage Kind = Storage.Byte)
{
    public int Max => Index < 0 ? 200 : Limit;
    public virtual string Format(int value) => Kind == Storage.Date ? DateOnly.FromDayNumber(value).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : value.ToString();
    public string Range => Kind == Storage.Date ? "日期格式 yyyy-MM-dd" : $"{Min} 至 {Max} 的整数";
    public bool TryParse(string input, out int value)
    {
        if (Kind != Storage.Date) return int.TryParse(input, out value) && value >= Min && value <= Max;
        bool valid = DateOnly.TryParseExact(input.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
        value = date.DayNumber;
        return valid && value >= Min && value <= Max;
    }
}

// The offline full name is inline UTF-8. The shared given/family name dictionaries stay unchanged.
public sealed record FullNameField : Field
{
    readonly List<string> names;
    internal FullNameField(string original) : base("档案", "全名", 106, 1, 0, int.MaxValue)
        => names = [original];

    public int Register(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Any(char.IsControl) || System.Text.Encoding.UTF8.GetByteCount(text) > 320)
            throw new ArgumentException("请输入非空全名，UTF-8 长度不可超过 320 字节。");
        int i = names.IndexOf(text);
        if (i >= 0) return i;
        names.Add(text);
        return names.Count - 1;
    }
    public override string Format(int value) => names[value];
}

internal sealed partial class People
{
    internal static readonly string[] Traits = "适应性 野心 忠诚度 抗压能力 职业素养 体育精神 情绪控制 争议性".Split();
    static readonly string[] Roles = "主教练 助理教练 教练 理疗师 球探 门将教练 体能教练 主席 足球总监 青训主管 外租总监 技术总监 分析师 运动科学顾问 定位球教练".Split();
    static readonly Dictionary<int, string> Languages = new()
    {
        [3] = "中文",
        [7] = "英语",
        [9] = "法语",
        [10] = "德语",
        [14] = "意大利语",
        [18] = "葡萄牙语",
        [23] = "西班牙语",
        [6] = "荷兰语",
        [21] = "挪威语",
        [29] = "瑞典语",
        [31] = "丹麦语"
    };

    // Strict zero-clause variant. Other layouts need a separate header calculation.
    bool ContractHeader(int j, int attr) => j >= attr + 103 && I(j - 51) == -1 && I(j - 47) == -1 &&
        I(j - 29) == 0 && I(j + 8) == 0 && ReadDate(j - 43) is { } end && ReadDate(j - 39) is { } start &&
        start <= end && I(j + 12) is >= 0 and <= 10000000;

    void ReadDetails(Person p, int birth, int prefix, int contract)
    {
        var map = p.Details;
        map.Add(new FullNameField(p.FullName), prefix);
        map.Add(new("档案", "出生日期", 105, 1, new DateOnly(1901, 1, 1).DayNumber,
            new DateOnly(2199, 12, 31).DayNumber, Storage.Date), birth);
        int x = p.Attributes;
        if (p.Role == Role.Player && data[x + 82] is >= 130 and <= 230)
            map.Add(new("资料", "身高（厘米）", 100, 1, 130, 230), x + 82);
        if (p.Role == Role.Player && I(x + 54) is > 0 and < 300000000)
            map.Add(new("资料", "参考金额（英镑）", 104, 1, 1, 299999999, Storage.Money), x + 54);
        int rep = p.Ability - 6;
        string[] labels = ["本土声誉", "当前声誉", "世界声誉"];
        for (int a = 0; a < 3; a++)
            if (U(rep + a * 2) <= 10000) map.Add(new("资料", labels[a], 101 + a, 1, 0, 10000, Storage.Word), rep + a * 2);

        if (birth + 30 <= data.Length && U(birth + 14) < 512 && data[birth + 22] is >= 1 and <= 20)
            for (int a = 0; a < Traits.Length; a++)
                if (data[birth + 22 + a] is >= 1 and <= 20)
                    map.Add(new("个性", Traits[a], 110 + a, 1), birth + 22 + a);

        if (contract >= 0 && !p.Pending && contract + 23 < prefix - 15)
        {
            int min = new DateOnly(1901, 1, 1).DayNumber, max = new DateOnly(2199, 12, 31).DayNumber;
            map.Add(new("合同", "合同开始", 120, 1, min, max, Storage.Date), contract - 39);
            map.Add(new("合同", "合同到期", 121, 1, min, max, Storage.Date), contract - 43);
            map.Add(new("合同", "周薪（英镑）", 122, 1, 0, 10000000, Storage.Money), contract + 12);
        }

        // Work back from the full-name length. Reject ambiguous or truncated arrays.
        int q = -1, roles = -1;
        for (int pos = Math.Max(x + 60, prefix - 1024); pos <= prefix - 59; pos++)
        {
            if (data[pos - 2] != 255 || data[pos - 1] != 0 || data[pos] > 32) continue;
            int end = pos + 1 + 9 * data[pos];
            if (end + 4 >= prefix || I(end) is < 0 or > 80) continue;
            int marker = end + 4 + I(end) * 9;
            if (marker + 5 > prefix || data[marker] > 1) continue;
            int tail = marker + 1 + data[marker] * 15;
            if (tail + 4 > prefix || tail + 4 + 4 * U(tail) != prefix - 49) continue;
            var seen = new HashSet<int>();
            int at = pos + 1;
            while (at < end && I(at) is > 0 and < 500 && seen.Add(I(at)) && I(at + 4) == 0 && data[at + 8] is >= 1 and <= 10) at += 9;
            if (at != end) continue;
            if (q >= 0) return;
            q = pos; roles = marker;
        }
        if (q < 0) return;
        if (p.Role != Role.Player && data[roles] == 1 && data.AsSpan(roles + 1, 15).IndexOfAnyExceptInRange((byte)1, (byte)20) < 0)
            for (int a = 0; a < Roles.Length; a++) map.Add(new("岗位", Roles[a], 130 + a, 1), roles + 1 + a);
        p.LanguageCount = q;
        var known = new Dictionary<int, int>();
        for (int a = 0; a < data[q]; a++) known.Add(I(q + 1 + 9 * a), q + 9 + 9 * a);
        foreach (int code in known.Keys.Concat(Languages.Keys).Distinct())
        {
            bool existing = known.TryGetValue(code, out int offset);
            if (!existing && (I(q - 5) != -1 || data[q] + Languages.Count > 32)) continue;
            string name = Languages.GetValueOrDefault(code) ?? "语言 #" + code;
            map.Add(new("语言", name, 200 + code, 1, existing ? 1 : 0, 10, Storage.Language), existing ? offset : -1);
        }
    }
}

public sealed partial class Career
{
    public DateOnly? ContractDate(Person p, bool expiry)
    {
        var f = p.Details.Keys.FirstOrDefault(f => f.Index == (expiry ? 121 : 120));
        return f == null ? (expiry ? p.ContractEnd : p.Joined) : DateOnly.FromDayNumber(Value(p, f));
    }

    public string? ContractError(Person p)
    {
        if (!changes.Values.Any(c => c.Person == p && c.Field.Kind == Storage.Date)) return null;
        var from = ContractDate(p, false); var to = ContractDate(p, true);
        if (from > to) return "合同开始日期不能晚于到期日期";
        if (GameDate is { } today && (from > today || to < today)) return "当前合同必须覆盖存档日期";
        if (p.Birthday is { } birthday)
        {
            if (from < birthday) return "合同开始日期不能早于出生日期";
            if (GameDate is { } now && birthday >= now) return "出生日期必须早于游戏日期";
        }
        return null;
    }

    public Change[] Prefer(Person p, Field chosen)
    {
        if (!members.Contains(p) || chosen.Group != "岗位" || !p.Details.ContainsKey(chosen)) throw new ArgumentException();
        return p.Details.Keys.Where(f => f.Group == "岗位")
            .Select(f => new Change(p, f, Value(p, f), f == chosen ? 20 : Math.Min(19, Value(p, f))))
            .Where(c => c.Before != c.After).ToArray();
    }

    static void WriteValue(byte[] db, int at, Field f, int value)
    {
        var span = db.AsSpan(at);
        switch (f.Kind)
        {
            case Storage.Money: BinaryPrimitives.WriteInt32LittleEndian(span, value); break;
            case Storage.Word: BinaryPrimitives.WriteUInt16LittleEndian(span, checked((ushort)value)); break;
            case Storage.Date:
                var date = DateOnly.FromDayNumber(value);
                int flags = BinaryPrimitives.ReadUInt16LittleEndian(span) & ~511;
                BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)(flags | date.DayOfYear));
                BinaryPrimitives.WriteUInt16LittleEndian(span[2..], (ushort)date.Year);
                break;
            default: db[at] = checked((byte)(value * f.Scale)); break;
        }
    }

    // Append only explicit language records. Do not delete or rewrite existing language IDs.
    static byte[] ReplaceVariableData(byte[] db, List<Change> additions, List<Change> names)
    {
        if (additions.Count == 0 && names.Count == 0) return db;
        var patches = new List<(int At, int Remove, byte[] Bytes)>();
        foreach (var group in additions.GroupBy(c => c.Person.LanguageCount))
        {
            int q = group.Key, end = q + 1 + db[q] * 9;
            if (db[q] + group.Count() > 32) throw new InvalidDataException("语言记录超出可验证范围。");
            var bytes = new byte[9 * group.Count()];
            int i = 0;
            foreach (var entry in group)
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i), entry.Field.Index - 200);
                bytes[i + 8] = checked((byte)entry.After);
                i += 9;
            }
            db[q] += (byte)group.Count();
            patches.Add((end, 0, bytes));
        }
        foreach (var change in names)
        {
            int at = Offset(change.Person, change.Field);
            byte[] text = System.Text.Encoding.UTF8.GetBytes(change.Field.Format(change.After));
            byte[] bytes = new byte[text.Length + 4];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, text.Length);
            text.CopyTo(bytes, 4);
            patches.Add((at, checked(4 + BitConverter.ToInt32(db, at)), bytes));
        }
        var result = new byte[checked(db.Length + patches.Sum(patch => patch.Bytes.Length - patch.Remove))];
        int read = 0, write = 0;
        foreach (var patch in patches.OrderBy(x => x.At))
        {
            if (patch.At < read || patch.Remove < 0) throw new InvalidDataException("记录范围重叠。");
            db.AsSpan(read, patch.At - read).CopyTo(result.AsSpan(write));
            write += patch.At - read;
            patch.Bytes.CopyTo(result, write);
            write += patch.Bytes.Length;
            read = patch.At + patch.Remove;
        }
        db.AsSpan(read).CopyTo(result.AsSpan(write));
        return result;
    }
}
