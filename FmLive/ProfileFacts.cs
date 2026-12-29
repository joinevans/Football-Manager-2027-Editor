using FmSave;

namespace FmLive;

// These values never enter the editable field map, history or roster cache.
public enum SquadRole { Member, Captain, ViceCaptain }
public sealed record ContractFacts(byte? PlayingTime, bool TransferListed, bool LoanListed);
public sealed record SquadFacts(bool PlayingFirstTeam, SquadRole? Role, bool? ContractFirstTeam = null,
    int? ShirtNumber = null, ContractFacts? Contract = null);
public sealed record ProfileFacts(PersonNames Names, string Nationality, string Birthplace,
    (int Caps, int Goals)? Senior, (int Caps, int Goals)? Under21, int? Licence, SquadFacts? Squad,
    (byte InPossession, byte OutOfPossession)? Formations);

internal sealed partial class GameReader
{
    // FM27 person layout, including the shifted player-coach and human manager blocks.
    // https://github.com/barak14/fm-editor/blob/main/docs/fm27/memory-layout.md
    public ProfileFacts ReadProfileFacts(Person p, Entry entry, DateOnly today)
    {
        bool player = p.Role == Role.Player;
        ulong person = entry.Address + (p.Role switch
        {
            Role.Player => entry.Dual ? 0x380UL : 0x288UL,
            Role.Manager => 0x440UL,
            _ => 0x100UL
        });
        string Place(uint offset)
        {
            Span<byte> pointer = stackalloc byte[8];
            if (!TryRead(person + offset, pointer) || !Valid(Ptr(pointer)) ||
                !TryRead(Ptr(pointer) + 0x18, pointer)) return "";
            return Name(Ptr(pointer));
        }

        Span<byte> b = stackalloc byte[4];
        (int Caps, int Goals)? senior = null, under21 = null;
        if (TryRead(person + 0x134, b))
        {
            int caps = BitConverter.ToUInt16(b), goals = BitConverter.ToUInt16(b[2..]);
            if (caps != ushort.MaxValue && goals != ushort.MaxValue) senior = (caps, goals);
        }
        if (player && TryRead(person + 0x138, b[..2]) && b[0] != byte.MaxValue && b[1] != byte.MaxValue)
            under21 = (b[0], b[1]);
        int? licence = !player && TryRead(person + 0x13C, b[..1]) && b[0] <= 8 ? b[0] : null;
        (byte, byte)? formations = null;
        Span<byte> styles = stackalloc byte[8];
        if (!player && p.Department is StaffDirectory.Coaching or StaffDirectory.Other &&
            TryRead(entry.Address + 0xDF, styles) && styles[0] != byte.MaxValue && styles[4] != byte.MaxValue &&
            (styles[0] != 0 || styles[4] != 0))
            formations = (styles[0], styles[4]);
        SquadFacts? squad = player ? ReadSquadFacts(entry, person, today) : null;
        return new(AddNames(entry.Identity), Place(0x68), Place(0x80), senior, under21, licence, squad, formations);
    }

    SquadFacts? ReadSquadFacts(Entry entry, ulong person, DateOnly today)
    {
        ulong playing = entry.Identity.Team, contract = entry.Identity.Contract;
        try
        {
            // A player without a contract may still belong to a verified playing squad.
            var club = Employer(entry, true, playing, out var teams);
            if (!ListAt(playing + 0x38).Items.Contains(entry.Address)) return null;
            Span<byte> b = stackalloc byte[16];
            SquadRole? role = null;
            if (TryRead(playing + 0x88, b))
            {
                ulong captain = Ptr(b), vice = Ptr(b, 8);
                if ((captain == 0 || Valid(captain)) && (vice == 0 || Valid(vice)) && (captain == 0 || captain != vice))
                    role = captain == person ? SquadRole.Captain : vice == person ? SquadRole.ViceCaptain : SquadRole.Member;
            }
            var squad = new SquadFacts(playing == club.Team, role);
            if (!TryRead(contract, b[..8]) || Ptr(b) != memory.Module + ContractClass) return squad;
            var fields = new Dictionary<Field, Detail>();
            ReadContract(fields, entry, person, true, today, out var agreement);
            var expiry = fields.Values.FirstOrDefault(d => d.EmployerTeam != 0);
            if (expiry.EmployerTeam == 0 || !teams.Contains(expiry.EmployerTeam)) return squad;
            if (expiry.Locked != null) return squad with { Contract = agreement };
            int? shirt = TryRead(contract + 0x5D, b[..1]) && b[0] != byte.MaxValue ? b[0] : null;
            return squad with { ContractFirstTeam = expiry.EmployerTeam == club.Team, ShirtNumber = shirt, Contract = agreement };
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException)
        {
            return null;
        }
    }
}

public sealed partial class LiveSession
{
    public ProfileFacts? GetProfileFacts(Person p)
    {
        if (!entries.ContainsKey(p)) return null;
        try
        {
            CheckSession();
            var entry = CheckedEntry(p);
            // Keep names read for display separate from the session's rename dictionaries.
            var facts = new GameReader(memory).ReadProfileFacts(p, entry, world.Date);
            CheckSession();
            CheckedEntry(p);
            return facts;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException)
        {
            return null;
        }
    }
}
