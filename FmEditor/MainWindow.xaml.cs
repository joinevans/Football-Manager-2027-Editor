using FmSave;
using FmLive;
using static FmSave.StaffDirectory;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.ComponentModel;

namespace FmEditor;

public partial class MainWindow : Window
{
    IPersonSource? career;
    LiveSession? Live => career as LiveSession;
    Person? person;
    Role role;
    int home = -1;
    string section = "";
    bool working, switching, ascending;
    string sortKey = nameof(Row.CA);
    readonly Dictionary<Field, RadioButton> preferences = [];
    readonly Dictionary<Field, ProgressBar> meters = [];
    bool[] onlyHome = [true, true, false];
    readonly Stack<Change[]> back = new(), forward = new();
    readonly Dictionary<Field, TextBox> boxes = [];
    class Row(IPersonSource data, Person item, int ca, int pa, bool edited) : INotifyPropertyChanged
    {
        public Person Item => item;
        public int? Age => data.Age(Item);
        public bool MissingAge => !Age.HasValue;
        public int CA => ca;
        public int PA => pa;
        public bool Edited => edited;
        public event PropertyChangedEventHandler? PropertyChanged;
        public void UpdateLanguage() => PropertyChanged?.Invoke(this, new(nameof(Position)));
        public void Update(int current, int potential, bool dirty)
        {
            ca = current; pa = potential; edited = dirty;
            foreach (string property in new[] { nameof(Age), nameof(MissingAge), nameof(CA), nameof(PA), nameof(Name), nameof(ShortName), nameof(Position) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
        public string Name => (Edited ? "●  " : "") + Item.Name;
        public string Position => (Item.Pending ? Chinese ? "待确认 · " : T("待确认") + " · " : "") + PositionText(data.Position(Item));
        public string ShortName => Initials(Item.Name);
        public string Accent => Palette(Item.Role == Role.Player ? "球员" : Item.Department).Accent;
        public string Tint => Palette(Item.Role == Role.Player ? "球员" : Item.Department).Tint;
    }
    static SolidColorBrush ColorOf(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    static Visibility ShowIf(bool ok) => ok ? Visibility.Visible : Visibility.Collapsed;
    static string Label(Role r) => r switch { Role.Manager => "我的教练", Role.Player => "球员", _ => "职员" };

    public MainWindow()
    {
        InitializeComponent();
        InitCurrency();
        InitLanguage();
        Department.SelectedValuePath = Job.SelectedValuePath = nameof(Choice.Label);
        SizeChanged += (_, _) =>
        {
            ModeTitle.Visibility = ShowIf(Chinese || ActualWidth >= 1200);
            ListWidth.Width = new GridLength(ActualWidth < 1110 ? 332 : 360);
            Bio.Columns = ActualWidth < 1110 ? 2 : 3;
            Values.Columns = section == "合同" && ActualWidth < 1110 ? 1 : Bio.Columns;
        };
        var work = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, work.Width);
        MinHeight = Math.Min(MinHeight, work.Height);
        Width = Math.Min(Width, work.Width);
        Height = Math.Min(Height, work.Height);
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder.Parent != null && !File.Exists(Path.Combine(folder.FullName, "Fm2027.slnx"))) folder = folder.Parent;
        var directory = folder.Parent == null ? Environment.CurrentDirectory : folder.FullName;
        try
        {
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*.fm").OrderByDescending(f => f.LastWriteTime).Take(4))
            {
                var button = new Button { Content = file.Name, Tag = "\uE8A5", ToolTip = file.FullName, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 4) };
                button.Click += async (_, _) => await Open(file.FullName);
                LocalFiles.Children.Add(button);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        LocalTitle.Visibility = ShowIf(LocalFiles.Children.Count > 0);
        if (Application.Current is App) Loaded += async (_, _) => { if (Environment.GetCommandLineArgs().Skip(1).FirstOrDefault() is string f) await Open(f); };
    }

    void SetBusy(string? message)
    {
        working = message != null;
        Shell.IsEnabled = !working;
        Busy.Visibility = ShowIf(working);
        Progress.Text = message ?? "";
    }
    void Error(Exception ex) => MessageBox.Show(this, Diagnostic(ex.Message), T("无法完成操作"), MessageBoxButton.OK, MessageBoxImage.Warning);
    bool CanLeave()
    {
        if (Live != null) return ConfirmDisconnect();
        return career is not Career { Changes.Count: > 0 } || MessageBox.Show(this, T("仍有未保存的修改。确定放弃这些修改吗？"),
            T("未保存的修改"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    }
    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (working) { e.Cancel = true; return; }
        CommitFocused();
        e.Cancel = !CanLeave();
        if (!e.Cancel) { watcher.Stop(); ConfigureProfileFollow(null); syncing?.Cancel(); Live?.Dispose(); }
    }
    async void OpenClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = Chinese ? "FM 生涯存档|*.fm" : "FM27 (*.fm)|*.fm", Title = T("打开存档") };
        if (dialog.ShowDialog(this) == true) await Open(dialog.FileName);
    }
    async void Dropped(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1) await Open(files[0]);
    }

