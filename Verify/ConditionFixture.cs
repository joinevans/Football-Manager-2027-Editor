using FmLive;

internal sealed partial class LiveFixture
{
    // Populate the profile shown in the user guide using only fixture data.
    internal void ShowConditionExample()
    {
        Word(player + 0x258, 7450);
        Word(player + 0x25C, 8975);
        Word(player + 0x25A, unchecked((ushort)-65));
        Bytes(player + 0x26C, 1)[0] = 14;
        ulong medical = Allocate(0x30), injury = Allocate(0x38), type = Allocate(64);
        Ptr(player + 0xF8, medical);
        ListAt(medical, injury);
        Ptr(injury + 8, type);
        Ptr(type + 0x20, Name("脚踝扭伤"));
        Word(injury + 0x20, 191);
        Word(injury + 0x22, 2026);
        Word(injury + 0x28, 16);
        Word(injury + 0x2A, 11);
    }

    static void ConditionCases(GameBuild build)
    {
        using var m = new LiveFixture(build);
        ulong a = m.player;
        m.Word(a + 0x258, 3800);
        m.Word(a + 0x25C, 8034);
        m.Word(a + 0x25A, unchecked((ushort)-122));
        m.Bytes(a + 0x26C, 1)[0] = 10;
        var original = m.Bytes(a, 0x338).ToArray();
        using var s = LiveSession.Load(m, default);
        var player = s.People.Single(p => p.Id == 10001);
        var dual = s.People.Single(p => p.Id == 10003);
        Reject(() => s.PlayerCondition(s.Manager!));
        Reject(() => s.PreviewRecovery(dual));
        Check(s.PlayerCondition(dual) is { Condition: 0, Morale: null, Injuries: [] } && m.writes.Count == 0,
            "read-only player-coach can view condition without opening recovery");

        var plan = s.PreviewRecovery(player);
        Reject(() => s.AdjustCondition(plan, -1, 5));
        Reject(() => s.AdjustCondition(plan, 4, 0));
        (uint Offset, int Size, int Before, int After, int Min, int Max)[] scores =
        [
            (0x258, 2, 3800, 0, 0, 10000),
            (0x25C, 2, 8034, 8123, 0, 10000),
            (0x25A, 2, -122, -347, -500, 10000),
            (0x26C, 1, 10, 1, 1, 20)
        ];
        for (int i = 0; i < scores.Length; i++)
        {
            var (offset, size, before, after, min, max) = scores[i];
            int writes = m.writes.Count;
            Reject(() => s.AdjustCondition(plan, i, min - 1));
            Reject(() => s.AdjustCondition(plan, i, max + 1));
            s.AdjustCondition(plan, i, before);
            Check(m.writes.Count == writes && s.UndoPreview == null, $"condition {i} range and no-op");
            s.AdjustCondition(plan, i, after);
            var state = s.PlayerCondition(player);
            int?[] actual = [state.Sharpness, state.Condition, state.Fatigue, state.Morale];
            Check(actual[i] == after && m.writes.Count == writes + 1 && m.writes[^1] == (a + offset, size) &&
                s.RecoveryHistory(false) is [var change] && change.Current == before && change.Target == after &&
                s.History.Last().Contains("竞技状态"), $"condition {i} single write, signed readback and undo preview");
            if (i == 1)
                Check(s.History.Last().Contains($"  体力  {80.34m}% → {81.23m}%  "), "condition history uses percentages");
            s.Undo();
            Check(m.Bytes(a, original.Length).SequenceEqual(original) && s.RecoveryHistory(true) is [var redo] &&
                redo.Target == after, $"condition {i} undo and redo preview");
            s.Redo();
            Check(s.PreviewRecovery(player).Options[i].Current == after, $"condition {i} redo");
            s.Undo();
        }

        int count = m.writes.Count;
        m.Word(a + 0x25A, 0);
        Reject(() => s.AdjustCondition(plan, 2, 50));
        m.Word(a + 0x25A, unchecked((ushort)-501));
        Reject(() => s.AdjustCondition(s.PreviewRecovery(player), 2, -500));
        Check(s.PlayerCondition(player).Fatigue == null && m.writes.Count == count, "stale or invalid signed fatigue blocks adjustment");
        m.Advance(202);
        Reject(() => s.AdjustCondition(plan, 0, 2000));
        Reject(() => s.PlayerCondition(player));
        Check(s.NeedsRefresh && m.writes.Count == count, "day change invalidates condition data and plan");

        using var blocked = new LiveFixture(build);
        blocked.Ptr(blocked.coach + 0x4E8, 0);
        using var view = LiveSession.Load(blocked, default);
        var target = view.People.Single(p => p.Id == 10001);
        Reject(() => view.PreviewRecovery(target));
        Check(!view.CanEdit && view.PlayerCondition(target).Injuries is [] && blocked.writes.Count == 0,
            "read-only session can view player condition");
        InjuryGuardCases(build);
    }

    static void InjuryGuardCases(GameBuild build)
    {
        using var m = new LiveFixture(build);
        ulong med = m.Allocate(24), row = m.Allocate(0x38), slots = m.Allocate(24), second = m.Allocate(0x38), end = slots + 16;
        m.Ptr(m.player + 0xF8, med);
        m.Ptr(slots, row);
        m.Ptr(slots + 8, second);
        m.Ptr(med, slots);
        m.Ptr(med + 8, end);
        m.Ptr(med + 16, end);
        m.Word(m.player + 0x258, 4500);
        m.Word(m.player + 0x25C, 6789);
        foreach (ulong address in new[] { row, second })
        {
            m.Ptr(address + 8, m.Allocate(64));
            m.Word(address + 0x20, 191);
            m.Word(address + 0x22, 2026);
            m.Word(address + 0x28, 30);
        }
        using var s = LiveSession.Load(m, default);
        var player = s.People.Single(p => p.Id == 10001);
        var plan = s.PreviewRecovery(player);
        void Apply() => s.Recover(plan, [0, 1, 4]);
        m.Ptr(slots, second);
        m.Ptr(slots + 8, row);
        Reject(Apply);
        m.Ptr(slots, row);
        Reject(Apply);
        m.Ptr(slots + 8, second);
        m.Ptr(med + 16, slots);
        Reject(Apply);
        m.Ptr(med + 16, end + 8);
        Reject(Apply);
        m.Ptr(med + 16, end);
        m.Word(second + 0x22, 0);
        Reject(Apply);
        Check(m.writes.Count == 0 && s.UndoPreview == null, "invalid injury list or changed capacity blocks entire recovery");

        m.Word(second + 0x22, 2026);
        Apply();
        Check(s.PlayerCondition(player).Injuries is [{ RemainingDays: 20 }] &&
            s.History.Last().Contains($"  比赛锐度  45% → 100%  体力  {67.89m}% → 100%  伤病  20 → 0  "),
            "recovery history uses percentages and unchanged injury days");
        m.Ptr(med + 16, end + 8);
        Reject(s.Undo);
        Check(m.writes.Count == 3 && s.UndoPreview != null, "changed capacity blocks undo without discarding it");
        m.Ptr(med + 16, end);
        s.Undo();
        Check(s.PlayerCondition(player) is { Sharpness: 4500, Condition: 6789, Injuries.Count: 2 } &&
            s.History.Last().Contains($"  比赛锐度  100% → 45%  体力  100% → {67.89m}%  伤病  0 → 20  "),
            "verified injury undo restores a resolved row and logs reversed percentages");
    }
}
