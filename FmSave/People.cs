using System.Text;

namespace FmSave;

public enum Role { Player, Staff, Manager }

public sealed class Person
{
    public string Name { get; internal set; } = "";
    public string FullName { get; internal set; } = "";
    public required uint Id { get; init; }
    public required Role Role { get; init; }
    public required string Position { get; init; }
    public required int Team { get; init; }
    public string? TeamName { get; init; }
    public int JobCode { get; init; }
    public string Department => StaffDirectory.Group(JobCode);
    public bool Pending { get; init; }
    public DateOnly? Birthday { get; internal set; }
    public DateOnly? Joined { get; init; }
    public DateOnly? ContractEnd { get; init; }
    internal int Ability, Attributes, LanguageCount = -1;
    internal readonly Dictionary<Field, int> Details = [];
    internal IReadOnlyList<Field>? AllFields;
    internal Person() { }
}

internal sealed partial class People(byte[] data, string manager)
{
    int I(int p) => BitConverter.ToInt32(data, p);
    ushort U(int p) => BitConverter.ToUInt16(data, p);
    bool Date(int p) => (U(p) & 511) is >= 1 and <= 366 && U(p + 2) is >= 1850 and <= 2200;
    bool Ability(int p) => U(p) > 0 && U(p) <= U(p + 2) && U(p + 2) <= 200;
    internal static readonly string[] Positions = "门将 清道夫 左后卫 中后卫 右后卫 后腰 左前卫 中前卫 右前卫 左边锋 前腰 右边锋 前锋 左翼卫 右翼卫".Split();
    // The three string pools use sequential IDs, not person IDs.
    int[] Pool(ref int p)
    {
        int n = I(p); p += 4;
        if (n is < 100 or > 3000000) throw new InvalidDataException();
        int[] rows = new int[n];
        for (int j = 0; j < n; j++)
        {
            if (I(p) != j || I(p + 4) is < 0 or > 4096) throw new InvalidDataException();
            rows[j] = p + 4;
            p += 8 + I(p + 4);
        }
        return rows;
    }

    int[] first = [], last = [], common = [];
    string Str(int p) => Encoding.UTF8.GetString(data, p + 4, I(p));
    int Names()
    {
        for (int j = 0; j < data.Length - 100; j++)
        {
            if (data[j + 4] != 0 || I(j) is < 50000 or > 1500000 || I(j + 4) != 0 || I(j + 8) is < 0 or > 128 || I(j + 12 + I(j + 8)) != 1) continue;
            int p = j;
            try { first = Pool(ref p); last = Pool(ref p); common = Pool(ref p); return p; }
            catch (InvalidDataException) { }
        }
        throw new InvalidDataException("没有找到完整的姓名索引。");
    }

    (string Name, string Full, int Birthday, int Prefix)? Identify(int start, int end)
    {
        (string, string, int, int)? fallback = null;
        for (int p = start + 15; p < end - 10; p++)
        {
            if (data[p - 1] != 0 || data[p - 6] != 0 || data[p - 11] != 0 || I(p) is < 0 or > 320) continue;

            int birthday = p + 4 + I(p);
            if (birthday + 4 >= end || !Date(birthday) || I(birthday) == 0x076c0001) continue;
            int f = I(p - 15), s = I(p - 10), c = I(p - 5);
            if ((f == 0 && s == 0 && c == 0) || f < -1 || f >= first.Length || s < -1 || s >= last.Length || c < -1 || c >= common.Length) continue;
            string name = ((f >= 0 ? Str(first[f]) : "") + " " + (s >= 0 ? Str(last[s]) : "")).Trim();
            string full = Str(p);
            if (c >= 0 && Str(common[c]).Length > 0) name = Str(common[c]);
            if (name.Length == 0) name = full;
            if (name.Length == 0 || name.Any(char.IsControl)) continue;
            // Zero-filled contract fields can resemble a common-name reference to row zero.
            if (c == 0) { fallback = (name, full, birthday, p); continue; }
            return (name, full, birthday, p);
        }
        return fallback;
    }

    bool StaffBlock(int p)
    {
        if (!Ability(p - 14)) return false;
        for (int k = 0; k < 52; k++)
            if (data[p + k] == 0 || data[p + k] > (k == 13 || k >= 26 ? 100 : 20)) return false;
        return true;
    }

    DateOnly? ReadDate(int p) => FootballDate.Decode(U(p), U(p + 2));

