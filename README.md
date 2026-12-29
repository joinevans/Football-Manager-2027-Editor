# Football Manager 2027 Editor

[简体中文](#简体中文) · [English](#english) · [Français](#français) · [Deutsch](#deutsch) · [日本語](#日本語) · [한국어](#한국어) · [Italiano](#italiano) · [Español](#español)

## 简体中文

**v1.3.0** · Windows x64 · .NET 11 Desktop Runtime · [查看字段说明](docs/FIELDS.md)

在 Steam Windows 27314995 中打开人物页，按 F8 定位，或开启「自动跟随」。程序读取当前人物 UID，不使用截图和 OCR。Game Pass 可用名单搜索。 在线可单独调整比赛锐度、体力、疲劳和士气，查看伤病和扩展档案。职员新增 24 项执教倾向，在线、离线均支持。

[Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases) · [更新记录](CHANGELOG.md#简体中文) · [实机验证指南](docs/LIVE-TEST.md) · [设计与验收方案](docs/LIVE-EDITOR.md)

点击顶栏地球图标即可切换简体中文、英语、法语、德语、日语、韩语、意大利语或西班牙语，默认简体中文。选择保存在本机 %LOCALAPPDATA%\FmEditor\language.txt。切换界面语言不改变游戏中的姓名、球队名称、人物掌握的语言或货币设置。部分底层诊断会附带中文原文。

在线和离线均支持[按多个位置、年龄、CA 和 PA 筛选球员](docs/USAGE.md#球员筛选与货币设置)。周薪和参考金额可跟随本机游戏货币偏好或手动切换。

「综合属性」并排显示位置熟练度、技术、精神、身体共 51 项。职员可在「职员能力」对照执教、管理、评估、分析与医疗。大窗口显示四栏，窄窗口自动换行。见[界面与字段范围](docs/LIVE-TEST.md#人物页面)。

在线模式按人物读取个性、身高、声誉、参考金额、岗位偏好、合同到期、周薪和已记录的语言。连接指定的 Steam 或 Game Pass FM 27.2.1 构建后，暂停游戏即可点击数值直接编辑。正常跨天自动同步。可从「档案」改姓名、出生日期和合同。**在线改名、转会和新增语言为实验功能，尚未通过游戏实测，可能导致游戏崩溃或存档异常，请先备份并只用单人副本。**在线操作由游戏负责保存，离线操作另存为新文件。两种模式均支持能力联动。

### 在线编辑

- **竞技状态**　在球员页点带铅笔的数值单独修改。查阅伤病名称、受伤日期和预计恢复日。批量操作请使用「恢复状态」。
- **职员和我的教练**　「执教倾向」按进攻、防守、临场与训练、经营与管理分组。修改不联动 CA 和 PA。展开页面底部可查看待核实的只读评分。
- **能力估算**　球员可重新估算 CA，在线编辑球员和职员的基础属性时可预览 CA / PA 联动，整组撤销。 估算依据当前名单，结果可能与游戏不同。

- **直接改名（实验）**　在「档案 → 全名」输入名字、姓氏、常用名或全名。列表优先显示常用名，档案全名单独保存。每项最多 80 个 UTF-8 字节，一次提交可整体撤销。新姓名会占用姓名表空间，撤销后仍保留新增记录。请先备份并暂停游戏，用副本另存、重载核对。
- **青训与预备队**　「仅看本队」包括同一俱乐部的梯队。实际梯队与签约队属于同一俱乐部且合同有效时，可在「档案 → 所属球队」选择目标俱乐部的一线队。缺少合同或无法核对归属时会显示原因。
- **名单统计**　「当前显示」受搜索和筛选影响。「已扫描」统计生涯提供的名单槽位，「已识别」统计通过校验的记录。悬停统计行或打开「修改记录」可查看跳过原因。没有 7,000 人上限。

**离线编辑**　支持球员、职员与玩家主教练的属性编辑、位置熟练度修改、CA / PA 联动和另存回读。项目由社区独立开发。

[已发布安装包](https://github.com/joinevans/Football-Manager-2027-Editor/releases/latest) · [版本更新说明](CHANGELOG.md) · [安装与构建](docs/INSTALL.md) · [操作手册](docs/USAGE.md) · [界面图解](docs/INTERFACE.md)

**运行环境**　Windows x64，下载页面 [.NET 11 Desktop Runtime x64](https://dotnet.microsoft.com/zh-cn/download/dotnet/11.0)。从源代码构建请安装 .NET 11 SDK x64。
也可直接下载[微软 .NET 11.0.1 桌面运行时安装包（Windows x64）](https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/11.0.1/windowsdesktop-runtime-11.0.1-win-x64.exe)。

[查看合同、岗位偏好和语言界面](docs/INTERFACE.md#合同岗位偏好与语言)。

![球员综合属性](docs/images/preview-core.png)

面向 Windows x64 的 C# / .NET 11 WPF 桌面应用。已用阿森纳五联赛和利兹联单联赛生涯的 FM 27.2.1+2536568 存档及其战术调整版测试。本版本只接受 27.2.1 系列及对应的 FMF 结构。

## 使用方法

1. 在 [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases) 核对版本，下载对应附件中的 `FmEditor.exe`。如附件尚未更新，可按[安装指南](docs/INSTALL.md#从源码生成-exe)从源码构建 v1.3.0。启动后可将 .fm 文件拖到窗口，或将文件路径作为启动参数传入。
2. 选择“球员”“职员”或“我的教练”。能识别执教球队时，球员和职员默认开启“仅看本队”。可按姓名、ID、球队或岗位搜索，ID 取自本份存档。
3. 输入整数后按 Enter 或切换焦点确认。黄色为已修改字段。按 Esc 取消当前输入。CA、PA 取值为 1 至 200，基础属性为 1 至 20，薪资和语言等按各页提示填写。CA 大于 PA 时会阻止另存。
4. “查看变更”列出人物、字段与前后值。“另存新档”需选择未占用的新文件名。另存完成后窗口切换到新档，撤销记录清空。
5. 在 FM27 中载入新文件，核对数值并推进日期测试，保留原档作为回退点。

快捷键包括 Ctrl+O 打开、Ctrl+F 搜索、Ctrl+Z 撤销、Ctrl+Y 重做、Ctrl+Shift+S 另存。

## 扩展编辑

[合同、周薪、适应性、岗位偏好、语言和球员资料](docs/USAGE.md#合同薪资和个人资料)支持撤销、重做和另存回读。新语言追加功能处于实验阶段，请保留原档。存档字段定位参考 [fm-open-scout 格式研究](https://github.com/YanivGabay/fm-open-scout/blob/main/FORMAT.md)，声誉、个性和参考金额的含义部分依赖推断。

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
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o release
```

FmSave 存放离线读写和共用人物模型，FmLive 负责本地游戏连接，FmEditor 为 WPF 界面。Verify 使用本地利兹联样本断言指定人物、字段和人数。测试存档不随项目分发。详细参数见[构建及验证说明](docs/INSTALL.md#回归验证)。

职员岗位代码参考 [FM27 职员与合同研究](https://github.com/barak14/fm-editor/blob/main/docs/fm27/memory-layout.md)，并以利兹联样本比对。格式研究参考 [fm-open-scout](https://github.com/YanivGabay/fm-open-scout/blob/main/FORMAT.md) 的球员记录说明及 [FM-24-Match-Harness](https://github.com/PhilipArmstead/FM-24-Match-Harness/blob/main/docs/FIXTURE.md) 的职员属性顺序。压缩使用 [ZstdSharp.Port](https://www.nuget.org/packages/ZstdSharp.Port/0.9.1)。

---

## English

**v1.3.0** · Windows x64 · .NET 11 Desktop Runtime · [Field guide in Chinese](docs/FIELDS.md)

On Steam Windows build 27314995, open a profile and press F8 or enable auto-follow. The editor reads the current UID without screenshots or OCR. Use roster search on Game Pass. Adjust four live player fitness and morale values, view injury details and edit 24 staff preferences in live games and offline saves.

[Release history](CHANGELOG.md#english) · [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases)

A community-built Windows editor for Football Manager 2027. Open a local save or connect to a running single-player career. Keep a backup before editing.

### Getting started

Install the [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) for Windows x64. Download the Windows executable under Assets and run it. For these language options, use version 1.2.2 or later. Click the globe in the top bar and choose English. The editor remembers your choice. It leaves names from the game and the currency setting alone.

### Offline editing

Open a .fm file or drop it into the window. Choose Players, Staff or Manager. Search by name, club, job or ID. Press Enter to apply a value or Esc to cancel. Review Changes and use Save as with a new filename. Load the copy in FM and advance a day to check the results.

Player filters match any selected position at the specified proficiency (default 15) and all age, CA and PA limits. Staff filters narrow by department and job. Basic ratings range from 1 to 20. CA and PA range from 1 to 200. Offline estimates can adjust both, but are not official formulas. CA above PA blocks saving.

Edit contract dates, wages, existing language skills, personality and role preferences where available. Hover over a wage to see the full amount. The editor converts the chosen currency to whole pounds. Special contracts may be read-only.

### Live editing

FM 27.2.1+2536568 · Steam Windows 27314995 · Game Pass Windows 0.9.2701.0

Load a single-player career and pause FM. Choose Live editor and double-click the correct process. Verify the date, club and manager. Edits write directly to the game. Save a copy inside FM before leaving. Disconnecting does not undo edits. A day change refreshes the roster and clears undo history.

### What’s new in live editing

- **Type a name (experimental).** Open **Profile → Full name**. Enter a first name, surname, common name or full name. Lists prefer the common name. The profile stores the full name separately. Each edited field allows up to 80 UTF-8 bytes. Undo restores all fields together but leaves new entries in the name table. Back up and pause FM first, then save a copy and reload it to verify.
- **Youth and reserve squads.** **My club** includes squads within the same club. When the playing squad and the team holding an active contract belong to that club, open **Profile → Club** to select another club’s first team. The profile explains why a transfer is unavailable.
- **Roster counts.** Search and filters affect **Shown**. **Scanned** counts career roster slots. **Recognized** counts records that passed validation. Hover over the counts or open **History** for skip reasons. There is no 7,000-player cap.

> [!WARNING]
> Live transfers and adding languages are experimental and may corrupt saves. Use a disposable copy. Transfers do not handle fees, registration, lineups or tactics. Both operations clear undo history. Some technical messages include the original Chinese diagnostic.

### Build from source with the .NET 11 SDK

```powershell
dotnet build Fm2027.slnx -c Release
dotnet run --project FmEditor -c Release
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o release
```

---

## Français

**v1.3.0** · Windows x64 · .NET 11 Desktop Runtime · [Guide des champs en chinois](docs/FIELDS.md)

Sur Steam Windows 27314995, ouvrez une fiche et appuyez sur F8 ou activez le suivi automatique. La lecture de l’UID ne nécessite ni capture ni OCR. Sur Game Pass, utilisez la recherche. Ajustez quatre valeurs de forme et de moral en direct, consultez les blessures et modifiez 24 préférences du staff en ligne ou hors ligne.

[Historique des versions](CHANGELOG.md#français) · [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases)

Éditeur communautaire de Football Manager 2027 pour Windows. Travaillez sur une sauvegarde locale ou connectez-vous à une carrière solo en cours. Conservez une copie de secours.

### Prise en main

Installez [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) pour Windows x64. Téléchargez le fichier exécutable sous Assets et lancez-le. À partir de la version 1.2.2, cliquez sur le globe en haut et choisissez Français. Ce choix est mémorisé sans modifier les noms du jeu ni la devise.

### Édition hors ligne

Ouvrez ou déposez un fichier .fm. Choisissez Joueurs, Staff ou Manager. Recherchez par nom, club, fonction ou ID. Validez avec Entrée ou annulez avec Échap. Vérifiez les modifications puis cliquez sur Enregistrer sous et choisissez un nouveau nom. Rechargez la copie dans FM et avancez d’un jour.

Un seul des postes sélectionnés doit atteindre le seuil fixé (15 par défaut). Toutes les limites d’âge, de CA et de PA s’appliquent. Filtrez le staff par département et fonction. Attributs de 1 à 20, CA et PA de 1 à 200. Les ajustements hors ligne sont des estimations. Une CA supérieure à la PA bloque la sauvegarde.

Modifiez les dates de contrat, le salaire, les langues connues, la personnalité et les préférences de poste. Survolez le salaire pour voir le montant complet. La conversion se fait en livres sterling entières. Certains contrats sont en lecture seule.

### Édition en direct

FM 27.2.1+2536568 · Steam Windows 27314995 · Game Pass Windows 0.9.2701.0

Chargez votre partie solo et mettez le jeu en pause. Dans Éditeur en direct, double-cliquez sur le processus voulu. Vérifiez la date, le club et le manager. Les modifications sont immédiates. Enregistrez une copie dans FM. La déconnexion ne les annule pas. Le changement de jour recharge la liste et efface l’historique d’annulation.

### Nouveautés de l’édition en direct

- **Saisie du nom (expérimentale).** Dans **Profil → Nom complet**, saisissez le prénom, le nom, le nom usuel ou le nom complet. Les listes privilégient le nom usuel. Le nom complet reste distinct. Chaque champ modifié accepte 80 octets UTF-8 au maximum. L’annulation rétablit tous les champs mais conserve les entrées ajoutées à la table des noms. Faites une sauvegarde et mettez FM en pause. Rechargez ensuite une copie pour vérifier.
- **Jeunes et réservistes.** **Mon club** inclut les équipes du même club. Si l’équipe du joueur et celle qui détient son contrat en cours relèvent de ce club, choisissez l’équipe première du club de destination dans **Profil → Club**. Le profil explique les blocages.
- **Effectifs.** Les filtres modifient le nombre de résultats affichés. Les compteurs indiquent les emplacements analysés, les fiches identifiées et celles ignorées. Survolez les chiffres ou ouvrez **Historique** pour connaître les motifs. Aucune limite de 7 000 joueurs ne s’applique.

> [!WARNING]
> Les transferts en direct et l’ajout de langues sont expérimentaux et risquent de corrompre la partie. Testez sur une copie. Les frais, inscriptions, compositions et tactiques ne sont pas gérés. Ces opérations effacent l’historique d’annulation. Certains diagnostics techniques restent en chinois.

### Compilation avec le SDK .NET 11

```powershell
dotnet build Fm2027.slnx -c Release
dotnet run --project FmEditor -c Release
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o release
```

---

## Deutsch

**v1.3.0** · Windows x64 · .NET 11 Desktop Runtime · [Feldübersicht auf Chinesisch](docs/FIELDS.md)

Öffne auf Steam Windows 27314995 ein Profil und drücke F8 oder aktiviere die automatische Verfolgung. Die UID wird ohne Bildschirmfoto oder OCR gelesen. Nutze bei Game Pass die Listensuche. Vier Werte für Fitness und Moral live anpassen, Verletzungen anzeigen und 24 Mitarbeiterpräferenzen im Spiel oder im Spielstand bearbeiten.

[Versionsverlauf](CHANGELOG.md#deutsch) · [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases)

Ein von der Community entwickelter Windows-Editor für Football Manager 2027. Bearbeite lokale Spielstände oder verbinde dich mit einer laufenden Einzelspielerkarriere. Lege vorher eine Sicherung an.

### Erste Schritte

Installiere die [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) für Windows x64. Lade die EXE unter Assets herunter und starte sie. Klicke ab Version 1.2.2 oben auf die Weltkugel und wähle Deutsch. Die Sprache wird lokal gespeichert. Namen im Spiel und Währung bleiben unverändert.

### Offline bearbeiten

Öffne eine .fm-Datei oder ziehe sie ins Fenster. Wähle Spieler, Stab oder Trainer. Suche nach Name, Verein, Funktion oder ID. Bestätige mit der Eingabetaste oder brich mit Esc ab. Prüfe die Änderungen und wähle Speichern unter mit neuem Dateinamen. Lade die Kopie in FM und gehe einen Tag weiter.

Mindestens eine gewählte Position muss den Mindestwert erreichen (Standard 15). Alle Alters-, CA- und PA-Grenzen gelten gemeinsam. Filtere Mitarbeiter nach Abteilung und Stelle. Attribute reichen von 1 bis 20, CA und PA von 1 bis 200. Die automatische Anpassung im Offline-Modus ist eine Schätzung. CA über PA verhindert das Speichern.

Bearbeite Vertragsdaten, Gehalt, Sprachkenntnisse, Persönlichkeit und Stellenpräferenzen. Der vollständige Betrag erscheint beim Zeigen auf den Wochenlohn. Beträge werden in ganze Pfund umgerechnet. Sonderverträge sind teilweise schreibgeschützt.

### Live bearbeiten

FM 27.2.1+2536568 · Steam Windows 27314995 · Game Pass Windows 0.9.2701.0

Lade die Einzelspielerkarriere und pausiere das Spiel. Öffne den Live-Editor und doppelklicke auf den richtigen Prozess. Prüfe Datum, Verein und Trainer. Änderungen wirken sofort. Speichere in FM eine Kopie. Trennen macht Änderungen nicht rückgängig. Beim Tageswechsel wird die Liste aktualisiert und der Rückgängig-Verlauf gelöscht.

### Neues im Live-Editor

- **Namen eingeben (experimentell).** Unter **Profil → Voller Name** kannst du Vornamen, Nachnamen, Rufnamen und vollständigen Namen eingeben. Listen zeigen bevorzugt den Rufnamen. Der vollständige Name bleibt separat. Pro geändertem Feld sind bis zu 80 UTF-8-Bytes möglich. Beim Rückgängigmachen werden alle Felder wiederhergestellt. Neue Einträge bleiben in der Namenstabelle. Erstelle ein Backup, pausiere FM und prüfe die Änderungen nach dem Laden einer Kopie.
- **Jugend und Reserve.** **Mein Club** umfasst die Mannschaften desselben Vereins. Gehören die aktuelle Mannschaft und das Team mit dem gültigen Vertrag zu diesem Verein, kannst du unter **Profil → Verein** die erste Mannschaft des Zielvereins wählen. Das Profil erklärt mögliche Sperren.
- **Kaderzahlen.** Suche und Filter beeinflussen die angezeigte Anzahl. Die Übersicht zählt geprüfte Listenplätze, erkannte und übersprungene Einträge. Gründe siehst du im **Verlauf** oder beim Zeigen auf die Zahlen. Es gibt keine Grenze von 7.000 Spielern.

> [!WARNING]
> Live-Transfers und neue Sprachen sind experimentell und können Spielstände beschädigen. Nutze eine Testkopie. Ablösen, Registrierung, Aufstellung und Taktik bleiben unberücksichtigt. Beide Vorgänge löschen den Rückgängig-Verlauf. Technische Details können auf Chinesisch erscheinen.

### Erstellen mit dem .NET 11 SDK

```powershell
dotnet build Fm2027.slnx -c Release
dotnet run --project FmEditor -c Release
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o release
```

---

## 日本語

**v1.3.0** · Windows x64 · .NET 11 Desktop Runtime · [項目の解説（中国語）](docs/FIELDS.md)

Steam Windows 27314995 では人物画面で F8 を押すか、自動追従を有効にします。画面撮影や OCR を使わずに UID を読み取ります。Game Pass では名簿から検索してください。 選手の状態と士気に関する 4 項目をゲーム中に調整し、負傷の詳細を確認できます。スタッフの指導傾向 24 項目はオンラインとオフラインの両方で編集できます。

[更新履歴](CHANGELOG.md#日本語) · [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases)

Football Manager 2027 向けのコミュニティ製 Windows エディターです。ローカルのセーブデータと、起動中のシングルプレイの両方に対応します。編集前に必ずバックアップを作成してください。

### はじめに

Windows x64 用の [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) をインストールし、Assets から実行ファイルをダウンロードして起動します。v1.2.2 以降では上部の地球アイコンから日本語を選べます。設定はこの PC に保存されます。ゲーム内の人名、クラブ名、通貨設定は変更されません。

### オフライン編集

.fm ファイルを開くか、ウィンドウにドロップします。選手、スタッフ、自分の監督から選び、名前、クラブ、役職、ID で検索します。Enter で確定、Esc でキャンセルできます。変更一覧を確認し「別名で保存」で新しいファイルを作成します。FM でコピーを読み込み、日付を進めて確認してください。

選択した位置のうち少なくとも一つが最低適性（初期値15）を満たし、年齢・CA・PA の全条件に合う選手を表示します。スタッフは部門と役職で絞り込めます。基本能力は1～20、CA と PA は1～200です。オフラインの自動調整は推定値です。CA が PA を超えると保存できません。

契約日、週給、既存言語の習熟度、性格、希望職種を編集できます。週給にカーソルを置くと全額を表示します。書き込み時に整数の英ポンドに換算します。特殊な契約は読取専用の場合があります。

### ライブ編集

FM 27.2.1+2536568 · Steam Windows 27314995 · Game Pass Windows 0.9.2701.0

シングルプレイを読み込んで一時停止し、「ライブ編集」で対象プロセスをダブルクリックします。日付、クラブ、監督を確認してください。変更は即時反映されます。FM 内で別名保存してください。切断しても変更は残ります。日付が変わると一覧が更新され、元に戻す履歴は消去されます。

### ライブ編集の新機能

- **名前の直接入力（試験機能）**　「プロフィール → フルネーム」で名、姓、通称、フルネームを入力できます。一覧は通称を優先し、フルネームは別に保存します。変更する各項目の上限は UTF-8 で 80 バイトです。一括で元に戻せますが、追加した名前は名前テーブルに残ります。事前にバックアップしてゲームを一時停止し、別名で保存したコピーを再読込して確認してください。
- **ユースとリザーブ**　「自クラブ」には同じクラブの下部チームも含まれます。所属チームと有効な契約を持つチームが同一クラブ内なら、「プロフィール → 所属クラブ」から移籍先のトップチームを選べます。移籍できない場合は理由を表示します。
- **人数の内訳**　検索と絞り込みで表示人数が変わります。名簿のスキャン件数、認識件数、スキップ件数を表示します。件数にカーソルを合わせるか「変更履歴」を開くと、スキップの理由を確認できます。7,000 人の上限はありません。

> [!WARNING]
> ライブ移籍と言語追加は試験機能で、セーブが破損する可能性があります。必ずテスト用コピーで使用してください。移籍金、登録、布陣、戦術には対応しません。両操作で元に戻す履歴が消えます。一部の技術情報には中国語の原文が含まれます。

### .NET 11 SDK でビルド

```powershell
dotnet build Fm2027.slnx -c Release
dotnet run --project FmEditor -c Release
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o release
```

---

## 한국어

**v1.3.0** · Windows x64 · .NET 11 Desktop Runtime · [항목 안내서 중국어판](docs/FIELDS.md)

Steam Windows 27314995에서는 인물 화면에서 F8을 누르거나 자동 추적을 켜세요. 화면 캡처나 OCR 없이 UID를 읽습니다. Game Pass에서는 명단 검색을 이용하세요. 온라인에서 선수 상태와 사기 4개 항목을 조절하고 부상 내역을 확인할 수 있습니다. 스태프 성향 24개는 오프라인에서도 편집할 수 있습니다.

[업데이트 기록](CHANGELOG.md#한국어) · [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases)

Football Manager 2027 커뮤니티에서 만든 Windows 편집기입니다. 로컬 세이브를 열거나 실행 중인 싱글 커리어에 연결할 수 있습니다. 편집 전에 반드시 원본을 백업하세요.

### 시작하기

Windows x64용 [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0)을 설치한 뒤 Assets에서 실행 파일을 내려받아 실행합니다. v1.2.2부터 상단 지구본을 눌러 한국어를 선택할 수 있습니다. 선택은 이 PC에 저장되며 게임의 인물명, 구단명, 통화 설정은 바뀌지 않습니다.

### 오프라인 편집

.fm 파일을 열거나 창으로 끌어 놓습니다. 선수, 스태프, 내 감독 중 하나를 선택하고 이름, 구단, 직책 또는 ID로 검색합니다. Enter로 확정하고 Esc로 취소합니다. 변경 내역을 확인한 뒤 다른 이름으로 저장합니다. FM에서 사본을 불러와 하루를 진행하고 확인하세요.

선택한 포지션 중 하나 이상이 최소 숙련도(기본 15)를 충족하고 나이, CA, PA의 모든 범위에 맞는 선수를 표시합니다. 스태프는 부서와 직책으로 필터링합니다. 기본 능력치는 1–20, CA와 PA는 1–200입니다. 오프라인 자동 조정은 추정치이며 CA가 PA를 넘으면 저장할 수 없습니다.

계약 날짜, 주급, 기존 언어 숙련도, 성격, 선호 직책을 편집할 수 있습니다. 주급에 마우스를 올리면 전체 금액이 표시됩니다. 저장 시 파운드 정수로 환산합니다. 일부 특수 계약은 읽기 전용입니다.

### 실시간 편집

FM 27.2.1+2536568 · Steam Windows 27314995 · Game Pass Windows 0.9.2701.0

싱글 커리어를 불러와 일시 정지합니다. 실시간 편집에서 해당 프로세스를 더블 클릭한 뒤 날짜와 구단, 감독을 확인합니다. 편집 즉시 게임에 반영되므로 FM에서 새 파일로 저장하세요. 연결을 끊어도 변경은 유지됩니다. 날짜가 바뀌면 명단을 갱신하고 실행 취소 기록을 초기화합니다.

### 실시간 편집의 새 기능

- **이름 직접 입력(실험 기능)**　「프로필 → 전체 이름」에서 이름, 성, 통칭, 전체 이름을 입력합니다. 목록에는 통칭이 우선 표시되며 전체 이름은 별도로 저장됩니다. 수정하는 항목당 UTF-8 기준 최대 80바이트입니다. 한 번에 실행을 취소해도 새 이름은 이름 표에 남습니다. 먼저 백업하고 게임을 일시 정지한 뒤 별도로 저장한 사본을 다시 불러와 확인하세요.
- **유소년 및 2군**　「내 구단」에는 같은 구단의 산하 팀도 포함됩니다. 소속 팀과 유효한 계약을 보유한 팀이 같은 구단에 속하면 「프로필 → 소속팀」에서 이적할 구단의 1군을 선택할 수 있습니다. 이적할 수 없는 경우 사유가 표시됩니다.
- **명단 통계**　검색과 필터는 표시 인원에 영향을 줍니다. 검사한 명단 슬롯 수와 인식한 기록 수, 건너뛴 기록 수가 표시됩니다. 통계에 마우스를 올리거나 「변경 기록」을 열면 건너뛴 이유를 확인할 수 있습니다. 7,000명 제한은 없습니다.

> [!WARNING]
> 실시간 이적과 언어 추가는 실험 기능으로 세이브가 손상될 수 있습니다. 테스트 사본에서만 사용하세요. 이적료, 등록, 경기 명단, 전술은 처리하지 않습니다. 두 작업 모두 실행 취소 기록을 지웁니다. 일부 기술 정보에는 중국어 원문이 표시됩니다.

### .NET 11 SDK로 빌드

```powershell
dotnet build Fm2027.slnx -c Release
dotnet run --project FmEditor -c Release
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o release
```

---

## Italiano

**v1.3.0** · Windows x64 · .NET 11 Desktop Runtime · [Guida ai campi in cinese](docs/FIELDS.md)

Su Steam Windows 27314995 apri un profilo e premi F8 o attiva il monitoraggio automatico. L’editor legge l’UID senza schermate o OCR. Su Game Pass usa la ricerca nell’elenco. Regola quattro valori di forma e morale in gioco, consulta gli infortuni e modifica 24 preferenze dello staff anche nei salvataggi offline.

[Cronologia delle versioni](CHANGELOG.md#italiano) · [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases)

Editor per Windows realizzato dalla comunità di Football Manager 2027. Apri un salvataggio locale o collegati a una carriera in corso per giocatore singolo. Crea prima una copia di sicurezza.

### Primi passi

Installa [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) per Windows x64. Scarica l’eseguibile da Assets e avvialo. Dalla versione 1.2.2, fai clic sul globo in alto e scegli Italiano. La scelta viene salvata sul PC. Nomi di persone e squadre e valuta restano invariati.

### Modifica offline

Apri o trascina un file .fm nella finestra. Scegli Giocatori, Staff o Mister. Cerca per nome, club, incarico o ID. Conferma con Invio o annulla con Esc. Controlla le modifiche e usa Salva come con un nuovo nome. Carica la copia in FM e avanza di un giorno.

Almeno una posizione selezionata deve raggiungere il livello minimo (15 di base). Tutti i limiti di età, CA e PA si applicano insieme. Filtra lo staff per reparto e incarico. Attributi da 1 a 20, CA e PA da 1 a 200. Gli adeguamenti offline sono stime. Se CA supera PA il salvataggio è bloccato.

Puoi modificare date del contratto, ingaggio, lingue note, personalità e preferenze. Passa il mouse sull’ingaggio per vedere l’importo completo. La conversione avviene in sterline intere. Alcuni contratti sono di sola lettura.

### Modifica in diretta

FM 27.2.1+2536568 · Steam Windows 27314995 · Game Pass Windows 0.9.2701.0

Carica la partita singola e metti in pausa. In Editor live fai doppio clic sul processo corretto. Controlla data, club e allenatore. Le modifiche sono immediate. Salva una copia in FM. La disconnessione non annulla le modifiche. Al cambio di giorno la rosa si aggiorna e la cronologia di annullamento viene cancellata.

### Novità della modifica in diretta

- **Inserimento del nome (sperimentale).** In **Profilo → Nome completo** digita nome, cognome, nome noto o nome completo. Negli elenchi ha la precedenza il nome noto. Il nome completo viene salvato a parte. Ogni campo modificato accetta fino a 80 byte UTF-8. Puoi annullare tutte le modifiche insieme, ma le nuove voci restano nella tabella dei nomi. Crea un backup e metti in pausa FM. Salva una copia e ricaricala per controllare.
- **Giovanili e riserve.** **Mio club** include le squadre dello stesso club. Se il giocatore milita in una squadra del club che detiene il contratto in vigore, scegli la prima squadra di destinazione in **Profilo → Club**. Il profilo spiega eventuali blocchi.
- **Conteggio dei giocatori.** Ricerca e filtri determinano i risultati visualizzati. I contatori distinguono le posizioni analizzate, le schede riconosciute e quelle saltate. Passa il mouse sui numeri o apri **Cronologia** per i motivi. Non c’è un limite di 7.000 giocatori.

> [!WARNING]
> I trasferimenti in diretta e le nuove lingue sono sperimentali e possono danneggiare il salvataggio. Usa una copia di prova. Costi, registrazione, formazione e tattiche non vengono gestiti. Entrambe le operazioni cancellano la cronologia di annullamento. Alcuni dettagli tecnici restano in cinese.

### Compilazione con .NET 11 SDK

```powershell
dotnet build Fm2027.slnx -c Release
dotnet run --project FmEditor -c Release
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o release
```

---

## Español

**v1.3.0** · Windows x64 · .NET 11 Desktop Runtime · [Guía de campos en chino](docs/FIELDS.md)

En Steam Windows 27314995 abre una ficha y pulsa F8 o activa el seguimiento automático. Se lee el UID sin capturas ni OCR. En Game Pass usa la búsqueda en la lista. Ajusta cuatro valores de forma y moral en vivo, consulta las lesiones y edita 24 preferencias del personal en vivo o en partidas guardadas.

[Historial de versiones](CHANGELOG.md#español) · [Releases](https://github.com/joinevans/Football-Manager-2027-Editor/releases)

Editor de Football Manager 2027 para Windows desarrollado por la comunidad. Abre un archivo local o conecta con una partida individual en curso. Haz una copia de seguridad antes de editar.

### Primeros pasos

Instala [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) para Windows x64. Descarga el ejecutable desde Assets y ábrelo. A partir de la versión 1.2.2, pulsa el globo de la barra superior y elige Español. La selección se guarda en el equipo sin cambiar nombres ni moneda.

### Edición local

Abre un archivo .fm o arrástralo a la ventana. Elige Jugadores, Personal o Mi DT. Busca por nombre, club, cargo o ID. Confirma con Intro o cancela con Esc. Revisa los cambios y usa Guardar como con un nombre nuevo. Carga la copia en FM y avanza un día.

Basta que una posición seleccionada alcance el mínimo (15 de forma predeterminada). Se aplican todos los límites de edad, CA y PA. Filtra el personal por área y cargo. Los atributos van de 1 a 20 y la CA y PA de 1 a 200. Los ajustes locales son estimaciones. Si CA supera PA no se puede guardar.

Puedes editar fechas de contrato, sueldo, idiomas conocidos, personalidad y preferencias de cargo. Pasa el cursor sobre el sueldo para ver el importe completo. Se convierte a libras enteras. Algunos contratos son de solo lectura.

### Edición en vivo

FM 27.2.1+2536568 · Steam Windows 27314995 · Game Pass Windows 0.9.2701.0

Carga la partida individual y pausa el juego. En Editor en vivo, haz doble clic en el proceso correcto. Comprueba la fecha, el club y el entrenador. Los cambios son inmediatos. Guarda una copia dentro de FM. Desconectar no deshace los cambios. Al cambiar de día se actualiza la lista y se borra el historial de deshacer.

### Novedades de la edición en vivo

- **Escritura directa del nombre (experimental).** En **Perfil → Nombre completo** escribe el nombre, el apellido, el apodo o el nombre completo. Las listas dan prioridad al apodo. El nombre completo se guarda por separado. Cada campo modificado admite hasta 80 bytes UTF-8. Al deshacer, se restauran todos los campos juntos y las nuevas entradas permanecen en la tabla de nombres. Haz una copia de seguridad y pausa FM. Guarda otra copia y vuelve a cargarla para comprobar los cambios.
- **Juveniles y reservas.** **Mi club** incluye los equipos del mismo club. Si el equipo del jugador y el que tiene su contrato vigente pertenecen al mismo club, elige el primer equipo de destino en **Perfil → Club**. El perfil explica por qué se bloquea un traspaso.
- **Recuento de jugadores.** La búsqueda y los filtros afectan al número de resultados mostrados. Se indican las posiciones analizadas y las fichas reconocidas y omitidas. Pasa el cursor sobre las cifras o abre **Historial** para ver los motivos. No hay un límite de 7.000 jugadores.

> [!WARNING]
> Los traspasos en vivo y la incorporación de idiomas son experimentales y pueden dañar la partida. Usa una copia de prueba. No se gestionan costes, inscripción, alineaciones ni tácticas. Ambas operaciones borran el historial de deshacer. Algunos detalles técnicos aparecen en chino.

### Compilación con el SDK de .NET 11

```powershell
dotnet build Fm2027.slnx -c Release
dotnet run --project FmEditor -c Release
dotnet publish FmEditor -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o release
```
