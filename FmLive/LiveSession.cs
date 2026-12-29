using FmSave;

namespace FmLive;

// Loaded on a worker. Ownership then passes to the window's dispatcher.
// The online API intentionally has no SaveAs or public address-based operations.
public sealed partial class LiveSession : IPersonSource, IDisposable
{
    internal static readonly Field[] PlayerFields = Career.Players;
    // The two additional GK subratings do not have verified runtime equivalents.
    internal static readonly Field[] StaffFields = Career.Staff.Where(f => f.Index is not (41 or 42))
        .Select(f => f.Index == 27 ? f with { Name = "守门" } : f).ToArray();
    readonly IGameMemory memory;
    LiveRoster roster;
    GameReader reader => roster.Reader;
    World world => roster.World;
    Dictionary<Person, Entry> entries => roster.Entries;
    World? observed;
    bool reloading;
    string? failedWrite;
    public bool NeedsRefresh { get; private set; }
    public string? ReconnectReason { get; private set; }
    public bool IsAlive => !Invalidated && memory.IsAlive;
    public int Revision { get; private set; }
    readonly Stack<EditRecord> undo = [], redo = [];
    readonly Dictionary<(Person, Field), int> originals = [];
    readonly List<string> history = [];
    readonly Dictionary<Person, Dictionary<Field, Detail>> details = [];
    sealed record EditRecord(Person Who, Field Field, int Before, int After, Detail? Expected)
    {
        public Change[] Linked { get; init; } = [];
    }
    AbilityEstimator? estimator;

    public IReadOnlyList<Person> People => roster.People;
    public int? GameProcessId => memory.ProcessId;
    public Person? Manager => roster.Manager;
    public string Club => Manager?.TeamName ?? "未识别执教球队";
    public DateOnly? GameDate => world.Date;
    public string Version => memory.Build == GameBuild.Steam ? "Steam 27314995" : "Game Pass 0.9.2701.0";
    public string Summary => roster.Summary;
    public RosterStats PlayerStats => roster.Players;
    public RosterStats StaffStats => roster.Staff;
    public IReadOnlyList<string> History => history;
    public Func<int, string>? MoneyForLog { get; set; }
    public bool CanEdit => !Invalidated && !NeedsRefresh && WriteBlock == null;
    public bool Invalidated { get; private set; }
    public string? WriteBlock => failedWrite ?? ReconnectReason ?? roster.WriteBlock;
    public Change? UndoPreview => Preview(undo, true);
    public Change? RedoPreview => Preview(redo, false);
    public DateTime LastChecked { get; private set; }
    public static LiveSession Connect(GameInstance instance, CancellationToken token, IProgress<string>? progress = null)
        => Load(new WindowsGame(instance), token, progress);

    internal static LiveSession Load(IGameMemory memory, CancellationToken token, IProgress<string>? progress = null)
    {
        try { return new LiveSession(memory, token, progress); }
        catch { memory.Dispose(); throw; }
    }

    LiveSession(IGameMemory memory, CancellationToken token, IProgress<string>? progress)
    {
        this.memory = memory;
        roster = new(memory, new GameReader(memory).CurrentWorld(), token, progress);
        LastChecked = DateTime.Now;
    }

    public void CheckSession()
    {
        if (!IsAlive) throw new InvalidOperationException("游戏已退出或连接已关闭。");
        if (NeedsRefresh) throw new InvalidOperationException(ReconnectReason ?? "游戏正在更新，请等待同步。");
        try { roster.Validate(); }
        catch { NeedsRefresh = true; throw; }
    }

    Entry CheckedEntry(Person p)
    {
        try { return roster.ReadChecked(p); }
        catch { NeedsRefresh = true; throw; }
    }

