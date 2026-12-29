using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace FmLive;

public sealed record GameInstance(int Id, DateTime Started, string Version)
{
    public static IReadOnlyList<GameInstance> Find() => WindowsGame.FindInstances();
    public override string ToString() => $"FM {Version}　PID {Id}　启动于 {Started:MM-dd HH:mm:ss}";
}

internal sealed class WindowsGame : IGameMemory
{
    const uint QueryLimited = 0x1000, Synchronize = 0x100000, ReadVm = 0x10;
    const uint Query = 0x400, WriteVm = 0x20, OperateVm = 0x8;
    readonly SafeProcessHandle reader;
    readonly int pid;
    public int? ProcessId => pid;
    public ulong Module { get; }
    public ulong ProfileModule { get; }
    public GameBuild Build { get; }
    public bool IsAlive => !reader.IsClosed && WaitForSingleObject(reader, 0) == 0x102; // WAIT_TIMEOUT

    static SafeProcessHandle Open(int id, uint access)
    {
        var handle = OpenProcess(access, false, id);
        if (!handle.IsInvalid) return handle;
        int error = Marshal.GetLastWin32Error();
        handle.Dispose();
        throw new Win32Exception(error, error == 5
            ? "访问 FM 被拒绝。请使用同一 Windows 账户和相同权限运行游戏与编辑器。"
            : $"无法访问 FM（Windows 错误 {error}），请检查游戏是否仍在运行。");
    }

    static bool SameUser(SafeProcessHandle handle)
    {
        if (!OpenProcessToken(handle, 8, out var token)) throw new Win32Exception(Marshal.GetLastWin32Error());
        using (token)
        using (var owner = new WindowsIdentity(token.DangerousGetHandle()))
        using (var current = WindowsIdentity.GetCurrent(TokenAccessLevels.Query))
            return owner.User is { } sid && current.User is { } currentSid && sid.Equals(currentSid);
    }

    static ProcessModule? Plugin(Process process) => process.Modules.Cast<ProcessModule>()
        .FirstOrDefault(m => string.Equals(m.ModuleName, "game_plugin.dll", StringComparison.OrdinalIgnoreCase));

