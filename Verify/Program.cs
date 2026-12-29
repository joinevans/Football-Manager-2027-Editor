using FmSave;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using FmEditor;

static class Program
{
    static void Check(bool value, string label)
    {
        if (!value) throw new Exception(label);
        Console.WriteLine("PASS  " + label);
    }
    static void Reject<T>(Action action, string label) where T : Exception
    {
        try { action(); } catch (T) { Check(true, label); return; }
        throw new Exception(label);
    }
    static Field Attr(Person p, string name) => Career.Fields(p).Single(f => f.Name == name);
    [STAThread]
    public static void Main(string[] args)
    {
        AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable", true);
        if (args.FirstOrDefault() == "--live")
        {
            LiveFixture.Run();
            LiveFixture.ProfileFactsCases();
            LiveFixture.StaffStyleCases();
            LiveView.Run(args.ElementAtOrDefault(1));
            return;
        }
        if (args.FirstOrDefault() == "--profile") { ProfileView.Run(); return; }
        string file = Path.GetFullPath(args[0]);
        byte[] hash = SHA256.HashData(File.ReadAllBytes(file));
        var c = new Career(file);
        if (args.Contains("--arsenal"))
        {
            var manager = c.People.Single(p => p.Role == Role.Manager);
            var squad = c.People.Where(p => p.Role == Role.Player && p.Team == manager.Team).ToArray();
            Console.WriteLine($"{c.Club}, {c.GameDate}, {c.People.Count} people, {manager.Team}, {squad.Length} players");
            Check(c.Club == "阿森纳" && c.GameDate == new DateOnly(2026, 7, 27), "multi-league summary");
            Check(squad.Any(p => p.Name.Contains("Saka")), "Arsenal squad");
            var app = new Application();
            var window = new MainWindow();
            typeof(MainWindow).GetMethod("Attach", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(window, [c, null]);
            var root = (FrameworkElement)window.Content;
            root.Measure(new Size(1200, 760));
            root.Arrange(new Rect(0, 0, 1200, 760));
            root.UpdateLayout();
            Check(((ListBox)window.FindName("Roster")).Items.Count == squad.Length &&
                ((TextBlock)window.FindName("FileInfo")).Text.Contains(c.Club), "Arsenal editor view");
            window.Close();
            app.Shutdown();
            var field = Attr(manager, "战术");
            var saka = squad.Single(p => p.Name.Contains("Saka"));
            var wage = Attr(saka, "周薪（英镑）");
            c.Set(saka, wage, c.Value(saka, wage) + 500);
            var extra = Career.Fields(saka).First(f => f.Kind == Storage.Language && f.Min == 0);
            c.Set(saka, extra, 8);
            int updated = c.Value(manager, field) == 20 ? 19 : 20;
            c.Set(manager, field, updated);
            string copy = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".fm");
            try
            {
                c.SaveAs(copy);
                var loaded = new Career(copy);
                var savedSaka = loaded.People.Single(p => p.Id == saka.Id);
                Check(loaded.Value(savedSaka, Attr(savedSaka, extra.Name)) == 8 && loaded.Value(savedSaka, wage) == c.Value(saka, wage), "multi-league wage and extra language");
                Check(loaded.Club == c.Club && loaded.GameDate == c.GameDate &&
                    loaded.People.Count == c.People.Count &&
                    loaded.Value(loaded.People.Single(p => p.Id == manager.Id), field) == updated, "multi-league round trip");
                Check(SHA256.HashData(File.ReadAllBytes(file)).SequenceEqual(hash), "original unchanged");
            }
            finally { if (File.Exists(copy)) File.Delete(copy); }
            return;
        }
        var player = c.People.Single(p => p.Name == "Ethan Ampadu");
        var coach = c.People.Single(p => p.Name == "Pep Guardiola");
        var me = c.People.Single(p => p.Role == Role.Manager);
        Console.WriteLine($"{c.People.Count} people. Team {me.Team}");
        Check(c.People.Count(p => p.Role == Role.Player) == 6951 && c.People.Count(p => p.Role == Role.Staff) == 5574, "sample roster");
        Check(me.Team == 524 && player.Team == me.Team && c.People.Count(p => p.Role == Role.Player && p.Team == me.Team) == 24, "Leeds squad");
        Check(c.Current(player) == 146 && c.Potential(player) == 148 && c.Value(player, Attr(player, "射门")) == 6, "player baseline");
        Check(c.Current(me) == 129 && c.Potential(me) == 200 && c.Value(me, Attr(me, "战术")) == 14, "manager baseline");
        Check(c.Current(coach) == 190 && c.Potential(coach) == 200, "staff baseline");
        var local = c.People.Where(p => p.Role != Role.Player && p.Team == me.Team).ToArray();
        Check(player.TeamName == "利兹联" && me.TeamName == "利兹联", "team name mapping");
        Check(c.GameDate == new DateOnly(2026, 7, 20) && c.Age(player) == 25, "date and age");
        Check(StaffDirectory.Teams.Select(g => local.Count(x => StaffDirectory.Includes(x, g))).SequenceEqual(new[] { 13, 11, 8 }), "coaching, recruitment, medical teams");
        Check(local.Count(p => p.Pending) == 6 && local.Count(p => StaffDirectory.Includes(p, StaffDirectory.Board)) == 6, "separate board and pending contracts");
        Check(local.Single(p => p.Name == "Rishi Dhand").Position == "首席医生" && local.Single(p => p.Name == "Michael Cooke").Position == "队医", "doctor contracts");
        var active = local.Where(x => StaffDirectory.Includes(x, StaffDirectory.Main)).ToList();
        var analyst = active.First(p => p.Position == "招募分析师");
        var physio = active.First(p => p.Position == "理疗师");
        Check(active.Count == 32 && active.Contains(me) && active.Select(p => p.Id).Distinct().Count() == 32, "active staff including head coach");
        Check(active.Count(x => x.Position == "表现分析师") == 4 && active.Count(x => x.Position == "首席表现分析师") == 1 && active.Count(x => x.Position == "招募分析师") == 3, "analyst specialties");
        Check(analyst.Joined != null && analyst.ContractEnd > c.GameDate, "contract dates");
        var chiefDoctor = active.Single(x => x.Position == "首席医生");
        Check(active.Count(x => x.Position == "理疗师") == 4 && active.Count(x => x.Position == "球探") == 6 && active.Count(x => x.Position == "运动科学团队主管") == 1, "team role counts");
        VerifyDetails(c, me);
        var refs = Career.StaffReferences(c, coach).ToArray();
        Check(refs.Length == 5 && refs.All(x => x.Value is >= 1 and <= 20) &&
            Career.Fields(coach).Where(f => f.Index is >= 0 and < 52).Concat(refs.Select(x => x.Field))
                .Select(f => f.Index).Distinct().Count() == 52, "offline ratings cover all staff slots");
        Reject<ArgumentException>(() => c.Set(coach, refs[0].Field, 10), "unconfirmed ratings are read-only");
        var tactic = Attr(me, "战术");
        var auto = c.Plan(me, tactic, 20, AbilityMode.PreserveGap);
        Console.WriteLine(auto.Note);
        Check(auto.Overflow && auto.Edits.Length == 2 && auto.Edits[1].Field.Name.Contains("CA"), "manager PA cap warning");
        Check(c.Plan(me, tactic, 20, AbilityMode.Manual).Edits.Length == 1, "manual mode");
        foreach (var e in auto.Edits) c.Set(me, e.Field, e.After);
        foreach (var e in c.Plan(me, tactic, 14, AbilityMode.PreserveGap).Edits) c.Set(me, e.Field, e.After);
        Check(!c.Changes.Any(), "cap reversible");
        c.Set(player, Attr(player, "当前能力 CA"), 20);
        var recalc = c.Reestimate(player, AbilityMode.RaiseLimit);
        Check(recalc.Edits[0].After > 20 && c.Current(player) == 20, "player estimate independent of low CA, preview only");
        c.Reset();
        var linked = c.Plan(player, Attr(player, "抢断"), 20, AbilityMode.PreserveGap);
        Console.WriteLine(linked.Note);
        Check(linked.Edits.Length == 3, "player linked adjustment");
        foreach (var e in linked.Edits) c.Set(player, e.Field, e.After);
        Check(c.Potential(player) - c.Current(player) == 2, "preserve CA/PA gap");
        c.Reset();
        string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".fm");
        try
        {
            Reject<ArgumentOutOfRangeException>(() => c.Set(player, Attr(player, "传球"), 21), "reject range");
            c.Set(player, Attr(player, "当前能力 CA"), 149);
            Reject<InvalidOperationException>(() => c.SaveAs(temp), "reject CA above PA");
            c.Reset();
            foreach (var p in new[] { player, coach, me })
            {
                c.Set(p, Attr(p, "当前能力 CA"), c.Current(p) + 1);
                c.Set(p, Attr(p, "潜在能力 PA"), p == player ? 162 : 199);
                c.Set(p, Attr(p, p == player ? "射门" : "战术"), 20);
            }
            c.Set(player, Attr(player, "前锋"), 20);
            c.Set(player, Attr(player, "左翼卫"), 17);
            c.Set(analyst, Attr(analyst, "数据分析"), c.Value(analyst, Attr(analyst, "数据分析")) == 20 ? 19 : 20);
            c.Set(physio, Attr(physio, "理疗"), c.Value(physio, Attr(physio, "理疗")) == 20 ? 19 : 20);
            c.Set(chiefDoctor, Attr(chiefDoctor, "理疗"), 19);
            foreach (string label in new[] { "比赛节奏", "战术多样性" })
            {
                var style = Attr(coach, label);
                int next = c.Value(coach, style) == 20 ? 1 : 20;
                Check(c.Plan(coach, style, next, AbilityMode.PreserveGap).Edits.Length == 1, label + " independent of CA/PA");
                c.Set(coach, style, next);
            }
            Reject<IOException>(() => c.SaveAs(file), "no overwrite");
            c.SaveAs(temp);
            Reject<IOException>(() => c.SaveAs(temp), "no overwrite of previous output");
            var reopened = new Career(temp);
            var all = reopened.People.ToDictionary(p => p.Id);
            Check(all.Count == c.People.Count && c.People.All(p => all.TryGetValue(p.Id, out var q) && p.Name == q.Name && p.Role == q.Role && Career.Fields(p).All(f => c.Value(p, f) == reopened.Value(q, f))), "every exposed field across all records");
            Check(c.Changes.Count == 16 && reopened.Changes.Count == 0, "16 independent changes");
            Check(c.People.All(p =>
            {
                var q = all[p.Id];
                return p.Birthday == q.Birthday && p.TeamName == q.TeamName && p.Team == q.Team && p.JobCode == q.JobCode &&
                    p.Pending == q.Pending && p.Joined == q.Joined && p.ContractEnd == q.ContractEnd;
            }), "preserve all profiles and contracts");
            Check(SHA256.HashData(File.ReadAllBytes(file)).SequenceEqual(hash), "source unchanged");
            File.WriteAllBytes(temp, [0, 1, 2, 3]);
            Reject<InvalidDataException>(() => new Career(temp), "malformed archive");
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        c.Reset();
        if (args.Length > 2)
        {
            var sample = new Career(args[2]);
            c.Set(me, Attr(me, "战术"), 20);
            var all = sample.People.ToDictionary(p => p.Id);
            Check(all.Count == c.People.Count && c.People.All(p => all.TryGetValue(p.Id, out var q) && p.Name == q.Name && p.Role == q.Role && Career.Fields(p).All(f => c.Value(p, f) == sample.Value(q, f))), "known tactical 20 save matches all fields");
            c.Reset();
        }
        UI(c, me, args.Length > 1 ? args[1] : null);
    }