    // Called on the owning dispatcher. Wait for two matching polls before scanning;
    // a new date during the scan invalidates only the candidate, not the open session.
    public async Task<bool> ReloadAsync(CancellationToken token)
    {
        if (!NeedsRefresh || reloading || ReconnectReason != null) return false;
        if (!IsAlive) throw new InvalidOperationException("游戏已退出或连接已关闭。");
        token.ThrowIfCancellationRequested();
        var next = reader.CurrentWorld();
        if (observed != next) { observed = next; return false; }
        if (world.Loads.HasValue && next.Loads != world.Loads)
        {
            ReconnectReason = "检测到重新读档，请断开并重新连接。";
            return false;
        }
        if (next.Date < world.Date)
        {
            ReconnectReason = "游戏日期已回退，请断开并重新连接。";
            return false;
        }
        reloading = true;
        try
        {
            var candidate = await Task.Run(() => new LiveRoster(memory, next, token, null), token);
            token.ThrowIfCancellationRequested();
            if (!IsAlive) return false;
            candidate.Validate();
            if (candidate.Manager == null || roster.WriteBlock == null && candidate.WriteBlock != null)
                throw new InvalidOperationException("正在等待主教练和完整名单。");
            if (!roster.SameCareer(candidate))
            {
                ReconnectReason = "无法确认仍是同一生涯，请断开并重新连接。";
                return false;
            }
            // All prior Person objects, field addresses and undo records belong to the old snapshot.
            roster = candidate;
            estimator = null;
            destinations = null;
            languages = null;
            details.Clear();
            originals.Clear();
            undo.Clear();
            redo.Clear();
            Revision++;
            observed = null;
            NeedsRefresh = false;
            LastChecked = DateTime.Now;
            return true;
        }
        finally { reloading = false; }
    }

    public void Refresh(Person p)
    {
        CheckSession();
        var entry = CheckedEntry(p);
        var extras = reader.ReadDetails(p, entry, world.Date);
        details[p] = extras;
        p.AllFields = [.. (p.Role == Role.Player ? PlayerFields : StaffFields), .. extras.Keys];
        entry.Ratings.CopyTo(entries[p].Ratings, 0);
        LastChecked = DateTime.Now;
    }

    public string? ReadOnlyReason(Person p, Field f)
    {
        if (Invalidated) return "连接已失效";
        if (!CanEdit) return WriteBlock ?? "正在同步游戏，暂时只读。";
        if (!entries.TryGetValue(p, out var e) || !Career.Fields(p).Contains(f)) return "当前人物没有此字段";
        if (e.Ambiguous || e.Dual) return "编号重复或兼任球员，仅供浏览";
        if (f.Index == 55) return "清道夫位置尚未核实，仅供浏览";
        if (p.Role != Role.Player && (p.JobCode == 0 || p.Department is StaffDirectory.Board or StaffDirectory.Other))
            return "未确认当前岗位，仅供浏览";
        if (f.Index >= 100) return details[p][f].Locked;
        if (f is Career.StyleField && Raw(e.Ratings, p, f) > f.Max * f.Scale)
            return "数值超出已知范围，仅供查看";
        if (Raw(e.Ratings, p, f) == 0) return "游戏未设置此属性";
        return null;
    }

    // Snapshot format: CA, PA (little-endian words), then positions + attributes or staff ratings.
    static int Index(Person p, Field f) => f.Index switch
    {
        -1 => 0, -2 => 2,
        _ when p.Role != Role.Player => 4 + f.Index,
        >= 54 => 4 + f.Index - 54,
        _ => 19 + f.Index
    };
    static int Raw(byte[] ratings, Person p, Field f)
    {
        int i = Index(p, f);
        return f.Index < 0 ? BitConverter.ToUInt16(ratings, i) : ratings[i];
    }
    static int Display(Field f, int raw) => f.Kind == Storage.Date
        ? FootballDate.Decode(raw & 511, raw >> 16)!.Value.DayNumber
        : raw == 0 ? 0 : Math.Max(1, (raw + f.Scale / 2) / f.Scale);
    public int Value(Person p, Field f) => Display(f, f.Index >= 100 ? details[p][f].Raw : Raw(entries[p].Ratings, p, f));
    public int Original(Person p, Field f) => originals.TryGetValue((p, f), out int v) ? v : Value(p, f);
    public int Current(Person p) => BitConverter.ToUInt16(entries[p].Ratings, 0);
    public int Potential(Person p) => BitConverter.ToUInt16(entries[p].Ratings, 2);
    public string Position(Person p) => p.Role == Role.Player && entries.TryGetValue(p, out var e) ? BestPosition(e.Ratings) : p.Position;
    internal static string BestPosition(byte[] ratings)
    {
        int best = 0;
        for (int i = 4; i < 19; i++) best = Math.Max(best, ratings[i]);
        if (best <= 1) return "未分配位置";
        return string.Join(" / ", FmSave.People.Positions.Where((_, i) => ratings[4 + i] == best));
    }
    public DateOnly? ContractDate(Person p, bool expiry)
    {
        if (!details.TryGetValue(p, out var extras)) return null;
        var field = extras.Keys.FirstOrDefault(f => f.Index == (expiry ? 121 : 120));
        return field == null ? null : DateOnly.FromDayNumber(Value(p, field));
    }
    public int? Age(Person p)
    {
        if (p.Birthday is not { } dob) return null;
        int n = world.Date.Year - dob.Year;
        if (dob.AddYears(n) > world.Date) n--;
        return n is >= 10 and <= 110 ? n : null;
    }