    public List<Person> Read()
    {
        int start = Names();
        var teamNames = TeamNames.Read(data, start);
        var result = new List<Person>();
        for (int i = start + 4; i < data.Length - 200; i++)
        {
            int type = data[i + 8];
            if (type is not (1 or 2 or 9) || I(i) == 0 || I(i) == -1 || I(i) != I(i + 4) || I(i - 4) is < 0 or > 3000000) continue;
            int attr, ca, team = -1;
            Role role;
            string position;
            if (type == 2)
            {
                ca = i + 15; attr = i + 54;
                if (!Ability(ca) || !Date(i + 113) || !Date(i + 117)) continue;
                int k = 39;
                while (k < 108 && data[i + k] > 0 && data[i + k] <= (k < 54 ? 20 : 100)) k++;
                if (k != 108) continue;
                team = U(i + 31);
                role = Role.Player;
                position = string.Join(" / ", Positions.Where((_, n) => data[i + 39 + n] == 20).Take(2));
                if (position == "") position = "球员";
            }
            else if (type == 1)
            {
                attr = i + 31 + 7 * U(i + 9);
                if (attr >= data.Length - 128 || !StaffBlock(attr)) continue;
                ca = attr - 14; role = Role.Staff; position = "未识别岗位";
            }
            else
            {
                // Human managers have a variable-length block before the staff attributes.
                int limit = Math.Min(data.Length - 128, i + 16000000);
                attr = i + 24;
                while (attr < limit && !StaffBlock(attr)) attr++;
                if (attr == limit) continue;
                ca = attr - 14; role = Role.Manager; position = "我的教练";
            }
            int end = Math.Min(data.Length - 1, attr + 24000);
            for (int j = attr + 55; j < end - 12; j++)
                if (I(j - 4) == I(i - 4) + 1 && I(j) is not (0 or -1 or 0x076c0001) && I(j) == I(j + 4)) { end = j - 4; break; }
            var id = Identify(attr + 54, end);
            if (id == null) continue;
            string name = id.Value.Name;
            if (role == Role.Manager)
            {
                if (!new[] { name, id.Value.Full }.Any(x => x == manager || string.Join(" ", x.Split(' ').Reverse()) == manager)) continue;
                name = manager;
            }
            int job = role == Role.Manager ? 16 : 0;
            bool pending = false;
            DateOnly? joined = null, expires = null;
            int contract = -1;
            for (int j = attr + 52; j < end - 23; j++)
            {
                if (I(j) != I(i - 4) + 1 || I(j + 4) is < 0 or >= 65535 || data[j + 16] == 0) continue;
                bool standard = I(j - 5) == 0x076c0001 && data[j - 1] == 0;
                // Doctors and board appointments have a shorter contract header.
                bool shortForm = I(j - 6) == -1 && U(j - 2) == 0x0505;
                if (role == Role.Player)
                {
                    if (I(j + 4) != team || data[j + 16] != 1 || data[j + 18] != 0 || !Date(j - 5) || data[j - 1] > 2) continue;
                    if (ContractHeader(j, attr) && I(j + 19) == -1)
                    {
                        contract = j; joined = ReadDate(j - 39); expires = ReadDate(j - 43);
                        break;
                    }
                    continue;
                }
                if (!standard && !shortForm) continue;
                team = I(j + 4);
                job = data[j + 16];
                if (standard)
                {
                    if (ContractHeader(j, attr)) contract = j;
                    joined = ReadDate(j - 39);
                    expires = ReadDate(j - 43);
                    // Both null-date markers occur on non-active offers in the sample.
                    pending = I(j - 39) == 0x076c0001 && I(j + 19) == 0x076c0001;
                }
                else joined = ReadDate(j - 12);
                break;
            }
            if (role != Role.Player) position = StaffDirectory.Title(job);
            var person = new Person { Name = name, FullName = id.Value.Full, Role = role, Id = (uint)I(i), Position = position, Team = team, TeamName = teamNames.GetValueOrDefault(team), JobCode = job, Pending = pending, Birthday = ReadDate(id.Value.Birthday), Joined = joined, ContractEnd = expires, Ability = ca, Attributes = attr };
            ReadDetails(person, id.Value.Birthday, id.Value.Prefix, contract);
            result.Add(person);
        }
        return result.GroupBy(x => x.Id).Where(g => g.Count() == 1).Select(g => g.First()).ToList();
    }
}
