using FmLive;
using FmSave;
using System.IO;
using System.Text;

// Only synthetic data. The fixture never opens a process or a save file.
internal sealed partial class LiveFixture : IGameMemory
{
    public ulong Module => 0x140000000;
    public int? ProcessId { get; set; }
    public GameBuild Build { get; }
    public bool IsAlive { get; private set; } = true;
    public void Dispose() => IsAlive = false;

    readonly Dictionary<ulong, byte[]> regions = [];
    readonly List<(ulong Address, int Count)> writes = [];
    readonly ulong player, coach, playersHeader, gameDate;
    bool dropNextWrite;
    ulong dropAddress, english, french;
    readonly ulong home, away, gameUi;

    public ulong CreateListData(ReadOnlySpan<byte> bytes)
    {
        ulong data = Allocate(bytes.Length);
        bytes.CopyTo(Bytes(data, bytes.Length));
        return data;
    }

    ulong At(ulong address) => BitConverter.ToUInt64(Bytes(address, 8));
    void ListAt(ulong at, params ulong[] items)
    {
        ulong start = Allocate(8 * items.Length);
        Ptr(at, start);
        Ptr(at + 8, start + (ulong)items.Length * 8);
        Ptr(at + 16, start + (ulong)items.Length * 8);
        for (int i = 0; i < items.Length; ++i) Ptr(start + (ulong)i * 8, items[i]);
    }
    ulong nextRegion = 0x220000000;

    Span<byte> Bytes(ulong address, int count)
    {
        foreach (var (start, data) in regions)
            if (address >= start && address - start < (ulong)data.Length && count <= data.Length - (int)(address - start))
                return data.AsSpan((int)(address - start), count);
        return default;
    }

    public bool Read(ulong address, Span<byte> buffer)
    {
        var range = Bytes(address, buffer.Length);
        if (!IsAlive || range.IsEmpty) return false;
        range.CopyTo(buffer);
        return true;
    }

    public void Write(ulong address, ReadOnlySpan<byte> bytes)
    {
        var dest = Bytes(address, bytes.Length);
        if (!IsAlive || dest.IsEmpty) throw new IOException("Invalid fixture write.");
        writes.Add((address, bytes.Length));
        if (!dropNextWrite && address != dropAddress) bytes.CopyTo(dest);
        if (address == dropAddress) dropAddress = 0;
        dropNextWrite = false;
    }

    ulong Allocate(int size)
    {
        nextRegion += 0x1000;
        regions.Add(nextRegion, new byte[size]);
        return nextRegion;
    }

    void Ptr(ulong address, ulong value) => BitConverter.TryWriteBytes(Bytes(address, 8), value);
    void Word(ulong address, ushort value) => BitConverter.TryWriteBytes(Bytes(address, 2), value);
    void Id(ulong address, uint value) => BitConverter.TryWriteBytes(Bytes(address, 4), value);
    ulong Name(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        ulong addr = Allocate(4 + bytes.Length);
        Id(addr, (uint)bytes.Length);
        bytes.CopyTo(Bytes(addr + 4, bytes.Length));
        return addr;
    }

    ulong NameRecord(string text)
    {
        ulong pointer = Allocate(24);
        Ptr(pointer, Name(text));
        return pointer;
    }

    ulong Team(string name, string shortName)
    {
        ulong team = Allocate(0x100), club = Allocate(0x200);
        Ptr(team + 0x30, club);
        Ptr(team, Module + (Build == GameBuild.Steam ? 0x4E9E6B8UL : 0x4AC4AD8UL));
        Ptr(club, Module + (Build == GameBuild.Steam ? 0x4E97948UL : 0x4ABFE78UL));
        Id(club + 12, name == "利兹联" ? 524u : 602u);
        ListAt(club + 0x18, team);
        Ptr(club + 0xC0, Name(name));
        Ptr(club + 0xC8, Name(shortName));
        return team;
    }

    ulong Record(uint id, string name, ulong team, byte job, ulong classRva, ulong personOffset)
    {
        ulong row = Allocate(0x600), person = row + personOffset, contract = Allocate(0x60);
        Ptr(row, Module + classRva);
        Id(person + 8, id + 23);
        Id(person + 0x0C, id);
        Ptr(person + 0x40, Name(name));
        Word(person + 0x88, 29);
        Word(person + 0x8A, (ushort)(job == 0 ? 2001 : 1981));
        Ptr(person + 0xA8, contract);
        Ptr(contract, Module + (Build == GameBuild.Steam ? 0x4CB6E48UL : 0x48F6948UL));
        Ptr(contract + 0x18, team);
        Ptr(contract + 8, person);
        Ptr(contract + 0x10, team);
        Bytes(contract + 0x26, 1)[0] = job == 0 ? (byte)1 : job;
        Id(contract + 0x20, 64000);
        Word(contract + 0x44, 182);
        Word(contract + 0x46, 2025);
        Word(contract + 0x48, 0x5200 | 181);
        Word(contract + 0x4A, 2030);
        Bytes(person + 0x70, 8).Fill(12);
        ulong languages = Allocate(8), item = Allocate(16), language = id == 10002 ? french : english;
        Ptr(person + 0x100, languages + 8);
        Ptr(person + 0xF0, languages);
        Ptr(person + 0xF8, languages + 8);
        Ptr(languages, item);
        Ptr(item, language);
        Id(item + 8, 7);
        Bytes(item + 9, 1)[0] = 0x5C;
        if (job == 0)
        {
            Ptr(row + 0x130, team);
            Bytes(row + 0x150, 15).Fill(1);
            Bytes(row + 0x155, 1)[0] = 20;
            Bytes(row + 0x15F, 54).Fill(60);
            Bytes(row + 0x161, 1)[0] = 31;
            Word(row + 0x22E, 178);
            Id(row + 0x234, 35000000);
            Word(row + 0x250, 182);
            Word(row + 0x252, 2025);
            Word(row + 0x25E, 5237);
            Word(row + 0x264, 146);
            Word(row + 0x266, 148);
        }
        else
        {
            Bytes(row + 0x10, 52).Fill(10);
            Bytes(row + 0x37, 1)[0] = 69;
            ulong roles = Allocate(16) + 1;
            Ptr(person + 0xD0, roles);
            Bytes(roles, 15).Fill(8);
            Bytes(roles + 7, 1)[0] = 14;
            Word(row + 0xDA, 129);
            Word(row + 0xDC, 200);
        }
        return row;
    }

    void Table(ulong header, params ulong[] rows)
    {
        regions.Add(header, new byte[16]);
        ulong table = Allocate(rows.Length * 8);
        Ptr(header, table);
        Ptr(header + 8, table + (ulong)rows.Length * 8);
        for (int i = 0; i < rows.Length; i++) Ptr(table + (ulong)i * 8, rows[i]);
    }

