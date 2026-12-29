using FmLive;
using FmSave;

internal sealed partial class LiveFixture
{
    internal static void StaffStyleCases()
    {
        // Keep the expected slots and encodings independent of the production field table.
        int[] direct = [0, 1, 3, 5, 6, 7, 8, 9, 10, 11, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25];
        int[] styles = [.. direct, 40, 43];
        int[] unknown = [2, 26, 41, 42, 45, 46, 48];
        foreach (var build in new[] { GameBuild.Steam, GameBuild.GamePass })
        {
            LiveFixture m;
            using var session = build == GameBuild.Steam ? Sample(out m) : LiveSession.Load(m = new LiveFixture(build), default);
            var coach = session.Manager!;
            ulong Address(int index) => m.coach + 0x10 + (uint)index;
            foreach (int i in direct) m.Bytes(Address(i), 1)[0] = (byte)(1 + i % 20);
            m.Bytes(Address(40), 1)[0] = 1;
            m.Bytes(Address(43), 1)[0] = 74;
            m.Word(m.coach + 0xDC, 160);
            session.Refresh(coach);
            var fields = Career.Fields(coach).Where(f => f.Index is >= 0 and < 52).ToDictionary(f => f.Index);
            Check(styles.All(i => fields.TryGetValue(i, out var f) && f.Scale == (i is 40 or 43 ? 5 : 1) &&
                    session.ReadOnlyReason(coach, f) == null) && !unknown.Any(fields.ContainsKey) && m.writes.Count == 0,
                $"{build} staff styles expose 24 verified slots and exclude unknown ratings");

            var baseline = m.Bytes(m.coach, 0x600).ToArray();
            foreach (int i in styles)
            {
                var field = fields[i];
                int before = i switch { 40 => 1, 43 => 15, _ => 1 + i % 20 };
                int next = before <= 10 ? 20 : 1;
                var changed = baseline.ToArray();
                changed[0x10 + i] = (byte)(next * (i is 40 or 43 ? 5 : 1));
                int writes = m.writes.Count;
                bool Matches(int count, int value, byte[] expected) =>
                    m.writes.Count == writes + count && m.writes[^1] == (Address(i), 1) &&
                    session.Value(coach, field) == value && session.Current(coach) == 129 && session.Potential(coach) == 160 &&
                    m.Bytes(m.coach, expected.Length).SequenceEqual(expected);

                bool valid = session.Value(coach, field) == before;
                var plan = session.Apply(coach, field, next);
                valid &= plan.Edits.Length == 1 && Matches(1, next, changed);
                session.Undo();
                valid &= Matches(2, before, baseline);
                session.Redo();
                valid &= Matches(3, next, changed);
                session.Undo();
                Check(valid && Matches(4, before, baseline), $"{build} staff style {i} edits only its own byte and restores precision");
            }

            int prior = m.writes.Count;
            foreach (int i in direct) m.Bytes(Address(i), 1)[0] = 21;
            session.Refresh(coach);
            foreach (int i in direct) Reject(() => session.Apply(coach, fields[i], 10));
            Check(direct.All(i => session.ReadOnlyReason(coach, fields[i]) != null && m.Bytes(Address(i), 1)[0] == 21) &&
                session.ReadOnlyReason(coach, fields[40]) == null && session.ReadOnlyReason(coach, fields[43]) == null &&
                session.CanEdit && m.writes.Count == prior, $"{build} out-of-range direct styles are individually read-only");
            foreach (int i in styles) m.Bytes(Address(i), 1)[0] = 0;
            session.Refresh(coach);
            Check(styles.All(i => session.ReadOnlyReason(coach, fields[i]) != null) &&
                session.CanEdit && m.writes.Count == prior, $"{build} unassigned staff styles stay read-only");
        }
    }
}
