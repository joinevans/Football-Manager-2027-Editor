using FmSave;

namespace FmLive;

internal sealed record Language(int Id, ulong Object, string Name);

internal sealed partial class GameReader
{
    static ulong LanguageList(Entry e, Role role) => e.Address + (role switch
    {
        Role.Player when !e.Dual => 0x378UL, Role.Manager => 0x530UL, Role.Staff => 0x1F0UL,
        _ => throw new InvalidOperationException("无法核对兼任者的语言列表。")
    });

    Language? LanguageAt(ulong address)
    {
        Span<byte> record = stackalloc byte[32];
        if (!TryRead(address, record) ||
            Ptr(record) != memory.Module + (memory.Build == GameBuild.Steam ? 0x50DFB08UL : 0x4CA1168UL)) return null;
        string name = LanguageLabel(Name(Ptr(record, 0x18)));
        int id = BitConverter.ToInt32(record[8..]);
        return name.Length is 0 or > 64 || id < 0 ? null : new(id, address, name);
    }

    public Dictionary<int, Language> Catalogue(Dictionary<Person, Entry> people, CancellationToken token)
    {
        var found = new Dictionary<ulong, Language>();
        Span<byte> b = stackalloc byte[32 * 8];
        Span<byte> record = stackalloc byte[8];
        foreach (var (p, entry) in people)
        {
            token.ThrowIfCancellationRequested();
            if (entry.Dual || !TryRead(LanguageList(entry, p.Role), b[..16])) continue;
            ulong start = Ptr(b), end = Ptr(b, 8);
            if (!Valid(start) || start >= end || end - start > 256 || (start | end) % 8 != 0) continue;
            int size = (int)(end - start);
            if (!TryRead(start, b[..size])) continue;
            for (int i = 0; i < size; i += 8)
            {
                ulong item = Ptr(b, i);
                if (!TryRead(item, record)) continue;
                ulong language = Ptr(record);
                if (!found.ContainsKey(language) && LanguageAt(language) is { } known) found[language] = known;
            }
        }
        return found.Values.GroupBy(x => x.Id).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
    }

    public HashSet<int> KnownLanguages(Person p, Entry entry, out GameList list)
    {
        list = ListAt(LanguageList(entry, p.Role), 32);
        HashSet<int> ids = [];
        foreach (ulong item in list.Items)
            if (LanguageAt(Pointer(item)) is not { } lang || !ids.Add(lang.Id))
                throw new InvalidOperationException("已有语言记录异常，不能追加。");
        return ids;
    }

    public void PlanLanguage(ListChanges plan, Person p, Entry entry, Language language, int level, int knownCount)
    {
        if (level is < 1 or > 10 || LanguageAt(language.Object) != language)
            throw new InvalidOperationException("语言记录或熟练度无效。");
        var known = KnownLanguages(p, entry, out var list);
        if (known.Count != knownCount || known.Count >= 32 || known.Contains(language.Id))
            throw new InvalidOperationException("语言已存在、数量达到上限或原列表发生变化。");
        var record = new byte[16];
        BitConverter.TryWriteBytes(record, language.Object);
        record[8] = (byte)level;
        plan.Append(list, memory.CreateListData(record));
    }
}

public sealed partial class LiveSession
{
    Dictionary<int, Destination>? destinations;
    Dictionary<int, Language>? languages;

    public string? StructureBlock(Person p)
    {
        if (!CanEdit) return WriteBlock ?? "正在同步，请稍后再试。";
        if (!entries.TryGetValue(p, out var e) || e.Ambiguous || e.Dual || !details.ContainsKey(p))
            return "人物信息不完整、重复或存在兼任。";
        if (p.Role != Role.Player && (p.JobCode == 0 || p.Department is StaffDirectory.Board or StaffDirectory.Other))
            return "未确认当前任职。";
        return null;
    }

    public string? TransferBlock(Person p)
    {
        if (StructureBlock(p) is { } reason) return reason;
        var expiry = details[p].Keys.FirstOrDefault(f => f.Index == 121);
        if (expiry == null) return entries[p].Identity.Contract == 0
            ? "没有可转移的合同，请先在游戏中签约。"
            : "无法核对合同或所属梯队，请检查租借状态和合同日期。";
        return details[p][expiry].Locked;
    }

    Entry CheckOriginal(Person p)
    {
        if (StructureBlock(p) is { } reason) throw new InvalidOperationException(reason);
        CheckSession();
        var entry = CheckedEntry(p);
        var current = reader.ReadDetails(p, entry, world.Date);
        if (!entry.Ratings.SequenceEqual(entries[p].Ratings) || current.Count != details[p].Count ||
            details[p].Any(kv => !current.TryGetValue(kv.Key, out var d) || d != kv.Value))
            throw new InvalidOperationException("游戏记录已发生变化，请刷新人物后再试。");
        return entry;
    }

