using FmSave;
using System.Text;

namespace FmLive;

public enum GameBuild { Steam, GamePass }

internal interface IGameMemory : IDisposable
{
    ulong Module { get; }
    GameBuild Build { get; }
    bool IsAlive { get; }
    bool Read(ulong address, Span<byte> buffer);
    void Write(ulong address, ReadOnlySpan<byte> bytes);
    ulong CreateListData(ReadOnlySpan<byte> bytes);
}

// Relative to game_plugin.dll 27.2.1+2536568. See docs/LIVE-TEST.md.
internal sealed record Layout(uint Players, uint Staff, uint Date, uint Dual, uint Manager)
{
    public static Layout For(GameBuild build) => build switch
    {
        GameBuild.Steam => new(0x58D96C8, 0x58D9710, 0x5884560, 0x5142848, 0x4E7CF7C),
        GameBuild.GamePass => new(0x545ECF8, 0x545ED40, 0x54019E0, 0x4CFC978, 0x4AA8A6C),
        _ => throw new NotSupportedException("没有此版本的在线布局。")
    };
}

internal readonly record struct RosterRange(ulong Start, int Count);
public sealed record RosterStats(int Slots, int Recognized, int Unreadable, int Identity, int Ability, int Attributes, int NoName)
{
    public int Skipped => Slots - Recognized;
}
internal enum SkipReason { Unreadable, Identity, Ability, Attributes, NoName }
internal readonly record struct World(RosterRange Players, RosterRange Staff, DateOnly Date, ulong? Loads);
internal readonly record struct Identity(ulong Class, uint Id, DateOnly Birthday, ulong Team,
    ulong Contract, byte Job, ulong Full, ulong First, ulong Last, ulong Common);
internal sealed record Entry(ulong Slot, ulong Address, Identity Identity, byte[] Ratings, bool Dual)
{
    public bool Ambiguous { get; set; }
}

internal sealed partial class GameReader(IGameMemory memory)
{
    readonly Layout layout = Layout.For(memory.Build);
    readonly Dictionary<ulong, string> names = [];
    readonly Dictionary<ulong, (int Key, string? Name)> teams = [];
    readonly Dictionary<ulong, int> clubKeys = [];
    static readonly UTF8Encoding Utf8 = new(false, true);
    static bool Valid(ulong a) => a is >= 0x10000 and < 0x800000000000;
    static ulong Ptr(ReadOnlySpan<byte> b, int i = 0) => BitConverter.ToUInt64(b[i..]);
    static DateOnly? Date(ReadOnlySpan<byte> b, int i = 0) =>
        FootballDate.Decode(BitConverter.ToUInt16(b[i..]), BitConverter.ToUInt16(b[(i + 2)..]));

    bool TryRead(ulong address, Span<byte> bytes) => Valid(address) && memory.Read(address, bytes);

    public void Require(ulong address, Span<byte> bytes)
    {
        if (!Valid(address) || !memory.Read(address, bytes))
            throw new IOException("读取游戏数据失败，请确认游戏已加载并暂停，再重新连接。");
    }

    public ulong Pointer(ulong address)
    {
        Span<byte> b = stackalloc byte[8];
        Require(address, b);
        return Ptr(b);
    }

    RosterRange Range(uint address)
    {
        Span<byte> b = stackalloc byte[16];
        Require(memory.Module + address, b);
        ulong start = Ptr(b), end = Ptr(b, 8);
        if (!Valid(start) || !Valid(end) || start >= end || (start | end) % 8 != 0 || end - start > 2_000_000 * 8)
            throw new InvalidDataException("未读到有效的球员和职员名单。请先载入生涯并停止推进日期。");
        return new(start, (int)((end - start) / 8));
    }