    static Change? Preview(Stack<EditRecord> stack, bool reverse)
    {
        if (!stack.TryPeek(out var t)) return null;
        int before = Display(t.Field, t.Before), after = Display(t.Field, t.After);
        return new(t.Who, t.Field, reverse ? after : before, reverse ? before : after);
    }

    public Proposal Plan(Person p, Field f, int value, AbilityMode mode = AbilityMode.PreserveGap)
    {
        if (ReadOnlyReason(p, f) is { } reason) throw new InvalidOperationException(reason);
        return (estimator ??= new(this)).Plan(p, f, value, mode);
    }

    public Proposal Apply(Person p, Field f, int value, AbilityMode mode = AbilityMode.PreserveGap)
    {
        var plan = Plan(p, f, value, mode);
        if (plan.Edits.Length == 0) return plan;
        Detail? extra = f.Index >= 100 ? details[p][f] : null;
        int before = extra?.Raw ?? Raw(entries[p].Ratings, p, f);
        int after = value * f.Scale;
        if (f.Kind == Storage.Date)
        {
            var date = DateOnly.FromDayNumber(value);
            after = (date.Year << 16) | (before & 0xFE00) | date.DayOfYear;
        }
        var item = new EditRecord(p, f, before, after, extra) { Linked = plan.Edits[1..] };
        Commit(item, "修改");
        undo.Push(item);
        redo.Clear();
        return plan;
    }

    public void Undo()
    {
        if (!undo.TryPeek(out var t)) return;
        Commit(t with { Before = t.After, After = t.Before, Linked = Reverse(t.Linked) }, "撤销");
        redo.Push(undo.Pop());
    }

    public void Redo()
    {
        if (!redo.TryPeek(out var t)) return;
        Commit(t, "重做");
        undo.Push(redo.Pop());
    }

    bool MatchDetails(Person p, Entry entry, Field field, Detail target)
    {
        var current = reader.ReadDetails(p, entry, world.Date);
        var prior = details[p];
        return current.Count == prior.Count && current.TryGetValue(field, out var actual) && actual == target &&
            prior.All(pair => pair.Key == field || current.TryGetValue(pair.Key, out var value) && value == pair.Value);
    }