    // Deliberately keep these expected layouts independent of the production definitions.
    LiveFixture(GameBuild build)
    {
        Build = build;
        bool steam = build == GameBuild.Steam;
        playersHeader = Module + (steam ? 0x58D96C8UL : 0x545ECF8UL);
        ulong staffHeader = Module + (steam ? 0x58D9710UL : 0x545ED40UL);
        gameDate = Module + (steam ? 0x5884560UL : 0x54019E0UL);
        regions.Add(gameDate, new byte[4]);
        Word(gameDate, 201);
        Word(gameDate + 2, 2026);
        home = Team("利兹联", "利兹联");
        away = Team("阿森纳", "阿森纳");
        gameUi = Allocate(0x108);
        ulong ui = Module + (steam ? 0x58DA288UL : 0x545F8B8UL);
        regions.Add(ui, new byte[8]);
        Ptr(ui, gameUi);
        Ptr(gameUi + 0x100, 1);
        Table(Module + (steam ? 0x58D9880UL : 0x545EEB0UL), At(home + 0x30), At(away + 0x30));
        english = Allocate(32);
        french = Allocate(32);
        foreach (ulong language in new[] { english, french })
        {
            Ptr(language, Module + (steam ? 0x50DFB08UL : 0x4CA1168UL));
            Id(language + 8, language == english ? 7u : 9u);
            Ptr(language + 0x18, Name(language == english ? "English" : "French"));
        }
        player = Record(10001, "Ethan Ampadu", home, 0, 0x4010000, 0x288);
        ulong guest = Record(10002, "Bukayo Saka", away, 0, 0x4010000, 0x288);
        Ptr(guest + 0x2C8, 0);
        Ptr(guest + 0x2D8, NameRecord("Bukayo"));
        Ptr(guest + 0x2E0, NameRecord("Saka"));
        ulong dual = Record(10003, "兼任教练", home, 0, steam ? 0x5142848UL : 0x4CFC978UL, 0x380);
        Table(playersHeader, player, guest, dual);
        coach = Record(20001, "云教练", home, 16, steam ? 0x4E7CF7CUL : 0x4AA8A6CUL, 0x440);
        Ptr(coach + 0x480, 0);
        Ptr(coach + 0x490, NameRecord("云"));
        Ptr(coach + 0x498, NameRecord("教练"));
        ulong physio = Record(20002, "刘理疗", home, 12, 0x4020000, 0x100);
        ulong analyst = Record(20003, "José Silva", home, 58, 0x4020000, 0x100);
        ulong account = Record(20004, "账号占位", home, 16, steam ? 0x4E7CF7CUL : 0x4AA8A6CUL, 0x440);
        Bytes(account + 0x440 + 0x88, 4).Clear();
        Ptr(analyst + 0x150, NameRecord("José"));
        Ptr(analyst + 0x158, NameRecord("Silva"));
        Ptr(analyst + 0x160, NameRecord("JS"));
        Table(staffHeader, account, physio, coach, analyst);
        ListAt(home + 0x38, player, dual);
        ListAt(away + 0x38, guest);
        ListAt(At(home + 0x30) + 0x60, physio);
        ListAt(At(home + 0x30) + 0x90, analyst);
        Ptr(home + 0x80, coach);
    }

    static void Check(bool condition, string test)
    {
        if (!condition) throw new InvalidOperationException("Live fixture failed: " + test);
        Console.WriteLine("PASS  " + test);
    }

