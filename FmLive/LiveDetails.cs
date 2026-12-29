using FmSave;

namespace FmLive;

// Snapshot of one known field. Keep the pointed-to object identity as well as the value.
internal readonly record struct Detail(ulong Address, int Size, int Raw, ulong Owner = 0, string? Locked = null,
    ulong EmployerTeam = 0);

internal sealed partial class GameReader
{
    // Runtime role order differs from the serialized list, notably at slots 7–11 and 14.
    static readonly string[] RuntimeRoles = "主教练 助理教练 教练 理疗师 球探 门将教练 体能教练 定位球教练 主席 足球总监 青训主管 外租总监 分析师 运动科学顾问 技术总监".Split();

    // Expand only the selected person. A missing optional record must not prevent browsing.
    public Dictionary<Field, Detail> ReadDetails(Person p, Entry entry, DateOnly today)
    {
        var fields = new Dictionary<Field, Detail>();
        ulong row = entry.Address;
        bool player = p.Role == Role.Player;
        ulong person = row + (p.Role switch
        {
            Role.Player => entry.Dual ? 0x380UL : 0x288UL,
            Role.Manager => 0x440UL,
            _ => 0x100UL
        });
        Span<byte> b = stackalloc byte[16];
        if (player)
        {
            if (TryRead(row + 0x22E, b[..2]) && BitConverter.ToUInt16(b) is >= 130 and <= 230)
                fields.Add(new("资料", "身高（厘米）", 100, 1, 130, 230, Storage.Word),
                    new(row + 0x22E, 2, BitConverter.ToUInt16(b)));
            if (TryRead(row + 0x234, b[..4]) && BitConverter.ToInt32(b) is > 0 and < 300000000)
                fields.Add(new("资料", "参考金额（英镑）", 104, 1, 1, 299999999, Storage.Money),
                    new(row + 0x234, 4, BitConverter.ToInt32(b)));
        }

        ulong rep = row + (player ? 0x25EUL : 0xD4UL);
        if (TryRead(rep, b[..6]))
        {
            string[] labels = ["本土声誉", "当前声誉", "世界声誉"];
            for (int i = 0; i < labels.Length; i++)
            {
                int value = BitConverter.ToUInt16(b[(2 * i)..]);
                if (value <= 10000) fields.Add(new("资料", labels[i], 101 + i, 1, 0, 10000, Storage.Word),
                    new(rep + (uint)(2 * i), 2, value));
            }
        }
        if (TryRead(person + 0x88, b[..4]) && Date(b) == entry.Identity.Birthday)
            fields.Add(new("档案", "出生日期", 105, 1, new DateOnly(1901, 1, 1).DayNumber,
                new DateOnly(2199, 12, 31).DayNumber, Storage.Date), new(person + 0x88, 4, BitConverter.ToInt32(b)));
        if (TryRead(person + 0x70, b[..8]))
            for (int i = 0; i < People.Traits.Length; i++)
                if (b[i] is >= 1 and <= 20)
                    fields.Add(new("个性", People.Traits[i], 110 + i, 1), new(person + 0x70 + (uint)i, 1, b[i]));

        if (!player && TryRead(person + 0xD0, b[..8]))
        {
            ulong roles = Ptr(b);
            if (TryRead(roles, b[..15]) && !b[..15].ContainsAnyExceptInRange((byte)1, (byte)20))
                for (int i = 0; i < RuntimeRoles.Length; i++)
                    fields.Add(new("岗位", RuntimeRoles[i], 130 + i, 1), new(roles + (uint)i, 1, b[i], roles, i == 8 ? "董事会偏好仅供浏览" : null));
        }
        ReadContract(fields, entry, person, player, today, out _);
        ReadLanguages(fields, person);
        return fields;
    }