    async Task Open(string file)
    {
        if (working || Live != null) return;
        CommitFocused();
        if (!CanLeave()) return;
        SetBusy(T("正在读取存档并建立人物索引…"));
        try
        {
            var result = await Task.Run(() => new Career(file));
            Attach(result, null);
        }
        catch (Exception ex) { Error(ex); }
        finally { SetBusy(null); }
    }

    void Attach(IPersonSource next, Person? selected)
    {
        career = next;
        if (selected == null) playerFilter = PlayerFilter.Empty;
        UpdateCurrency();
        staff = [];
        back.Clear(); forward.Clear();
        var manager = next is LiveSession game ? game.Manager : next.People.FirstOrDefault(p => p.Role == Role.Manager);
        home = manager?.Team ?? -1;
        ShowMode();
        if (next is Career file)
        {
            FileInfo.Text = file.Club + "    /    " + Path.GetFileName(file.Source);
            FileInfo.ToolTip = file.Source;
            SetFileVersion(file);
        }
        Welcome.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        onlyHome = [HasHome, HasHome, false];
        if (selected != null && selected.Team != home) onlyHome[(int)selected.Role] = false;
        Switch(selected?.Role ?? Role.Player, selected?.Id);
    }
    void SetFileVersion(Career file) =>
        Version.Text = (file.GameDate is { } date ? $"{date:yyyy-MM-dd}    ·    " : "") + "FM " + file.Version + "    ·    " + file.People.Count.ToString("N0") + (Chinese ? " 人" : "");

    Button Tab(string caption, bool active, Action click, string? icon = null)
    {
        bool primary = icon != null;
        var b = new Button
        {
            Content = T(caption),
            Tag = icon,
            Padding = primary ? new Thickness(2, 8, 2, 8) : new Thickness(11, 8, 11, 8),
            Margin = primary ? new Thickness(0) : new Thickness(0, 7, 4, 7),
            FontSize = Chinese ? 14 : 12,
            Background = ColorOf(!active ? "#00000000" : primary ? "#183953" : "#DCF6ED"),
            Foreground = ColorOf(!active ? "#51677B" : primary ? "#FFFFFF" : "#00765F"),
            BorderBrush = Brushes.Transparent
        };
        b.Click += (_, _) => click();
        return b;
    }
    void Switch(Role r, uint? id = null) => SwitchView(r, id, null);

    void SwitchView(Role r, uint? id, Person? require)
    {
        switching = true;
        role = r;
        if (r == Role.Player && id != null && playerFilter.Active &&
            career!.People.FirstOrDefault(p => p.Role == r && p.Id == id) is { } targetPlayer &&
            !playerFilter.Matches(career, targetPlayer)) playerFilter = PlayerFilter.Empty;
        UpdateFilterBar();
        Mine.IsChecked = onlyHome[(int)r];
        StaffFilters.Visibility = StaffSummary.Visibility = ShowIf(r == Role.Staff);
        if (r == Role.Staff)
        {
            var target = id.HasValue ? career!.People.FirstOrDefault(p => p.Id == id) : null;
            var group = target?.Pending == true ? Pending : target?.Department ?? (Mine.IsChecked == true ? Main : All);
            UpdateMenus(group, AnyJob);
        }
        BuildNavigation();
        Search.Clear();
        section = "";
        switching = false;
        Filter(id, require);
        Refresh();
    }

    void BuildNavigation()
    {
        UpdateFilterBar();
        Navigation.Children.Clear();
        foreach (var item in Enum.GetValues<Role>())
            Navigation.Children.Add(Tab(Label(item), role == item, () => Switch(item),
                item switch { Role.Player => "\uE77B", Role.Staff => "\uE716", _ => "\uE734" }));
        Mine.Visibility = ShowIf(role != Role.Manager && HasHome);
        RosterTitle.Text = role == Role.Player ? T("姓名 / 位置") : T("姓名 / 岗位");
    }