    static void VerifyDetails(Career c, Person me)
    {
        var bogle = c.People.Single(p => p.Name == "Jayden Bogle");
        var assistant = c.People.Single(p => p.Name == "Eddie Riemer");
        int Read(Person p, string key) => c.Value(p, Attr(p, key));
        Check(Read(me, "适应性") == 12 && Read(me, "英语") == 10 && Read(me, "中文") == 10, "manager personality and languages");
        Check(Read(bogle, "身高（厘米）") == 178 && Read(bogle, "周薪（英镑）") == 55000 && bogle.ContractEnd == new DateOnly(2030, 6, 30), "Bogle height wage expiry");
        Check(Read(assistant, "助理教练") == 20 && Read(assistant, "教练") == 15 && Read(assistant, "主教练") == 12, "role preference ratings");
        Console.WriteLine(string.Join(" ", new[] { "合同", "语言", "岗位", "个性" }.Select(g => g + c.People.Count(p => Career.Fields(p).Any(f => f.Group == g)))));
        var expiry = Attr(bogle, "合同到期");
        Check(!expiry.TryParse("2031-02-29", out _), "invalid date rejected");
        Reject<ArgumentOutOfRangeException>(() => c.Set(me, Attr(me, "英语"), 11), "invalid language rejected");
        string copy = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".fm");
        try
        {
            c.Set(bogle, expiry, new DateOnly(2025, 6, 30).DayNumber);
            Reject<InvalidOperationException>(() => c.SaveAs(copy), "reject expired contract");
            c.Set(bogle, expiry, new DateOnly(2032, 2, 29).DayNumber);
            c.Set(bogle, Attr(bogle, "周薪（英镑）"), 123456);
            c.Set(bogle, Attr(bogle, "出生日期"), new DateOnly(1996, 2, 29).DayNumber);
            var fullName = Career.Fields(bogle).OfType<FullNameField>().Single();
            c.Set(bogle, fullName, fullName.Register("人物全名 Test 01"));
            var coachName = Career.Fields(me).OfType<FullNameField>().Single();
            c.Set(me, coachName, coachName.Register("主教练 Test"));
            Check(c.Age(bogle) == 30, "profile age updated");
            c.Set(bogle, Attr(bogle, "身高（厘米）"), 180);
            c.Set(bogle, Attr(bogle, "参考金额（英镑）"), 43999999);
            c.Set(bogle, Attr(bogle, "世界声誉"), 8200);
            c.Set(me, Attr(me, "适应性"), 20);
            c.Set(me, Attr(me, "英语"), 9);
            c.Set(me, Attr(me, "合同开始"), new DateOnly(2026, 7, 10).DayNumber);
            c.Set(me, Attr(me, "周薪（英镑）"), 33333);
            foreach (var x in c.Prefer(assistant, Attr(assistant, "主教练"))) c.Set(x.Person, x.Field, x.After);
            c.Set(assistant, Attr(assistant, "法语"), 7);
            c.Set(bogle, Attr(bogle, "中文"), 8);
            c.Set(bogle, Attr(bogle, "德语"), 5);
            c.SaveAs(copy);
            var next = new Career(copy);
            var all = next.People.ToDictionary(p => p.Id);
            foreach (var p in c.People)
            {
                var q = all[p.Id];
                var target = Career.Fields(q).ToDictionary(f => f.Index);
                foreach (var f in Career.Fields(p))
                {
                    if (!target.TryGetValue(f.Index, out var dest) || f.Format(c.Value(p, f)) != dest.Format(next.Value(q, dest))) throw new Exception(p.Name + " " + f.Name);
                }
            }
            Check(all[bogle.Id].FullName == "人物全名 Test 01" && all[me.Id].FullName == "主教练 Test" &&
                all[bogle.Id].Birthday == new DateOnly(1996, 2, 29), "profile full names and birthday saved");
            Check(all[assistant.Id].Position == assistant.Position && next.Value(all[assistant.Id], Attr(all[assistant.Id], "主教练")) == 20, "preferred role does not change contract");
            Check(next.ContractDate(all[bogle.Id], true) == new DateOnly(2032, 2, 29), "all fields after language insertions and contract updates");
        }
        finally { c.Reset(); if (File.Exists(copy)) File.Delete(copy); }
    }

    static void UI(Career c, Person me, string? path)
    {
        var app = new Application();
        var win = new MainWindow();
        object? Invoke(string name, params object?[] args) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(win, args);
        var root = (FrameworkElement)win.Content;
        void Capture(string name, FrameworkElement visual)
        {
            if (path == null) return;
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth), (int)Math.Ceiling(visual.ActualHeight), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bmp.Render(visual);
            var output = new PngBitmapEncoder();
            output.Frames.Add(BitmapFrame.Create(bmp));
            using var stream = File.Create(Path.Combine(path, name + ".png"));
            output.Save(stream);
        }
        void MenuPreview(string name)
        {
            var combo = (ComboBox)win.FindName(name);
            var popup = (System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup", combo);
            var menu = (FrameworkElement)popup.Child;
            menu.Measure(new Size(480, 530));
            menu.Arrange(new Rect(menu.DesiredSize));
            menu.UpdateLayout();
            Check(menu.ActualWidth >= 220 && menu.ActualHeight > 140 && combo.ItemContainerGenerator.ContainerFromIndex(combo.SelectedIndex) is ComboBoxItem { IsSelected: true }, "UI menu template " + name);
            Capture("menu-" + name, menu);
        }
        void Render(string name, int width = 1200, int height = 760)
        {
            ((ColumnDefinition)win.FindName("ListWidth")).Width = new GridLength(width < 1110 ? 332 : 360);
            foreach (var id in new[] { "Values", "Bio" }) ((System.Windows.Controls.Primitives.UniformGrid)win.FindName(id)).Columns = width < 1110 ? 2 : 3;
            root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout();
            Capture(name, root);
        }
        bool examples = Environment.GetCommandLineArgs().Contains("--docs");
        if (examples)
        {
            ((Panel)win.FindName("LocalFiles")).Children.Clear();
            ((TextBlock)win.FindName("LocalTitle")).Visibility = Visibility.Collapsed;
        }
        Render("home");
        Invoke("Attach", c, null);
        if (examples) ((TextBlock)win.FindName("FileInfo")).Text = "利兹联    /    示例生涯.fm";
        Render("player", 1600, 996);
        Check(((ScrollViewer)win.FindName("Scroll")).ScrollableHeight == 0, "all 51 visible on a large display");
        MenuPreview("Mode");
        var list = (ListBox)win.FindName("Roster");
        Check(list.Items.Count == 24, "UI roster");
        void Page(string group) => ((Panel)win.FindName("Tabs")).Children.Cast<Button>().Single(x => (string)x.Content == group).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var search = (TextBox)win.FindName("Search");
        var filter = new PlayerFilter(Career.PlayerPositions.Where(f => f.Name is "后腰" or "中后卫" or "右后卫").ToArray(),
            15, new(18, 29), new(120, null), new(130, 200));
        Invoke("ApplyPlayerFilter", filter);
        int filtered = list.Items.Count;
        Check(filtered > 0 && filtered < 24, "UI offline multi-position and numeric ranges");
        Render("filtered", 980, 650);
        var dialog = new PlayerFilterDialog(filter, f => c.People.Count(p => p.Role == Role.Player && p.Team == me.Team && f.Matches(c, p)));
        var panel = (FrameworkElement)dialog.Content;
        panel.Measure(new Size(512, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, 512, panel.DesiredSize.Height)); panel.UpdateLayout();
        panel.SetValue(Panel.BackgroundProperty, dialog.Background);
        panel.UpdateLayout();
        Capture("filter", panel);
        var minAge = (TextBox)dialog.FindName("MinAge");
        minAge.Text = "33";
        Check(!((Button)dialog.FindName("Apply")).IsEnabled, "invalid range blocked");
        minAge.Clear();
        Check(((Button)dialog.FindName("Apply")).IsEnabled && dialog.Result.Age.Min == null, "one-sided age filter");
        dialog.Close();
        search.Text = "Jayden Bogle";
        Check(list.Items.Count == 1, "combine advanced filter with search");
        Invoke("RemovePlayerFilterClick", null, new RoutedEventArgs());
        Check(list.Items.Count == 1 && search.Text == "Jayden Bogle", "remove advanced filter keeps query");
        Page("合同"); Render("contract");
        var inputsDetail = (Dictionary<Field, TextBox>)typeof(MainWindow).GetField("boxes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(win)!;
        var salary = inputsDetail.Single(x => x.Key.Index == 122);
        Check(salary.Value.Text == win.Money.Compact(salary.Key, 55000) && salary.Value.ToolTip.ToString()!.Contains(win.Money.Detail(55000)), "offline converted weekly wage and raw value");
        var endBox = inputsDetail.Single(x => x.Key.Name == "合同到期").Value;
        endBox.Text = "2032-06-30"; Invoke("Commit", endBox);
        Check(((TextBlock)win.FindName("Contract")).Text.Contains("2032-06-30"), "UI contract header");
        foreach (int index in Enumerable.Range(1, 7).Append(0))
        {
            win.SetLanguage(index);
            Check(search.Text == "Jayden Bogle" && list.Items.Count == 1 && inputsDetail.Single(kv => kv.Key.Index == 121).Value.Text == "2032-06-30"
                && ((Button)win.FindName("Undo")).IsEnabled, "offline edits and search preserved " + I18n.Codes[index]);
            Check(((MainWindow.Choice)((ComboBox)win.FindName("Mode")).SelectedItem).DisplayLabel ==
                I18n.Catalog["估算 CA，PA 同幅调整"][index], "translated CA mode " + I18n.Codes[index]);
            if (index == 2) Render("contract-fr", 980, 650);
        }
        Invoke("History", false); Page("语言"); Render("language");
        search.Clear(); Page("综合属性");
        var age = (Button)win.FindName("SortAge");
        var ca = (Button)win.FindName("SortCA");
        var pa = (Button)win.FindName("SortPA");
        int[] Column(string label) => list.Items.Cast<object>().Select(r => (int)r.GetType().GetProperty(label)!.GetValue(r)!).ToArray();
        Invoke("SortClick", age, new RoutedEventArgs());
        Check(Column("Age").SequenceEqual(Column("Age").Order()), "UI age ascending");
        Render("age", 980, 650);
        Invoke("SortClick", age, new RoutedEventArgs());
        Check(Column("Age").SequenceEqual(Column("Age").OrderDescending()), "UI age descending");
        Invoke("SortClick", pa, new RoutedEventArgs());
        Check(Column("PA").SequenceEqual(Column("PA").OrderDescending()), "UI PA descending");
        Invoke("SortClick", pa, new RoutedEventArgs());
        Check(Column("PA").SequenceEqual(Column("PA").Order()), "UI PA ascending");
        Invoke("SortClick", ca, new RoutedEventArgs());
        Check(Column("CA").SequenceEqual(Column("CA").OrderDescending()), "UI CA descending");
        ((TextBox)win.FindName("Search")).Text = "Ampadu";
        Check(list.Items.Count == 1, "UI filter");
        Render("positions", 980, 650);
        var activeInputs = (Dictionary<Field, TextBox>)typeof(MainWindow).GetField("boxes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(win)!;
        Check(activeInputs.Count == 53 && ((Grid)win.FindName("GroupBoard")).ColumnDefinitions.Count == 2, "compact core groups reflow");
        Render("wide", 1520, 950);
        Check(((Grid)win.FindName("GroupBoard")).ColumnDefinitions.Count == 4, "wide core groups");
        Page("门将与其他");
        Check(activeInputs.Count == 20, "keeper and hidden ratings");
        Page("综合属性");
        var newPos = activeInputs.Single(x => x.Key.Name == "前锋").Value;
        newPos.Text = "20"; Invoke("Commit", newPos);
        Check(c.Changes.Count == 1 && ((TextBlock)win.FindName("Subtitle")).Text.Contains("前锋"), "position edits independent of CA");
        Invoke("History", false);
        Invoke("Switch", Role.Staff, null);
        Check(list.Items.Count == 32, "UI staff team");
        search.Text = "Eddie Riemer"; Page("岗位偏好"); Render("preferred");
        var choices = (Dictionary<Field, RadioButton>)typeof(MainWindow).GetField("preferences", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(win)!;
        var primary = choices.Single(x => x.Key.Name == "主教练").Value;
        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(primary.IsChecked == true && c.Changes.Count == 2, "UI preferred job");
        Invoke("History", false); Check(!c.Changes.Any(), "UI preferred job undo");
        search.Clear(); Page("岗位重点");
        var team = (ComboBox)win.FindName("Department");
        var job = (ComboBox)win.FindName("Job");
        var mode = (ComboBox)win.FindName("Mode");
        Render("staff");
        Check(mode.SelectedIndex == 0 && mode.Items.Count == 3, "UI estimate mode");
        team.SelectedValue = StaffDirectory.Coaching;
        Check(list.Items.Count == 13, "UI coaches");
        job.SelectedValue = "表现分析师";
        Check(list.Items.Count == 4, "UI performance analysts");
        team.SelectedValue = StaffDirectory.Recruitment;
        Check(list.Items.Count == 11 && job.SelectedIndex == 0 && !job.Items.Cast<MainWindow.Choice>().Any(i => i.Label == "表现分析师"), "UI cascading menus");
        job.SelectedValue = "招募分析师";
        Check(list.Items.Count == 3 && activeInputs.Keys.Any(f => f.Name == "数据分析"), "UI recruitment analysts");
        Render("analyst"); MenuPreview("Department"); MenuPreview("Job");
        var analysis = activeInputs.Single(pair => pair.Key.Name == "数据分析");
        mode.SelectedIndex = (int)AbilityMode.Manual;
        analysis.Value.Text = analysis.Value.Text == "20" ? "19" : "20";
        Invoke("Commit", analysis.Value);
        Check(c.Changes.Count == 1 && c.Changes.Single().Field == analysis.Key, "UI manual staff edit");
        Invoke("History", false);
        Check(c.Changes.Count == 0, "UI staff undo");
        mode.SelectedIndex = 0;
        ((CheckBox)win.FindName("Mine")).IsChecked = false;
        Invoke("FilterClick", job, new RoutedEventArgs());
        Check(list.Items.Count > 3 && (string)job.SelectedValue == "招募分析师", "UI global analysts");
        ((CheckBox)win.FindName("Mine")).IsChecked = true;
        Invoke("FilterClick", job, new RoutedEventArgs());
        var shortcuts = (Panel)win.FindName("StaffSummary");
        ((Button)shortcuts.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(list.Items.Count == 8 && (string)team.SelectedValue == StaffDirectory.Medical, "UI medical shortcut");
        job.SelectedValue = "运动科学团队主管";
        Render("compact", 964, 611);
        job.SelectedValue = "运动科学顾问";
        Check(list.Items.Count == 0 && ((FrameworkElement)win.FindName("Empty")).Visibility == Visibility.Visible && activeInputs.Count == 0, "UI vacant role");
        job.SelectedValue = "首席医生";
        Check(list.Items.Count == 1 && activeInputs.Keys.Any(f => f.Name == "理疗"), "UI chief doctor");
        Render("medical");
        ((Button)((Panel)win.FindName("Tabs")).Children.Cast<Button>().Single(x => (string)x.Content == "档案")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(((Panel)win.FindName("Bio")).Children.Count == 9, "UI profile");
        Render("profile");
        team.SelectedValue = StaffDirectory.Pending;
        Check(list.Items.Count == 6, "UI pending");
        team.SelectedValue = StaffDirectory.All;
        Check(list.Items.Count == 44, "UI all staff");
        job.SelectedValue = "主教练";
        Check(list.Items.Count == 1 && activeInputs.ContainsKey(Attr(me, "战术")), "UI coach in staff list");
        foreach (var category in StaffDirectory.Filters)
        {
            team.SelectedValue = category;
            var jobs = job.Items.Cast<MainWindow.Choice>().ToArray();
            foreach (var entry in jobs)
            {
                job.SelectedValue = entry.Label;
                if (list.Items.Count != entry.Total) throw new Exception(category + " " + entry.Label);
            }
        }
        Check(true, "all home groups and job counts");
        var mine = (CheckBox)win.FindName("Mine");
        mine.IsChecked = false;
        Invoke("FilterClick", mine, new RoutedEventArgs());
        job.SelectedValue = StaffDirectory.AnyJob;
        Check(list.Items.Count == 5575, "UI all staff across career");
        ((TextBox)win.FindName("Search")).Text = "利兹联";
        Check(list.Items.Count >= 44, "UI club name search");
        Invoke("Switch", Role.Manager, null);
        var inputs = (Dictionary<Field, TextBox>)typeof(MainWindow).GetField("boxes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(win)!;
        Page("职员能力");
        Check(inputs.ContainsKey(Attr(me, "适应性")), "manager adaptability in management");
        Page("执教倾向");
        var tempo = Attr(me, "比赛节奏");
        var styleBox = inputs[tempo];
        int tempoBefore = c.Value(me, tempo);
        Check(inputs.Count == 26 && !styleBox.IsReadOnly && ((Panel)win.FindName("ExtraInfo")).Children[0] is
            Expander { Content: WrapPanel { Children.Count: 5 } }, "offline manager style page");
        styleBox.Text = tempoBefore == 20 ? "1" : "20";
        Invoke("Commit", styleBox);
        Check(c.Changes.Count == 1 && c.Value(me, tempo) != tempoBefore, "offline style edit without ability changes");
        Invoke("History", false);
        Check(c.Changes.Count == 0 && inputs[tempo].Text == tempoBefore.ToString(), "offline style undo");
        Page("语言");
        Check(inputs[Attr(me, "英语")].Text == "10", "manager languages");
        Page("职员能力");
        var box = inputs[Attr(me, "战术")];
        box.Text = "20";
        Invoke("Commit", box);
        Check(c.Changes.Count == 2 && c.Value(me, Attr(me, "战术")) == 20, "UI change");
        if (!examples) Render("manager");
        Invoke("History", false);
        Check(c.Changes.Count == 0, "UI undo");
        Invoke("History", true);
        Check(c.Changes.Count == 2 && c.Value(me, Attr(me, "战术")) == 20, "UI redo");
        c.Reset();
        using (var live = LiveFixture.Sample())
        {
            Invoke("Attach", live, null);
            Check(list.Items.Count == 2 && inputs.Values.All(t => t.IsReadOnly), "offline to online, no pending offline edits");
            Invoke("Disconnect", "断开");
            Invoke("Attach", c, me);
            Check(list.Items.Count == 1 && !inputs[Attr(me, "战术")].IsReadOnly &&
                ((Button)win.FindName("OpenButton")).Visibility == Visibility.Visible &&
                (string)((Button)win.FindName("Save")).Content == "另存新档", "offline editing restored after live disconnect");
            Invoke("History", false);
            Check(c.Changes.Count == 0 && !((Button)win.FindName("Undo")).IsEnabled, "separate session undo history");
        }
        win.Close();
        app.Shutdown();
    }
}