    void ReadContract(Dictionary<Field, Detail> fields, Entry entry, ulong person, bool player, DateOnly today,
        out ContractFacts? agreement)
    {
        agreement = null;
        var id = entry.Identity;
        ulong contract = id.Contract;
        Span<byte> c = stackalloc byte[0x58];
        if (!Valid(id.Team) || !TryRead(contract, c) || Ptr(c, 8) != person ||
            c[0x26] != (player ? 1 : id.Job) || c[0x26] == 0 ||
            Date(c, 0x44) is not { } signed || Date(c, 0x48) is not { } expiry || signed > expiry) return;
        ulong employer = Ptr(c, 0x10);
        if (employer != id.Team)
        {
            if (!player || entry.Dual || Ptr(c) != memory.Module + ContractClass || Ptr(c, 0x18) != employer) return;
            // A missing or inconsistent youth squad must not hide the rest of the profile.
            try { Employer(entry, player, employer, out _); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException) { return; }
        }
        string? locked = today < signed || today > expiry || (c[0x57] & 2) != 0 || (player && Ptr(c, 0x18) != employer)
            ? "不在有效期内或存在租借标记，仅供浏览" : null;
        int min = new DateOnly(1901, 1, 1).DayNumber, max = new DateOnly(2199, 12, 31).DayNumber;
        Span<byte> start = stackalloc byte[4];
        if (player && TryRead(entry.Address + 0x250, start) && Date(start) is { } from && from <= expiry)
        {
            if (from > today) locked = "尚未生效的合同仅供浏览";
            fields.Add(new("合同", "合同开始", 120, 1, min, max, Storage.Date),
                new(entry.Address + 0x250, 4, BitConverter.ToInt32(start), contract, locked));
            // Loan listing is distinct from an active loan. Keep the conservative
            // editing lock while showing both listing flags from this same read.
            if (from <= today && signed <= today && expiry >= today && Ptr(c, 0x18) == employer && c[0x57] != byte.MaxValue)
                agreement = new(c[0x54] is 0 or byte.MaxValue ? null : c[0x54], (c[0x57] & 1) != 0, (c[0x57] & 2) != 0);
        }
        fields.Add(new("合同", "签约日期", 123, 1, min, max, Storage.Date),
            new(contract + 0x44, 4, BitConverter.ToInt32(c[0x44..]), contract, locked));
        fields.Add(new("合同", "合同到期", 121, 1, min, max, Storage.Date),
            new(contract + 0x48, 4, BitConverter.ToInt32(c[0x48..]), contract, locked, employer));
        int wage = BitConverter.ToInt32(c[0x20..]);
        if (wage is >= 0 and <= 10000000)
            fields.Add(new("合同", "周薪（英镑）", 122, 1, 0, 10000000, Storage.Money),
                new(contract + 0x20, 4, wage, contract, locked));
    }

    static string LanguageLabel(string name) => name switch
    {
        "English" => "英语", "French" => "法语", "Spanish" => "西班牙语", "German" => "德语",
        "Portuguese" => "葡萄牙语", "Italian" => "意大利语", "Mandarin" => "普通话", "Chinese" => "中文",
        "Dutch" => "荷兰语", "Japanese" => "日语", "Korean" => "韩语", "Cantonese" => "粤语",
        "Swedish" => "瑞典语", "Norwegian" => "挪威语", "Danish" => "丹麦语", "Arabic" => "阿拉伯语",
        "Russian" => "俄语", "Polish" => "波兰语", "Turkish" => "土耳其语", "Greek" => "希腊语",
        "Serbian" => "塞尔维亚语", "Croatian" => "克罗地亚语", "Finnish" => "芬兰语",
        "Catalan" => "加泰罗尼亚语", "Basque" => "巴斯克语", "Welsh" => "威尔士语",
        "Hungarian" => "匈牙利语", "Ukrainian" => "乌克兰语", "Czech" => "捷克语", _ => name
    };

    void ReadLanguages(Dictionary<Field, Detail> fields, ulong person)
    {
        Span<byte> b = stackalloc byte[16];
        if (!TryRead(person + 0xF0, b)) return;
        ulong begin = Ptr(b), end = Ptr(b, 8);
        if (!Valid(begin) || !Valid(end) || begin >= end || end - begin > 32 * 8 || (begin | end) % 8 != 0) return;
        var seen = new HashSet<ulong>();
        var labels = new HashSet<string>();
        var languages = new Dictionary<Field, Detail>();
        for (ulong slot = begin; slot < end; slot += 8)
        {
            if (!TryRead(slot, b[..8])) return;
            ulong item = Ptr(b);
            if (!TryRead(item, b)) return;
            ulong language = Ptr(b);
            int level = b[8];
            if (!Valid(language) || !seen.Add(language) || level is < 1 or > 10 ||
                !TryRead(language + 0x18, b[..8])) return;
            string label = LanguageLabel(Name(Ptr(b)));
            if (label.Length is 0 or > 64 || !labels.Add(label)) return;
            languages.Add(new("语言", label, 200 + languages.Count, 1, 1, 10, Storage.Language),
                new(item + 8, 1, level, language));
        }
        foreach (var (field, detail) in languages) fields.Add(field, detail);
    }
}