    void SearchChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Shortcut.Visibility = ShowIf(Search.Text.Length == 0);
        Clear.Visibility = ShowIf(Search.Text.Length != 0);
        if (career != null && !switching) Filter();
    }
    void FilterClick(object sender, RoutedEventArgs e)
    {
        onlyHome[(int)role] = Mine.IsChecked == true;
        if (role == Role.Staff) UpdateMenus(SelectedTeam, SelectedJob);
        Filter(person?.Id);
    }
    void SortClick(object sender, RoutedEventArgs e)
    {
        string next = sender == SortAge ? nameof(Row.Age) : sender == SortPA ? nameof(Row.PA) : nameof(Row.CA);
        ascending = sortKey == next ? !ascending : next == nameof(Row.Age);
        sortKey = next;
        Filter();
    }
    IEnumerable<Person> Query(IPersonSource data, PlayerFilter criteria)
    {
        string query = Search.Text.Trim();
        bool byBirthday = DateOnly.TryParseExact(query, "yyyy-M-d", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var birthday);
        bool Match(Person p) => query.Length == 0 || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            p.FullName.Contains(query, StringComparison.OrdinalIgnoreCase) || p.Id.ToString() == query || byBirthday && p.Birthday == birthday ||
            PositionText(data.Position(p)).Contains(query, StringComparison.OrdinalIgnoreCase) || TeamName(p).Contains(query, StringComparison.OrdinalIgnoreCase);
        var team = SelectedTeam;
        var job = SelectedJob;
        bool mine = Mine.IsChecked == true;
        var source = role == Role.Staff ? staff.Where(p => Includes(p, team) && (job == AnyJob || p.Position == job)) :
            data.People.Where(p => p.Role == role && (role == Role.Manager || !mine || p.Team == home));
        if (role == Role.Player && criteria.Active) source = source.Where(p => criteria.Matches(data, p));
        return query.Length == 0 ? source : source.Where(Match);
    }
    void UpdateCount(int count)
    {
        var arrow = ascending ? " ↑" : " ↓";
        SortAge.Content = Chinese ? "Age" + (sortKey == nameof(Row.Age) ? arrow : "") : T("年龄") + (sortKey == nameof(Row.Age) ? arrow : "");
        SortCA.Content = "CA" + (sortKey == nameof(Row.CA) ? arrow : "");
        SortPA.Content = "PA" + (sortKey == nameof(Row.PA) ? arrow : "");
        string label = sortKey == nameof(Row.Age) ? "年龄" : sortKey;
        Count.Text = !Chinese ? $"{count:N0}   ·   {T(label)}{arrow}" : $"{count:N0} 人    ·    {label} {(ascending ? "升序" : "降序")}";
        Count.ToolTip = null;
        ScanSummary.Visibility = ShowIf(Live != null && role != Role.Manager);
        if (Live is { } session && role != Role.Manager)
        {
            var stats = role == Role.Player ? session.PlayerStats : session.StaffStats;
            Count.Text = $"{T("当前显示")} {count:N0}   ·   {T(label)}{arrow}";
            ScanSummary.Text = $"{T("已扫描")} {stats.Slots:N0}  ·  {T("已识别")} {stats.Recognized:N0}  ·  {T("已跳过")} {stats.Skipped:N0}";
            Count.ToolTip = ScanSummary.ToolTip = $"{T("当前显示")} {count:N0}\n" + ScanReport(session);
        }
    }
    void Filter(uint? id = null, Person? restore = null)
    {
        if (career == null) return;
        var dirty = (career as Career)?.Changes.Select(c => c.Person).ToHashSet();
        var rows = Query(career, playerFilter)
            .Select(p => new Row(career, p, career.Current(p), career.Potential(p), dirty?.Contains(p) == true)).ToList();
        UpdateCount(rows.Count);
        var view = new System.Windows.Data.ListCollectionView(rows);
        if (sortKey == nameof(Row.Age))
            view.SortDescriptions.Add(new SortDescription(nameof(Row.MissingAge), ListSortDirection.Ascending));
        view.SortDescriptions.Add(new SortDescription(sortKey, ascending ? ListSortDirection.Ascending : ListSortDirection.Descending));
        view.SortDescriptions.Add(new SortDescription("Item.Name", ListSortDirection.Ascending));
        // WPF live sorting creates observers per item. Avoid that cost for full-world searches.
        view.IsLiveSorting = Live == null || rows.Count <= 10000;
        Roster.ItemsSource = view;
        if (restore == null)
            Roster.SelectedItem = rows.FirstOrDefault(x => x.Item.Id == id) ?? view.Cast<Row>().FirstOrDefault();
        else
        {
            var matches = rows.Where(x => x.Item.Id == restore.Id && x.Item.Role == restore.Role &&
                x.Item.Birthday == restore.Birthday && x.Item.FullName == restore.FullName).Take(2).ToArray();
            Roster.SelectedItem = matches.Length == 1 ? matches[0] : null;
        }
        if (Roster.SelectedItem != null) Roster.ScrollIntoView(Roster.SelectedItem);
        else
        {
            Blank();
            if (restore != null) EmptyMessage.Text = T("当前筛选下无法唯一识别原人物，请重新选择");
        }
    }
    void Blank()
    {
        person = null;
        Details.Visibility = Visibility.Collapsed;
        Empty.Visibility = Visibility.Visible;
        EmptyMessage.Text = Chinese && role == Role.Staff && Search.Text.Trim().Length == 0 && SelectedJob != AnyJob ?
            $"未找到「{SelectedJob}」的任职记录" : T("未找到匹配记录");
        boxes.Clear(); meters.Clear(); preferences.Clear();
        Reset.IsEnabled = LiveRefresh.IsEnabled = false;
    }
    void SelectPerson(object sender, SelectionChangedEventArgs e)
    {
        if (Roster.SelectedItem is not Row row) { Blank(); return; }
        if (Live is { } session && !ReadLive(session, row.Item)) return;
        person = row.Item;
        Details.Visibility = Visibility.Visible;
        Empty.Visibility = Visibility.Collapsed;
        var p = person;
        TitleName.Text = p.Name; TitleName.ToolTip = p.FullName;
        Initial.Text = row.ShortName;
        Badge.Background = ColorOf(row.Tint);
        Initial.Foreground = ColorOf(row.Accent);
        Estimate.Visibility = Visibility.Collapsed;
        UpdateSubtitle(p);
        Draw();
    }