    static void Reject(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or ArgumentException or InvalidOperationException or InvalidDataException)
        {
            return;
        }
        throw new InvalidOperationException("Unexpected acceptance in live fixture.");
    }

    static Field FieldNamed(Person p, string name) => Career.Fields(p).Single(f => f.Name == name);

    public static LiveSession Sample() => Sample(out _);
    public static LiveSession Sample(out LiveFixture fixture) =>
        LiveSession.Load(fixture = new LiveFixture(GameBuild.Steam), CancellationToken.None);

    // The club holds the contract, but its U18 team alone lists the player.
    ulong YouthSquad()
    {
        ulong club = At(home + 0x30), youth = Allocate(0x100);
        Ptr(youth, At(home));
        Bytes(youth + 0x28, 1)[0] = 2;
        Ptr(youth + 0x30, club);
        ListAt(club + 0x18, home, youth);
        ListAt(home + 0x38, At(At(home + 0x38) + 8));
        ListAt(youth + 0x38, player);
        Ptr(youth + 0x90, player + 0x288);
        Ptr(player + 0x130, youth);
        Word(player + 0x312, 2009);
        return youth;
    }

    public static LiveSession YouthSample(bool contract)
    {
        var m = new LiveFixture(GameBuild.Steam);
        m.YouthSquad();
        if (!contract) m.Ptr(m.player + 0x330, 0);
        return LiveSession.Load(m, default);
    }

    internal void Advance(ushort day, ushort ability = 148)
    {
        Word(gameDate, day);
        Word(player + 0x264, ability);
        Bytes(coach + 0x4B0, 1)[0] = 16;
    }
    internal void Transfer() => Ptr(player + 0x130, 0);
    internal void EndGame() => IsAlive = false;
    static bool Reload(LiveSession s) => s.ReloadAsync(CancellationToken.None).GetAwaiter().GetResult();

    public static void Run()
    {
        ProfileCases();
        foreach (var build in new[] { GameBuild.Steam, GameBuild.GamePass })
        {
            Console.WriteLine($"Live simulation only — {build}");
            using var memory = new LiveFixture(build);
            using var session = LiveSession.Load(memory, CancellationToken.None);
            var people = session.People.ToDictionary(p => p.Id);
            var player = people[10001];
            var manager = people[20001];
            var shot = FieldNamed(player, "射门");
            var tactic = FieldNamed(manager, "战术");
            var ca = FieldNamed(player, "当前能力 CA");
            var pa = FieldNamed(player, "潜在能力 PA");
            Check(session.GameDate == new DateOnly(2026, 7, 20) && session.Club == "利兹联", "live game date and club");
            Check(people.Count == 6 && manager.Role == Role.Manager && manager.Name == "云 教练" && !people.ContainsKey(20004),
                "live manager, excluding empty birthday account");
            Check(player.Team == manager.Team && people[10002].Team != player.Team && people[10002].TeamName == "阿森纳" &&
                player.Name == "Ethan Ampadu" && player.Birthday == new DateOnly(2001, 1, 29), "live player identity and teams");
            Check(people[10003].Role == Role.Player && people[10003].Name == "兼任教练" && people[10003].Team == manager.Team,
                "live player-coach identity");
            Check(people[20002].Position == "理疗师" && people[20003].Position == "招募分析师" && people[20003].FullName == "José Silva",
                "live staff roles and UTF-8 names");
            Check(people[10002].Name == "Bukayo Saka" && people[20003].Name == "JS", "live first, last and common names");
            Check(session.Current(player) == 146 && session.Potential(player) == 148 && session.Value(player, shot) == 6 &&
                session.Current(manager) == 129 && session.Potential(manager) == 200 && session.Value(manager, tactic) == 14,
                "live player and manager ability and attributes");
            Check(session.CanEdit && session.ReadOnlyReason(manager, tactic) == null && memory.writes.Count == 0,
                "live direct editing available without writes on connect");

            Reject(() => session.Apply(player, ca, 149));
            Reject(() => session.Apply(player, pa, 145));
            Reject(() => session.Apply(player, ca, 0));
            Reject(() => session.Apply(player, pa, 201));
            Reject(() => session.Apply(manager, tactic, 21));
            Reject(() => session.Apply(manager, shot, 12));
            session.Apply(player, shot, 6);
            Check(memory.writes.Count == 0, "live range, CA/PA, foreign field and no-op guards");
            Reject(() => session.Apply(player, FieldNamed(player, "后腰"), 19));
            Reject(() => session.Apply(player, FieldNamed(player, "清道夫"), 20));
            Reject(() => session.Apply(people[10003], shot, 19));
            Check(memory.writes.Count == 0, "live guards last natural position, unverified sweeper and dual-role players");

            session.Apply(manager, tactic, 20, AbilityMode.Manual);
            Check(session.Value(manager, tactic) == 20 && memory.Bytes(memory.coach + 0x37, 1)[0] == 100 &&
                memory.writes.Single() == (memory.coach + 0x37, 1), "live manager tactical write and readback");
            session.Undo();
            Check(memory.Bytes(memory.coach + 0x37, 1)[0] == 69 && session.Value(manager, tactic) == 14,
                "live undo restores exact unrounded byte");
            session.Redo();
            Check(session.Value(manager, tactic) == 20, "live redo");
            session.Undo();
            session.Apply(player, shot, 1, AbilityMode.Manual);
            Check(session.Value(player, shot) == 1 && memory.writes[^1] == (memory.player + 0x161, 1), "live single player attribute");
            session.Undo();
            Check(memory.Bytes(memory.player + 0x161, 1)[0] == 31, "live player precision after undo");
            session.Apply(player, pa, 200);
            session.Apply(player, ca, 199);
            Check(session.Current(player) == 199 && session.Potential(player) == 200 &&
                memory.writes[^2] == (memory.player + 0x266, 2) && memory.writes[^1] == (memory.player + 0x264, 2),
                "live two independent ability writes");
            session.Undo();
            session.Undo();
            Check(session.Current(player) == 146 && session.Potential(player) == 148, "live CA and PA undo");
            var physio = people[20002];
            var therapy = FieldNamed(physio, "理疗");
            session.Apply(physio, therapy, 17);
            session.Apply(physio, ca, 135);
            session.Apply(physio, pa, 170);
            Check(session.Value(physio, therapy) == 17 && session.Current(physio) == 135 && session.Potential(physio) == 170,
                "live staff attribute and abilities");
            session.Undo();
            session.Undo();
            session.Undo();
            Check(session.Value(physio, therapy) == 2 && session.Current(physio) == 129 && session.Potential(physio) == 200,
                "live staff undo");

            memory.Word(memory.player + 0x264, 145);
            session.Refresh(player);
            Check(session.Current(player) == 145, "live refresh game-side update");
            session.Apply(manager, FieldNamed(manager, "权威"), 16);
            Check(memory.Bytes(memory.coach + 0x14, 1)[0] == 16, "live direct-scale staff rating");
            session.Undo();
            session.Apply(manager, ca, 130);
            session.Apply(manager, pa, 199);
            Check(memory.Bytes(memory.coach + 0xDA, 4).SequenceEqual(new byte[] {130, 0, 199, 0}), "live manager ability locations");
            session.Undo();
            session.Undo();
            Check(session.Current(manager) == 129 && session.Potential(manager) == 200, "live manager undo");
            session.Refresh(manager);
            session.Refresh(physio);
            ulong PointerAt(ulong a) => BitConverter.ToUInt64(memory.Bytes(a, 8));
            void Roundtrip(Person p, string name, int original, int value, ulong address, int bytes)
            {
                var f = FieldNamed(p, name);
                Check(session.Value(p, f) == original, "live read " + name);
                var prior = memory.Bytes(address, bytes).ToArray();
                session.Apply(p, f, value);
                session.Refresh(p);
                Check(session.Value(p, f) == value && memory.writes[^1] == (address, bytes), "live write " + name);
                session.Undo();
                Check(session.Value(p, f) == original && memory.Bytes(address, bytes).SequenceEqual(prior), "live restore " + name);
            }
            Roundtrip(player, "前锋", 1, 20, memory.player + 0x15C, 1);
            Roundtrip(player, "身高（厘米）", 178, 182, memory.player + 0x22E, 2);
            Roundtrip(player, "本土声誉", 5237, 9999, memory.player + 0x25E, 2);
            Roundtrip(player, "参考金额（英镑）", 35000000, 42800000, memory.player + 0x234, 4);
            Roundtrip(manager, "适应性", 12, 20, memory.coach + 0x4B0, 1);
            Roundtrip(manager, "定位球教练", 14, 20, PointerAt(memory.coach + 0x510) + 7, 1);
            Roundtrip(manager, "英语", 7, 10, PointerAt(PointerAt(memory.coach + 0x530)) + 8, 1);
            ulong contract = PointerAt(memory.player + 0x330);
            Roundtrip(player, "周薪（英镑）", 64000, 126000, contract + 0x20, 4);
            var expiry = FieldNamed(player, "合同到期");
            Reject(() => session.Apply(player, expiry, new DateOnly(2026, 7, 19).DayNumber));
            Reject(() => session.Apply(player, FieldNamed(player, "签约日期"), new DateOnly(2027, 1, 1).DayNumber));
            Reject(() => session.Apply(manager, FieldNamed(manager, "出生日期"), new DateOnly(2026, 1, 1).DayNumber));
            Roundtrip(player, "合同开始", new DateOnly(2025, 7, 1).DayNumber, new DateOnly(2025, 7, 4).DayNumber, memory.player + 0x250, 4);
            Roundtrip(manager, "签约日期", new DateOnly(2025, 7, 1).DayNumber, new DateOnly(2025, 7, 2).DayNumber, PointerAt(memory.coach + 0x4E8) + 0x44, 4);
            Roundtrip(player, "出生日期", new DateOnly(2001, 1, 29).DayNumber, new DateOnly(2004, 2, 29).DayNumber, memory.player + 0x310, 4);
            Roundtrip(manager, "出生日期", new DateOnly(1981, 1, 29).DayNumber, new DateOnly(1987, 7, 18).DayNumber, memory.coach + 0x4C8, 4);
            var names = session.GetNames(manager);
            session.Rename(manager, names, names with { First = "Bukayo" });
            session.Refresh(manager);
            Check(manager.Name == "Bukayo 教练" && people[10002].Name == "Bukayo Saka" &&
                memory.writes[^1] == (memory.coach + 0x490, 8), "live manager existing name only");
            session.Undo();
            Check(manager.Name == "云 教练" && session.RedoPreview!.ToString().Contains("Bukayo"), "live name undo and preview");
            session.Apply(player, expiry, new DateOnly(2032, 2, 29).DayNumber);
            Check(session.ContractDate(player, true) == new DateOnly(2032, 2, 29) &&
                BitConverter.ToUInt16(memory.Bytes(contract + 0x48, 2)) == (0x5200 | 60), "live leap-day and packed date flags");
            session.Undo();
            Check(session.ContractDate(player, true) == new DateOnly(2030, 6, 30) &&
                session.ContractDate(player, false) == new DateOnly(2025, 7, 1), "live contract undo and start");
            session.Redo();
            Check(session.History.Last().Contains("2032-02-29"), "live formatted date redo");
            session.Undo();
            Check(session.Value(physio, FieldNamed(physio, "适应性")) == 12 && Career.Fields(physio).Count(f => f.Group == "岗位") == 15,
                "live staff traits and roles");
            FaultCases(build);
            ListCases(build);
            YouthCases(build);
            NameCases(build);
            CountCases(build);
            LinkedStaffCases(build);
            LinkedPlayerCases(build);
            RecoveryCases(build);
            ConditionCases(build);
        }
    }

    static void RecoveryCases(GameBuild build)
    {
        using var m = new LiveFixture(build);
        ulong a = m.player, med = m.Allocate(0x30), row = m.Allocate(2 * 0x38);
        m.Word(a + 0x258, 3500);
        m.Word(a + 0x25A, 221);
        m.Word(a + 0x25C, 8745);
        m.Bytes(a + 0x26C, 1)[0] = 6;
        m.Ptr(a + 0xF8, med);
        ulong slots = m.Allocate(16);
        m.Ptr(slots, row);
        m.Ptr(med, slots);
        m.Ptr(med + 8, slots + 8);
        m.Ptr(med + 16, slots + 8);
        m.Ptr(med + 24, 123456);
        m.Ptr(row + 8, m.Allocate(64));
        m.Ptr(m.At(row + 8) + 0x20, m.Name("Knee sprain"));
        m.Word(row + 0x20, 191);
        m.Word(row + 0x22, 2026);
        m.Word(row + 0x28, 30);
        m.Word(row + 0x2A, 18);
        var original = m.Bytes(a, 0x288).ToArray();
        var injury = m.Bytes(row, 0x38).ToArray();
        using var s = LiveSession.Load(m, default);
        var p = s.People.Single(x => x.Id == 10001);
        s.Refresh(p);
        var state = s.PlayerCondition(p);
        Check(state is { Sharpness: 3500, Condition: 8745, Fatigue: 221, Morale: 6, Injuries: [var active] } &&
            active == new InjuryInfo(new DateOnly(2026, 7, 10), 30, 20, new DateOnly(2026, 8, 9), "Knee sprain"),
            "condition includes injury start, duration, remaining days and recovery date");
        var plan = s.PreviewRecovery(p);
        Check(plan.Options.Last().Current == 20 && m.writes.Count == 0, "injury preview uses days remaining");
        var all = Enumerable.Range(0, 5);
        m.Word(row + 0x20, 190);
        Reject(() => s.Recover(plan, all));
        Check(m.writes.Count == 0, "changed injury blocks recovery");
        m.Word(row + 0x20, 191);
        m.dropAddress = row + 0x28;
        Reject(() => s.Recover(plan, all));
        Check(m.Bytes(a, 0x288).SequenceEqual(original) && s.UndoPreview == null, "recovery rollback");
        s.Recover(plan, all);
        Check(s.PlayerCondition(p) is { Sharpness: 10000, Condition: 10000, Fatigue: -500, Morale: 20, Injuries: [] },
            "condition refresh excludes resolved injuries");
        Check(s.PreviewRecovery(p).Options.All(x => x.Available && x.Current == x.Target) &&
            m.At(med + 24) == 123456 && s.Current(p) == 146 && s.Potential(p) == 148, "restore all without changing absences or ability");
        s.Undo();
        Check(m.Bytes(a, 0x288).SequenceEqual(original) && m.Bytes(row, 0x38).SequenceEqual(injury), "recovery exact undo");
        s.Redo();
        m.Ptr(med + 8, slots);
        Reject(s.Undo);
        m.Ptr(med + 8, slots + 8);
        s.Undo();
        s.Recover(plan, [3]);
        Check(m.Bytes(a + 0x26C, 1)[0] == 20 && m.Bytes(row, 0x38).SequenceEqual(injury), "select morale only");
        s.Undo();
        ulong next = row + 0x38;
        m.Ptr(slots + 8, next);
        m.Ptr(med + 8, slots + 16);
        m.Ptr(med + 16, slots + 16);
        injury.AsSpan().CopyTo(m.Bytes(next, 0x38));
        m.Word(next + 0x20, 0x5200 | 201);
        Check(s.PlayerCondition(p).Injuries is [{ RemainingDays: 20 }, { RemainingDays: 30 }], "each ongoing injury reported separately");
        m.Word(next + 0x20, 171);
        Check(s.PlayerCondition(p).Injuries is [{ RemainingDays: 20 }], "injury resolved today omitted from active list");
        m.Word(a + 0x258, 65535);
        m.Ptr(a + 0xF8, 1);
        var invalid = s.PreviewRecovery(p);
        Check(!invalid.Options[0].Available && !invalid.Options.Last().Available, "invalid fields disabled");
        Reject(() => s.AdjustCondition(invalid, 0, 2500));
        Check(s.PlayerCondition(p) is { Sharpness: null, Condition: 8745, Fatigue: 221, Morale: 6, Injuries: null },
            "unknown condition values are distinct from zero and an empty injury list");
    }

    static void LinkedPlayerCases(GameBuild build)
    {
        using var m = new LiveFixture(build);
        var rows = new List<ulong> { m.player };
        for (uint i = 0; i < 30; i++)
        {
            ulong row = m.Record(40000 + i, "Peer" + i, m.home, 0, 0x4010000, 0x288);
            m.Bytes(row + 0x15F, 54).Fill((byte)(30 + i * 2));
            m.Word(row + 0x264, (ushort)(60 + i * 3));
            m.Word(row + 0x266, 190);
            rows.Add(row);
        }
        ulong data = m.CreateListData(GameList.Bytes(rows.ToArray()));
        m.Ptr(m.playersHeader, data);
        m.Ptr(m.playersHeader + 8, data + (ulong)rows.Count * 8);
        m.Word(m.player + 0x264, 20);
        m.Word(m.player + 0x266, 40);
        using var s = LiveSession.Load(m, default);
        var p = s.People.Single(x => x.Id == 10001);
        s.Refresh(p);
        var plan = s.Reestimate(p, AbilityMode.PreserveGap);
        Check(plan.Edits.Length == 2 && plan.Edits[0].After > 40 && m.writes.Count == 0, "player absolute preview");
        s.ApplyEstimate(p, AbilityMode.PreserveGap, plan);
        s.Refresh(p);
        Check(s.Potential(p) - s.Current(p) == 20 && s.Current(p) > 40, "player recalculation raises prior PA");
        s.Undo();
        Check(s.Current(p) == 20 && s.Potential(p) == 40, "undo player recalculation");
        var shot = FieldNamed(p, "射门");
        s.Apply(p, shot, 20);
        s.Refresh(p);
        Check(s.Current(p) > 20 && s.Potential(p) - s.Current(p) == 20, "linked player change");
        s.Undo();
        Check(s.Current(p) == 20 && s.Potential(p) == 40 && m.Bytes(m.player + 0x161, 1)[0] == 31, "undo player precision");
    }

    static void LinkedStaffCases(GameBuild build)
    {
        using var m = new LiveFixture(build);
        using var s = LiveSession.Load(m, default);
        var manager = s.Manager!;
        s.Refresh(manager);
        var tactic = FieldNamed(manager, "战术");
        var pa = FieldNamed(manager, "潜在能力 PA");
        var preview = s.Plan(manager, tactic, 20);
        Check(preview.Overflow && preview.Edits.Length == 2 && preview.Edits[1].After > 129 && m.writes.Count == 0,
            "staff preview raises CA and warns before capped PA without writing");
        s.Apply(manager, tactic, 20);
        s.Refresh(manager);
        Check(s.Current(manager) == preview.Edits[1].After && s.Potential(manager) == 200 &&
            s.LinkedPreview(false).Contains("CA") && s.Original(manager, preview.Edits[1].Field) == 129,
            "manager linked CA persists on refresh at PA cap");
        s.Undo();
        Check(s.Current(manager) == 129 && m.Bytes(m.coach + 0x37, 1)[0] == 69 && s.UndoPreview == null,
            "one undo restores ability and unrounded attribute");

        s.Apply(manager, pa, 150);
        m.dropAddress = m.coach + 0xDA;
        Reject(() => s.Apply(manager, tactic, 20));
        Check(m.Bytes(m.coach + 0x37, 1)[0] == 69 && s.CanEdit && s.Current(manager) == 129 &&
            s.Potential(manager) == 150 && s.UndoPreview?.Field == pa, "failed CA write rolls back staff attribute and preserves undo");
        s.Apply(manager, tactic, 20);
        int delta = s.Current(manager) - 129;
        Check(delta > 0 && s.Potential(manager) == 150 + delta && s.LinkedPreview(false).Contains("PA") &&
            m.writes.Last() == (m.coach + 0xDA, 4), "linked ability pair preserves growth gap in one write");
        s.Undo();
        Check(s.Current(manager) == 129 && s.Potential(manager) == 150 && s.Value(manager, tactic) == 14,
            "linked staff undo restores all three values");
        s.Redo();
        Check(s.Current(manager) == 129 + delta && s.Potential(manager) == 150 + delta && s.Value(manager, tactic) == 20,
            "linked staff redo restores all three values");
        s.Undo();
        s.Apply(manager, tactic, 20, AbilityMode.RaiseLimit);
        Check(s.Current(manager) > 129 && s.Potential(manager) == 150, "raise-limit keeps sufficient PA");
        s.Undo();
        s.Apply(manager, pa, 129);
        s.Apply(manager, tactic, 20, AbilityMode.RaiseLimit);
        Check(s.Current(manager) > 129 && s.Potential(manager) == s.Current(manager), "raise-limit increases PA when required");
        s.Undo();
        s.Apply(manager, FieldNamed(manager, "适应性"), 18);
        Check(s.Current(manager) == 129 && s.Potential(manager) == 129, "personality stays independent of CA");
        s.Undo();
        foreach (var (id, name) in new[] { (20002u, "理疗"), (20003u, "数据分析") })
        {
            var staff = s.People.Single(x => x.Id == id);
            s.Refresh(staff);
            var field = FieldNamed(staff, name);
            s.Apply(staff, field, 3);
            Check(s.Current(staff) == 129, "sub-point edit rounds once " + id);
            s.Apply(staff, field, 4);
            Check(s.Current(staff) == 130, "staff fractional increases accumulate " + id);
            s.Apply(staff, field, 20);
            int ca = s.Current(staff);
            s.Refresh(staff);
            Check(ca > 130 && s.Current(staff) == ca && s.Potential(staff) == 200, "specialist linked CA readback " + id);
            s.Apply(staff, field, 2);
            Check(s.Current(staff) == 129 && s.Potential(staff) == 200, "staff value reversal " + id);
        }
        m.Word(m.coach + 0xDA, 130);
        m.Word(m.coach + 0xDC, 150);
        int priorWrites = m.writes.Count;
        Reject(() => s.Apply(manager, tactic, 20));
        Check(m.writes.Count == priorWrites, "external ability change rejects entire group");
    }

    ulong NameTable(int part, ulong model)
    {
        ulong at = playersHeader - 0x38 + (ulong)part * 8;
        regions.Add(at, new byte[8]);
        ulong table = Allocate(24), start = Allocate(104 * 8);
        Ptr(at, table);
        Ptr(table, start);
        Ptr(table + 8, start + 800);
        Ptr(table + 16, start + 832);
        for (uint i = 0; i < 100; i++)
        {
            var item = i == 7 ? model : NameRecord("Entry" + i);
            Id(item + 8, i);
            Word(item + 12, 139);
            Word(item + 14, 1);
            Ptr(start + i * 8, item);
        }
        return table;
    }

    static void NameCases(GameBuild build)
    {
        using var m = new LiveFixture(build);
        ulong person = m.coach + 0x440;
        ulong first = m.At(person + 0x50), last = m.At(person + 0x58);
        ulong guest = m.At(m.At(m.playersHeader) + 8);
        m.Ptr(guest + 0x2E0, last);
        ulong a = m.NameTable(0, first), b = m.NameTable(1, last), c = m.NameTable(2, m.NameRecord("Alias"));
        using var s = LiveSession.Load(m, default);
        var p = s.Manager!;
        s.Refresh(p);
        var old = s.GetNames(p);
        var changed = new PersonNames("Renée", "新姓", "テスト", "Renée 新姓");
        Reject(() => s.Rename(p, old, old with { First = " " }));
        Reject(() => s.Rename(p, old, old with { First = "A\nB" }));
        Reject(() => s.Rename(p, old, old with { Last = new string('中', 27) }));
        Reject(() => s.Rename(p, old, old with { Common = "\uD800" }));
        s.Rename(p, old, old with { First = " 云 " });
        Check(m.writes.Count == 0, "name input validates UTF-8 bytes, blanks, controls and no-op");
        m.Ptr(c + 16, m.At(c + 8));
        Reject(() => s.Rename(p, old, changed));
        m.Ptr(c + 16, m.At(c + 8) + 32);
        m.Id(last + 8, 8);
        Reject(() => s.Rename(p, old, changed));
        m.Id(last + 8, 7);
        Check(m.writes.Count == 0, "name tables require both capacity and correct model ID");
        var before = m.regions.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
        m.dropAddress = person + 0x40;
        Reject(() => s.Rename(p, old, changed));
        Check(m.writes.Count > 6 && before.All(kv => m.regions[kv.Key].SequenceEqual(kv.Value)) &&
            s.CanEdit && s.UndoPreview == null && s.GetNames(p) == old, "name edit rolls back all fields and tables");
        s.Rename(p, old, changed);
        s.Refresh(p);
        Check(s.GetNames(p) == changed && p.Name == changed.Common && p.FullName == changed.Full &&
            s.People.Single(x => x.Id == 10002).Name == "Bukayo 教练" && m.At(guest + 0x2E0) == last &&
            m.Bytes(last, 24).SequenceEqual(before[last]), "typed names and shared surname isolation");
        foreach (ulong table in new[] { a, b, c })
        {
            ulong item = m.At(m.At(table) + 800);
            Check(m.At(table + 8) == m.At(table) + 808 && BitConverter.ToUInt32(m.Bytes(item + 8, 4)) == 100 &&
                BitConverter.ToUInt16(m.Bytes(item + 14, 2)) == 0, "appended name has its own ID and zero weight");
        }
        Reject(() => s.Rename(p, old, changed with { First = "stale" }));
        s.Undo();
        Check(s.GetNames(p) == old && p.FullName == "云 教练" && m.At(person + 0x58) == last, "one undo restores all name links");
        s.Redo();
        Check(s.GetNames(p) == changed && m.At(a + 8) == m.At(a) + 808, "redo without another table append");
        s.Rename(p, changed, changed with { Common = "", Full = "" });
        Check(p.Name == "Renée 新姓" && p.FullName == p.Name, "clear optional name fields");
        m.Advance(202);
        Reject(s.CheckSession);
        Check(!Reload(s) && Reload(s) && s.Manager!.Name == "Renée 新姓", "renamed manager survives simulated day change");
        var player = s.People.Single(x => x.Id == 10001);
        s.Refresh(player);
        var full = s.GetNames(player);
        s.Rename(player, full, full with { Full = "李 明" });
        Check(player.Name == "李 明" && player.FullName == player.Name, "full-name-only player direct typing");
        s.Undo();
        Check(player.Name == "Ethan Ampadu", "full name undo");
    }

    static void CountCases(GameBuild build)
    {
        using var m = new LiveFixture(build);
        ulong Row() => m.Record(10042, "Sample", m.home, 0, 0x4010000, 0x288);
        ulong noId = Row(), noAbility = Row(), noAttr = Row(), noName = Row();
        m.Id(noId + 0x294, 0);
        m.Word(noAbility + 0x264, 201);
        m.Bytes(noAttr + 0x150, 1)[0] = 21;
        m.Ptr(noName + 0x2C8, 0);
        ulong last = Row();
        m.Id(last + 0x294, 99999);
        // Put a unique valid player beyond the reported 7,007 boundary.
        ulong[] rows = [.. Enumerable.Repeat(m.player, 7100), 0, noId, noAbility, noAttr, noName, last];
        ulong data = m.CreateListData(GameList.Bytes(rows));
        m.Ptr(m.playersHeader, data);
        m.Ptr(m.playersHeader + 8, data + (ulong)rows.Length * 8);
        using var s = LiveSession.Load(m, default);
        Check(s.PlayerStats == new RosterStats(7106, 7101, 1, 1, 1, 1, 1) && s.PlayerStats.Skipped == 5 &&
            s.People.Any(p => p.Id == 99999) && s.StaffStats.Identity == 1 && s.StaffStats.Recognized == 3,
            "scan reaches last player beyond 7007 and separates skipped slots by reason");
    }

    static void YouthCases(GameBuild build)
    {
        foreach (string variant in new[] { "senior contract", "youth contract", "multiple squads" })
        {
            using var m = new LiveFixture(build);
            ulong youth = m.YouthSquad(), contract = m.At(m.player + 0x330);
            if (variant == "youth contract")
            {
                m.Ptr(contract + 0x10, youth);
                m.Ptr(contract + 0x18, youth);
            }
            if (variant == "multiple squads") m.ListAt(m.home + 0x38, m.At(m.At(m.home + 0x38)), m.player);
            using var s = LiveSession.Load(m, default);
            Person Selected() => s.People.Single(p => p.Id == 10001);
            var p = Selected();
            s.Refresh(p);
            Check(s.Age(p) == 17 && p.Team == s.Manager!.Team && s.TransferBlock(p) == null &&
                s.ContractDate(p, true) == new DateOnly(2030, 6, 30), "youth recognition " + variant);
            var wage = FieldNamed(p, "周薪（英镑）");
            s.Apply(p, wage, 1234);
            Check(s.Value(p, wage) == 1234, "youth contract change " + variant);
            s.Undo();
            var choice = s.Options(p, true, default).Single();
            var before = m.regions.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
            m.dropAddress = contract + 0x18;
            Reject(() => s.Transfer(p, choice));
            Check(before.All(kv => m.regions[kv.Key].SequenceEqual(kv.Value)) && s.CanEdit,
                "youth rollback including squads, captaincy and contract " + variant);
            s.Transfer(p, choice);
            Check(!Reload(s) && Reload(s) && Selected().TeamName == "阿森纳" && Selected().Team != s.Manager!.Team &&
                m.At(youth + 0x38) == m.At(youth + 0x40) && m.At(youth + 0x90) == 0 &&
                m.At(m.home + 0x40) - m.At(m.home + 0x38) == 8 && m.At(m.At(m.home + 0x38)) != m.player &&
                m.At(m.away + 0x40) - m.At(m.away + 0x38) == 16 && m.At(m.At(m.away + 0x38) + 8) == m.player &&
                m.At(contract + 0x10) == m.away && m.At(contract + 0x18) == m.away, "youth move " + variant);
            p = Selected();
            s.Refresh(p);
            Check(s.Value(p, FieldNamed(p, "周薪（英镑）")) == 64000 && s.ContractDate(p, true) == new DateOnly(2030, 6, 30),
                "youth terms preserved " + variant);
        }
        foreach (string fault in new[] { "loan", "unknown squad", "missing contract", "split contract", "loan flag",
            "wrong owner", "absent player", "changed employer", "future contract" })
        {
            using var m = new LiveFixture(build);
            ulong youth = m.YouthSquad(), contract = m.At(m.player + 0x330);
            switch (fault)
            {
                case "loan": m.Ptr(contract + 0x10, m.away); m.Ptr(contract + 0x18, m.away); break;
                case "unknown squad": m.ListAt(m.At(m.home + 0x30) + 0x18, m.home); break;
                case "missing contract": m.Ptr(m.player + 0x330, 0); break;
                case "split contract": m.Ptr(contract + 0x18, youth); break;
                case "loan flag": m.Bytes(contract + 0x57, 1)[0] = 2; break;
                case "wrong owner": m.Ptr(contract + 8, m.coach); break;
                case "future contract": m.Word(contract + 0x46, 2028); break;
            }
            using var s = LiveSession.Load(m, default);
            var p = s.People.Single(p => p.Id == 10001);
            s.Refresh(p);
            if (fault is "absent player" or "changed employer")
            {
                var choice = s.Options(p, true, default).Single();
                if (fault == "absent player") m.Bytes(youth + 0x38, 24).Clear();
                else { m.Ptr(contract + 0x10, youth); m.Ptr(contract + 0x18, youth); }
                Reject(() => s.Transfer(p, choice));
            }
            else
            {
                Check(s.TransferBlock(p) != null, "youth blocked " + fault);
                Reject(() => s.Options(p, true, default));
            }
            Check(m.writes.Count == 0, "youth no writes " + fault);
        }
    }

    static void ListCases(GameBuild build)
    {
        foreach (uint id in new uint[] { 10001, 20001, 20002, 20003 })
        {
            using var m = new LiveFixture(build);
            using var s = LiveSession.Load(m, CancellationToken.None);
            Person Selected() => s.People.Single(p => p.Id == id);
            var p = Selected();
            s.Refresh(p);
            var language = s.Options(p, false, default).Single();
            Check(language.Name == "法语" && m.writes.Count == 0, "language catalogue excludes existing " + id);
            Reject(() => s.AddLanguage(p, language, 11));
            s.AddLanguage(p, language, 8);
            s.Refresh(p);
            Check(s.Value(p, FieldNamed(p, "法语")) == 8 && s.Value(p, FieldNamed(p, "英语")) == 7, "added language " + id);
            Reject(() => s.AddLanguage(p, language, 3));
            var club = s.Options(p, true, default).Single();
            Check(club.Name == "阿森纳", "valid senior destination " + id);
            s.Transfer(p, club);
            Check(s.NeedsRefresh && !Reload(s) && Reload(s) && Selected().TeamName == "阿森纳", "transfer after reindex " + id);
            p = Selected();
            s.Refresh(p);
            Check(s.Value(p, FieldNamed(p, "法语")) == 8 && s.Value(p, FieldNamed(p, "周薪（英镑）")) == 64000,
                "transfer retains language and terms " + id);
            if (id == 10001)
                Check(m.At(m.away + 0x40) - m.At(m.away + 0x38) == 16 && m.At(m.At(m.away + 0x38) + 8) == m.player &&
                    m.At(m.home + 0x40) - m.At(m.home + 0x38) == 8 && m.Bytes(m.At(m.player + 0x330) + 0x5D, 1)[0] == 255,
                    "both squads and vacant number");
            if (id == 20001)
                Check(s.Club == "阿森纳" && m.At(m.home + 0x80) == 0 && m.At(m.away + 0x80) == m.coach, "manager vacancy updated");
        }
        using (var m = new LiveFixture(build))
        using (var s = LiveSession.Load(m, CancellationToken.None))
        {
            var p = s.Manager!;
            s.Refresh(p);
            var names = s.GetNames(p);
            s.Rename(p, names, names with { First = "Bukayo" });
            s.Apply(p, FieldNamed(p, "出生日期"), new DateOnly(1987,7,18).DayNumber);
            s.Apply(p, FieldNamed(p, "合同到期"), new DateOnly(2032,6,30).DayNumber);
            m.Advance(202);
            Reject(s.CheckSession);
            Check(!Reload(s) && Reload(s) && s.CanEdit && s.Manager!.Name == "Bukayo 教练" &&
                s.Manager.Birthday == new DateOnly(1987,7,18), "updated identity survives day rollover");
            s.Refresh(s.Manager!);
            Check(s.ContractDate(s.Manager!, true) == new DateOnly(2032,6,30), "updated contract after day rollover");
        }
        using (var m = new LiveFixture(build))
        using (var s = LiveSession.Load(m, CancellationToken.None))
        {
            var p = s.People.Single(x => x.Id == 10001);
            m.Bytes(m.player + 0x378, 24).Clear();
            s.Refresh(p);
            var options = s.Options(p, false, default);
            Check(options.Count == 2, "blank language list can use catalogue");
            s.AddLanguage(p, options[0], 5);
            var start = m.At(m.player + 0x378);
            s.AddLanguage(p, options[1], 8);
            Check(m.At(m.player + 0x378) == start && s.Value(p, FieldNamed(p, options[1].Name)) == 8,
                "second language uses spare capacity");
        }
        using var memory = new LiveFixture(build);
        using var session = LiveSession.Load(memory, CancellationToken.None);
        var who = session.People.Single(p => p.Id == 10001);
        session.Refresh(who);
        var destination = session.Options(who, true, default).Single();
        var other = memory.At(memory.At(memory.home + 0x38) + 8) + 0x380;
        var reserve = memory.Allocate(0x100);
        memory.Ptr(reserve + 0x30, memory.At(memory.home + 0x30));
        memory.ListAt(memory.At(memory.home + 0x30) + 0x18, memory.home, reserve);
        memory.Ptr(memory.home + 0x88, memory.player + 0x288);
        memory.Ptr(memory.home + 0x90, other);
        memory.Ptr(reserve + 0x88, other);
        memory.Ptr(reserve + 0x90, memory.player + 0x288);
        var incomingCaptain = memory.At(memory.At(memory.away + 0x38)) + 0x288;
        memory.Ptr(memory.away + 0x88, incomingCaptain);
        memory.Ptr(memory.away + 0x80, memory.player);
        session.Refresh(session.Manager!);
        Check(memory.writes.Count == 0 && session.Options(session.Manager!, true, default).Count == 0, "occupied post guarded");
        var before = memory.regions.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
        memory.dropAddress = memory.At(memory.player + 0x330) + 0x18;
        Reject(() => session.Transfer(who, destination));
        Check(memory.writes.Count > 5 && before.All(kv => memory.regions[kv.Key].SequenceEqual(kv.Value)), "partial transfer rolled back");
        Check(memory.At(memory.home + 0x88) == memory.player + 0x288 &&
            memory.At(reserve + 0x90) == memory.player + 0x288, "failed move restores captain and vice-captain roles");
        session.Transfer(who, destination);
        Check(memory.At(memory.home + 0x88) == 0 && memory.At(reserve + 0x90) == 0,
            "transfer clears both captaincy roles of departing player");
        Check(memory.At(memory.home + 0x90) == other && memory.At(reserve + 0x88) == other &&
            memory.At(memory.away + 0x88) == incomingCaptain, "transfer preserves other team officers");
        Check(!Reload(session) && Reload(session) && session.People.Single(x => x.Id == who.Id).TeamName == destination.Name,
            "former captain on destination roster");
        memory.Ptr(memory.gameUi + 0x100, 2);
        Reject(session.CheckSession);
        Check(!Reload(session) && !Reload(session) && session.ReconnectReason != null, "same day save reload protection");
    }

    static void FaultCases(GameBuild build)
    {
        using (var m = new LiveFixture(build))
        {
            m.Bytes(m.coach + 0x4E8, 8).Clear();
            using var s = LiveSession.Load(m, CancellationToken.None);
            Reject(() => s.Apply(s.Manager!, FieldNamed(s.Manager!, "战术"), 18));
            Check(!s.CanEdit && m.writes.Count == 0, "live missing manager contract forces read-only mode");
        }
        using (var m = new LiveFixture(build))
        {
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            try { LiveSession.Load(m, canceled.Token); }
            catch (OperationCanceledException) { }
            Check(!m.IsAlive, "live canceled indexing closes the read handle");
        }

        void Scenario(Action<LiveFixture, LiveSession, Person, Field> test)
        {
            using var memory = new LiveFixture(build);
            using var session = LiveSession.Load(memory, CancellationToken.None);
            var p = session.People.Single(x => x.Id == 10001);
            test(memory, session, p, FieldNamed(p, "射门"));
        }

        Scenario((m, s, p, field) =>
        {
            s.Refresh(p);
            var contract = BitConverter.ToUInt64(m.Bytes(m.player + 0x330, 8));
            m.Id(contract + 0x20, 64001);
            Reject(() => s.Apply(p, FieldNamed(p, "周薪（英镑）"), 65000));
            m.Bytes(contract + 0x57, 1)[0] = 2;
            s.Refresh(p);
            Reject(() => s.Apply(p, FieldNamed(p, "周薪（英镑）"), 65000));
            m.Ptr(contract + 8, m.coach);
            s.Refresh(p);
            Check(m.writes.Count == 0 && !Career.Fields(p).Any(f => f.Group == "合同"), "live changed wage, loan and contract owner guards");
        });
        Scenario((m, s, p, field) =>
        {
            s.Refresh(p);
            var language = FieldNamed(p, "英语");
            s.Apply(p, language, 8);
            ulong begin = BitConverter.ToUInt64(m.Bytes(m.player + 0x378, 8));
            ulong old = BitConverter.ToUInt64(m.Bytes(begin, 8)), replacement = m.Allocate(16);
            m.Bytes(old, 16).CopyTo(m.Bytes(replacement, 16));
            m.Ptr(begin, replacement);
            s.Refresh(p);
            Reject(s.Undo);
            Check(m.writes.Count == 1, "live replacement language blocks undo with identical name and score");
            m.Ptr(begin, 0);
            s.Refresh(p);
            Check(!Career.Fields(p).Any(f => f.Group == "语言"), "live invalid language skipped");
        });
        Scenario((m, s, p, field) =>
        {
            // Both 31 and 32 display as 6. Detect a conflict even when the rounded values match.
            m.Bytes(m.player + 0x161, 1)[0] = 32;
            Reject(() => s.Apply(p, field, 17, AbilityMode.Manual));
            Check(m.writes.Count == 0, "live game-side change blocks write");
        });
        Scenario((m, s, p, field) =>
        {
            s.Apply(p, field, 18, AbilityMode.Manual);
            m.Bytes(m.player + 0x161, 1)[0] = 65;
            Reject(() => s.Undo());
            Check(m.writes.Count == 1 && m.Bytes(m.player + 0x161, 1)[0] == 65, "live guarded undo");
        });
        Scenario((m, s, p, field) =>
        {
            m.Id(m.player + 0x288 + 0x0C, 11111);
            Reject(() => s.Apply(p, field, 19, AbilityMode.Manual));
            Check(m.writes.Count == 0, "live UID replacement blocks write");
        });
        Scenario((m, s, p, field) =>
        {
            m.Ptr(m.playersHeader, 0);
            Reject(() => s.CheckSession());
            Reject(() => s.Apply(p, field, 19, AbilityMode.Manual));
            Check(m.writes.Count == 0, "live roster change blocks stale write");
        });
        Scenario((m, s, p, field) =>
        {
            m.Word(m.gameDate, 202);
            Reject(() => s.CheckSession());
            Reject(() => s.Apply(p, field, 19, AbilityMode.Manual));
            Check(m.writes.Count == 0 && s.NeedsRefresh && !s.Invalidated && !s.CanEdit, "live day change suspends edits");
            Check(!Reload(s), "live wait for date stability");
            m.Advance(203);
            Check(!Reload(s) && Reload(s), "live multiple days resume when stable");
            var person = s.People.Single(x => x.Id == p.Id);
            Check(s.GameDate == new DateOnly(2026, 7, 22) && s.CanEdit && s.Current(person) == 148, "live new date and updated values");
            Reject(() => s.Apply(p, field, 17, AbilityMode.Manual));
            s.Apply(person, field, 17, AbilityMode.Manual);
            Check(m.writes.Count == 1 && s.Value(person, field) == 17, "live stale person rejected and current person editable");
        });
        Scenario((m, s, p, field) =>
        {
            s.Apply(p, field, 18, AbilityMode.Manual);
            m.Advance(202);
            Reject(s.Undo);
            Check(!Reload(s) && Reload(s) && s.UndoPreview == null && s.RedoPreview == null &&
                s.History.Count == 1 && m.writes.Count == 1, "live day change retains history, no old undo or replay");
        });
        Scenario((m, s, p, field) =>
        {
            ulong old = BitConverter.ToUInt64(m.Bytes(m.playersHeader, 8));
            m.Ptr(m.playersHeader, 0);
            Reject(s.CheckSession);
            Reject(() => Reload(s));
            ulong table = m.Allocate(24);
            m.Bytes(old, 24).CopyTo(m.Bytes(table, 24));
            m.Ptr(m.playersHeader, table);
            m.Ptr(m.playersHeader + 8, table + 24);
            Check(!Reload(s) && Reload(s) && s.CanEdit && m.writes.Count == 0, "live temporary invalid roster recovers with relocated table");
        });
        Scenario((m, s, p, field) =>
        {
            m.Advance(200);
            Reject(s.CheckSession);
            Check(!Reload(s) && !Reload(s) && s.ReconnectReason != null && !s.CanEdit, "live backwards date requires reconnect");
        });
        Scenario((m, s, p, field) =>
        {
            m.Advance(202);
            m.Id(m.coach + 0x44C, 44444);
            Reject(s.CheckSession);
            Check(!Reload(s) && !Reload(s) && s.ReconnectReason != null && !s.CanEdit, "live different manager requires reconnect");
        });
        Scenario((m, s, p, field) =>
        {
            m.dropNextWrite = true;
            Reject(() => s.Apply(p, field, 19, AbilityMode.Manual));
            Check(m.writes.Count == 1 && !s.CanEdit && m.Bytes(m.player + 0x161, 1)[0] == 31,
                "live readback mismatch stops writes");
            m.Advance(202);
            Reject(s.CheckSession);
            Check(!Reload(s) && Reload(s) && !s.CanEdit, "live failed-write lock survives date change");
        });
        Scenario((m, s, p, field) =>
        {
            m.IsAlive = false;
            Reject(() => s.CheckSession());
            Reject(() => s.Apply(p, field, 19, AbilityMode.Manual));
            Check(m.writes.Count == 0, "live closed process");
        });
    }
}