    // The window pauses its polling timer and editing commands while a catalogue is read.
    public IReadOnlyList<LiveOption> Options(Person person, bool transfer, CancellationToken token)
    {
        var e = CheckOriginal(person);
        var directory = new GameReader(memory);
        if (transfer)
        {
            if (TransferBlock(person) is { } reason) throw new InvalidOperationException(reason);
            var expiry = details[person].Single(pair => pair.Key.Index == 121).Value;
            var source = reader.Employer(e, person.Role == Role.Player, expiry.EmployerTeam, out _);
            destinations ??= directory.Clubs(token);
            return destinations.Values.Where(c => c.Gender == source.Gender && c.Id != source.Id && directory.Vacant(c, person.JobCode))
                .OrderBy(c => c.Name).Select(c => new LiveOption(c.Id, c.Name, $"一线队    ·    UID {c.Id}")).ToArray();
        }
        var known = reader.KnownLanguages(person, e, out _);
        languages ??= directory.Catalogue(entries, token);
        return languages.Values.Where(l => !known.Contains(l.Id)).OrderBy(l => l.Name)
            .Select(l => new LiveOption(l.Id, l.Name, $"语言 ID {l.Id}")).ToArray();
    }

    public void Transfer(Person p, LiveOption choice)
    {
        if (TransferBlock(p) is { } reason) throw new InvalidOperationException(reason);
        if (destinations == null || !destinations.TryGetValue(choice.Id, out var club) || club.Name != choice.Name)
            throw new InvalidOperationException("请重新选择目的球队。");
        var e = CheckOriginal(p);
        var plan = new ListChanges(memory, reader, world);
        reader.PlanTransfer(plan, e, p, club, world.Date);
        string label = $"{p.Name} ({p.Id})  {p.TeamName} → {club.Name}  UID {club.Id}";
        Execute(p, plan, label, () =>
        {
            if (reader.Pointer(e.Slot) != e.Address || reader.ReadEntry(e.Slot, e.Address, p.Role == Role.Player) is not { } after ||
                after.Identity != (e.Identity with { Team = club.Team }) || !after.Ratings.SequenceEqual(e.Ratings) ||
                reader.Pointer(e.Identity.Contract + 0x10) != club.Team || reader.Pointer(e.Identity.Contract + 0x18) != club.Team)
                throw new IOException("所属球队、合同或人物核对失败。");
        });
        NeedsRefresh = true;
    }

    public void AddLanguage(Person p, LiveOption choice, int level)
    {
        if (languages == null || !languages.TryGetValue(choice.Id, out var lang) || lang.Name != choice.Name)
            throw new InvalidOperationException("请重新选择语言。");
        var e = CheckOriginal(p);
        var plan = new ListChanges(memory, reader, world);
        int count = details[p].Keys.Count(f => f.Kind == Storage.Language);
        reader.PlanLanguage(plan, p, e, lang, level, count);
        Dictionary<Field, Detail>? result = null;
        Execute(p, plan, $"{p.Name} ({p.Id})  添加{lang.Name}  熟练度 {level}", () =>
        {
            var current = CheckedEntry(p);
            result = reader.ReadDetails(p, current, world.Date);
            if (result.Count != details[p].Count + 1 ||
                !result.Any(kv => kv.Key.Kind == Storage.Language && kv.Value.Owner == lang.Object && kv.Value.Raw == level) ||
                details[p].Any(kv => !result.TryGetValue(kv.Key, out var d) || d != kv.Value))
                throw new IOException("语言追加后核对失败。");
        });
        details[p] = result!;
        p.AllFields = [.. (p.Role == Role.Player ? PlayerFields : StaffFields), .. result!.Keys];
    }

    void Execute(Person p, ListChanges plan, string description, Action verify)
    {
        CheckOriginal(p);
        string label = $"{world.Date:yyyy-MM-dd}  {DateTime.Now:HH:mm:ss}  实验  {description}";
        try { plan.Commit(verify); }
        catch (Exception ex)
        {
            history.Add(label + "  操作失败  " + ex.Message);
            if (plan.Uncertain) failedWrite = "无法确认回退，请勿保存，请重载备份。";
            throw;
        }
        undo.Clear();
        redo.Clear();
        LastChecked = DateTime.Now;
        history.Add(label + "  回读一致");
    }
}
