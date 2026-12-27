using FmSave;

namespace FmLive;

public sealed record LiveOption(int Id, string Name, string Description);
internal sealed record Destination(ulong Slot, ulong Club, ulong Team, int Id, string Name, byte Gender);

internal sealed partial class GameReader
{
    uint ClubClass => memory.Build == GameBuild.Steam ? 0x4E97948u : 0x4ABFE78u;
    uint TeamClass => memory.Build == GameBuild.Steam ? 0x4E9E6B8u : 0x4AC4AD8u;
    uint ContractClass => memory.Build == GameBuild.Steam ? 0x4CB6E48u : 0x48F6948u;

    Destination? ReadDestination(ulong slot, ulong club)
    {
        Span<byte> b = stackalloc byte[0xD0];
        if (!TryRead(club, b) || Ptr(b) != memory.Module + ClubClass || b[0xB9] > 1) return null;
        int uid = BitConverter.ToInt32(b[12..]);
        ulong begin = Ptr(b, 0x18), end = Ptr(b, 0x20);
        Span<byte> team = stackalloc byte[0x38];
        if (uid <= 0 || !Valid(begin) || end <= begin || end - begin > 64 * 8 || !TryRead(begin, team[..8])) return null;
        ulong senior = Ptr(team);
        if (!TryRead(senior, team) || Ptr(team) != memory.Module + TeamClass ||
            Ptr(team, 0x30) != club || team[0x28] != 0) return null;
        string name = Name(Ptr(b, 0xC8));
        if (name.Length == 0) name = Name(Ptr(b, 0xC0));
        return name.Length == 0 ? null : new(slot, club, senior, uid, name, b[0xB9]);
    }

    public Dictionary<int, Destination> Clubs(CancellationToken token)
    {
        var range = Range(memory.Build == GameBuild.Steam ? 0x58D9880u : 0x545EEB0u);
        var slots = new byte[range.Count * 8];
        Require(range.Start, slots);
        var found = new List<Destination>();
        for (int i = 0; i < range.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            if (ReadDestination(range.Start + (uint)(8 * i), Ptr(slots, 8 * i)) is { } club) found.Add(club);
        }
        return found.GroupBy(c => c.Id).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
    }

    ulong[] ClubTeams(Destination club)
    {
        var teams = ListAt(club.Club + 0x18, 64).Items;
        if (teams.FirstOrDefault() != club.Team || teams.Any(t => Pointer(t + 0x30) != club.Club))
            throw new InvalidOperationException("俱乐部梯队无法核对。");
        return teams;
    }

    // A youth player can play for a different squad from the one holding the contract.
    // Verify the two actual team objects, never infer ownership from age or club name.
    public Destination Employer(Entry entry, bool player, ulong employer, out ulong[] teams)
    {
        ulong playing = entry.Identity.Team;
        if (!Valid(playing) || !Valid(employer) ||
            ReadDestination(0, Pointer(playing + 0x30)) is not { } club ||
            (!player && (playing != club.Team || employer != playing)))
            throw new InvalidOperationException("无法确认所属球队或签约球队。");
        teams = ClubTeams(club);
        if (!teams.Contains(playing) || !teams.Contains(employer) ||
            Pointer(playing) != memory.Module + TeamClass || Pointer(employer) != memory.Module + TeamClass)
            throw new InvalidOperationException("实际梯队和签约球队不属于同一俱乐部，或梯队无法核对。");
        return club;
    }

    public bool Vacant(Destination club, int job)
    {
        if (job is not (16 or 10)) return true;
        Span<byte> current = stackalloc byte[8];
        return TryRead(job == 16 ? club.Team + 0x80 : club.Club + 0x148, current) && Ptr(current) == 0;
    }

