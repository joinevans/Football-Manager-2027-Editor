using FmSave;
using FmLive;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static FmSave.StaffDirectory;
using ShapePath = System.Windows.Shapes.Path;

namespace FmEditor;

public partial class MainWindow
{
    const string GridIcon = "M2,2 H9 V9 H2 Z M14,2 H21 V9 H14 Z M2,14 H9 V21 H2 Z M14,14 H21 V21 H14 Z";
    const string BagIcon = "M4,6 H20 Q22,6 22,8 V19 Q22,21 20,21 H4 Q2,21 2,19 V8 Q2,6 4,6 Z M8,6 V3 H16 V6 M2,11 Q12,16 22,11 M12,12 V15";
    const string CoachIcon = "M4,19 L10,3 Q12,0 14,3 L20,19 M2,20 H22 M8,9 H16 M6,14 H18";
    const string ScoutIcon = "M18,10 A8,8 0 1 0 2,10 A8,8 0 1 0 18,10 M16,16 L22,22";
    const string CrossIcon = "M22,12 A10,10 0 1 0 2,12 A10,10 0 1 0 22,12 M7,12 H17 M12,7 V17";
    const string ChartIcon = "M3,20 V13 M9,20 V8 M15,20 V11 M21,20 V3 M1,21 H23";
    const string TimeIcon = "M22,12 A10,10 0 1 0 2,12 A10,10 0 1 0 22,12 M12,5 V12 L17,15";
    const string PeopleIcon = "M8,3 A4,4 0 1 0 8,11 A4,4 0 1 0 8,3 M1,21 Q1,14 8,14 Q15,14 15,21 M16,3 Q22,7 16,11 M17,14 Q22,15 22,21";
    const string StarIcon = "M12,1 L15,8 23,9 17,14 19,22 12,18 5,22 7,14 1,9 9,8 Z";
    public record Choice(string Label, string Shape, string Accent, string Tint, int? Total = null, string? Description = null)
    {
        public string DisplayLabel { get; } = T(Label);
        public string? DisplayDescription { get; } = Description == null ? null : T(Description);
        public string CountLabel => Total?.ToString("N0") ?? "";
        public override string ToString() => DisplayLabel;
    }
    static Choice[] Modes => [
        new("估算 CA，PA 同幅调整","M3,18 L10,11 14,15 22,5 M15,5 H22 V12","#007D69","#DBF6EE",Description:"尽量保留原有成长空间，最高为 200"),
        new("估算 CA，必要时提高 PA","M12,21 V3 M4,11 L12,3 20,11 M3,21 H21","#6352B4","#F0EDFC",Description:"仅在 CA 超过原有 PA 时提高上限"),
        new("手动修改 CA / PA","M3,15 L16,2 22,8 9,21 2,22 Z M13,5 L19,11","#466686","#E6EFF7",Description:"编辑属性时保持能力值不变")
    ];

    static (string Accent, string Tint, string Icon) Palette(string group) => group switch
    {
        Coaching => ("#6351B2", "#F0ECFC", CoachIcon),
        Recruitment => ("#007D69", "#E0F6EE", ScoutIcon),
        Medical => ("#B74B26", "#FFEEE6", CrossIcon),
        Board => ("#346099", "#E6F0FB", BagIcon),
        Pending => ("#9C6503", "#FFF3D0", TimeIcon),
        All => ("#315271", "#EAF0F6", PeopleIcon),
        _ => ("#365978", "#E7EFF8", GridIcon)
    };

    static string Initials(string name)
    {
        var pieces = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (pieces.Length == 0) return "?";
        static string First(string text) => System.Globalization.StringInfo.GetNextTextElement(text);
        return (First(pieces[0]) + (pieces.Length > 1 ? First(pieces[^1]) : "")).ToUpperInvariant();
    }

    static Choice Entry(string text, string group, int count, bool job = false)
    {
        var (accent, tint, icon) = Palette(group);
        if (job)
        {
            if (text == AnyJob) icon = GridIcon;
            else if (text.Contains("分析")) icon = ChartIcon;
            else if (text.StartsWith("首席") || text.EndsWith("主管") || text == "主教练") icon = StarIcon;
            else if (text.EndsWith("总监")) icon = BagIcon;
        }
        return new Choice(text, icon, accent, tint, count);
    }

