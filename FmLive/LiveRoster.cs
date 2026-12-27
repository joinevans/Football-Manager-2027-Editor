using FmSave;

namespace FmLive;

// Each scan has its own reader and string/team caches. Never publish a half-read roster.
internal sealed class LiveRoster
{
    public GameReader Reader { get; }
    public World World { get; }
    public Dictionary<Person, Entry> Entries { get; }
    public IReadOnlyList<Person> People { get; }
    public Person? Manager { get; }
    public string Summary { get; }
    public RosterStats Players { get; }
    public RosterStats Staff { get; }
    public string? WriteBlock { get; }
    readonly Entry[] sentinels;

    public LiveRoster(IGameMemory memory, World world, CancellationToken token, IProgress<string>? progress)
    {
        Reader = new(memory);
        World = world;
        Entries = Reader.LoadPeople(world, token, progress, out var playerStats, out var staffStats);
        Players = playerStats;
        Staff = staffStats;
        token.ThrowIfCancellationRequested();
        People = Entries.Keys.ToArray();
        int players = Players.Recognized;
        int staff = Staff.Recognized;
        Summary = $"球员 {players:N0}/{world.Players.Count:N0}   职员 {staff:N0}/{world.Staff.Count:N0}";
        var managers = People.Where(p => p.Role == Role.Manager).ToArray();
        Manager = managers.Length == 1 ? managers[0] : null;
        if (Manager == null || Manager.Team < 0 || Manager.JobCode != 16 || Manager.TeamName == null || Entries[Manager].Ambiguous)
            WriteBlock = "无法唯一确认执教者及所属球队，仅允许浏览。";
        else if (players < world.Players.Count * 0.8 || staff < (world.Staff.Count - 1) * 0.8)
            WriteBlock = "有效人物比例过低，仅允许浏览。";
        sentinels = [Entries.First(x => x.Key.Role == Role.Player).Value,
            Entries.First(x => x.Key.Role != Role.Player).Value, Entries.Last().Value];
        Validate();
    }

    public void Validate()
    {
        if (Reader.CurrentWorld() != World || sentinels.Any(e => Reader.Pointer(e.Slot) != e.Address))
            throw new InvalidOperationException("游戏日期或名单变化，等待重新读取。");
        if (Manager != null) ReadChecked(Manager);
    }

    public Entry ReadChecked(Person person)
    {
        var old = Entries[person];
        if (Reader.Pointer(old.Slot) == old.Address &&
            Reader.ReadEntry(old.Slot, old.Address, person.Role == Role.Player) is { } current &&
            old.Identity == current.Identity)
            return current;
        throw new InvalidOperationException("人物或任职已变化，等待重新读取。");
    }

    public bool SameCareer(LiveRoster next)
    {
        if (Manager == null || next.Manager == null) return false;
        var before = Entries[Manager];
        var after = next.Entries[next.Manager];
        return !before.Ambiguous && !after.Ambiguous && before.Address == after.Address &&
            before.Identity.Class == after.Identity.Class && Manager.Id == next.Manager.Id &&
            Manager.Birthday == next.Manager.Birthday && Manager.FullName == next.Manager.FullName;
    }
}