    void Commit(EditRecord t, string action)
    {
        var (p, f, before, after, extra) = t;
        if (f is NameEdit name) { CommitNames(p, name, before, action); return; }
        if (f is RecoveryEdit recovery) { CommitRecovery(p, recovery, before == 2, action); return; }
        if (ReadOnlyReason(p, f) is { } reason) throw new InvalidOperationException(reason);
        if (t.Linked.Length == 0 && (f.Index == -1 && after > Potential(p) || f.Index == -2 && after < Current(p)))
            throw new InvalidOperationException("CA 不能高于 PA。提高能力时请先提高 PA，降低上限时请先降低 CA。");
        if (f.Kind == Storage.Date)
        {
            var date = DateOnly.FromDayNumber(Display(f, after));
            if (f.Index == 105 && (date >= world.Date || details[p].Keys.Where(x => x.Index is 120 or 123)
                .Any(x => Value(p, x) <= date.DayNumber)))
                throw new InvalidOperationException("出生日期必须早于游戏日期和现有合同的开始、签约日期。");
            if (f.Index == 121 && date < world.Date)
                throw new InvalidOperationException("合同到期日不能早于当前游戏日期。");
            if (f.Index is 120 or 123 && (date > world.Date || date <= p.Birthday))
                throw new InvalidOperationException("合同开始和签约日期必须晚于出生日期，且不能晚于游戏日期。");
        }
        CheckSession();
        var prior = entries[p].Ratings;
        var target = CheckedEntry(p);
        var expected = target.Ratings;
        if (!expected.AsSpan().SequenceEqual(prior))
            throw new InvalidOperationException("游戏中的能力或属性已变化，请刷新人物后重新核对。");
        if (t.Linked.Length != 0)
        {
            CommitLinked(t, target, action);
            return;
        }
        ulong address;
        int size;
        if (extra is { } d)
        {
            if (!MatchDetails(p, target, f, d with { Raw = before }))
                throw new InvalidOperationException("人物资料、合同或语言记录已变化，请刷新人物后重新核对。");
            address = d.Address;
            size = d.Size;
        }
        else
        {
            if (Raw(expected, p, f) != before)
                throw new InvalidOperationException("目标字段已发生变化，操作已取消。");
            int i = Index(p, f);
            bool player = p.Role == Role.Player;
            int offset = f.Index < 0 ? (player ? 0x264 : 0xDA) + i :
                player ? 0x150 + i - 4 : 0x10 + f.Index;
            address = target.Address + (uint)offset;
            size = f.Index < 0 ? 2 : 1;
            if (f.Index < 0) BitConverter.TryWriteBytes(expected.AsSpan(i), checked((ushort)after));
            else expected[i] = checked((byte)after);
            if (f.Group == "位置" && !expected.AsSpan(4, 15).Contains((byte)20))
                throw new InvalidOperationException("至少保留一个熟练度为 20 的位置，请先设置新的擅长位置。");
        }
        var identity = target.Identity;
        if (f.Index == 105) identity = identity with { Birthday = DateOnly.FromDayNumber(Display(f, after)) };
        byte[] payload = BitConverter.GetBytes(after);
        string label = $"{world.Date:yyyy-MM-dd}  {DateTime.Now:HH:mm:ss}  {action}  {p.Name} ({p.Id})  {f.Name}  {f.Format(Display(f, before))} → {f.Format(Display(f, after))}";
        if (f.Kind == Storage.Money && MoneyForLog is { } format)
            label += $"    ({format(before)} → {format(after)})";
        CheckSession();
        try
        {
            memory.Write(address, payload.AsSpan(0, size));
            // Only allow the requested change to identity fields when checking the result.
            if (identity != target.Identity) entries[p] = entries[p] with { Identity = identity };
            CheckSession();
            var result = CheckedEntry(p);
            if (!expected.AsSpan().SequenceEqual(result.Ratings) ||
                extra is { } previous && !MatchDetails(p, result, f, previous with { Raw = after }))
                throw new IOException("回读与目标值不一致，或其他属性同时发生变化。");
            if (f.Index == 105) p.Birthday = result.Identity.Birthday;
            originals.TryAdd((p, f), Display(f, before));
            if (extra is { } old) details[p][f] = old with { Raw = after };
            result.Ratings.CopyTo(prior, 0);
            LastChecked = DateTime.Now;
            history.Add(label + "  回读一致");
        }
        catch (Exception ex)
        {
            if (identity != target.Identity) entries[p] = entries[p] with { Identity = target.Identity };
            failedWrite = "写入结果未确认，已停用编辑。请在游戏中核对并重新连接。";
            history.Add(label + "  未确认");
            throw new IOException($"{ex.Message}\n{failedWrite}", ex);
        }
    }

    public void Dispose()
    {
        if (Invalidated) return;
        Invalidated = true;
        undo.Clear();
        redo.Clear();
        memory.Dispose();
    }
}