    public void PlanTransfer(ListChanges plan, Entry entry, Person p, Destination target, DateOnly today)
    {
        var id = entry.Identity;
        ulong contract = id.Contract;
        bool player = p.Role == Role.Player;
        ulong owner = entry.Address + (player ? 0x288UL : p.Role == Role.Manager ? 0x440UL : 0x100UL);
        var c = new byte[0x5E];
        if (!TryRead(contract, c) || Ptr(c) != memory.Module + ContractClass ||
            Ptr(c, 8) != owner || Ptr(c, 0x10) != Ptr(c, 0x18) || (c[0x57] & 2) != 0 ||
            c[0x26] != (player ? 1 : p.JobCode) || Date(c, 0x44) is not { } signed || signed > today ||
            Date(c, 0x48) is not { } expiry || expiry < today)
            throw new InvalidOperationException("仅支持生效中的常规合同，不支持租借或兼任。");

        ulong employer = Ptr(c, 0x10);
        var source = Employer(entry, player, employer, out var oldTeams);
        if (source.Club == target.Club || source.Gender != target.Gender ||
            Pointer(target.Slot) != target.Club || ReadDestination(target.Slot, target.Club) != target)
            throw new InvalidOperationException("目标一线队不匹配，请重新选择。");
        var newTeams = ClubTeams(target);
        ulong person = entry.Address;
        if (player)
        {
            foreach (ulong team in oldTeams)
            {
                // Captaincy slots refer to the person block, not the player object in the squad.
                // Stage each vacancy with the transfer so a failed move restores both roles.
                if (Pointer(team + 0x88) == owner) plan.Link(team + 0x88, owner, 0);
                if (Pointer(team + 0x90) == owner) plan.Link(team + 0x90, owner, 0);
                var squad = ListAt(team + 0x38);
                if (team == id.Team || squad.Items.Contains(person)) plan.Remove(squad, person);
            }
            if (newTeams.Any(t => ListAt(t + 0x38).Items.Contains(person)))
                throw new InvalidOperationException("新俱乐部名单已有此球员。");
            plan.Append(ListAt(target.Team + 0x38), person);
            plan.Link(person + 0x130, id.Team, target.Team);
            plan.Replace(contract + 0x5D, [c[0x5D]], [255]);
            plan.Replace(contract + 0x57, [c[0x57]], [(byte)(c[0x57] & ~3)]);
            byte[] start = new byte[4];
            Require(person + 0x250, start);
            if (Date(start) is { } date && date <= today) UpdateDate(person + 0x250, start);
        }
        else
        {
            if (!Vacant(target, p.JobCode)) throw new InvalidOperationException("目标球队同一岗位已有任职者。");
            bool moved = false;
            foreach (uint offset in new uint[] { 0x60, 0x78, 0x90 })
            {
                var from = ListAt(source.Club + offset);
                var to = ListAt(target.Club + offset);
                if (to.Items.Contains(person)) throw new InvalidOperationException("新俱乐部已有此职员。");
                if (!from.Items.Contains(person)) continue;
                plan.Remove(from, person);
                plan.Append(to, person);
                moved = true;
            }
            if (p.JobCode is 16 or 10)
            {
                ulong previous = p.JobCode == 16 ? source.Team + 0x80 : source.Club + 0x148;
                ulong next = p.JobCode == 16 ? target.Team + 0x80 : target.Club + 0x148;
                if (Pointer(previous) != person) throw new InvalidOperationException("未能确认主管岗位的原任职记录。");
                plan.Link(previous, person, 0);
                plan.Link(next, 0, person);
                moved = true;
            }
            if (!moved || oldTeams.Any(t => (p.JobCode != 16 || t != source.Team) && Pointer(t + 0x80) == person) ||
                p.JobCode != 10 && Pointer(source.Club + 0x148) == person)
                throw new InvalidOperationException("存在未确认的职务或兼任，请在游戏中处理。");
        }

        plan.Link(contract + 0x10, employer, target.Team);
        plan.Link(contract + 0x18, employer, target.Team);
        foreach (int offset in new[] { 0x44, 0x4C })
            if (Date(c, offset) != null) UpdateDate(contract + (uint)offset, c[offset..(offset + 4)]);

        void UpdateDate(ulong at, byte[] raw)
        {
            int packed = (today.Year << 16) | (BitConverter.ToUInt16(raw) & 0xFE00) | today.DayOfYear;
            plan.Replace(at, raw, BitConverter.GetBytes(packed));
        }
    }
}
