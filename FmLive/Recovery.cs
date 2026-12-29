using FmSave;

namespace FmLive;

public sealed record PlayerConditionInfo(int? Sharpness, int? Condition, int? Fatigue, int? Morale,
    IReadOnlyList<InjuryInfo>? Injuries);
public sealed record InjuryInfo(DateOnly Start, int TotalDays, int RemainingDays, DateOnly RecoveryDate, string Name = "");

public sealed record RecoveryOption(string Name, int Current, int Target, bool Available)
{
    public int Min { get; internal init; }
    public int Max { get; internal init; }
    public string? InjuryName { get; internal init; }

    internal string LogChange(bool reverse)
    {
        string Value(int v) => Name is "体力" or "比赛锐度" ? $"{v / 100m:0.##}%" : v.ToString();
        var (before, after) = reverse ? (Target, Current) : (Current, Target);
        return $"{Name}  {Value(before)} → {Value(after)}";
    }
}
internal sealed record RecoveryPart(RecoveryOption Option, ulong Address, int Size, int Before, int After,
    GameList? Wounds = null, ulong Kind = 0, int Started = 0, InjuryInfo? Injury = null)
{
    public byte[] Bytes(int value) => BitConverter.GetBytes(value)[..Size];
}

public sealed class RecoveryPlan
{
    internal Person Player { get; }
    internal RecoveryPart[] Parts { get; }
    public IReadOnlyList<RecoveryOption> Options { get; }
    internal RecoveryPlan(Person player, RecoveryPart[] parts)
    {
        Player = player;
        Parts = parts;
        Options = Array.AsReadOnly(parts.Select(x => x.Option).ToArray());
    }
}

internal sealed record RecoveryEdit(RecoveryPart[] Parts, string Label) : Field("档案", Label, 151, 1, 1, 2);

internal sealed partial class GameReader
{
    public RecoveryPart[] Recovery(ulong player, DateOnly today)
    {
        List<RecoveryPart> parts = [];
        void Score(string label, uint offset, int value, int min, int max, int goal, int size = 2)
        {
            var option = new RecoveryOption(label, value, goal, value >= min && value <= max) { Min = min, Max = max };
            parts.Add(new(option, player + offset, size, value, goal));
        }
        Span<byte> scores = stackalloc byte[6];
        Require(player + 0x258, scores);
        Score("比赛锐度", 0x258, BitConverter.ToUInt16(scores), 0, 10000, 10000);
        Score("体力", 0x25C, BitConverter.ToUInt16(scores[4..]), 0, 10000, 10000);
        Score("疲劳", 0x25A, BitConverter.ToInt16(scores[2..]), -500, 10000, -500);
        Require(player + 0x26C, scores[..1]);
        Score("士气", 0x26C, scores[0], 1, 20, 20, 1);
        try
        {
            var wounds = Injuries(Pointer(player + 0xF8), today);
            parts.AddRange(wounds);
            if (wounds.Count == 0) parts.Add(new(new("伤病", 0, 0, true), 0, 0, 0, 0));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            parts.Add(new(new("伤病", 0, 0, false), 0, 0, 0, 0));
        }
        return parts.ToArray();
    }

    List<RecoveryPart> Injuries(ulong medical, DateOnly today)
    {
        List<RecoveryPart> result = [];
        if (medical == 0) return result;
        Span<byte> data = stackalloc byte[0x38];
        // FM27 stores pointers here, not inline 0x38-byte objects. Keep every
        // pointer for validation, even when a healed row is no longer displayed.
        var wounds = ListAt(medical, 16);
        foreach (ulong row in wounds.Items)
        {
            if (row % 8 != 0) throw new IOException();
            Require(row, data);
            ulong kind = Ptr(data, 8);
            var date = Date(data, 0x20);
            int full = BitConverter.ToUInt16(data[0x28..]), light = BitConverter.ToUInt16(data[0x2A..]);
            if (!Valid(kind) || date == null || date > today || full > 3650 || light > full) throw new IOException();
            int elapsed = today.DayNumber - date.Value.DayNumber;
            if (elapsed >= full) continue;
            // Keep completed light training in the past. Never touch bans or absences.
            int target = elapsed | (Math.Min(light, elapsed) << 16);
            string label = Name(kind + 0x20, true);
            result.Add(new(new("伤病", full - elapsed, 0, true) { InjuryName = label }, row + 0x28, 4,
                full | (light << 16), target, wounds, kind, BitConverter.ToInt32(data[0x20..]),
                new(date.Value, full, full - elapsed, date.Value.AddDays(full), label)));
        }
        return result;
    }
}

