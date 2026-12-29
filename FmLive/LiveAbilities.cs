using FmSave;

namespace FmLive;

public sealed partial class LiveSession
{
    static Change[] Reverse(Change[] edits) =>
        edits.Select(c => c with { Before = c.After, After = c.Before }).ToArray();

    static string AbilityText(Change[] edits) => string.Join("    ", edits.Select(c =>
        $"{(c.Field.Index == -1 ? "CA" : "PA")} {c.Before} → {c.After}"));

    public string LinkedPreview(bool repeat)
    {
        if (!(repeat ? redo : undo).TryPeek(out var item)) return "";
        return AbilityText(repeat ? item.Linked : Reverse(item.Linked));
    }

    public Proposal Reestimate(Person p, AbilityMode mode)
    {
        foreach (var field in Career.Players.Take(2))
            if (ReadOnlyReason(p, field) is { } reason) throw new InvalidOperationException(reason);
        return (estimator ??= new(this)).Reestimate(p, mode);
    }

    public void ApplyEstimate(Person p, AbilityMode mode, Proposal preview)
    {
        var plan = Reestimate(p, mode);
        if (!plan.Edits.SequenceEqual(preview.Edits))
            throw new InvalidOperationException("游戏中的能力或属性已变化，请刷新人物后重新核对。");
        if (plan.Edits.Length == 0) return;
        var c = plan.Edits[0];
        var item = new EditRecord(p, c.Field, c.Before, c.After, null) { Linked = plan.Edits[1..] };
        Commit(item, "修改");
        undo.Push(item);
        redo.Clear();
    }

    // The original attribute byte may contain more precision than its displayed score.
    // Keep it for undo and verify the complete rating block before publishing the change.
    void CommitLinked(EditRecord edit, Entry target, string action)
    {
        var (p, f, before, after, _) = edit;
        var prior = entries[p].Ratings;
        bool player = p.Role == Role.Player;
        bool abilityOnly = f.Index == -1;
        if (f.Index < -1 || f.Index >= (player ? 54 : 52) || Raw(prior, p, f) != before)
            throw new InvalidOperationException("目标字段已发生变化，操作已取消。");
        var expected = prior.ToArray();
        if (abilityOnly) BitConverter.TryWriteBytes(expected, checked((ushort)after));
        else expected[Index(p, f)] = checked((byte)after);
        foreach (var c in edit.Linked)
        {
            if (c.Field.Index is not (-1 or -2) || c.After is < 1 or > 200 ||
                ReadOnlyReason(p, c.Field) != null || Raw(prior, p, c.Field) != c.Before)
                throw new InvalidOperationException("游戏中的能力或属性已变化，请刷新人物后重新核对。");
            BitConverter.TryWriteBytes(expected.AsSpan(Index(p, c.Field)), (ushort)c.After);
        }
        if (BitConverter.ToUInt16(expected) > BitConverter.ToUInt16(expected, 2))
            throw new InvalidOperationException("CA 不能高于 PA。");

        var batch = new ListChanges(memory, reader, world);
        batch.GuardLink(target.Slot, target.Address);
        if (!abilityOnly)
            batch.Replace(target.Address + (uint)(player ? 0x15F : 0x10) + (uint)f.Index, [(byte)before], [(byte)after]);
        // CA and PA are adjacent words. Change both in one write when both move,
        // so an increase cannot temporarily leave CA above the previous PA.
        int start = abilityOnly || edit.Linked[0].Field.Index == -1 ? 0 : 2;
        int end = abilityOnly ? 4 : start + 2 * edit.Linked.Length;
        batch.Replace(target.Address + (uint)(player ? 0x264 : 0xDA) + (uint)start, prior[start..end], expected[start..end]);
        string label = $"{world.Date:yyyy-MM-dd}  {DateTime.Now:HH:mm:ss}  {action}  {p.Name} ({p.Id})  {f.Name}  " +
            $"{Display(f, before)} → {Display(f, after)}  {AbilityText(edit.Linked)}";
        CheckSession();
        try
        {
            batch.Commit(() =>
            {
                if (!CheckedEntry(p).Ratings.AsSpan().SequenceEqual(expected))
                    throw new IOException("回读与目标值不一致，或其他属性同时发生变化。");
            });
        }
        catch (Exception ex)
        {
            if (batch.Uncertain) failedWrite = "无法确认回退，请勿保存，请重载备份。";
            history.Add(label + "  操作失败  " + ex.Message);
            throw;
        }
        originals.TryAdd((p, f), Display(f, before));
        foreach (var c in edit.Linked) originals.TryAdd((p, c.Field), c.Before);
        expected.CopyTo(prior, 0);
        LastChecked = DateTime.Now;
        history.Add(label + "  回读一致");
    }
}