    string SelectedTeam => Department.SelectedValue as string ?? Main;
    string SelectedJob => Job.SelectedValue as string ?? AnyJob;
    Person[] staff = [];
    bool updatingMenus;
    Choice[] departments = [];

    void UpdateMenus(string team, string job)
    {
        if (career == null) return;
        updatingMenus = true;
        try
        {
            staff = career.People.Where(x => x.Role != Role.Player && (Mine.IsChecked != true || x.Team == home)).ToArray();
            departments = Filters.Select(g => Entry(g, g, staff.Count(p => Includes(p, g)))).ToArray();
            Department.ItemsSource = departments;
            Department.SelectedValue = team;
            PopulateJobs(team, job);
            ShowTeams(team);
        }
        finally { updatingMenus = false; }
    }

    void ShowTeams(string team)
    {
        StaffSummary.Children.Clear();
        foreach (string group in Teams)
        {
            var choice = departments.Single(c => c.Label == group);
            var selected = team == group;
            var button = new Button
            {
                Margin = new Thickness(4, 0, 4, 0),
                Padding = new Thickness(12, 9, 12, 9),
                Background = selected ? ColorOf(choice.Tint) : Brushes.White,
                BorderBrush = selected ? ColorOf(choice.Accent) : ColorOf("#DBE4ED"),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                ToolTip = selected ? T("返回三大团队") : T("筛选") + " " + T(group)
            };
            var dock = new DockPanel();
            var num = new TextBlock
            {
                Text = choice.CountLabel,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = ColorOf(choice.Accent),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(num, Dock.Right);
            dock.Children.Add(num);
            dock.Children.Add(new ShapePath
            {
                Data = Geometry.Parse(choice.Shape),
                Stroke = ColorOf(choice.Accent),
                StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 0, 9, 0)
            });
            dock.Children.Add(new TextBlock { Text = T(group), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            button.Content = dock;
            button.Click += (_, _) => Department.SelectedValue = selected ? Main : group;
            StaffSummary.Children.Add(button);
        }
    }

    void PopulateJobs(string team, string selected)
    {
        var records = staff.Where(p => Includes(p, team)).ToArray();
        var items = new List<Choice> { Entry(AnyJob, team, records.Length, true) };
        foreach (var name in Titles(team, staff))
        {
            var group = records.FirstOrDefault(p => p.Position == name)?.Department ?? team;
            items.Add(Entry(name, group, records.Count(x => x.Position == name), true));
        }
        Job.ItemsSource = items;
        Job.SelectedValue = items.Any(j => j.Label == selected) ? selected : AnyJob;
    }

    void DepartmentChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updatingMenus || switching || role != Role.Staff || career == null) return;
        string team = SelectedTeam;
        updatingMenus = true;
        try { PopulateJobs(team, AnyJob); ShowTeams(team); }
        finally { updatingMenus = false; }
        section = "";
        Filter(person?.Id);
    }
    void JobChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updatingMenus || switching || role != Role.Staff || career == null) return;
        section = "";
        Filter(person?.Id);
    }
    string Preferred(Person p) => p switch
    {
        { Role: Role.Player } => "综合属性",
        { Department: Medical or Recruitment or Coaching } when role == Role.Staff => "岗位重点",
        { Department: Board } => "档案",
        _ => "职员能力"
    };
    // Shortcuts reuse the existing editable fields. They do not change estimate weights.
    static IEnumerable<Field> KeyFields(Person person)
    {
        string names = person.JobCode switch
        {
            58 or 60 or 62 => "数据分析 战术知识 判断球员能力 判断球员潜力 决心 人员管理",
            40 or 48 => "运动科学 理疗 数据分析 人员管理 激励 决心",
            12 or 38 or 46 or 50 => "理疗 运动科学 人员管理 决心 激励 数据分析",
            34 => "门将扑救 门将手控球 门将分球 培养年轻球员 激励 决心",
            26 => "体能 激励 权威 决心 人员管理 运动科学",
            22 => "定位球 战术知识 战术 技术 进攻 防守",
            64 => "培养年轻球员 判断球员潜力 判断球员能力 人员管理 激励 决心",
            _ when person.Department == Recruitment => "判断球员能力 判断球员潜力 判断职员能力 谈判 战术知识 数据分析",
            _ => "战术 战术知识 进攻 防守 技术 控球 体能 人员管理 激励"
        };
        var map = Career.Fields(person).Where(f => f.Index < 100).ToDictionary(f => f.Name);
        return names.Split(' ').Select(name => name == "门将扑救" && map.ContainsKey("守门") ? "守门" : name).Where(map.ContainsKey).Select(name => map[name]);
    }
    void ClearSearch(object sender, RoutedEventArgs e) { Search.Clear(); Search.Focus(); }
    void ClearFilters(object sender, RoutedEventArgs e)
    {
        switching = true; Search.Clear(); section = "";
        if (role == Role.Player) { playerFilter = PlayerFilter.Empty; UpdateFilterBar(); }
        if (role == Role.Staff) UpdateMenus(Mine.IsChecked == true ? Main : All, AnyJob);
        switching = false; Filter();
    }
    bool HasHome => Live == null ? home is >= 0 and < 65535 : home >= 0;
    string TeamName(Person p) => Live != null ? p.TeamName ?? "" : p.Team == home && home is >= 0 and < 65535 ? career!.Club :
        p.TeamName ?? (p.Team is >= 0 and < 65535 ? "球队 " + p.Team : "");
    void UpdateSubtitle(Person p)
    {
        int? age = career!.Age(p);
        string state = p.Pending ? "待确认合同" : p.Role == Role.Player ? "" : p.Department;
        Subtitle.Text = string.Join("   /   ", new[] { T(state), PositionText(career.Position(p)), TeamName(p), age.HasValue ? $"{age} {T("岁")}" : "" }.Where(x => x.Length > 0));
        Subtitle.ToolTip = Subtitle.Text;
        Identity.Text = "ID  " + p.Id;
        Contract.Text = career!.ContractDate(p, true) is { } expiry ? $"{T("合同至")} {expiry:yyyy-MM-dd}" :
            p.Birthday is { } dob ? $"{T("出生于")} {dob:yyyy-MM-dd}" : "";
    }
    void ShowEmployment(Person p)
    {
        Employment.Visibility = ShowIf(section == "岗位重点");
        if (section != "岗位重点") return;
        var details = new List<string>();
        if (p.Pending) details.Add(T("待确认合同"));
        var joined = Live == null ? career!.ContractDate(p, false) : null;
        if (joined is { } start) details.Add($"{T("到任")}  {start:yyyy-MM-dd}");
        else if (Live is { } session && Career.Fields(p).FirstOrDefault(f => f.Index == 123) is { } signed)
            details.Add($"{T("签约日期")}  {signed.Format(session.Value(p, signed))}");
        if (career!.ContractDate(p, true) is { } expiry) details.Add($"{T("合同到期")}  {expiry:yyyy-MM-dd}");
        if (!p.Pending && joined is { } from && career?.GameDate is { } today && today >= from)
        {
            int months = (today.Year - from.Year) * 12 + today.Month - from.Month - (today.Day < from.Day ? 1 : 0);
            details.Add(!Chinese ? $"{months} {T("个月")}" : months < 1 ? "任职不足 1 个月" : months < 12 ? $"已任职 {months} 个月" :
                $"已任职 {months / 12} 年" + (months % 12 > 0 ? $" {months % 12} 个月" : ""));
        }
        EmploymentText.Text = string.Join("     ·     ", details);
        Employment.Visibility = ShowIf(details.Count > 0);
    }
    UIElement FactCard(Person p, IPersonSource source, string label, string? value, Action? action, string? hint)
    {
        if (label is "团队" or "岗位" or "合同识别" or "擅长位置" && value != null) value = PositionText(value);
        label = T(label);
        if (hint != null) hint = Diagnostic(hint);
        string text = string.IsNullOrWhiteSpace(value) ? "—" : value;
        var part = new StackPanel();
        var header = new DockPanel();
        if (action != null)
        {
            var icon = new TextBlock { Style = (Style)FindResource("Icon"), Text = "\uE70F", FontSize = 13,
                Foreground = ColorOf("#00806B") };
            DockPanel.SetDock(icon, Dock.Right);
            header.Children.Add(icon);
        }
        header.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("Caption"), TextWrapping = TextWrapping.Wrap });
        part.Children.Add(header);
        part.Children.Add(new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap });
        if (action == null)
        {
            return new Border { Child = part, Padding = new Thickness(13, 12, 13, 12), Margin = new Thickness(4),
                CornerRadius = new CornerRadius(8), Background = ColorOf("#F4F7FA"), ToolTip = hint };
        }
        var button = new Button { Content = part, Padding = new Thickness(12, 11, 12, 11), Margin = new Thickness(4),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = ColorOf("#F2FBF8"),
            BorderBrush = ColorOf("#C5E9DF"), ToolTip = hint ?? T("修改") + " " + label };
        System.Windows.Automation.AutomationProperties.SetName(button, label);
        button.Click += (_, _) => { if (p == person && source == career) action(); };
        return button;
    }

    // FM27 formation IDs. Only the two primary choices have been identified in the UI.
    static string Formation(byte id) => id switch
    {
        3 => "4-4-2", 4 => "4-3-3 DM " + T("宽阵"), 7 => "4-4-2 ◇ " + T("窄阵"),
        22 => "4-4-2 2DM", 27 => "4-3-2-1 DM AM " + T("窄阵"), 28 => "4-2-4 DM " + T("宽阵"),
        29 => "4-2-3-1 DM AM " + T("宽阵"), 30 => "5-3-2 DM WB", 32 => "4-1-4-1 DM",
        33 => "4-4-1-1 2DM", 35 => "5-2-3 DM " + T("宽阵"), 62 => "4-2-2-2 DM AM " + T("窄阵"),
        63 => "5-2-2-1 DM AM", 64 => "5-2-1-2 DM AM",
        0 => "—", _ => $"{T("未确认")}  #{id}"
    };

    void Profile(Person p)
    {
        var fields = Career.Fields(p);
        var source = career!;
        void Fact(string label, string? value, Action? action = null, string? hint = null) =>
            Bio.Children.Add(FactCard(p, source, label, value, action, hint));
        void Editable(string label, int index, string? fallback = null)
        {
            var f = fields.FirstOrDefault(x => x.Index == index);
            if (f == null) { Fact(label, fallback); return; }
            int value = source.Value(p, f);
            string? reason = Live?.ReadOnlyReason(p, f);
            Fact(label, f.Kind == Storage.Money ? Money.Compact(f, value) : f.Format(value),
                reason == null ? () => EditProfile(p, f) : null, reason ?? (f.Kind == Storage.Money ? Money.Detail(value) : null));
        }

        var facts = Live?.GetProfileFacts(p);
        string full = string.IsNullOrWhiteSpace(p.FullName) ? p.Name : p.FullName;
        if (Live is { } session)
        {
            var blocked = session.StructureBlock(p);
            Fact("全名", full, blocked == null ? () => EditNames(session, p) : null, blocked ?? "修改姓名");
        }
        else Fact("全名", full, () => EditProfile(p, fields.OfType<FullNameField>().Single()));
        Editable("出生日期", 105, p.Birthday?.ToString("yyyy-MM-dd"));
        Fact(Live != null ? "游戏 UID" : "存档 ID", p.Id.ToString());
        var reason = Live?.TransferBlock(p);
        bool allowTransfer = Live != null && reason == null;
        Fact("所属球队", TeamName(p), allowTransfer ? () => ChangeList(p, true) : null,
            reason ?? (allowTransfer ? "选择目标球队并确认转会（实验）" : "仅支持在线常规合同"));
        if (facts != null)
        {
            Fact("国籍", facts.Nationality);
            Fact("出生地", facts.Birthplace);
            if (p.Role == Role.Player) Fact("球衣号码", facts.Squad?.ShirtNumber?.ToString());
            else Fact("执教证书", facts.Licence switch
            {
                0 or 8 => T("无执教证书"),
                1 => T("洲际职业级"),
                2 => T("洲际 A 级"),
                3 => T("洲际 B 级"),
                4 => T("洲际 C 级"),
                5 => T("国家 A 级"),
                6 => T("国家 B 级"),
                7 => T("国家 C 级"),
                _ => null
            });
        }
        if (p.Role != Role.Player)
        {
            Fact("团队", p.Department);
            Fact("岗位", p.Position);
            if (facts?.Formations is { } styles)
            {
                Fact("有球阵型偏好", Formation(styles.InPossession));
                Fact("无球阵型偏好", Formation(styles.OutOfPossession));
            }
            if (Live != null)
            {
                Fact("岗位代码", p.JobCode == 0 ? null : p.JobCode.ToString());
                Editable("签约日期", 123);
            }
            else Editable("到任日期", 120, source.ContractDate(p, false)?.ToString("yyyy-MM-dd"));
        }
        else
        {
            Fact("擅长位置", source.Position(p));
            if (facts?.Squad is { } squad)
            {
                Fact("实际梯队", T(squad.PlayingFirstTeam ? "一线队" : "其他梯队"));
                Fact("签约梯队", squad.ContractFirstTeam is { } first ? T(first ? "一线队" : "其他梯队") : null);
                Fact("队长职务", squad.Role switch
                {
                    SquadRole.Captain => T("队长"),
                    SquadRole.ViceCaptain => T("副队长"),
                    SquadRole.Member => T("未担任"),
                    _ => null
                });
                if (squad.Contract is { } contract)
                {
                    Fact("合同约定出场时间", contract.PlayingTime switch
                    {
                        1 => T("明星球员"), 2 => T("重要球员"), 3 => T("常规首发"), 4 => T("轮换球员"),
                        5 => T("冲击型替补"), 7 => T("边缘球员"), 10 => T("崭露头角的新秀"),
                        11 => T("未来新星"), 15 => T("首选门将"),
                        byte code => $"{T("未确认")}  #{code}", _ => null
                    });
                    Fact("挂牌状态", (contract.TransferListed, contract.LoanListed) switch
                    {
                        (true, true) => T("挂牌出售") + " / " + T("挂牌出租"),
                        (true, false) => T("挂牌出售"),
                        (false, true) => T("挂牌出租"),
                        _ => T("未挂牌")
                    });
                }
            }
            Editable("合同开始", 120, source.ContractDate(p, false)?.ToString("yyyy-MM-dd"));
            if (Live != null && fields.Any(f => f.Index == 123)) Editable("签约日期", 123);
        }
        var expiry = source.ContractDate(p, true);
        Editable("合同到期", 121, expiry?.ToString("yyyy-MM-dd"));
        if (p.Role != Role.Player || Live != null)
            Fact("合同识别", p.Pending ? "待确认" : expiry != null ? "已识别" : "未识别");
        if (p.Role == Role.Player) Fact("成长空间", (source.Potential(p) - source.Current(p)).ToString());
        if (fields.Any(f => f.Index == 122)) Editable("周薪", 122);
        if (facts?.Senior is { } senior) Fact("国家队出场 / 进球", $"{senior.Caps} / {senior.Goals}");
        if (facts?.Under21 is { } youth) Fact("U21 国家队出场 / 进球", $"{youth.Caps} / {youth.Goals}");
        if (facts != null)
        {
            Fact("名字", facts.Names.First);
            Fact("姓氏", facts.Names.Last);
            Fact("常用名", facts.Names.Common);
        }
    }

    void EditProfile(Person target, Field f)
    {
        if (Live != null) { EditLive(Live, target, f); return; }
        if (career is not Career file) return;
        try
        {
            var next = f is FullNameField full ? LiveDialog.FullName(this, target, full) : LiveDialog.Edit(this, file, target, f);
            if (next == null || target != person || file != career) return;
            Apply(file.Plan(target, f, next.Value, AbilityMode.Manual).Edits);
        }
        catch (Exception ex) { Error(ex); }
    }

    void EditNames(LiveSession source, Person target)
    {
        if (source != Live || !source.CanEdit) return;
        try
        {
            int revision = source.Revision;
            var original = source.GetNames(target);
            var result = LiveDialog.EditNames(this, target, original);
            if (result == null || source != Live || !source.CanEdit || person != target || revision != source.Revision) return;
            source.Rename(target, original, result);
            Draw();
        }
        catch (Exception ex) { LiveError(source, ex); }
    }
}
