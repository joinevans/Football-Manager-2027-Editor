# 版本更新说明

[简体中文](#简体中文) · [English](#english) · [Français](#français) · [Deutsch](#deutsch) · [日本語](#日本語) · [한국어](#한국어) · [Italiano](#italiano) · [Español](#español)

## 简体中文

### v1.3.0 · 人物跟随、竞技状态与执教倾向

- 在 Steam Windows 27314995 中打开人物页，按 F8 定位，或开启「自动跟随」。程序读取当前人物 UID，不使用截图和 OCR。Game Pass 可用名单搜索。
- 球员可重新估算 CA，在线编辑球员和职员的基础属性时可预览 CA / PA 联动，整组撤销。
- 在线档案增加国籍、出生地、国家队数据、梯队归属、球衣号码、出场约定、挂牌状态、执教证书和阵型偏好。

- 在线可单独调整球员锐度、体力、疲劳和士气，查看伤病明细与扩展档案。修复了伤病列表读取。
- 新增 24 项职员执教倾向，在线和离线均支持，不联动 CA / PA。待核实字段只读。 [查看字段说明](docs/FIELDS.md)

### v1.2.3 · 在线改名、青训转会和名单统计

- 在线姓名改为直接输入，支持多项一起提交、撤销和重做。常用名和档案全名可分别修改。
- 修复青训和预备队球员因签约队与实际梯队不同而缺少合同及转会入口的问题。「仅看本队」按俱乐部筛选。
- 增加当前显示、已扫描、已识别和已跳过的数量，提供跳过原因。在线改名、转会和新增语言仍为实验功能，请在单人生涯备份副本上验证。

### v1.2.2 · 多语言界面

- 顶栏新增语言选择，可在简体中文、英语、法语、德语、日语、韩语、意大利语和西班牙语之间切换。选择保存在本机，无需重新打开存档。
- 在线与离线模式共用翻译。覆盖人物属性、岗位、位置、筛选、合同、常用提示和操作对话框。调整窄窗口布局，保留原始人名、球队名和游戏数据。部分技术诊断附带中文原文。
- README 和版本记录提供八种语言。在线转会和添加人物语言仍为实验功能，请在备份副本中测试。

### v1.2.1 · 正式版

- 新增在线编辑模式，双击游戏进程连接，支持球员、职员和主教练的数据读写、回读核对、撤销与重做。跨日重新同步并保留筛选。原有离线存档另存功能保留。
- 增加位置多选、熟练度和年龄、CA、PA 范围筛选，支持组合查询和预览人数。综合属性改为同页分栏显示。
- 合同和档案支持按游戏偏好显示货币，可手动切换币种，编辑时预览实际写入的英镑金额。
- 在线转会、添加语言仍为实验功能，尚未实机验证。请先备份，暂停游戏后操作，并在游戏内另存。详见[在线编辑指南](docs/LIVE-TEST.md)。

### v1.2.0-preview.6 · 本地测试版

- 「在线编辑」窗口支持鼠标左键双击游戏进程卡片直接连接。保留单击选中后按 Enter 或点击「连接游戏」的方式。双击列表空白处不会触发连接。

### v1.2.0-preview.5 · 本地测试版

- 在线和离线的球员搜索都支持 15 个位置多选、最低熟练度及年龄、CA、PA 上下限。可同时使用关键词、本队和排序，应用前预览人数，跨日同步保留筛选。
- 档案、合同和参考金额支持跟随本机 FM27 的已知币种，也可在顶栏手动选择。默认回退到欧元。周薪按「€6.5万/周」显示，悬停查看完整金额。确认前显示实际写入的英镑整数。

### v1.2.0-preview.4 · 本地测试版

- 在线转会时自动解除该球员在原俱乐部各梯队的队长、副队长职务，无需手动处理。职位留空，不指定继任人。职务与转会名单一起回读，失败时一并尝试回退。
- 球员、职员和主教练列表增加 Age 列，按当前游戏日期计算，点击列标题可切换年龄升序与降序。略微缩小名单字号，保留 CA 和 PA 排序。

### v1.2.0-preview.3 · 本地测试版

- 正常推进日期时保留当前界面。日期和名单稳定后自动重读，恢复人物、分页、搜索与筛选。同步后清空过期的撤销和重做，保留修改记录。
- 移除「开启单项验证」。连接后即可打开数值编辑框，确认后才会写入。身份、游戏构建、数值范围及写入回读检查继续生效。
- 「档案」增加可编辑卡片，支持出生日期、合同开始或签约日期、到期日、英镑周薪。在线可以选取生涯内已有的名、姓、常用名记录。离线可修改档案全名。
- **实验功能**　点击「所属球队」搜索目标球队并确认转会。打开「语言」可选择新语言和熟练度。两项均直接修改游戏，成功后会清空撤销和重做。先备份，只在单人副本验证。[限制与实测步骤](docs/LIVE-TEST.md#转会与在线添加语言)

### v1.2.0-preview.2 · 本地测试版

- 窗口默认尺寸增至 1640 × 1040，并按屏幕工作区缩小。球员的 51 项核心数据合并至「综合属性」，职员四组能力同页展示，组间有分隔线。
- 在线模式补充适应性等个性、资料、岗位偏好、合同到期日、英镑周薪、已有语言熟练度和位置修改。按人物读取，刷新时显示时间和当前能力。详情及只读范围见[实机验证指南](docs/LIVE-TEST.md)。
- 写入前重新核对扩展记录，写入后回读。合同日期保留原有标记，语言记录变化时阻止使用旧记录撤销。在线修改需在游戏内另存。保留 v1.1.0 离线编辑、能力联动与另存回读。
- 精简版需要 Windows x64 和 .NET 11 Desktop Runtime。新增在线字段通过模拟数据验证，仍需在真实游戏中核对。

### v1.1.0 · 合同、岗位偏好与语言

#### 新增功能

- **合同与薪资**　在“合同”页调整可识别常规合同的起止日期及英镑周薪。日期需覆盖存档当天，游戏若显示其他币种请先换算。租借、待确认和特殊合同可能不支持编辑。
- **职员岗位偏好**　可调整 15 项偏好评分。点选圆圈会将该项设为 20，其他满分降至 19。需要并列时可手动输入。岗位偏好不会改变实际任职或所属俱乐部。
- **语言**　可将已有语言的熟练度设为 1–10。带加号的项目可追加，填 0 则不添加。追加语言为实验功能，母语可能由国籍决定。
- **个性与资料**　新增适应性、职业素养等个性属性，以及球员身高、声誉和参考金额。部分字段依据样本推断，参考金额不保证等同于游戏中的身价。上述扩展字段均不触发 CA / PA 联动。

#### 保存与验证

扩展字段支持撤销、重做和查看变更。另存时，编辑器会重新解析人物索引并逐项核对修改。利兹联单联赛与阿森纳五联赛样本已通过编辑器回读，尚未验证游戏内载入和推进日期。

#### 升级方法

保存未完成的修改并关闭旧程序。下载 [v1.1.0 的 FmEditor.exe](https://github.com/joinevans/Football-Manager-2027-Editor/releases/download/v1.1.0/FmEditor.exe) 替换旧版。Windows x64 需要 [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/zh-cn/download/dotnet/11.0)。仅支持结构匹配的 FM 27.2.1 存档。建议保留原档，先在副本上验证。

[界面图解](docs/INTERFACE.md) · [使用手册](docs/USAGE.md)

### v1.0.1 · 多联赛存档修复

- 修复加载多个联赛时出现“存档目录、数据长度或文件格式不符合预期”的问题。现在会按存档中记录的数量读取全部联赛名称，再读取主教练、俱乐部和日期。
- 增加五联赛阿森纳样本回归测试。验证了 40,497 名人物和 25 名本队球员的读取、名单界面、修改主教练战术后另存及回读。利兹联单联赛样本也通过了回归测试。
- 适用范围仍为结构匹配的 FM 27.2.1 存档，测试版本为 27.2.1+2536568。回读测试在编辑器内完成，尚未验证游戏内推进。

**升级方法**　保存待处理的修改，关闭旧版，下载新版 `FmEditor.exe` 替换旧程序。已有存档无需转换。首次运行需安装 [.NET 11 Desktop Runtime x64](https://dotnet.microsoft.com/zh-cn/download/dotnet/11.0)。

### v1.0.0 · 首次发布

支持球员及职员属性、位置熟练度、CA / PA 估算联动、团队和岗位筛选、撤销重做及另存回读。

---

## English

### v1.3.0 · Profile follow, fitness and coaching preferences

- On Steam Windows build 27314995, open a profile and press F8 or enable auto-follow. The editor reads the current UID without screenshots or OCR. Use roster search on Game Pass.
- Re-estimate player CA and preview linked CA/PA changes for players and staff before applying or undoing the group.

- Live profiles now show injuries and additional details. Edit match sharpness, condition, fatigue and morale individually. Fixed injury list reading.
- Edit 24 staff preferences online or in a save without changing CA or PA. Unconfirmed fields are read-only. [Field guide in Chinese](docs/FIELDS.md)

**Release history** · [Getting started](README.md#english)

- **v1.2.3** — Type names directly in the live editor and undo or redo a group of changes together. Fixed missing contract and transfer controls for eligible youth and reserve players. Added club-wide filtering, roster counts and reasons for skipped records. Live name changes remain experimental.
- **v1.2.2** — Switch between eight interface languages without reopening your save. The choice is stored locally. Localized filters, roles, attributes, contracts, dialogs and documentation.
- **v1.2.1** — Live editing joins offline Save as. Added combined filters, game currency preferences, grouped attributes and automatic daily refresh. Transfers and new languages remain experimental.
- **v1.2.0-preview.6** — Double-click a process to connect. Single selection and Enter still work.
- **v1.2.0-preview.5** — Added position and range filters, result counts and currency conversion.
- **v1.2.0-preview.4** — Added sortable ages and automatic removal of captain duties on transfer.
- **v1.2.0-preview.3** — Preserved selection on day changes. Added profile edits and experimental transfers and languages.
- **v1.2.0-preview.2** — Grouped attributes and expanded live editing of contracts, positions and staff preferences.
- **v1.1.0** — Added contracts, wages, personality, staff preferences, languages and player details.
- **v1.0.1** — Fixed multi-league saves, including the five-league Arsenal test case.
- **v1.0.0** — First offline editor with ratings, positions, CA/PA estimates, undo and verified save copies.

> Live transfers and adding languages are experimental and may corrupt saves. Use a disposable copy. Transfers do not handle fees, registration, lineups or tactics. Both operations clear undo history. Some technical messages include the original Chinese diagnostic.

---

## Français

### v1.3.0 · Suivi des profils, état physique et préférences

- Sur Steam Windows 27314995, ouvrez une fiche et appuyez sur F8 ou activez le suivi automatique. La lecture de l’UID ne nécessite ni capture ni OCR. Sur Game Pass, utilisez la recherche.
- Réestimez la CA des joueurs et vérifiez les ajustements de CA/PA liés aux attributs des joueurs et du staff. Annulez le groupe en une fois.

- Les fiches en jeu affichent les blessures et de nouvelles informations. Ajustez séparément le rythme de match, la condition physique, la fatigue et le moral. Lecture des blessures corrigée.
- Modifiez 24 préférences du staff en jeu ou dans une sauvegarde sans changer la CA ni la PA. Les champs incertains restent en lecture seule. [Guide des champs en chinois](docs/FIELDS.md)

**Historique des versions** · [Prise en main](README.md#français)

- **v1.2.3** — Saisie directe des noms en direct avec annulation et rétablissement groupés. Rétablissement des contrats et transferts pour les jeunes et réservistes admissibles. Filtre par club, compteurs et motifs des fiches ignorées. Le changement de nom reste expérimental.
- **v1.2.2** — Huit langues d’interface, sélection mémorisée et changement sans rouvrir la partie. Filtres, fonctions, attributs, contrats, dialogues et documentation traduits.
- **v1.2.1** — Édition en direct et sauvegarde hors ligne. Filtres combinés, devise du jeu, attributs regroupés et actualisation quotidienne. Transferts et ajout de langues expérimentaux.
- **v1.2.0-preview.6** — Connexion par double-clic ou sélection suivie d’Entrée.
- **v1.2.0-preview.5** — Filtres par poste et plage, aperçu du nombre de résultats et conversion des devises.
- **v1.2.0-preview.4** — Tri par âge et retrait automatique du capitanat lors d’un transfert.
- **v1.2.0-preview.3** — Sélection conservée au changement de jour. Profils modifiables, transferts et langues à l’essai.
- **v1.2.0-preview.2** — Attributs regroupés. Contrats, postes et préférences du staff en direct.
- **v1.1.0** — Contrats, salaires, personnalité, préférences du staff, langues et fiches des joueurs.
- **v1.0.1** — Correction du chargement des parties avec plusieurs championnats, dont le test Arsenal à cinq championnats.
- **v1.0.0** — Première édition hors ligne avec attributs, postes, estimation CA/PA, annulation et vérification des copies.

> Les transferts en direct et l’ajout de langues sont expérimentaux et risquent de corrompre la partie. Testez sur une copie. Les frais, inscriptions, compositions et tactiques ne sont pas gérés. Ces opérations effacent l’historique d’annulation. Certains diagnostics techniques restent en chinois.

---

## Deutsch

### v1.3.0 · Profilwechsel, Fitness und Trainerpräferenzen

- Öffne auf Steam Windows 27314995 ein Profil und drücke F8 oder aktiviere die automatische Verfolgung. Die UID wird ohne Bildschirmfoto oder OCR gelesen. Nutze bei Game Pass die Listensuche.
- Spieler-CA neu schätzen, gekoppelte CA/PA-Änderungen bei Spielern und Mitarbeitern prüfen und gemeinsam rückgängig machen.

- Erweiterte Live-Profile mit korrigierter Verletzungsanzeige. Spielpraxis, Kondition, Ermüdung und Moral lassen sich einzeln ändern.
- 24 Mitarbeiterpräferenzen im Spiel und in Spielständen bearbeiten, ohne CA oder PA zu ändern. Unbestätigte Felder sind schreibgeschützt. [Feldübersicht auf Chinesisch](docs/FIELDS.md)

**Versionsverlauf** · [Erste Schritte](README.md#deutsch)

- **v1.2.3** — Namen lassen sich direkt eingeben und Änderungen gemeinsam rückgängig machen oder wiederholen. Vertrags- und Transferoptionen für berechtigte Jugend- und Reservespieler korrigiert. Vereinsfilter, Kaderzahlen und Gründe für übersprungene Einträge ergänzt. Namensänderungen im Live-Editor bleiben experimentell.
- **v1.2.2** — Acht Oberflächensprachen, gespeicherte Auswahl und Wechsel ohne erneutes Laden. Filter, Funktionen, Attribute, Verträge, Dialoge und Dokumentation übersetzt.
- **v1.2.1** — Live-Editor zusätzlich zum Offline-Modus. Kombinierte Filter, Spielwährung, Attributgruppen und tägliche Aktualisierung. Transfers und neue Sprachen experimentell.
- **v1.2.0-preview.6** — Doppelklick auf den Prozess zum Verbinden. Auswahl und Eingabetaste bleiben möglich.
- **v1.2.0-preview.5** — Positions- und Bereichsfilter, Trefferzahl und Währungsumrechnung.
- **v1.2.0-preview.4** — Sortierung nach Alter und automatische Abgabe der Kapitänsrolle beim Transfer.
- **v1.2.0-preview.3** — Auswahl beim Tageswechsel beibehalten. Profile bearbeitbar, Transfers und Sprachen im Test.
- **v1.2.0-preview.2** — Attribute gruppiert. Verträge, Positionen und Stellenpräferenzen im Live-Modus erweitert.
- **v1.1.0** — Verträge, Gehälter, Persönlichkeit, Präferenzen, Sprachen und Spielerdetails.
- **v1.0.1** — Laden von Spielständen mit mehreren Ligen korrigiert, darunter der Arsenal-Test mit fünf Ligen.
- **v1.0.0** — Erste Offline-Version mit Attributen, Positionen, CA/PA-Schätzung, Rückgängig-Funktion und geprüften Kopien.

> Live-Transfers und neue Sprachen sind experimentell und können Spielstände beschädigen. Nutze eine Testkopie. Ablösen, Registrierung, Aufstellung und Taktik bleiben unberücksichtigt. Beide Vorgänge löschen den Rückgängig-Verlauf. Technische Details können auf Chinesisch erscheinen.

---

## 日本語

### v1.3.0 · プロフィール追従、コンディションと指導傾向

- Steam Windows 27314995 では人物画面で F8 を押すか、自動追従を有効にします。画面撮影や OCR を使わずに UID を読み取ります。Game Pass では名簿から検索してください。
- 選手の CA を再推定できます。選手とスタッフの属性に連動する CA / PA を適用前に確認し、まとめて取り消せます。

- オンラインで試合勘、コンディション、疲労、士気を個別に調整できます。プロフィールを拡充し、負傷一覧の読み取りを修正しました。
- スタッフの指導傾向 24 項目をオンラインとオフラインで編集できます。CA と PA は変わりません。未確認の項目は閲覧専用です。 [項目の解説（中国語）](docs/FIELDS.md)

**更新履歴** · [はじめに](README.md#日本語)

- **v1.2.3** — 名前の直接入力と一括の取り消し・やり直しに対応しました。条件を満たすユースとリザーブの選手で契約や移籍の項目が表示されない問題を修正しました。クラブ単位の絞り込み、名簿の集計、スキップ理由を追加しました。ライブでの名前変更は試験機能です。
- **v1.2.2** — 8言語の切り替えと設定保存に対応。再読込せずにフィルター、役職、能力、契約、ダイアログの表示を変更できます。文書も多言語化しました。
- **v1.2.1** — ライブ編集を追加。オフラインの別名保存を維持し、複合検索、ゲーム通貨、能力の分割表示、日付変更時の自動更新に対応。移籍と言語追加は試験機能です。
- **v1.2.0-preview.6** — プロセスをダブルクリックして接続。選択後の Enter にも対応。
- **v1.2.0-preview.5** — 位置・数値範囲の絞り込み、該当人数の表示、通貨換算を追加。
- **v1.2.0-preview.4** — 年齢順の並べ替えと、移籍時の主将・副主将の自動解除を追加。
- **v1.2.0-preview.3** — 日付変更時に選択を維持。プロフィール編集、移籍と言語の試験機能を追加。
- **v1.2.0-preview.2** — 能力をグループ化し、契約・位置・スタッフの希望職種のライブ編集を拡張。
- **v1.1.0** — 契約、週給、性格、希望職種、言語、選手情報の編集を追加。
- **v1.0.1** — 複数リーグのセーブ読込を修正。アーセナルの5リーグのデータで確認。
- **v1.0.0** — 初版。オフラインでの能力・位置編集、CA/PA 推定、元に戻す操作、別名保存と検証に対応。

> ライブ移籍と言語追加は試験機能で、セーブが破損する可能性があります。必ずテスト用コピーで使用してください。移籍金、登録、布陣、戦術には対応しません。両操作で元に戻す履歴が消えます。一部の技術情報には中国語の原文が含まれます。

---

## 한국어

### v1.3.0 · 프로필 추적, 경기 상태 및 지도 성향

- Steam Windows 27314995에서는 인물 화면에서 F8을 누르거나 자동 추적을 켜세요. 화면 캡처나 OCR 없이 UID를 읽습니다. Game Pass에서는 명단 검색을 이용하세요.
- 선수 CA를 다시 추정하고 선수와 스태프의 연동 CA/PA 변경 사항을 미리 확인하거나 한 번에 취소할 수 있습니다.

- 온라인에서 경기 감각, 체력, 피로, 사기를 개별 조정할 수 있습니다. 프로필 정보를 추가하고 부상 목록 읽기 오류를 수정했습니다.
- 온라인과 오프라인에서 스태프 성향 24개를 CA 및 PA 변경 없이 편집할 수 있습니다. 미확인 항목은 읽기 전용입니다. [항목 안내서 중국어판](docs/FIELDS.md)

**업데이트 기록** · [시작하기](README.md#한국어)

- **v1.2.3** — 이름을 직접 입력하고 여러 변경을 한 번에 취소하거나 다시 실행할 수 있습니다. 조건을 충족한 유소년 및 2군 선수의 계약과 이적 항목이 표시되지 않던 문제를 수정했습니다. 구단 단위 필터, 명단 통계, 건너뛴 이유를 추가했습니다. 실시간 이름 변경은 실험 기능입니다.
- **v1.2.2** — 8개 언어 지원. 세이브를 다시 열지 않고 화면 언어를 변경하고 선택을 저장합니다. 필터, 직책, 능력치, 계약, 대화 상자와 문서를 번역했습니다.
- **v1.2.1** — 오프라인 저장을 유지하고 실시간 편집을 추가했습니다. 복합 필터, 게임 통화, 능력치 그룹, 날짜별 자동 갱신을 지원합니다. 이적과 언어 추가는 실험 기능입니다.
- **v1.2.0-preview.6** — 프로세스를 더블 클릭하거나 선택 후 Enter로 연결합니다.
- **v1.2.0-preview.5** — 포지션과 범위 필터, 검색 인원 미리 보기, 통화 환산을 추가했습니다.
- **v1.2.0-preview.4** — 나이 정렬과 이적 시 주장 및 부주장 자동 해제를 추가했습니다.
- **v1.2.0-preview.3** — 날짜 변경 시 선택을 유지합니다. 프로필 편집과 실험용 이적 및 언어 추가를 지원합니다.
- **v1.2.0-preview.2** — 능력치를 그룹화하고 계약, 포지션, 스태프 선호 직책 실시간 편집을 확장했습니다.
- **v1.1.0** — 계약, 급여, 성격, 스태프 선호 직책, 언어 및 선수 정보를 추가했습니다.
- **v1.0.1** — 여러 리그가 있는 세이브의 로딩 오류를 수정하고 아스널 5개 리그 사례로 검증했습니다.
- **v1.0.0** — 첫 오프라인 버전으로 능력치, 포지션, CA/PA 추정, 실행 취소, 새 파일 저장과 검증을 지원합니다.

> 실시간 이적과 언어 추가는 실험 기능으로 세이브가 손상될 수 있습니다. 테스트 사본에서만 사용하세요. 이적료, 등록, 경기 명단, 전술은 처리하지 않습니다. 두 작업 모두 실행 취소 기록을 지웁니다. 일부 기술 정보에는 중국어 원문이 표시됩니다.

---

## Italiano

### v1.3.0 · Profili, condizione e preferenze dello staff

- Su Steam Windows 27314995 apri un profilo e premi F8 o attiva il monitoraggio automatico. L’editor legge l’UID senza schermate o OCR. Su Game Pass usa la ricerca nell’elenco.
- Ricalcola la stima della CA dei giocatori. Controlla l’anteprima delle modifiche collegate a CA e PA di giocatori e staff e annullale insieme.

- Profili in gioco ampliati e lettura degli infortuni corretta. Puoi regolare separatamente ritmo partita, condizione, affaticamento e morale.
- Modifica 24 preferenze dello staff in gioco o nel salvataggio senza cambiare CA e PA. I campi da verificare sono in sola lettura. [Guida ai campi in cinese](docs/FIELDS.md)

**Cronologia delle versioni** · [Primi passi](README.md#italiano)

- **v1.2.3** — Inserimento diretto dei nomi con annullamento e ripristino in gruppo. Ripristinati contratti e trasferimenti per i giocatori idonei delle giovanili e delle riserve. Aggiunti filtro per club, conteggi e motivi delle esclusioni. La modifica dei nomi in diretta resta sperimentale.
- **v1.2.2** — Otto lingue, scelta memorizzata e cambio senza riaprire la partita. Tradotti filtri, incarichi, attributi, contratti, finestre e documentazione.
- **v1.2.1** — Editor live accanto alla modalità offline. Filtri combinati, valuta del gioco, attributi raggruppati e aggiornamento giornaliero. Trasferimenti e nuove lingue sperimentali.
- **v1.2.0-preview.6** — Connessione con doppio clic sul processo o selezione e Invio.
- **v1.2.0-preview.5** — Filtri per posizione e intervallo, conteggio risultati e conversione valuta.
- **v1.2.0-preview.4** — Ordinamento per età e rimozione automatica di capitano e vice al trasferimento.
- **v1.2.0-preview.3** — Selezione mantenuta al cambio di giorno. Profili modificabili, trasferimenti e lingue in prova.
- **v1.2.0-preview.2** — Attributi raggruppati. Ampliata la modifica in diretta di contratti, posizioni e preferenze dello staff.
- **v1.1.0** — Contratti, ingaggi, personalità, preferenze dello staff, lingue e dati dei giocatori.
- **v1.0.1** — Corretto il caricamento di salvataggi con più campionati, incluso il test Arsenal con cinque leghe.
- **v1.0.0** — Prima versione offline con attributi, posizioni, stime CA/PA, annullamento e copie verificate.

> I trasferimenti in diretta e le nuove lingue sono sperimentali e possono danneggiare il salvataggio. Usa una copia di prova. Costi, registrazione, formazione e tattiche non vengono gestiti. Entrambe le operazioni cancellano la cronologia di annullamento. Alcuni dettagli tecnici restano in cinese.

---

## Español

### v1.3.0 · Seguimiento de perfiles, estado físico y preferencias

- En Steam Windows 27314995 abre una ficha y pulsa F8 o activa el seguimiento automático. Se lee el UID sin capturas ni OCR. En Game Pass usa la búsqueda en la lista.
- Vuelve a estimar la CA de los jugadores, revisa los cambios vinculados de CA y PA de jugadores y personal y deshazlos en grupo.

- Se ampliaron los perfiles en vivo y se corrigió la lectura de lesiones. Ajusta por separado el ritmo de partido, la condición física, la fatiga y la moral.
- Edita 24 preferencias del personal en el juego o en la partida guardada sin cambiar la CA ni la PA. Los campos pendientes de verificación son de solo lectura. [Guía de campos en chino](docs/FIELDS.md)

**Historial de versiones** · [Primeros pasos](README.md#español)

- **v1.2.3** — Edición directa de nombres con la opción de deshacer o rehacer los cambios en conjunto. Se han recuperado las opciones de contrato y traspaso para juveniles y reservas que cumplen los requisitos. Se añaden el filtro por club, los recuentos y los motivos de omisión. El cambio de nombre en vivo sigue siendo experimental.
- **v1.2.2** — Ocho idiomas, selección guardada y cambio sin volver a abrir la partida. Se traducen filtros, cargos, atributos, contratos, diálogos y documentación.
- **v1.2.1** — Editor en vivo además del modo local. Filtros combinados, moneda del juego, atributos agrupados y actualización diaria. Traspasos y nuevos idiomas experimentales.
- **v1.2.0-preview.6** — Conexión con doble clic en el proceso o selección e Intro.
- **v1.2.0-preview.5** — Filtros por posición e intervalo, recuento de resultados y conversión de moneda.
- **v1.2.0-preview.4** — Ordenación por edad y retirada automática de la capitanía y subcapitanía al cambiar de club.
- **v1.2.0-preview.3** — Selección conservada al avanzar de día. Edición de perfiles, traspasos e idiomas en pruebas.
- **v1.2.0-preview.2** — Atributos agrupados. Edición en vivo de contratos, posiciones y preferencias del personal ampliada.
- **v1.1.0** — Contratos, sueldos, personalidad, preferencias del personal, idiomas y datos de jugadores.
- **v1.0.1** — Se corrigió la carga de partidas con varias ligas, incluida la prueba del Arsenal con cinco ligas.
- **v1.0.0** — Primera versión local con atributos, posiciones, estimaciones de CA/PA, deshacer y copias verificadas.

> Los traspasos en vivo y la incorporación de idiomas son experimentales y pueden dañar la partida. Usa una copia de prueba. No se gestionan costes, inscripción, alineaciones ni tácticas. Ambas operaciones borran el historial de deshacer. Algunos detalles técnicos aparecen en chino.
