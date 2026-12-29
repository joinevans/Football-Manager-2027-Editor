using FmSave;

namespace FmLive;

public enum ProfileStatusKind { Unavailable, NoProfile, Unmatched, Found }

public readonly record struct ViewedProfileResult(ProfileStatusKind Status, Person? Person = null, uint? MissingUid = null);

internal sealed partial class GameReader
{
    // FM27 Steam 27.2.1+2536568. These type slots are relative to the verified
    // Unity GameAssembly, not game_plugin. Never retain a managed object address.
    ulong UiPointer(ulong address)
    {
        Span<byte> bytes = stackalloc byte[8];
        if (!TryRead(address, bytes)) return 0;
        ulong p = Ptr(bytes);
        return Valid(p) && p % 8 == 0 ? p : 0;
    }

    ulong UiClass(uint slot, ReadOnlySpan<byte> expected)
    {
        ulong type = UiPointer(memory.ProfileModule + slot);
        Span<byte> address = stackalloc byte[8];
        if (type == 0 || !TryRead(type + 0x10, address)) return 0;
        Span<byte> name = stackalloc byte[expected.Length + 1];
        return TryRead(Ptr(address), name) && name[^1] == 0 && name[..^1].SequenceEqual(expected) ? type : 0;
    }

    // Managed List<T> and Dictionary<K,V> store the array and count at
    // different offsets. Bound both the live count and the array length.
    bool UiItems(ulong container, uint offset, int stride, Span<byte> buffer, out int count)
    {
        count = 0;
        Span<byte> header = stackalloc byte[12];
        if (!Valid(container) || !TryRead(container + offset, header)) return false;
        ulong array = Ptr(header);
        count = BitConverter.ToInt32(header[8..]);
        if (count < 0 || count > buffer.Length / stride || !Valid(array) || array % 8 != 0 ||
            !TryRead(array + 0x18, header[..8]) || Ptr(header) < (uint)count || Ptr(header) > 4096) return false;
        return count == 0 || TryRead(array + 0x20, buffer[..(count * stride)]);
    }

    bool FindUiObject(ulong list, ulong type, ref ulong match)
    {
        Span<byte> items = stackalloc byte[128 * 8];
        if (!UiItems(list, 0x10, 8, items, out int count)) return false;
        for (int i = 0; i < count; i++)
        {
            ulong item = Ptr(items, i * 8);
            if (UiPointer(item) != type) continue;
            if (match != 0 && match != item) return false;
            match = item;
        }
        return true;
    }

    ulong ProfileTabs()
    {
        ulong systems = UiClass(0x352D208, "GameSubsystems"u8);
        ulong bindingsType = UiClass(0x3564828, "BindingSubsystem"u8);
        ulong handlerType = UiClass(0x352D530, "GameWorldTabsAndBookmarksLookupDataHandler"u8);
        ulong tabsType = UiClass(0x352D648, "GameWorldTabsAndBookmarksModule"u8);
        if (systems == 0 || bindingsType == 0 || handlerType == 0 || tabsType == 0) return 0;

        // GameSubsystems.s_subsystems -> BindingSubsystem.m_handlers.
        ulong bindings = 0, handler = 0;
        if (!FindUiObject(UiPointer(UiPointer(systems + 0xB8)), bindingsType, ref bindings) || bindings == 0) return 0;
        ulong dictionary = UiPointer(bindings + 0xD8);
        const int stride = 24;
        Span<byte> entries = stackalloc byte[256 * stride];
        if (!UiItems(dictionary, 0x18, stride, entries, out int count)) return 0;
        for (int i = 0; i < count; i++)
        {
            var entry = entries.Slice(i * stride, stride);
            if (BitConverter.ToInt32(entry) < 0) continue; // free dictionary slot
            if (!FindUiObject(Ptr(entry, 16), handlerType, ref handler)) return 0;
        }
        if (handler == 0) return 0;
        ulong tabs = UiPointer(handler + 0xA8);
        return UiPointer(tabs) == tabsType && UiPointer(tabs + 0x128) == handler &&
            UiPointer(tabs + 0x328) == bindings ? tabs : 0;
    }

    internal ProfileStatusKind ReadViewedProfile(out uint uid, out uint index)
    {
        uid = index = 0;
        if (memory.Build != GameBuild.Steam || !Valid(memory.ProfileModule)) return ProfileStatusKind.Unavailable;
        ulong tabs = ProfileTabs();
        if (tabs == 0) return ProfileStatusKind.Unavailable;

        // Snapshot the open panel, current viewed entity, selected tab UID
        // and reference type together. The UID alone can outlive a profile.
        Span<byte> snapshot = stackalloc byte[0x184];
        if (!TryRead(tabs + 0x1F0, snapshot)) return ProfileStatusKind.Unavailable;
        uint secondaryTab = BitConverter.ToUInt32(snapshot);
        var page = snapshot[0x10..];
        uint panel = BitConverter.ToUInt32(page);
        ulong value = Ptr(page, 0x60);
        uint kind = BitConverter.ToUInt32(page[0x80..]);
        uid = BitConverter.ToUInt32(page[0xC8..]);
        uint reference = BitConverter.ToUInt32(page[0x170..]);
        if (panel is 0 or uint.MaxValue || secondaryTab != panel ||
            kind != 1 || reference != 0x44420001 || uid is 0 or uint.MaxValue)
            return ProfileStatusKind.NoProfile;

        ulong typedValue = UiClass(0x351D770, "ReferenceTypedValue"u8);
        ulong person = UiClass(0x35031A0, "PersonReference"u8);
        if (typedValue == 0 || person == 0) return ProfileStatusKind.Unavailable;
        Span<byte> data = stackalloc byte[0x28];
        if (!TryRead(value, data[..0x20]) || Ptr(data) != typedValue || (data[0x10] & 1) == 0 ||
            !TryRead(Ptr(data, 0x18), data) || Ptr(data) != person || BitConverter.ToUInt32(data[0x24..]) != 1)
            return ProfileStatusKind.NoProfile;
        index = BitConverter.ToUInt32(data[0x20..]); // DatabaseRecordReference.m_index, not the UID
        return ProfileStatusKind.Found;
    }
}

public sealed partial class LiveSession
{
    // A navigation event is not a roster revision. Validate against this
    // session's current identities without changing the selected person.
    public ViewedProfileResult ViewedProfile()
    {
        CheckSession();
        var status = reader.ReadViewedProfile(out uint uid, out uint index);
        if (status != ProfileStatusKind.Found) return new(status);
        Person? target = null;
        foreach (var p in People)
        {
            if (p.Id != uid) continue;
            if (target != null) return new(ProfileStatusKind.Unmatched);
            target = p;
        }
        if (target == null) return new(ProfileStatusKind.Unmatched, MissingUid: uid);
        if (entries[target].Ambiguous || CheckedEntry(target).Identity.Index != index)
            return new(ProfileStatusKind.Unmatched);
        return new(ProfileStatusKind.Found, target);
    }
}
