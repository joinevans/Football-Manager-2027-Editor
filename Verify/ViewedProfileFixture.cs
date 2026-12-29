using FmLive;
using System.Text;

internal sealed partial class LiveFixture
{
    public ulong ProfileModule { get; private set; }
    ulong profileTabs, profileObject, profileValue, handlers, binding;

    // Synthetic UI layout independent of the reader. UI objects and the
    // roster are separate, including the two identifiers of each person.
    void ProfileTree()
    {
        ProfileModule = 0x180000000;
        ulong Type(uint offset, string name)
        {
            ulong type = Allocate(0xC0);
            regions.Add(ProfileModule + offset, BitConverter.GetBytes(type));
            var bytes = Encoding.ASCII.GetBytes(name + "\0");
            ulong text = Allocate(bytes.Length + 1) + 1;
            bytes.CopyTo(Bytes(text, bytes.Length));
            Ptr(type + 0x10, text);
            return type;
        }

        ulong List(params ulong[] values)
        {
            ulong list = Allocate(32), items = Allocate(32 + 8 * values.Length);
            Ptr(list + 16, items);
            Id(list + 24, (uint)values.Length);
            Ptr(items + 24, (uint)values.Length);
            for (int i = 0; i < values.Length; i++) Ptr(items + 32 + 8u * (uint)i, values[i]);
            return list;
        }

        ulong systems = Type(0x352D208, "GameSubsystems"), statics = Allocate(32);
        Ptr(systems + 0xB8, statics);
        binding = Allocate(0x120);
        Ptr(binding, Type(0x3564828, "BindingSubsystem"));
        Ptr(statics, List(Allocate(32), binding));
        handlers = Allocate(0x50);
        Ptr(binding + 0xD8, handlers);
        ulong entries = Allocate(32 + 2 * 24);
        Ptr(handlers + 24, entries);
        Id(handlers + 32, 2);
        Ptr(entries + 24, 2);
        Id(entries + 32, uint.MaxValue); // freed slot
        ulong handler = Allocate(0xB0);
        Ptr(entries + 32 + 24 + 16, List(Allocate(32), handler));
        Ptr(handler, Type(0x352D530, "GameWorldTabsAndBookmarksLookupDataHandler"));
        profileTabs = Allocate(0x3D8);
        Ptr(profileTabs, Type(0x352D648, "GameWorldTabsAndBookmarksModule"));
        Ptr(profileTabs + 0x128, handler);
        Ptr(profileTabs + 0x328, binding);
        Ptr(handler + 0xA8, profileTabs);

        profileObject = Allocate(40);
        Ptr(profileObject, Type(0x35031A0, "PersonReference"));
        Id(profileObject + 36, 1);
        profileValue = Allocate(32);
        Ptr(profileValue, Type(0x351D770, "ReferenceTypedValue"));
        Id(profileValue + 16, 3);
        Ptr(profileValue + 24, profileObject);
        Ptr(profileTabs + 0x260, profileValue);
    }

    internal void ViewProfile(uint uid)
    {
        if (profileTabs == 0) ProfileTree();
        Id(profileTabs + 0x1F0, uid == 0 ? 0x3BE40F60u : 0xDB19F120u);
        Id(profileTabs + 0x200, uid == 0 ? 0x3BE40F60u : 0xDB19F120u);
        Id(profileTabs + 0x280, uid == 0 ? 3u : 1u);
        Id(profileTabs + 0x370, uid == 0 ? 0x44420003u : 0x44420001u);
        if (uid == 0) return; // briefly stale person UID on a club page
        Id(profileTabs + 0x2C8, uid);
        Id(profileObject + 32, uid + 23);
    }

    static void ProfileCases()
    {
        using var s = Sample(out var m);
        bool NoPerson(ProfileStatusKind status) => s.ViewedProfile() is { Person: null } result && result.Status == status;
        Check(NoPerson(ProfileStatusKind.Unavailable), "missing UI module leaves the roster usable");
        foreach (uint uid in new uint[] { 10001, 10003, 20002, 20001 })
        {
            m.ViewProfile(uid);
            Check(s.ViewedProfile().Person?.Id == uid, "memory profile UID " + uid);
        }
        m.ViewProfile(0);
        Check(NoPerson(ProfileStatusKind.NoProfile), "club page rejects stale person UID");
        m.ViewProfile(99999);
        Check(s.ViewedProfile() is { Status: ProfileStatusKind.Unmatched, Person: null, MissingUid: 99999 },
            "unlisted profile exposes only its UID");
        m.ViewProfile(10001);
        m.Id(m.profileTabs + 0x1F0, 0x3BE40F60);
        Check(NoPerson(ProfileStatusKind.NoProfile), "panel transition rejects the previous tab's UID");
        m.ViewProfile(10001);
        m.Id(m.profileTabs + 0x2C8, 10002);
        Check(NoPerson(ProfileStatusKind.Unmatched), "mixed tab UID and record index");
        m.ViewProfile(10002);
        m.Id(m.profileTabs + 0x370, 0x44420003);
        Check(NoPerson(ProfileStatusKind.NoProfile), "non-person reference");
        m.ViewProfile(10002);
        m.Id(m.profileValue + 16, 2);
        Check(NoPerson(ProfileStatusKind.NoProfile), "released typed value");
        m.Id(m.profileValue + 16, 3);
        m.Ptr(m.profileTabs + 0x328, 0);
        Check(NoPerson(ProfileStatusKind.Unavailable), "disconnected UI module");
        m.Ptr(m.profileTabs + 0x328, m.binding);
        m.Id(m.handlers + 32, 4000);
        Check(NoPerson(ProfileStatusKind.Unavailable), "malformed handler count");
        m.Id(m.handlers + 32, 2);
        var before = s.ViewedProfile().Person;
        m.Advance(202);
        Reject(() => s.ViewedProfile());
        Check(!Reload(s) && Reload(s) && before != null && s.ViewedProfile().Person is { Id: 10002 } after &&
            after != before, "reloaded profile uses fresh person identities");
        m.Id(m.player + 0x290, 777);
        m.ViewProfile(10001);
        Reject(() => s.ViewedProfile());
        Check(s.NeedsRefresh && m.writes.Count == 0 && s.History.Count == 0, "stale index rejected without writes");

        using var other = new LiveFixture(GameBuild.GamePass);
        using var otherSession = LiveSession.Load(other, default);
        other.ViewProfile(10001);
        Check(otherSession.ViewedProfile().Status == ProfileStatusKind.Unavailable && otherSession.CanEdit,
            "unsupported UI does not use Steam offsets or disable ordinary editing");
        using var duplicate = new LiveFixture(GameBuild.Steam);
        duplicate.Id(duplicate.coach + 0x44C, 10001);
        using var duplicated = LiveSession.Load(duplicate, default);
        duplicate.ViewProfile(10001);
        Check(duplicated.ViewedProfile().Status == ProfileStatusKind.Unmatched, "cross-role duplicate UID not selected");
    }
}
