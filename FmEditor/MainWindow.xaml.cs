using FmSave;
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
    Career? career;
    Person? person;
    Role role;
    int home = -1;
    string section = "";
    bool working, switching, byPotential, ascending;
    readonly Dictionary<Field, RadioButton> preferences = [];
    readonly Dictionary<Field, ProgressBar> meters = [];
    bool[] onlyHome = [true, true, false];
    readonly Stack<Change[]> back = new(), forward = new();
    readonly Dictionary<Field, TextBox> boxes = [];
    class Row(Career data, Person item, int ca, int pa, bool edited) : INotifyPropertyChanged
    {
        public Person Item => item;
        public int CA => ca;
        public int PA => pa;
        public bool Edited => edited;
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Update(int current, int potential, bool dirty)
        {
            ca = current; pa = potential; edited = dirty;
            foreach (string property in new[] { nameof(CA), nameof(PA), nameof(Name), nameof(Position) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
        public string Name => (Edited ? "●  " : "") + Item.Name;
        public string Position => (Item.Pending ? "待确认 · " : "") + data.Position(Item);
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
        Mode.ItemsSource = Modes;
        Mode.SelectedIndex = 0;
        Department.SelectedValuePath = Job.SelectedValuePath = nameof(Choice.Label);
        SizeChanged += (_, _) =>
        {
            ListWidth.Width = new GridLength(ActualWidth < 1110 ? 332 : 360);
            Bio.Columns = ActualWidth < 1110 ? 2 : 3;
            Values.Columns = section == "合同" && ActualWidth < 1110 ? 1 : Bio.Columns;
        };
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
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
    void Error(Exception ex) => MessageBox.Show(this, ex.Message, "无法完成操作", MessageBoxButton.OK, MessageBoxImage.Warning);
    bool CanLeave() => career?.Changes.Count is not > 0 || MessageBox.Show(this, "仍有未保存的修改。确定放弃这些修改吗？", "未保存的修改", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (working) { e.Cancel = true; return; }
        CommitFocused();
        e.Cancel = !CanLeave();
    }
    async void OpenClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "FM 生涯存档|*.fm", Title = "打开存档" };
        if (dialog.ShowDialog(this) == true) await Open(dialog.FileName);
    }
    async void Dropped(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1) await Open(files[0]);
    }

    async Task Open(string file)
    {
        if (working) return;
        CommitFocused();
        if (!CanLeave()) return;
        SetBusy("正在读取存档并建立人物索引…");
        try
        {
            var result = await Task.Run(() => new Career(file));
            Attach(result, null);
        }
        catch (Exception ex) { Error(ex); }
        finally { SetBusy(null); }
    }

    void Attach(Career next, Person? selected)
    {
        career = next;
        staff = [];
        back.Clear(); forward.Clear();
        home = next.People.FirstOrDefault(p => p.Role == Role.Manager)?.Team ?? -1;
        FileInfo.Text = next.Club + "    /    " + Path.GetFileName(next.Source);
        FileInfo.ToolTip = next.Source;
        Version.Text = (next.GameDate is { } date ? $"{date:yyyy-MM-dd}    ·    " : "") + "FM " + next.Version + "    ·    " + next.People.Count.ToString("N0") + " 人";
        Welcome.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        onlyHome = [home is >= 0 and < 65535, home is >= 0 and < 65535, false];
        if (selected != null && selected.Team != home) onlyHome[(int)selected.Role] = false;
        Switch(selected?.Role ?? Role.Player, selected?.Id);
    }
    Button Tab(string caption, bool active, Action click, string? icon = null)
    {
        bool primary = icon != null;
        var b = new Button
        {
            Content = caption,
            Tag = icon,
            Padding = primary ? new Thickness(2, 8, 2, 8) : new Thickness(5, 7, 5, 7),
            Margin = primary ? new Thickness(0) : new Thickness(0, 7, 4, 7),
            FontSize = 13,
            Background = ColorOf(!active ? "#00000000" : primary ? "#183953" : "#DCF6ED"),
            Foreground = ColorOf(!active ? "#51677B" : primary ? "#FFFFFF" : "#00765F"),
            BorderBrush = Brushes.Transparent
        };
        b.Click += (_, _) => click();
        return b;
    }
    void Switch(Role r, uint? id = null)
    {
        switching = true;
        role = r;
        Mine.IsChecked = onlyHome[(int)r];
        StaffFilters.Visibility = StaffSummary.Visibility = ShowIf(r == Role.Staff);
        if (r == Role.Staff)
        {
            var target = id.HasValue ? career!.People.FirstOrDefault(p => p.Id == id) : null;
            var group = target?.Pending == true ? Pending : target?.Department ?? (Mine.IsChecked == true ? Main : All);
            UpdateMenus(group, AnyJob);
        }
        Navigation.Children.Clear();
        foreach (var item in Enum.GetValues<Role>())
            Navigation.Children.Add(Tab(Label(item), role == item, () => Switch(item),
                item switch { Role.Player => "\uE77B", Role.Staff => "\uE716", _ => "\uE734" }));
        Mine.Visibility = ShowIf(role != Role.Manager && home is >= 0 and < 65535);
        RosterTitle.Text = r == Role.Player ? "姓名 / 位置" : "姓名 / 岗位";
        Search.Clear();
        section = "";
        switching = false;
        Filter(id);
        Refresh();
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
        ascending = byPotential == (sender == SortPA) && !ascending;
        byPotential = sender == SortPA;
        Filter();
    }
    void Filter(uint? id = null)
    {
        if (career == null) return;
        string query = Search.Text.Trim();
        var dirty = career.Changes.Select(c => c.Person).ToHashSet();
        bool Match(Person p) => query.Length == 0 || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            p.FullName.Contains(query, StringComparison.OrdinalIgnoreCase) || p.Id.ToString() == query ||
            p.Position.Contains(query, StringComparison.OrdinalIgnoreCase) || TeamName(p).Contains(query, StringComparison.OrdinalIgnoreCase);
        var team = SelectedTeam;
        var job = SelectedJob;
        bool mine = Mine.IsChecked == true;
        var source = role == Role.Staff ? staff.Where(p => Includes(p, team) && (job == AnyJob || p.Position == job)) :
            career.People.Where(p => p.Role == role && (role == Role.Manager || !mine || p.Team == home));
        var rows = source.Where(Match)
            .Select(p => new Row(career, p, career.Current(p), career.Potential(p), dirty.Contains(p))).ToList();
        var arrow = ascending ? " ↑" : " ↓";
        SortCA.Content = "CA" + (byPotential ? "" : arrow);
        SortPA.Content = "PA" + (byPotential ? arrow : "");
        string key = byPotential ? "PA" : "CA";
        Count.Text = $"{rows.Count:N0} 人    ·    {key} {(ascending ? "升序" : "降序")}";
        var view = new System.Windows.Data.ListCollectionView(rows);
        view.SortDescriptions.Add(new SortDescription(key, ascending ? ListSortDirection.Ascending : ListSortDirection.Descending));
        view.SortDescriptions.Add(new SortDescription("Item.Name", ListSortDirection.Ascending));
        view.IsLiveSorting = true;
        Roster.ItemsSource = view;
        Roster.SelectedItem = rows.FirstOrDefault(x => x.Item.Id == id) ?? view.Cast<Row>().FirstOrDefault();
        if (Roster.SelectedItem != null) Roster.ScrollIntoView(Roster.SelectedItem);
        else Blank();
    }
    void Blank()
    {
        person = null;
        Details.Visibility = Visibility.Collapsed;
        Empty.Visibility = Visibility.Visible;
        EmptyMessage.Text = role == Role.Staff && Search.Text.Trim().Length == 0 && SelectedJob != AnyJob ?
            $"未找到「{SelectedJob}」的任职记录" : "未找到匹配记录";
        boxes.Clear(); meters.Clear(); preferences.Clear();
        Reset.IsEnabled = false;
    }
    void SelectPerson(object sender, SelectionChangedEventArgs e)
    {
        if (Roster.SelectedItem is not Row row) { Blank(); return; }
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
        if (!Sections(p).Contains(section)) section = Preferred(p);
        Draw();
    }

    IEnumerable<string> Sections(Person p)
    {
        if (role == Role.Staff && p.Department is Coaching or Medical or Recruitment) yield return "岗位重点";
        foreach (var group in Career.Fields(p).Skip(2).Select(f => f.Group).Distinct()) yield return group;
        foreach (var extra in new[] { "合同", "语言" })
            if (!Career.Fields(p).Any(f => f.Group == extra)) yield return extra;
        yield return "档案";
    }

    void Draw()
    {
        if (person == null) return;
        Bio.Columns = ActualWidth < 1110 ? 2 : 3;
        Values.Columns = section == "合同" && ActualWidth < 1110 ? 1 : Bio.Columns;
        Values.Children.Clear(); Bio.Children.Clear(); Tabs.Children.Clear(); Abilities.Children.Clear(); boxes.Clear(); meters.Clear(); preferences.Clear();
        var fields = Career.Fields(person);
        foreach (string group in Sections(person))
            Tabs.Children.Add(Tab(group == "岗位" ? "岗位偏好" : group, section == group, () => { section = group; Draw(); }));
        foreach (var f in fields.Take(2)) Abilities.Children.Add(Input(person, f));
        Bio.Visibility = ShowIf(section == "档案");
        if (section == "档案") Profile(person);
        else
        {
            var current = section == "岗位重点" ? KeyFields(person) : fields.Where(f => f.Group == section || (section == "管理" && f.Name == "适应性"));
            foreach (var f in current) Values.Children.Add(Input(person, f));
        }
        ShowEmployment(person);
        FieldHint.Text = section switch
        {
            "位置" => "熟练度为 1–20，列表显示最高的位置，可并列。修改位置不联动 CA / PA。",
            "岗位" => "点选圆圈将该岗位偏好设为 20，其他满分降至 19。也可分别输入 1–20，保留并列。当前任职不变。",
            "语言" when Values.Children.Count == 0 => "未识别到可安全编辑的语言记录。",
            "语言" => "已有语言熟练度 1–10。带 ＋ 的项目为可追加语言，0 表示不添加。母语可能由国籍决定。新增为实验功能，请保留原档。",
            "合同" when Values.Children.Count == 0 => "未识别到可编辑的常规合同。租借、待确认或特殊合同不开放写入。",
            "合同" => "日期按 yyyy-MM-dd 输入，须覆盖存档日期。周薪用英镑整数，游戏显示的其他币种需先换算。仅修改当前合同。",
            "资料" => "声誉范围 0–10000，本土和当前声誉顺序为推断。" + (person.Role == Role.Player ? "参考金额可能与估值或要价有关，游戏可能重算。" : ""),
            "个性" => "隐藏个性值为 1–20，字段次序由存档样本推断。修改不会联动 CA / PA。",
            _ => ""
        };
        FieldHint.Visibility = ShowIf(FieldHint.Text.Length > 0);
        Scroll.ScrollToTop();
        Refresh();
    }

    UIElement Input(Person p, Field f)
    {
        var box = new TextBox
        {
            Text = f.Format(career!.Value(p, f)),
            Style = (Style)FindResource("Number"),
            Width = f.Kind == Storage.Date ? 111 : f.Kind == Storage.Money ? 100 : f.Max >= 1000 ? 70 : f.Index < 0 ? 65 : 47,
            Height = f.Index < 0 ? 39 : 33,
            FontSize = f.Index < 0 ? 20 : 16,
            MaxLength = f.Kind == Storage.Date ? 10 : Math.Max(3, f.Max.ToString().Length),
            IsUndoEnabled = false,
            Tag = (p, f),
            ToolTip = "原值 " + f.Format(career.Original(p, f)) + "    ·    " + f.Range
        };
        System.Windows.Automation.AutomationProperties.SetName(box, f.Name);
        boxes[f] = box;
        box.GotKeyboardFocus += (_, _) => box.Dispatcher.BeginInvoke(new Action(box.SelectAll));
        box.TextChanged += (_, _) =>
        {
            if (box.IsKeyboardFocused && box.Text != f.Format(career.Value(p, f)))
            {
                Save.IsEnabled = true;
                Status.Text = "按 Enter 或移出输入框确认修改。";
            }
        };
        box.LostKeyboardFocus += (_, _) => Commit(box);
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { box.Text = f.Format(career.Value(p, f)); Refresh(); box.SelectAll(); e.Handled = true; }
            if (e.Key == Key.Enter) { Commit(box); box.SelectAll(); e.Handled = true; }
        };
        var dock = new DockPanel();
        DockPanel.SetDock(box, Dock.Right); dock.Children.Add(box);
        if (f.Group == "岗位")
        {
            var radio = new RadioButton { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0), ToolTip = "首选" + f.Name, GroupName = "PreferredRole" };
            System.Windows.Automation.AutomationProperties.SetName(radio, "首选" + f.Name);
            radio.Click += (_, _) => { if (person == p) Apply(career.Prefer(p, f)); };
            preferences[f] = radio;
            dock.Children.Add(radio);
        }
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, f.Max > 200 ? 6 : 12, 0) };
        label.Children.Add(new TextBlock
        {
            Text = FieldLabel(f),
            FontWeight = f.Index < 0 ? FontWeights.SemiBold : FontWeights.Normal,
            FontSize = 13.5,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = f.Name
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
        label.Children.Add(meter);
        meters[f] = meter;
        dock.Children.Add(label);
        return new Border
        {
            Child = dock,
            CornerRadius = new CornerRadius(9),
            Margin = new Thickness(4),
            Padding = f.Index < 0 ? new Thickness(14, 10, 12, 10) : new Thickness(12, 8, 9, 8),
            Background = ColorOf(f.Index == -1 ? "#E1F7F0" : f.Index == -2 ? "#F0EEFC" : "#F5F8FB")
        };
    }

    static string FieldLabel(Field f) => f.Kind == Storage.Language && f.Min == 0 ? "＋ " + f.Name : f.Name switch
    {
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
        if (career == null || person != p) return;
        int old = career.Value(p, f);
        if (!f.TryParse(box.Text, out int v))
        {
            box.Text = f.Format(old); Refresh();
            Status.Text = $"{f.Name} 输入要求为{f.Range}，已恢复为 {f.Format(old)}。";
            Estimate.Text = Status.Text;
            Estimate.Foreground = ColorOf("#AD4900");
            Estimate.Visibility = Visibility.Visible;
            return;
        }
        box.Text = f.Format(v);
        if (old == v) { Refresh(); return; }
        var plan = career.Plan(p, f, v, (AbilityMode)Mode.SelectedIndex);
        Apply(plan.Edits);
        Estimate.Text = plan.Note;
        Estimate.Foreground = ColorOf(plan.Overflow ? "#AD4900" : "#007768");
        Estimate.Visibility = ShowIf(plan.Note.Length > 0);
    }
    void Apply(Change[] edits)
    {
        if (edits.Length == 0) return;
        foreach (var c in edits) career!.Set(c.Person, c.Field, c.After);
        Estimate.Visibility = Visibility.Collapsed;
        back.Push(edits); forward.Clear();
        Refresh();
    }

    void Refresh()
    {
        if (career == null) return;
        int n = career.Changes.Count;
        Save.IsEnabled = Changes.IsEnabled = n > 0;
        Changes.Content = $"查看变更（{n}）";
        Undo.IsEnabled = back.Count > 0; Redo.IsEnabled = forward.Count > 0;
        Reset.IsEnabled = career.Changes.Any(c => c.Person == person);
        var bad = career.Changes.Select(c => c.Person).FirstOrDefault(p => career.Current(p) > career.Potential(p));
        var invalid = career.Changes.Select(c => c.Person).Distinct().FirstOrDefault(p => career.ContractError(p) != null);
        if (bad != null || invalid != null) Save.IsEnabled = false;
        Status.Foreground = ColorOf(!Save.IsEnabled && n > 0 ? "#AE480D" : "#007767");
        StateIcon.Text = bad != null || invalid != null ? "\uE7BA" : n == 0 ? "\uE73E" : "\uE70F";
        StateIcon.Foreground = Status.Foreground;
        Status.Text = invalid != null ? invalid.Name + " 的" + career.ContractError(invalid) : bad != null ? $"{bad.Name} 的 CA 超过 PA {career.Current(bad) - career.Potential(bad)} 点，请调整后另存。" : n == 0 ? "没有待保存的修改    ·    原档受保护" : $"已修改 {career.Changes.Select(c => c.Person).Distinct().Count()} 人，共 {n} 项    ·    另存后生效";
        if (person == null) return;
        int gap = career.Potential(person) - career.Current(person);
        Growth.Text = gap >= 0 ? $"成长空间   +{gap}" : $"CA 超出 PA   {-gap}";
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
            meters[f].Value = v;
            meters[f].Foreground = ColorOf(changed ? "#E5A126" : f.Index == -2 ? "#806ADB" : f.Index == -1 || v >= 15 ? "#0CAA8D" : v >= 10 ? "#6B99C6" : "#A6B8C8");
            box.Text = f.Format(v);
            box.Background = ColorOf(changed ? "#FFF2CB" : "#FFFFFF");
            box.BorderBrush = ColorOf(changed ? "#DF9C23" : "#DCE4EB");
            box.Foreground = ColorOf(f.Index == -2 ? "#514797" : v >= 15 ? "#007768" : "#233D51");
        }
        UpdateSubtitle(person); ShowEmployment(person);
        if (Roster.SelectedItem is Row row)
        {
            row.Update(career.Current(person), career.Potential(person), Reset.IsEnabled);
        }
    }
    void History(bool redo)
    {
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
        if (edits[0].Field.Index >= 0) section = edits[0].Field.Group;
        Estimate.Visibility = Visibility.Collapsed;
        Draw();
    }
    void ResetClick(object s, RoutedEventArgs e) => Apply(career!.Changes.Where(c => c.Person == person).Select(c => new Change(c.Person, c.Field, c.After, c.Before)).ToArray());
    void UndoClick(object s, RoutedEventArgs e) => History(false);
    void RedoClick(object s, RoutedEventArgs e) => History(true);
    void ReviewClick(object s, RoutedEventArgs e) => Review(false);
    bool Review(bool save)
    {
        var dialog = new Window { Owner = this, Title = save ? "确认另存新档" : "待保存的修改", Width = 610, Height = 440, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = ColorOf("#F1F4F8"), FontFamily = FontFamily, FontSize = 14 };
        dialog.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/FmEditor;component/Theme.xaml", UriKind.Relative) });
        var root = new DockPanel { Margin = new Thickness(18) };
        dialog.Content = root;
        var head = new TextBlock { Text = $"{career!.Changes.Count} 项变更    ·    {Path.GetFileName(career.Source)}", FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        DockPanel.SetDock(actions, Dock.Bottom); root.Children.Add(actions);
        actions.Children.Add(new Button { Content = "返回编辑", IsCancel = true });
        if (save)
        {
            var ok = new Button { Content = "选择保存位置", Style = (Style)FindResource("Action"), Margin = new Thickness(10, 0, 0, 0) };
            ok.Click += (_, _) => dialog.DialogResult = true; actions.Children.Add(ok);
        }
        if (career.Changes.Any(c => c.Field.Kind == Storage.Language && c.Before == 0))
        {
            var warning = new TextBlock { Text = "本次会追加语言记录。该功能处于实验阶段，请保留原档，在游戏中载入并推进日期核对。", Foreground = ColorOf("#A44D0A"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(warning, Dock.Top); root.Children.Add(warning);
        }
        var list = new ListBox { ItemsSource = career.Changes.OrderBy(c => c.Person.Name).Select(c => $"{c.Person.Id}    {c}").ToList() };
        root.Children.Add(list);
        return dialog.ShowDialog() == true;
    }
    async void SaveClick(object s, RoutedEventArgs e) => await SaveCopy();
    async Task SaveCopy()
    {
        CommitFocused();
        if (career == null || career.Changes.Count == 0 || !Save.IsEnabled || !Review(true)) return;
        var original = career.Source;
        var picker = new SaveFileDialog
        {
            Filter = "FM 生涯存档|*.fm",
            DefaultExt = ".fm",
            InitialDirectory = Path.GetDirectoryName(original),
            FileName = Path.GetFileNameWithoutExtension(original) + "_修改版.fm",
            OverwritePrompt = false
        };
        if (picker.ShowDialog(this) != true) return;
        SetBusy("正在另存并逐项回读校验…");
        try
        {
            string destination = picker.FileName;
            await Task.Run(() => career.SaveAs(destination));
            var next = await Task.Run(() => new Career(destination));
            Attach(next, person);
            Status.Text = "新档已生成，回读通过。请在 FM27 中载入核对。";
        }
        catch (Exception ex) { Error(ex); }
        finally { SetBusy(null); }
    }
    async void Hotkey(object s, KeyEventArgs e)
    {
        if (working || !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        if (Keyboard.FocusedElement == Search && e.Key is Key.Z or Key.Y) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.O: OpenClick(this, e); break;
            case Key.F: Search.Focus(); Search.SelectAll(); break;
            case Key.S: await SaveCopy(); break;
            case Key.Z: History(false); break;
            case Key.Y: History(true); break;
            default: e.Handled = false; break;
        }
    }
}
