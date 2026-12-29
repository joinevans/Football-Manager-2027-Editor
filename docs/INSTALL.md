# 安装与构建

[返回首页](../README.md) · [使用手册](USAGE.md) · [界面说明](INTERFACE.md)

## 先选择安装包

| 目的 | 需要安装 | 本项目验证版本 |
| --- | --- | --- |
| 已有 FmEditor.exe，直接运行 | Windows x64 的 .NET Desktop Runtime 11.0.x | 11.0.1 |
| 从 GitHub 源码生成程序或二次开发 | Windows x64 的 .NET SDK 11.0.x | 11.0.101 |

WPF 界面的目标框架为 `net11.0-windows`。当前发布命令生成依赖系统运行时的单文件应用。即使目录中只有一个 EXE，仍需要桌面运行时。仅安装 ASP.NET Core Runtime、基础 .NET Runtime、.NET Framework 4.8 或 .NET 10 都不能满足这项依赖。

1. 在 Windows 设置的“系统 → 系统信息”确认是 x64 设备。
2. 打开[微软 .NET 11 下载页](https://dotnet.microsoft.com/zh-cn/download/dotnet/11.0)。运行程序选 **.NET Desktop Runtime → Windows → x64**。编译源码选 **SDK → Windows → x64**。推荐同一主版本的最新稳定补丁。
3. 运行安装程序，完成后重新打开 PowerShell。在安装了 SDK 的电脑上，也可以直接检查以下结果。

```powershell
dotnet --list-runtimes
dotnet --list-sdks
```

第一条命令的输出应同时包含 `Microsoft.WindowsDesktop.App 11.0.x` 和 `Microsoft.NETCore.App 11.0.x`。第二条只用于检查编译环境，应有 11.0 开头的 SDK。安装步骤也可参见[微软 Windows 安装指南](https://learn.microsoft.com/zh-cn/dotnet/core/install/windows)。

## 已有可执行文件

在 [GitHub Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases) 核对版本与附件。v1.3.0 使用 Windows x64 精简版 `FmEditor.exe`。从预览版升级时先在游戏中保存需要保留的在线修改，退出旧编辑器，避免两个实例同时占用 F8。

将程序放在有读取权限的本地目录，双击 FmEditor.exe。首次使用先复制一份本地单人生涯存档。应用不需要游戏安装目录，也不会自动下载存档。打开方式见[操作手册](USAGE.md)。

## 从源码生成 EXE

在 GitHub 项目首页选择 **Code → Download ZIP**，解压到可写目录。也可用 Git 克隆。打开包含 `Fm2027.slnx` 的目录，在此处启动 PowerShell。

```powershell
dotnet --version
dotnet restore .\Fm2027.slnx
dotnet build .\Fm2027.slnx -c Release --no-restore
dotnet publish .\FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o .\release
.\release\FmEditor.exe
```

首次还原需要访问 NuGet，存档压缩依赖 ZstdSharp.Port 0.9.1。程序发布后可以离线编辑。源代码 ZIP 不含生成的 EXE。调试时可运行 `dotnet run --project FmEditor -c Release`。再次发布前请保存修改并关闭旧程序，避免文件被占用。

| 目录 | 内容 |
| --- | --- |
| FmEditor | WPF 启动窗口、主题、筛选菜单和编辑操作 |
| FmSave | 存档解析、人物索引、联动估算及另存校验 |
| FmLive | Windows 游戏连接、名单与当前人物 UID 读取、在线修改和撤销 |
| Verify | 针对开发样本的回归验证和界面渲染 |
| docs | 用户文档与示例截图 |

## 回归验证

在根目录完成 Release 构建后运行 `dotnet run --project Verify -c Release --no-build -- --live`，即可使用模拟数据检查在线功能和 WPF 界面。需要生成界面示例时，在命令末尾追加 `artifacts/ui`。测试不连接真实游戏。

测试 F8 和自动跟随时，先关闭占用 F8 的编辑器实例，运行 `dotnet run --project Verify -c Release --no-build -- --profile`，让模拟游戏窗口保持前台直至自动关闭。测试窗口显示的编号与模拟游戏中的 UID 不同，定位结果应以 UID 为准。

多联赛测试需使用匹配的阿森纳五联赛基线档，执行 `dotnet run -c Release --project Verify -- "C:\Samples\Arsenal.fm" --arsenal`。测试会打开编辑器视图，在临时副本上验证修改与回读，并检查原档哈希。


离线基础测试依赖特定的利兹联样本和人物基线。普通玩家无需执行此步骤。仓库不提供个人存档，其他生涯触发样本断言不代表构建失败。持有匹配样本的维护者可运行以下命令，替换示例路径。

```powershell
New-Item -ItemType Directory -Force .\artifacts
dotnet run -c Release --project Verify -- "C:\Samples\baseline.fm" ".\artifacts" "C:\Samples\tactics20.fm" --docs
```

参数依次为基线档、已存在的截图目录、仅将主教练战术改至 20 的对照档。只传基线档可跳过截图和对照档。末尾可选的 `--docs` 隐藏本机存档列表，替换标题栏文件名，并跳过主教练截图。公开图片前仍需人工复核。验证程序会检查原档哈希、临时另存及回读、字段边界、筛选联动和撤销重做。游戏载入还需单独验证。

## 安装问题排查

| 现象 | 处理 |
| --- | --- |
| 找不到 dotnet | 重开终端并执行 `where.exe dotnet`，确认 x64 安装路径生效 |
| 启动要求安装 Microsoft.WindowsDesktop.App | 确认是 Desktop Runtime 11 x64，并重新执行运行时检查 |
| NETSDK1045 或无法识别 slnx | 在项目根目录检查 `dotnet --version`，确认选中了 .NET 11 SDK |
| NU1301 或还原超时 | 检查网络与 NuGet 源，恢复后重新执行 restore |
| 另存或读档报错 | 参阅[读写排查](USAGE.md#读写排查) |