    IEnumerable<string> Sections(Person p)
    {
        if (role == Role.Staff && p.Department is Coaching or Medical or Recruitment) yield return "岗位重点";
        foreach (var group in Career.Fields(p).Skip(2).Where(f => f.Group != "档案").Select(f => PageFor(f.Group)).Distinct()) yield return group;
        if (p.Role == Role.Player && Live != null) yield return "竞技状态";
        foreach (var extra in new[] { "合同", "语言" })
            if (!Career.Fields(p).Any(f => f.Group == extra)) yield return extra;
        yield return "档案";
    }

    void Draw()
    {
        if (person == null) return;
        bool editable = Live == null || Live.CanEdit;
        Mode.Visibility = ModeLabel.Visibility = ShowIf(editable);
        LiveBar.Visibility = ShowIf(!editable);
        Recalculate.Visibility = ShowIf(editable && person.Role == Role.Player);
        RecoverPlayer.Visibility = ShowIf(person.Role == Role.Player && Live is { CanEdit: true } live &&
            live.ReadOnlyReason(person, Career.Fields(person)[0]) == null);
        if (Live != null) Estimate.Visibility = Visibility.Collapsed;
        if (!Sections(person).Contains(section)) section = Preferred(person);
        Bio.Columns = ActualWidth < 1110 ? 2 : 3;
        Values.Columns = section == "合同" && ActualWidth < 1110 ? 1 : Bio.Columns;
        Values.Children.Clear(); Bio.Children.Clear(); Tabs.Children.Clear(); Abilities.Children.Clear(); boxes.Clear(); meters.Clear(); preferences.Clear();
        var fields = Career.Fields(person);
        foreach (string group in Sections(person))
            Tabs.Children.Add(Tab(group == "岗位" ? "岗位偏好" : group, section == group, () => { section = group; Draw(); }));
        foreach (var f in fields.Take(2)) Abilities.Children.Add(Input(person, f));
        Bio.Visibility = ShowIf(section == "档案");
        GroupBoard.Children.Clear();
        ExtraInfo.Children.Clear();
        GroupBoard.Visibility = ShowIf(IsGrouped);
        if (IsGrouped) DrawGroups(person, fields);
        else if (section == "竞技状态" && Live != null) DrawCondition(Live, person);
        else if (section == "档案") Profile(person);
        else
        {
            var current = section == "岗位重点" ? KeyFields(person) : fields.Where(f => f.Group == section);
            foreach (var f in current) Values.Children.Add(Input(person, f));
        }
        if (section == "语言" && Live is { } game)
        {
            var target = person;
            var reason = game.StructureBlock(target);
            var add = new Button { Content = T("添加语言（实验）"), Tag = "\uE710", Margin = new Thickness(4),
                Foreground = ColorOf("#007762"), BorderBrush = ColorOf("#8ED6C6"), Background = ColorOf("#E9FAF4"),
                ToolTip = reason != null ? Diagnostic(reason) : T("搜索当前生涯的语言库并设置熟练度"), IsEnabled = reason == null };
            add.Click += (_, _) => ChangeList(target, false);
            Values.Children.Add(add);
        }
        ShowEmployment(person);
        FieldHint.Text = section switch
        {
            "竞技状态" => "锐度和体力按百分比输入，最多两位小数。疲劳可为负值，数值越小越轻。调整士气不会消除不满。",
            "执教倾向" => "倾向按 1–20 分显示，数值高低代表不同偏好。修改不联动 CA / PA，也不会直接改变俱乐部预算。",
            "档案" when Live != null => "点击带铅笔的项目修改。点击所属球队选择转会目标（实验），请先备份并暂停游戏。",
            "档案" => "点击带铅笔的项目修改。灰色项目仅供查看。",
            "岗位" when Live != null => "岗位偏好按 1–20 分单项调整，不改变当前任职。最高分可并列。",
            "合同" when Live != null && Values.Children.Count == 0 => "未识别有效的当前合同。请核对是否自由身或合同已变更。",
            "合同" when Live != null => "点击周薪可查看和输入完整金额。开始和签约日期不得晚于游戏日期，到期日不得早于游戏日期。特殊合同可能只读。",
            "语言" when Live != null => "熟练度为 1–10，国籍带来的母语可能另行显示。新增语言为实验功能，仅在暂停的备份副本中使用。",
            "岗位" => "点选圆圈将该岗位偏好设为 20，其他满分降至 19。也可分别输入 1–20，保留并列。当前任职不变。",
            "语言" when Values.Children.Count == 0 => "未识别到可安全编辑的语言记录。",
            "语言" => "已有语言熟练度 1–10。带 ＋ 的项目为可追加语言，0 表示不添加。母语可能由国籍决定。新增为实验功能，请保留原档。",
            "合同" when Values.Children.Count == 0 => "未识别到可编辑的常规合同。租借、待确认或特殊合同不开放写入。",
            "合同" => "日期按 yyyy-MM-dd 输入，须覆盖存档日期。点击周薪，按所选币种输入完整金额。仅修改当前合同。",
            "资料" when Live != null => "声誉范围 0–10000。" + (person.Role == Role.Player ? "点击参考金额可查看完整数值，游戏可能显示估值区间或重新计算。" : ""),
            "资料" => "声誉范围 0–10000，本土和当前声誉顺序为推断。" + (person.Role == Role.Player ? "参考金额可能与估值或要价有关，游戏可能重算。" : ""),
            "个性" when Live != null => "个性范围 1–20。职员的适应性也显示在「职员能力」的管理栏，两处共用同一个数值。",
            "个性" => "隐藏个性值为 1–20，字段次序由存档样本推断。修改不会联动 CA / PA。",
            _ => ""
        };
        FieldHint.Text = PageHint(FieldHint.Text);
        if (section == "档案" && Live?.TransferBlock(person) is { } blocked)
            FieldHint.Text = T("所属球队") + " · " + Diagnostic(blocked);
        FieldHint.Visibility = ShowIf(FieldHint.Text.Length > 0);
        Scroll.ScrollToTop();
        Refresh();
    }

