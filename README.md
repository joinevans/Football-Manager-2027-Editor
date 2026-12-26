# Football Manager 2027 Editor

简体中文离线存档编辑器，支持球员、职员与玩家主教练的属性编辑、位置熟练度修改、CA / PA 联动和另存回读。项目由社区独立开发。

[下载最新版](https://github.com/joinevans/Football-Manager-2027-Editor/releases/latest) · [版本更新说明](CHANGELOG.md) · [安装与构建](docs/INSTALL.md) · [操作手册](docs/USAGE.md) · [界面图解](docs/INTERFACE.md)

**运行环境**　Windows x64，下载页面 [.NET 11 Desktop Runtime x64](https://dotnet.microsoft.com/zh-cn/download/dotnet/11.0)。从源代码构建请安装 .NET 11 SDK x64。
也可直接下载[微软 .NET 11.0.1 桌面运行时安装包（Windows x64）](https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/11.0.1/windowsdesktop-runtime-11.0.1-win-x64.exe)。

**v1.1.0** 增加合同、周薪、语言、职员岗位偏好和个性编辑。[查看新版界面](docs/INTERFACE.md#合同岗位偏好与语言)。

![职员岗位筛选与能力编辑](docs/images/analyst.png)

面向 Windows x64 的 C# / .NET 11 WPF 桌面应用。已用阿森纳五联赛和利兹联单联赛生涯的 FM 27.2.1+2536568 存档及其战术调整版测试。本版本只接受 27.2.1 系列及对应的 FMF 结构。

## 使用方法

1. 在 [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases/latest) 的 Assets 下载并运行 `FmEditor.exe`，或按安装指南从源码构建。也可以将 .fm 文件拖到窗口，或将文件路径作为启动参数传入。
2. 选择“球员”“职员”或“我的教练”。能识别执教球队时，球员和职员默认开启“仅看本队”。可按姓名、ID、球队或岗位搜索，ID 取自本份存档。
3. 输入整数后按 Enter 或切换焦点确认。黄色为已修改字段。按 Esc 取消当前输入。CA、PA 取值为 1 至 200，基础属性为 1 至 20，薪资和语言等按各页提示填写。CA 大于 PA 时会阻止另存。
4. “查看变更”列出人物、字段与前后值。“另存新档”需选择未占用的新文件名。另存完成后窗口切换到新档，撤销记录清空。
5. 在 FM27 中载入新文件，核对数值并推进日期测试，保留原档作为回退点。

快捷键包括 Ctrl+O 打开、Ctrl+F 搜索、Ctrl+Z 撤销、Ctrl+Y 重做、Ctrl+Shift+S 另存。

## 扩展编辑

[合同、英镑周薪、适应性、岗位偏好、语言和球员资料](docs/USAGE.md#合同薪资和个人资料)支持撤销、重做和另存回读。新语言追加功能处于实验阶段，请保留原档。存档字段定位参考 [fm-open-scout 格式研究](https://github.com/YanivGabay/fm-open-scout/blob/main/FORMAT.md)，声誉、个性和参考金额的含义部分依赖推断。

## 职员团队与岗位

1. 打开“职员”，在左边第一个菜单选团队，第二个菜单选岗位。右侧三张团队卡片也可切换团队，再次点击当前卡片返回“三大团队”。
2. 切换团队会重置岗位。切换“仅看本队”会保留可用的岗位。菜单和卡片按本队或全档统计，搜索框下方显示进一步筛选后的人数。菜单中的 0 表示未读到匹配的任职记录。
3. 选择职员后，“岗位重点”汇集与岗位相关的常用属性，与“执教”“管理”“评估”“分析与医疗”共用数值。可在“档案”查看全名、出生日期、球队、团队、岗位及能读取的合同日期。档案资料只读，缺失项显示为“—”。年龄按存档日期计算。
4. 选择“全部职员”并关闭“仅看本队”可搜索全档职员，包括没有识别出岗位的人。职员按合同中的球队编号归属，独立编号的预备队及青年队分开统计。

| 团队 | 岗位示例 | 利兹联样本人数 |
| --- | --- | ---: |
| 教练团队 | 主教练、助理教练、门将教练、体能教练、定位球教练、首席表现分析师、表现分析师 | 13 |
| 招募团队 | 足球总监、技术总监、首席球探、球探、招募分析师、外租总监 | 11 |
| 医疗团队 | 首席理疗师、理疗师、首席医生、队医、运动科学团队主管、运动科学顾问 | 8 |

上述人数由存档计算。主教练同时可从“我的教练”打开，两处共享同一条记录。另有管理层 6 人和待确认合同 6 条，单独列出。岗位代码与合同状态根据样本推断，待确认合同依据两个日期标记识别，可能存在误判。尚未验证编制上限。

[团队菜单](docs/images/menu-Department.png) · [岗位菜单](docs/images/menu-Job.png) · [能力联动菜单](docs/images/menu-Mode.png)

## 排序与位置

- 点击列表的 CA 或 PA 可按该列降序排列，再点同一列改为升序。可配合姓名、ID、岗位及本队筛选。
- 球员“位置”页提供 15 个熟练度值，范围为 1 至 20。最高值并列的位置会一起显示。只改位置不会改 CA、PA。

## 能力联动

默认依据原档同位置球员或同岗位职员的属性与 CA 关系估算变化，PA 同幅调整。模型按原档最熟练位置（并列取首位）分组，主教练与管理者使用主教练组。少于 25 条样本时使用同类型全部人物。以各属性与 CA 的正相关程度加权，再用加权均值与 CA 的线性关系估算净变化，按累计差值取整。小幅改动、关联度低或为零的属性可能不改变 CA。

联动结果仅为估算。位置、受伤倾向、肮脏程度和部分行为倾向不计入估算。CA 或 PA 超出 1 至 200 时提示超出量并限制在边界，此时成长空间可能缩小。可切换为仅在必要时提高 PA，或完全手动。模式只影响之后的编辑。属性和本次联动的能力值作为一步撤销。主字段的实际游戏效果以游戏载入为准。

## 读写边界

- 本地解析目录、存档摘要和主数据库，通过姓名索引、人物记录、属性范围及日期识别对象。未能可靠识别的记录可能不会列出。职员页包含非教练职员。
- 常规属性按存档的 1 至 100 原始量表换算，未更改的原始精度保持不变。读写 CA、PA 的主字段，保留未修改的属性和含义未确定的历史值。部分属性名称依赖格式推断，游戏后续可能重算。
- 另存前检查原文件的 SHA-256。只重新压缩主数据库和目录，复用其他数据项。临时文件重开后比对完整数据库与其他压缩项，校验通过才以新文件名提交。没有覆盖写入功能。
- 文件回读和界面测试不能代替游戏载入及推进测试。测试覆盖利兹联及阿森纳两份生涯。

## 构建与回归验证

使用 .NET 11 SDK，在项目根目录运行以下 PowerShell 命令。

```powershell
dotnet build Fm2027.slnx -c Release
dotnet run --project FmEditor -c Release
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o release
```

FmSave 存放读写模块，FmEditor 为 WPF 界面。Verify 使用本地利兹联样本断言指定人物、字段和人数。测试存档不随项目分发。详细参数见[构建及验证说明](docs/INSTALL.md#回归验证)。

职员岗位代码参考 [FM27 职员与合同研究](https://github.com/barak14/fm-editor/blob/main/docs/fm27/memory-layout.md)，并以利兹联样本比对。格式研究参考 [fm-open-scout](https://github.com/YanivGabay/fm-open-scout/blob/main/FORMAT.md) 的球员记录说明及 [FM-24-Match-Harness](https://github.com/PhilipArmstead/FM-24-Match-Harness/blob/main/docs/FIXTURE.md) 的职员属性顺序。压缩使用 [ZstdSharp.Port](https://www.nuget.org/packages/ZstdSharp.Port/0.9.1)。