public sealed partial class LiveSession
{
    public RecoveryOption[]? RecoveryHistory(bool repeat) =>
        (repeat ? redo : undo).TryPeek(out var item) && item.Field is RecoveryEdit recovery
            ? recovery.Parts.Select(x => x.Option).ToArray() : null;

    Entry RecoveryEntry(Person p, bool write)
    {
        if (p.Role != Role.Player || !entries.ContainsKey(p)) throw new ArgumentException(nameof(p));
        if (write && ReadOnlyReason(p, Career.Players[0]) is { } reason) throw new InvalidOperationException(reason);
        CheckSession();
        return CheckedEntry(p);
    }

    // Match sharpness and condition use hundredths of a percent. An unavailable
    // injury list is distinct from a verified list with no active injury.
    public PlayerConditionInfo PlayerCondition(Person p)
    {
        var parts = reader.Recovery(RecoveryEntry(p, write: false).Address, world.Date);
        CheckSession();
        CheckedEntry(p);
        int? Score(int i) => parts[i].Option.Available ? parts[i].Before : null;
        var injuries = parts[4].Option.Available
            ? Array.AsReadOnly(parts.Select(x => x.Injury).OfType<InjuryInfo>().ToArray()) : null;
        return new(Score(0), Score(1), Score(2), Score(3), injuries);
    }

    public RecoveryPlan PreviewRecovery(Person p) =>
        new(p, reader.Recovery(RecoveryEntry(p, write: true).Address, world.Date));

    public void AdjustCondition(RecoveryPlan plan, int index, int target)
    {
        if (index is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(index));
        var part = plan.Parts[index];
        var option = part.Option;
        if (!option.Available) throw new InvalidOperationException("目标字段已发生变化，操作已取消。");
        if (target < option.Min || target > option.Max) throw new ArgumentOutOfRangeException(nameof(target));
        if (target == part.Before) return;
        ApplyRecovery(plan.Player, [part with { Option = option with { Target = target }, After = target }], "竞技状态", "修改");
    }

    public void Recover(RecoveryPlan plan, IEnumerable<int> selected)
    {
        var parts = selected.Distinct().Select(i => plan.Parts[i]).Where(x => x.Option.Available && x.Before != x.After).ToArray();
        if (parts.Length == 0) return;
        ApplyRecovery(plan.Player, parts, "恢复状态", "恢复状态");
    }

    void ApplyRecovery(Person player, RecoveryPart[] parts, string label, string action)
    {
        var item = new EditRecord(player, new RecoveryEdit(parts, label), 1, 2, null);
        Commit(item, action);
        undo.Push(item);
        redo.Clear();
    }

    void CommitRecovery(Person p, RecoveryEdit edit, bool reverse, string action)
    {
        var entry = RecoveryEntry(p, write: true);
        var batch = new ListChanges(memory, reader, world);
        batch.GuardLink(entry.Slot, entry.Address);
        var current = reader.Recovery(entry.Address, world.Date);
        foreach (var list in edit.Parts.Select(x => x.Wounds).OfType<GameList>().Distinct())
        {
            if (!current[4].Option.Available)
                throw new InvalidOperationException("目标字段已发生变化，操作已取消。");
            batch.GuardLink(entry.Address + 0xF8, list.Address);
            batch.GuardLink(list.Address, list.Begin);
            batch.GuardLink(list.Address + 8, list.End);
            batch.GuardLink(list.Address + 16, list.Capacity);
            for (int i = 0; i < list.Items.Length; i++)
                batch.GuardLink(list.Begin + (uint)(8 * i), list.Items[i]);
        }
        foreach (var part in edit.Parts)
        {
            if (part.Wounds != null)
            {
                // A healed injury is absent from the active list during undo.
                batch.GuardLink(part.Address - 0x20, part.Kind);
                batch.GuardInt(part.Address - 8, part.Started);
            }
            else if (!current.Any(c => c.Address == part.Address && c.Option.Available))
                throw new InvalidOperationException("目标字段已发生变化，操作已取消。");
            batch.Replace(part.Address, part.Bytes(reverse ? part.After : part.Before), part.Bytes(reverse ? part.Before : part.After));
        }
        try
        {
            batch.Commit(() => { CheckSession(); CheckedEntry(p); });
        }
        catch
        {
            if (batch.Uncertain) failedWrite = "无法确认回退，请勿保存，请重载备份。";
            throw;
        }
        LastChecked = DateTime.Now;
        string changes = string.Join("  ", edit.Parts.Select(x => x.Option.LogChange(reverse)));
        history.Add($"{world.Date:yyyy-MM-dd}  {LastChecked:HH:mm:ss}  {action}  {p.Name} ({p.Id})  {edit.Name}  {changes}  回读一致");
    }
}