    UIElement Input(Person p, Field f, bool compact = false)
    {
        var box = new TextBox
        {
            Text = f.Format(career!.Value(p, f)),
            Style = (Style)FindResource("Number"),
            Width = compact ? 40 : f.Kind == Storage.Date ? 111 : f.Kind == Storage.Money ? 118 : f.Max >= 1000 ? 70 : f.Index < 0 ? 65 : 47,
            Height = compact ? 28 : f.Index < 0 ? 39 : 33,
            FontSize = f.Index < 0 ? 20 : f.Kind == Storage.Money ? 14 : 16,
            MaxLength = f.Kind == Storage.Date ? 10 : Math.Max(3, f.Max.ToString().Length),
            IsUndoEnabled = false,
            Tag = (p, f),
            ToolTip = T("原值") + " " + f.Format(career.Original(p, f)) + "    ·    " + RangeText(f)
        };
        System.Windows.Automation.AutomationProperties.SetName(box, FieldLabel(f));
        boxes[f] = box;
        if (f.Kind == Storage.Money) BindMoney(p, f, box);
        else if (Live is { } session) ConfigureLiveField(session, p, f, box);
        else BindOfflineInput((Career)career, p, f, box);
        var dock = new DockPanel();
        DockPanel.SetDock(box, Dock.Right); dock.Children.Add(box);
        if (f.Group == "岗位" && Live == null)
        {
            var radio = new RadioButton { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0), ToolTip = Chinese ? "首选" + f.Name : T(f.Name), GroupName = "PreferredRole" };
            System.Windows.Automation.AutomationProperties.SetName(radio, Chinese ? "首选" + f.Name : T(f.Name));
            radio.Click += (_, _) => { if (person == p) Apply(((Career)career).Prefer(p, f)); };
            preferences[f] = radio;
            dock.Children.Add(radio);
        }
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, f.Max > 200 ? 6 : 12, 0) };
        label.Children.Add(new TextBlock
        {
            Text = compact && Chinese ? ShortLabel(f) : FieldLabel(f),
            FontWeight = f.Index < 0 ? FontWeights.SemiBold : FontWeights.Normal,
            FontSize = 14,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = !Chinese ? FieldLabel(f) : f.Kind == Storage.Money ? FieldLabel(f) + "（" + Money.Name + "）" : f.Name
        });
        var meter = new ProgressBar
        {
            Style = (Style)FindResource("Meter"),
            Maximum = f.Max,
            Visibility = ShowIf(f.Group != "合同" && f.Kind != Storage.Money),
            Margin = new Thickness(0, 6, 0, 0),
            IsHitTestVisible = false
        };
        if (f.Index < 0) meter.Background = ColorOf(f.Index == -1 ? "#C1E8DF" : "#DBD8F6");
        if (compact)
        {
            DockPanel.SetDock(label, Dock.Left);
            dock.Children.Add(label);
            meter.VerticalAlignment = VerticalAlignment.Center;
            meter.Margin = new Thickness(0, 0, 10, 0);
            meter.Height = 4;
            dock.Children.Add(meter);
        }
        else
        {
            label.Children.Add(meter);
            dock.Children.Add(label);
        }
        meters[f] = meter;
        return new Border
        {
            Child = dock,
            CornerRadius = new CornerRadius(compact ? 0 : 9),
            Margin = compact ? new Thickness(0) : new Thickness(4),
            BorderThickness = compact ? new Thickness(0, 0, 0, 1) : new Thickness(0),
            BorderBrush = ColorOf("#E9EFF4"),
            Padding = compact ? new Thickness(3, 2, 1, 2) : f.Index < 0 ? new Thickness(14, 10, 12, 10) : new Thickness(12, 8, 9, 8),
            Background = compact ? Brushes.White : ColorOf(f.Index == -1 ? "#E1F7F0" : f.Index == -2 ? "#F0EEFC" : "#F5F8FB")
        };
    }

    void BindOfflineInput(Career career, Person p, Field f, TextBox box)
    {
        box.GotKeyboardFocus += (_, _) => box.Dispatcher.BeginInvoke(new Action(box.SelectAll));
        box.TextChanged += (_, _) =>
        {
            if (box.IsKeyboardFocused && box.Text != f.Format(career.Value(p, f)))
            {
                Save.IsEnabled = true;
                Status.Text = T("按 Enter 或移出输入框确认修改。");
            }
        };
        box.LostKeyboardFocus += (_, _) => Commit(box);
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { box.Text = f.Format(career.Value(p, f)); Refresh(); box.SelectAll(); e.Handled = true; }
            if (e.Key == Key.Enter) { Commit(box); box.SelectAll(); e.Handled = true; }
        };
    }

    internal static string FieldLabel(Field f) => !Chinese ? (f.Kind == Storage.Language && f.Min == 0 ? "+ " : "") + T(f.Kind == Storage.Money ? f.Index == 122 ? "周薪" : "参考金额" : f.Name).Replace("语言 #", T("语言") + " #") : f.Kind == Storage.Language && f.Min == 0 ? "＋ " + f.Name : f.Name switch
    {
        "周薪（英镑）" => "周薪",
        "参考金额（英镑）" => "参考金额",
        "想象力" => "才华（想象力）",
        "决心" => "意志力（决心）",
        "点球" => "罚点球",
        "权威" => "威严（权威）",
        "战术" => "战术指导",
        "培养年轻球员" => "与年轻球员共事",
        "门将扑救" => "守门 · 扑救",
        "门将手控球" => "守门 · 手控球",
        "门将分球" => "守门 · 分球",
        _ => f.Name
    };

    void CommitFocused() { if (Keyboard.FocusedElement is TextBox { Tag: ValueTuple<Person, Field> } box) Commit(box); }
    void Commit(TextBox box)
    {
        var (p, f) = ((Person, Field))box.Tag;
        if (box.IsReadOnly || this.career is not Career career || person != p) return;
        int old = career.Value(p, f);
        if (!f.TryParse(box.Text, out int v))
        {
            box.Text = f.Format(old); Refresh();
            Status.Text = !Chinese ? $"{FieldLabel(f)}  {RangeText(f)} → {f.Format(old)}" : $"{f.Name} 输入要求为{f.Range}，已恢复为 {f.Format(old)}。";
            Estimate.Text = Status.Text;
            Estimate.Foreground = ColorOf("#AD4900");
            Estimate.Visibility = Visibility.Visible;
            return;
        }
        box.Text = f.Format(v);
        if (old == v) { Refresh(); return; }
        var plan = career.Plan(p, f, v, (AbilityMode)Mode.SelectedIndex);
        Apply(plan.Edits);
        ShowEstimate(plan);
    }

    void RecalculateClick(object sender, RoutedEventArgs e)
    {
        if (person is not { Role: Role.Player } target || career is not { } source) return;
        var session = Live;
        var revision = session?.Revision;
        var mode = (AbilityMode)Mode.SelectedIndex;
        try
        {
            var plan = session != null ? session.Reestimate(target, mode) : ((Career)source).Reestimate(target, mode);
            if (plan.Note.Length == 0)
            {
                MessageBox.Show(this, T("同位置有效样本不足，无法估算。"), T("重新估算 CA"));
                return;
            }
            if (plan.Edits.Length == 0) { ShowEstimate(plan); return; }
            var dialog = new LiveDialog(this, T("重新估算 CA"), $"{target.Name}    UID {target.Id}\n{EstimateText(plan)}",
                T("按当前属性和同位置球员估算，结果仅供参考。") + (session == null ? "" : "\n" + T("此操作将直接写入游戏。请确认仍是暂停的同一份生涯。")),
                session == null ? T("确认修改") : T("应用到游戏"));
            if (dialog.ShowDialog() != true || career != source || person != target || revision != session?.Revision) return;
            if (session == null) Apply(plan.Edits);
            else
            {
                session.ApplyEstimate(target, mode, plan);
                if (Roster.Items.IsLiveSorting == false) Filter(restore: target);
                else Draw();
            }
            if (person == target) ShowEstimate(plan);
        }
        catch (Exception ex) { if (session != null) LiveError(session, ex); else Error(ex); }
    }

    internal static string EstimateText(Proposal plan)
    {
        var note = Chinese ? plan.Note : plan.Note.Replace("估算联动", T("估算联动")).Replace("超出当前", ">").Replace(" 点", "").Replace("越界", "±").Replace("，限为", " →").Replace("，", ", ");
        if (note.Length > 0 && plan.Edits.Length == 1 && plan.Edits[0].Field.Index >= 0 && !plan.Overflow)
            note += "   ·   " + T("本次调整未改变取整后的 CA。");
        return note;
    }

    void ShowEstimate(Proposal plan)
    {
        Estimate.Text = EstimateText(plan);
        Estimate.Foreground = ColorOf(plan.Overflow ? "#AD4900" : "#007768");
        Estimate.Visibility = ShowIf(plan.Note.Length > 0);
    }
    void Apply(Change[] edits)
    {
        if (edits.Length == 0 || this.career is not Career career) return;
        foreach (var c in edits) career!.Set(c.Person, c.Field, c.After);
        Estimate.Visibility = Visibility.Collapsed;
        back.Push(edits); forward.Clear();
        if (section == "档案") Draw(); else Refresh();
    }

    void Refresh()
    {
        if (career == null) return;
        if (career is Career file) RefreshOffline(file);
        else RefreshOnline((LiveSession)career);
        if (person == null) return;
        int gap = career.Potential(person) - career.Current(person);
        Growth.Text = !Chinese ? gap >= 0 ? $"{T("成长空间")} +{gap}" : $"CA > PA (+{-gap})" : gap >= 0 ? $"成长空间   +{gap}" : $"CA 超出 PA   {-gap}";
        Growth.Foreground = ColorOf(gap >= 0 ? "#52697B" : "#AE480D");
        if (preferences.Count > 0)
        {
            int highest = preferences.Keys.Max(f => career.Value(person, f));
            bool unique = preferences.Keys.Count(f => career.Value(person, f) == highest) == 1;
            foreach (var (f, r) in preferences) r.IsChecked = unique && career.Value(person, f) == highest;
        }
        foreach (var (f, box) in boxes)
        {
            int v = career.Value(person, f);
            bool changed = v != career.Original(person, f);
            bool unavailable = Live != null && (v < f.Min || v > f.Max);
            meters[f].Value = unavailable ? 0 : v;
            meters[f].Foreground = ColorOf(changed ? "#E5A126" : f.Index == -2 ? "#806ADB" : f.Index == -1 || v >= 15 ? "#0CAA8D" : v >= 10 ? "#6B99C6" : "#A6B8C8");
            if (f.Kind == Storage.Money)
            {
                box.Text = Money.Compact(f, v);
                box.ToolTip = Money.Detail(v) + (changed ? "    " + T("原值") + " " + Money.Detail(career.Original(person, f)) : "") +
                    "\n" + (Live?.ReadOnlyReason(person, f) is string lockReason ? Diagnostic(lockReason) : T("点击或按 Enter 修改完整金额"));
            }
            else box.Text = unavailable ? "—" : f.Format(v);
            box.Background = ColorOf(changed ? "#FFF2CB" : "#FFFFFF");
            box.BorderBrush = ColorOf(changed ? "#DF9C23" : "#DCE4EB");
            box.Foreground = ColorOf(f.Index == -2 ? "#514797" : v >= 15 ? "#007768" : "#233D51");
        }
        TitleName.Text = person.Name;
        TitleName.ToolTip = person.FullName;
        Initial.Text = Initials(person.Name);
        if (Live != null) UpdateLiveHeader(Live);
        UpdateSubtitle(person); ShowEmployment(person);
        if (Roster.SelectedItem is Row row)
        {
            row.Update(career.Current(person), career.Potential(person), Reset.IsEnabled);
            if (role == Role.Player && playerFilter.Active)
            {
                UpdateFilterBar();
                if (!playerFilter.Matches(career, person))
                {
                    Criteria.Text = T("本次修改已超出筛选范围");
                    Criteria.Foreground = ColorOf("#A44D0A");
                    Criteria.ToolTip = playerFilter.Summary() + (Chinese ? "\n保留当前球员，重新筛选时更新名单。" : "");
                }
            }
        }
    }
    void RefreshOffline(Career career)
    {
        int n = career.Changes.Count;
        Save.IsEnabled = Changes.IsEnabled = n > 0;
        Changes.Content = Chinese ? $"查看变更（{n}）" : $"{T("查看变更")} ({n})";
        Undo.IsEnabled = back.Count > 0; Redo.IsEnabled = forward.Count > 0;
        Reset.IsEnabled = career.Changes.Any(c => c.Person == person);
        var bad = career.Changes.Select(c => c.Person).FirstOrDefault(p => career.Current(p) > career.Potential(p));
        var invalid = career.Changes.Select(c => c.Person).Distinct().FirstOrDefault(p => career.ContractError(p) != null);
        if (bad != null || invalid != null) Save.IsEnabled = false;
        Status.Foreground = ColorOf(!Save.IsEnabled && n > 0 ? "#AE480D" : "#007767");
        StateIcon.Text = bad != null || invalid != null ? "\uE7BA" : n == 0 ? "\uE73E" : "\uE70F";
        StateIcon.Foreground = Status.Foreground;
        Status.Text = !Chinese && n > 0 ? invalid != null ? invalid.Name + " · " + T("合同日期") : bad != null ? $"{bad.Name} CA > PA" : $"{T("已修改")} · {n}" : invalid != null ? invalid.Name + " 的" + career.ContractError(invalid) : bad != null ? $"{bad.Name} 的 CA 超过 PA {career.Current(bad) - career.Potential(bad)} 点，请调整后另存。" : n == 0 ? T("没有待保存的修改    ·    原档受保护") : $"已修改 {career.Changes.Select(c => c.Person).Distinct().Count()} 人，共 {n} 项    ·    另存后生效";
    }
    void History(bool redo)
    {
        if (Live is { } session) { LiveHistory(session, redo); return; }
        if (this.career is not Career career) return;
        CommitFocused();
        var from = redo ? forward : back;
        if (!from.TryPop(out var edits)) return;
        foreach (var c in edits) career!.Set(c.Person, c.Field, redo ? c.After : c.Before);
        (redo ? back : forward).Push(edits);
        var who = edits[0].Person;
        if (who != person)
        {
            var existing = Roster.Items.Cast<Row>().FirstOrDefault(x => x.Item == who);
            if (existing != null) { Roster.SelectedItem = existing; Roster.ScrollIntoView(existing); }
            else
            {
                if (who.Team != home) onlyHome[(int)who.Role] = false;
                Switch(who.Role, who.Id);
            }
        }
        if (edits[0].Field.Index >= 0) section = PageFor(edits[0].Field.Group);
        Estimate.Visibility = Visibility.Collapsed;
        Draw();
    }
    void ResetClick(object s, RoutedEventArgs e)
    {
        if (career is Career file)
            Apply(file.Changes.Where(c => c.Person == person).Select(c => new Change(c.Person, c.Field, c.After, c.Before)).ToArray());
    }
    void UndoClick(object s, RoutedEventArgs e) => History(false);
    void RedoClick(object s, RoutedEventArgs e) => History(true);
    void ReviewClick(object s, RoutedEventArgs e) => Review(false);
    bool Review(bool save)
    {
        if (this.career is not Career career)
        {
            if (Live != null) ShowLiveLog(Live);
            return false;
        }
        var dialog = new Window { Owner = this, Title = save ? T("确认另存新档") : T("待保存的修改"), Width = 610, Height = 440, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = ColorOf("#F1F4F8"), FontFamily = FontFamily, FontSize = 14 };
        dialog.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/FmEditor;component/Theme.xaml", UriKind.Relative) });
        var root = new DockPanel { Margin = new Thickness(18) };
        dialog.Content = root;
        var head = new TextBlock { Text = !Chinese ? $"{T("查看变更")} ({career.Changes.Count}) · {Path.GetFileName(career.Source)}" : $"{career!.Changes.Count} 项变更    ·    {Path.GetFileName(career.Source)}", FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        DockPanel.SetDock(actions, Dock.Bottom); root.Children.Add(actions);
        actions.Children.Add(new Button { Content = T("返回编辑"), IsCancel = true });
        if (save)
        {
            var ok = new Button { Content = T("选择保存位置"), Style = (Style)FindResource("Action"), Margin = new Thickness(10, 0, 0, 0) };
            ok.Click += (_, _) => dialog.DialogResult = true; actions.Children.Add(ok);
        }
        if (career.Changes.Any(c => c.Field.Kind == Storage.Language && c.Before == 0))
        {
            var warning = new TextBlock { Text = T("本次会追加语言记录。该功能处于实验阶段，请保留原档，在游戏中载入并推进日期核对。"), Foreground = ColorOf("#A44D0A"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(warning, Dock.Top); root.Children.Add(warning);
        }
        var list = new ListBox { ItemsSource = career.Changes.OrderBy(c => c.Person.Name).Select(c => $"{c.Person.Id}    {ChangeText(c)}").ToList() };
        root.Children.Add(list);
        return dialog.ShowDialog() == true;
    }
    async void SaveClick(object s, RoutedEventArgs e) => await SaveCopy();
    async Task SaveCopy()
    {
        CommitFocused();
        if (Live != null) { SaveHelp(); return; }
        if (this.career is not Career career || career.Changes.Count == 0 || !Save.IsEnabled || !Review(true)) return;
        var original = career.Source;
        var picker = new SaveFileDialog
        {
            Filter = Chinese ? "FM 生涯存档|*.fm" : "FM27 (*.fm)|*.fm",
            DefaultExt = ".fm",
            InitialDirectory = Path.GetDirectoryName(original),
            FileName = Path.GetFileNameWithoutExtension(original) + (Chinese ? "_修改版.fm" : "_edited.fm"),
            OverwritePrompt = false
        };
        if (picker.ShowDialog(this) != true) return;
        SetBusy(T("正在另存并逐项回读校验…"));
        try
        {
            string destination = picker.FileName;
            await Task.Run(() => career.SaveAs(destination));
            var next = await Task.Run(() => new Career(destination));
            Attach(next, person);
            Status.Text = T("新档已生成，回读通过。请在 FM27 中载入核对。");
        }
        catch (Exception ex) { Error(ex); }
        finally { SetBusy(null); }
    }
    async void Hotkey(object s, KeyEventArgs e)
    {
        if (Live != null && e.Key == Key.F8 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (!e.IsRepeat) LocateProfileNow();
            return;
        }
        if (working || Live?.NeedsRefresh == true || !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        if (Keyboard.FocusedElement == Search && e.Key is Key.Z or Key.Y) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.O: if (Live == null) OpenClick(this, e); break;
            case Key.F: Search.Focus(); Search.SelectAll(); break;
            case Key.S: await SaveCopy(); break;
            case Key.Z: History(false); break;
            case Key.Y: History(true); break;
            default: e.Handled = false; break;
        }
    }
}