    public World CurrentWorld()
    {
        if (!memory.IsAlive) throw new InvalidOperationException("游戏已退出。");
        Span<byte> b = stackalloc byte[4];
        Require(memory.Module + layout.Date, b);
        var date = Date(b) ?? throw new InvalidDataException("未读到游戏日期，请先载入单人生涯。");
        Span<byte> pointer = stackalloc byte[8];
        ulong? loads = TryRead(memory.Module + (memory.Build == GameBuild.Steam ? 0x58DA288UL : 0x545F8B8UL), pointer)
            && Valid(Ptr(pointer)) && TryRead(Ptr(pointer) + 0x100, pointer) ? Ptr(pointer) : null;
        return new(Range(layout.Players), Range(layout.Staff), date, loads);
    }

    string Name(ulong address, bool indirect = false)
    {
        if (!Valid(address)) return "";
        Span<byte> tmp = stackalloc byte[8];
        if (indirect)
        {
            if (!memory.Read(address, tmp) || !Valid(address = Ptr(tmp))) return "";
        }
        if (names.TryGetValue(address, out string? cached)) return cached;
        if (!memory.Read(address, tmp[..4]) || BitConverter.ToUInt32(tmp) is 0 or > 512) return "";
        Span<byte> bytes = stackalloc byte[BitConverter.ToInt32(tmp)];
        if (!memory.Read(address + 4, bytes)) return "";
        try
        {
            var value = Utf8.GetString(bytes).TrimEnd('\0').Trim();
            return names[address] = value.Any(char.IsControl) ? "" : value;
        }
        catch (DecoderFallbackException) { return ""; }
    }

    (int Key, string? Name) Team(ulong pointer)
    {
        if (!Valid(pointer)) return (-1, null);
        if (teams.TryGetValue(pointer, out var team)) return team;
        Span<byte> b = stackalloc byte[16];
        string title = "";
        // The directory filters by club. Identity.Team still tracks the exact playing squad.
        int key = teams.Count;
        if (memory.Read(pointer + 0x30, b[..8]) && Valid(Ptr(b)))
        {
            ulong club = Ptr(b);
            if (!clubKeys.TryAdd(club, key)) key = clubKeys[club];
            if (memory.Read(club + 0xC0, b))
            {
                title = Name(Ptr(b, 8));
                if (title.Length == 0) title = Name(Ptr(b));
            }
        }
        return teams[pointer] = (key, title.Length == 0 ? null : title);
    }

    // Only the person block moves for a player-coach or the human manager.
    public Entry? ReadEntry(ulong slot, ulong address, bool player) => ReadEntry(slot, address, player, out _);

    Entry? ReadEntry(ulong slot, ulong address, bool player, out SkipReason reason)
    {
        reason = SkipReason.Unreadable;
        if (!Valid(address) || address % 8 != 0) return null;
        Span<byte> b = stackalloc byte[0x4F0];
        int length = player ? 0x338 : 0x1B0;
        if (!memory.Read(address, b[..length])) return null;
        ulong type = Ptr(b);
        if (type < memory.Module || type - memory.Module >= (memory.Build == GameBuild.Steam ? 0x188FF000UL : 0x178F4000UL)) return null;
        bool dual = player && type == memory.Module + layout.Dual;
        bool manager = !player && type == memory.Module + layout.Manager;
        int core = player ? dual ? 0x380 : 0x288 : manager ? 0x440 : 0x100;
        if (core + 0xB0 > length && !memory.Read(address + (uint)core, b.Slice(core, 0xB0))) return null;
        reason = SkipReason.Identity;
        var dob = Date(b, core + 0x88);
        uint id = BitConverter.ToUInt32(b[(core + 0x0C)..]);
        if (dob == null || id is 0 or uint.MaxValue) return null;
        int ability = player ? 0x264 : 0xDA;
        int ca = BitConverter.ToUInt16(b[ability..]);
        int pa = BitConverter.ToUInt16(b[(ability + 2)..]);
        reason = SkipReason.Ability;
        if (ca < 1 || ca > pa || pa > 200) return null;
        reason = SkipReason.Attributes;
        var raw = b.Slice(player ? 0x150 : 0x10, player ? 69 : 52);
        if (player && raw[..15].ContainsAnyExceptInRange((byte)0, (byte)20)) return null;
        if (raw.ContainsAnyExceptInRange((byte)0, (byte)100)) return null;
        if (!player && (raw[4] > 20 || raw[12] > 20)) return null;

        ulong contract = Ptr(b, core + 0xA8);
        ulong team = player ? Ptr(b, 0x130) : 0;
        byte job = 0;
        Span<byte> c = stackalloc byte[0x27];
        if (!player && Valid(contract) && memory.Read(contract, c) && Ptr(c, 8) == address + (uint)core)
        {
            team = Ptr(c, 0x10);
            job = c[0x26];
        }
        var key = new Identity(type, id, dob.Value, team, contract, job,
            Ptr(b, core + 0x40), Ptr(b, core + 0x50), Ptr(b, core + 0x58), Ptr(b, core + 0x60));
        var ratings = new byte[raw.Length + 4];
        b.Slice(ability, 4).CopyTo(ratings);
        raw.CopyTo(ratings.AsSpan(4));
        return new(slot, address, key, ratings, dual);
    }