    internal static IReadOnlyList<GameInstance> FindInstances()
    {
        using var current = Process.GetCurrentProcess();
        var games = new List<GameInstance>();
        Win32Exception? denied = null;
        foreach (var process in Process.GetProcessesByName("fm"))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId != current.SessionId) continue;
                    using var handle = Open(process.Id, QueryLimited);
                    if (!SameUser(handle)) continue;
                    using var module = Plugin(process);
                    games.Add(new(process.Id, process.StartTime, module?.FileVersionInfo.ProductVersion ?? "版本待识别"));
                }
                catch (InvalidOperationException) { } // Process exited during enumeration.
                catch (Win32Exception ex) when (ex.NativeErrorCode is 87 or 299) { }
                catch (Win32Exception ex) { denied = ex; }
            }
        }
        if (games.Count == 0 && denied != null) throw denied;
        return games.OrderByDescending(g => g.Started).ToArray();
    }

    internal WindowsGame(GameInstance game)
    {
        if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException("在线模式需要 Windows x64 版本。");
        using var current = Process.GetCurrentProcess();
        using var process = Process.GetProcessById(game.Id);
        if (process.SessionId != current.SessionId || !process.ProcessName.Equals("fm", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("目标不是当前会话中的 FM，请重新选择。");
        pid = game.Id;
        reader = Open(pid, QueryLimited | ReadVm | Synchronize);
        try
        {
            if (!SameUser(reader)) throw new UnauthorizedAccessException("只能连接当前 Windows 账户启动的游戏。");
            if (!GetProcessTimes(reader, out var started, out _, out _, out _) || DateTime.FromFileTime(started) != game.Started)
                throw new InvalidOperationException("游戏已重新启动，请重新连接。");
            using var exe = process.MainModule;
            if (!string.Equals(exe?.ModuleName, "fm.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("无法确认 FM 主程序。");
            using var module = Plugin(process) ?? throw new InvalidOperationException("未找到 game_plugin.dll，请等待 FM27 完成加载。");
            Module = (ulong)module.BaseAddress;
            Build = Identify(module.ModuleMemorySize, game.Version);
            // The Unity UI has its own build. An unknown UI must not affect
            // ordinary roster access or inherit another release's offsets.
            using var ui = process.Modules.Cast<ProcessModule>().FirstOrDefault(m =>
                string.Equals(m.ModuleName, "GameAssembly.dll", StringComparison.OrdinalIgnoreCase));
            if (Build == GameBuild.Steam && ui is { ModuleMemorySize: 0x3DC6000 } &&
                ImageTimestamp((ulong)ui.BaseAddress, ui.ModuleMemorySize) == 0x6B1BD409)
                ProfileModule = (ulong)ui.BaseAddress;
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    // Check the loaded image, not the file on disk, which may have just been updated.
    uint? ImageTimestamp(ulong image, int size)
    {
        Span<byte> header = stackalloc byte[84];
        if (size < header.Length || !Read(image, header) || !header.StartsWith("MZ"u8)) return null;
        int pe = BinaryPrimitives.ReadInt32LittleEndian(header[60..]);
        if (pe < 64 || pe > size - header.Length || !Read(image + (uint)pe, header) ||
            !header.StartsWith("PE\0\0"u8) || BinaryPrimitives.ReadUInt16LittleEndian(header[4..]) != 0x8664 ||
            BinaryPrimitives.ReadUInt16LittleEndian(header[24..]) != 0x20B ||
            BinaryPrimitives.ReadInt32LittleEndian(header[80..]) != size) return null;
        return BinaryPrimitives.ReadUInt32LittleEndian(header[8..]);
    }

    GameBuild Identify(int size, string version)
    {
        uint timestamp = ImageTimestamp(Module, size) ??
            throw new InvalidDataException("FM27 模块格式或大小不符，无法连接。");
        return (timestamp, size) switch
        {
            (0x6B1BD38E, 0x188FF000) => GameBuild.Steam,
            (0x6B1BD113, 0x178F4000) => GameBuild.GamePass,
            _ => throw new NotSupportedException($"暂不支持此游戏构建（{version}，{timestamp:X8} / {size:X8}）。仅支持已核对的 FM27 27.2.1 Steam 和 Game Pass 构建。")
        };
    }

    public unsafe bool Read(ulong address, Span<byte> buffer)
    {
        if (reader.IsClosed || address < 0x10000 || address > (ulong)long.MaxValue - (ulong)buffer.Length) return false;
        fixed (byte* target = buffer)
            return ReadProcessMemory(reader, address, target, (nuint)buffer.Length, out var count) && count == (nuint)buffer.Length;
    }

    // Normal fields and validated, bounded list updates. Never change page permissions.
    public unsafe void Write(ulong address, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 1 or > 4096 || (bytes.Length is not (1 or 2 or 4) && bytes.Length % 8 != 0) ||
            address < 0x10000 || address > (ulong)long.MaxValue - 4096)
            throw new ArgumentException("数据长度或地址无效。");
        if (!IsAlive) throw new InvalidOperationException("FM 已退出，请重新连接。");
        using var writer = Open(pid, Query | OperateVm | WriteVm);
        if (!CompareObjectHandles(reader, writer)) throw new InvalidOperationException("游戏进程已更换，请重新连接。");
        // Require an ordinary, committed private data page. Never change page permissions.
        nuint size = (nuint)sizeof(MemoryInfo);
        if (VirtualQueryEx(writer, address, out var page, size) != size ||
            page.State != 0x1000 || page.Type != 0x20000 || page.Protect != 4 ||
            address < page.Base || address + (ulong)bytes.Length > page.Base + page.Size)
            throw new InvalidOperationException("字段不在可写的游戏数据区，请刷新或重新连接。");
        fixed (byte* source = bytes)
            if (!WriteProcessMemory(writer, address, source, (nuint)bytes.Length, out var count) || count != (nuint)bytes.Length)
                throw new IOException($"写入结果未确认（Windows 错误 {Marshal.GetLastWin32Error()}），请重新读取核对。");
    }

    // Data only. A published roster or language record may outlive this connection.
    // Use one private page per bounded block and never reclaim a page used by the game.
    public ulong CreateListData(ReadOnlySpan<byte> bytes)
    {
        if (!IsAlive || bytes.Length is < 8 or > 4096 || bytes.Length % 8 != 0)
            throw new InvalidOperationException("不能创建此列表记录。");
        using var writer = Open(pid, Query | OperateVm | WriteVm);
        if (!CompareObjectHandles(reader, writer)) throw new InvalidOperationException("游戏进程已更换。");
        ulong address = VirtualAllocEx(writer, 0, 4096, 0x3000, 0x04);
        if (address == 0) throw new IOException("无法为游戏列表分配数据页。");
        Write(address, bytes);
        var check = new byte[bytes.Length];
        if (!Read(address, check) || !bytes.SequenceEqual(check)) throw new IOException("新列表记录回读失败。");
        return address;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern ulong VirtualAllocEx(SafeProcessHandle process, ulong address, nuint size, uint type, uint protect);

    public void Dispose() => reader.Dispose();

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryInfo
    {
        public ulong Base, AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public ulong Size;
        public uint State, Protect, Type;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
    [DllImport("kernel32.dll")]
    static extern bool GetProcessTimes(SafeProcessHandle process, out long start, out long exit, out long kernel, out long user);
    [DllImport("kernel32.dll")]
    static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
    [DllImport("kernelbase.dll")]
    static extern bool CompareObjectHandles(SafeProcessHandle first, SafeProcessHandle second);
    [DllImport("kernel32.dll")]
    static extern nuint VirtualQueryEx(SafeProcessHandle process, ulong address, out MemoryInfo info, nuint length);
    [DllImport("kernel32.dll")]
    static extern unsafe bool ReadProcessMemory(SafeProcessHandle process, ulong address, byte* buffer, nuint length, out nuint read);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern unsafe bool WriteProcessMemory(SafeProcessHandle process, ulong address, byte* buffer, nuint length, out nuint written);
}