    public Dictionary<Person, Entry> LoadPeople(World world, CancellationToken token, IProgress<string>? progress,
        out RosterStats players, out RosterStats staff)
    {
        Dictionary<Person, Entry> results = [];
        Dictionary<(bool Player, uint Id), Entry> ids = [];
        players = ReadList(world.Players, true);
        staff = ReadList(world.Staff, false);
        names.Clear();
        names.TrimExcess();
        teams.Clear();
        teams.TrimExcess();
        clubKeys.Clear();
        clubKeys.TrimExcess();
        return results;

        RosterStats ReadList(RosterRange range, bool player)
        {
            var skipped = new int[Enum.GetValues<SkipReason>().Length];
            string label = player ? "球员" : "职员";
            var slots = new byte[range.Count * 8];
            Require(range.Start, slots);
            int before = results.Count;
            for (int i = 0; i < range.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                if (i % 4096 == 0) progress?.Report($"读取{label}   {i:N0} / {range.Count:N0}");
                var entry = ReadEntry(range.Start + (uint)(8 * i), Ptr(slots, i * 8), player, out var reason);
                if (entry == null) { skipped[(int)reason]++; continue; }
                var key = entry.Identity;
                var full = Name(key.Full);
                var name = Name(key.Common, true);
                if (name.Length == 0) name = (Name(key.First, true) + " " + Name(key.Last, true)).Trim();
                if (name.Length == 0) name = full;
                if (name.Length == 0) { skipped[(int)SkipReason.NoName]++; continue; }
                AddNames(key);
                var team = Team(key.Team);
                Role role = player ? Role.Player : key.Class == memory.Module + layout.Manager ? Role.Manager : Role.Staff;
                var p = new Person
                {
                    Id = key.Id, Role = role, Name = name, FullName = full.Length == 0 ? name : full,
                    Birthday = key.Birthday, Team = team.Key, TeamName = team.Name, JobCode = key.Job,
                    Position = player ? LiveSession.BestPosition(entry.Ratings) : StaffDirectory.Title(key.Job),
                    AllFields = player ? LiveSession.PlayerFields : LiveSession.StaffFields
                };
                if (!ids.TryAdd((player, p.Id), entry)) entry.Ambiguous = ids[(player, p.Id)].Ambiguous = true;
                results.Add(p, entry);
            }
            if (results.Count == before)
                throw new InvalidDataException($"未识别出可核对的{label}（共 {range.Count:N0} 个位置），请检查游戏版本和生涯。");
            return new(range.Count, results.Count - before, skipped[(int)SkipReason.Unreadable],
                skipped[(int)SkipReason.Identity], skipped[(int)SkipReason.Ability], skipped[(int)SkipReason.Attributes],
                skipped[(int)SkipReason.NoName]);
        }
    }
}
