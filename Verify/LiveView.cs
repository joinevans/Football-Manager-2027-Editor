using FmEditor;
using FmLive;
using System.Windows.Input;
using FmSave;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class LiveView
{
    // Exercise the same XAML and commands with an owned fixture, without launching FM.
    public static void Run(string? output)
    {
        var app = new Application();
        using var session = LiveFixture.Sample(out var fixture);
        var w = new MainWindow();
        const BindingFlags flag = BindingFlags.Instance | BindingFlags.NonPublic;
        object? Call(string name, params object?[] args) => typeof(MainWindow).GetMethod(name, flag)!.Invoke(w, args);
        var fields = (Dictionary<Field, TextBox>)typeof(MainWindow).GetField("boxes", flag)!.GetValue(w)!;
        var list = (ListBox)w.FindName("Roster");
        var find = (TextBox)w.FindName("Search");
        Button Button(string id) => (Button)w.FindName(id);
        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            Console.WriteLine("PASS  live UI " + label);
        }
        void View(string name, int width = 1230, int height = 800)
        {
            var root = (FrameworkElement)w.Content;
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
            if (output == null) return;
            Directory.CreateDirectory(output);
            var bmp = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(Path.Combine(output, name + ".png"));
            png.Save(file);
        }
        void Page(string name)
        {
            var tab = ((Panel)w.FindName("Tabs")).Children.OfType<Button>().Single(b => b.Content?.ToString() == name);
            tab.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        }
        void Poll()
        {
            // Run via WPF's dispatcher, just like the production timer, and pump asynchronous continuations.
            var frame = new System.Windows.Threading.DispatcherFrame();
            Task? task = null;
            w.Dispatcher.BeginInvoke(async () =>
            {
                task = (Task)Call("PollGameAsync")!;
                try { await task; }
                finally { frame.Continue = false; }
            });
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            task!.GetAwaiter().GetResult();
        }
        Call("Attach", session, null);
        View("read");
        var primary = session.People.Single(p => p.Id == 10001);
        var mode = (ComboBox)w.FindName("Mode");
        Check(mode.Visibility == Visibility.Visible && ((Button)w.FindName("Recalculate")).Visibility == Visibility.Visible,
            "online players offer linked edits and recalculation");
        Check(((Button)w.FindName("RecoverPlayer")).Visibility == Visibility.Visible, "player recovery button");
        new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
        w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            var dialog = w.OwnedWindows.OfType<LiveDialog>().Single();
            try
            {
                var panel = (StackPanel)dialog.FindName("NameInputs");
                var rows = (StackPanel)((ScrollViewer)panel.Children[0]).Content;
                Check(rows.Children.Count == 5 && ((Button)dialog.FindName("Confirm")).IsEnabled,
                    "recovery dialog displays five choices");
            }
            finally { dialog.Close(); }
        });
        Call("RecoverClick", w, new RoutedEventArgs());
        Check(session.UndoPreview == null, "cancel recovery does not write");
        var scan = (TextBlock)w.FindName("ScanSummary");
        Check(scan.Text.Contains("已扫描 3") && scan.Text.Contains("已识别 3") && scan.Text.Contains("已跳过 0") &&
            ((TextBlock)w.FindName("Count")).Text.Contains("当前显示 2") && scan.ToolTip.ToString()!.Contains("出生日期 / UID 1"),
            "scanned roster and home filter counts are separate");
        var follow = (CheckBox)w.FindName("AutoFollow");
        Check(!follow.IsChecked.GetValueOrDefault() && Button("LocateProfile").ToolTip is string,
            "online follow opt-in and help");
        bool Jump(uint uid, ProfileStatusKind expected = ProfileStatusKind.Found)
        {
            fixture.ViewProfile(uid);
            var view = session.ViewedProfile();
            if (view.Status != expected || (expected == ProfileStatusKind.Found ? view.Person?.Id != uid : view.Person != null))
                throw new InvalidOperationException($"Unexpected profile for UID {uid}: {view.Status} / {view.Person?.Id}");
            return view.Person is { } target && (bool)Call("SelectProfile", session, target)!;
        }
        Check(Jump(20002) && ((TextBlock)w.FindName("TitleName")).Text == "刘理疗" &&
            fields.Keys.Any(k => k.Name == "理疗"), "jump to staff profile");
        Check(!Jump(99999, ProfileStatusKind.Unmatched) && ((TextBlock)w.FindName("TitleName")).Text == "刘理疗",
            "unknown UID preserves selection");
        Check(!Jump(0, ProfileStatusKind.NoProfile) && ((TextBlock)w.FindName("TitleName")).Text == "刘理疗",
            "non-person page preserves selection");
        Check(Jump(20001) && ((TextBlock)w.FindName("TitleName")).Text == session.Manager!.Name, "jump to manager");
        Check(Jump(10002) && ((CheckBox)w.FindName("Mine")).IsChecked == false &&
            ((TextBlock)w.FindName("TitleName")).Text == "Bukayo Saka", "out-of-club jump escapes team filter");
        find.Text = "2001-01-29";
        Check(list.Items.Count == 3, "birthday search includes both players and the player-coach sharing the date");
        find.Text = "2001-1-29";
        Check(list.Items.Count == 3, "birthday search accepts FM date formatting");
        find.Text = "2001-01-30";
        Check(list.Items.Count == 0, "birthday search excludes other dates");
        find.Clear();
        ((CheckBox)w.FindName("Mine")).IsChecked = true;
        Call("FilterClick", w, new RoutedEventArgs());
        Check(Jump(10001) && session.History.Count == 0 && session.UndoPreview == null && session.RedoPreview == null,
            "navigation is read-only");
        var snapshot = Career.Fields(primary).Select(x => session.Value(primary, x)).ToArray();
        foreach (int lang in Enumerable.Range(1, 7).Append(0))
        {
            w.SetLanguage(lang);
            View("language-" + I18n.Codes[lang], 1040, 740);
            Check(follow.Content?.ToString() == I18n.T("自动跟随") && Button("LocateProfile").ToolTip is string,
                "profile follow language " + I18n.Codes[lang]);
            Check(scan.Text.Contains(I18n.T("已扫描")) && scan.Text.Contains(I18n.T("已跳过")),
                "localized scan summary " + I18n.Codes[lang]);
            var nav = (Panel)w.FindName("Navigation");
            Check((string)((Button)nav.Children[0]).Content == I18n.Catalog["球员"][lang] &&
                (string)Button("Save").Content == I18n.Catalog["保存说明"][lang] &&
                (string)Button("Undo").Content == I18n.Catalog["撤销"][lang] &&
                fields.Keys.Any(k => MainWindow.FieldLabel(k) == I18n.Catalog["射门"][lang]), "language controls " + I18n.Codes[lang]);
            Check(snapshot.SequenceEqual(Career.Fields(primary).Select(x => session.Value(primary, x))) &&
                session.History.Count == 0 && list.Items.Count == 2, "language leaves game data intact " + I18n.Codes[lang]);
            var filters = new PlayerFilterDialog(PlayerFilter.Empty, _ => 2);
            Check(((Button)filters.FindName("Apply")).Content as string == I18n.Catalog["应用筛选"][lang] &&
                ((Panel)filters.FindName("Positions")).Children.Count == 15, "filter language " + I18n.Codes[lang]);
            filters.Close();
        }
        Check(list.Items.Count == 2 && fields.Single(x => x.Key.Name == "射门").Value.IsTabStop && w.FindName("TrialButton") == null, "direct editing on connect");
        Check(Button("OpenButton").Visibility == Visibility.Collapsed && (string)Button("Save").Content == "保存说明" && !w.AllowDrop, "offline actions hidden");
        Check(fields.Count == 53, "all core attributes on one page");
        int? RowAge() => (int?)list.SelectedItem!.GetType().GetProperty("Age")!.GetValue(list.SelectedItem);
        Check(RowAge() == 25, "player age calculated on game date");
        var mid = Career.PlayerPositions.Single(x => x.Name == "后腰");
        var wing = Career.PlayerPositions.Single(x => x.Name == "右边锋");
        var criteria = new PlayerFilter([wing, mid], 20, new(25, 25), new(146, 146), new(148, 148));
        Call("ApplyPlayerFilter", criteria);
        Check(list.Items.Count == 2, "multi-position OR and inclusive exact age, CA, PA");
        Call("ApplyPlayerFilter", criteria with { Positions = [wing] });
        Check(list.Items.Count == 0, "non-matching proficiency excluded");
        Call("ApplyPlayerFilter", criteria with { Age = new(null, 24) });
        Check(list.Items.Count == 0, "age cap");
        Call("ApplyPlayerFilter", criteria with { CA = new(147, null) });
        Check(list.Items.Count == 0, "CA floor");
        Call("ApplyPlayerFilter", criteria with { PA = new(null, 147) });
        Check(list.Items.Count == 0, "PA cap");
        Call("ApplyPlayerFilter", criteria);
        Page("合同");
        Check(fields.Single(x => x.Key.Index == 121).Value.Text == "2030-06-30" &&
            fields.Single(x => x.Key.Index == 122).Value.Text == w.Money.Compact(fields.Keys.Single(k => k.Index == 122), 64000), "player contract date and wage");
        var wage = fields.Keys.Single(k => k.Index == 122);
        Check(GameCurrency.Euro.Compact(wage, 56250) == "€6.5万/周" && GameCurrency.Euro.Compact(wage, 55000) == "€6.4万/周",
            "FM weekly display for manager and Bogle");
        var amount = new Field("资料", "参考金额（英镑）", 104, 1, 1, 299999999, Storage.Money);
        foreach (var money in GameCurrency.All)
        {
            Check(new[] { 0, 1, 55000, 56250, wage.Max }.All(n => money.Parse(wage, money.Amount(n).ToString(), out var raw) && raw == n)
                && money.Parse(amount, money.Amount(amount.Max).ToString(), out var large) && large == amount.Max &&
                !money.Parse(wage, (money.Amount(wage.Max)+1).ToString(), out _) && !money.Parse(wage, "6.5万", out _),
                "exact amount roundtrip and bounds " + money.Code);
        }
        var xml = Path.GetTempFileName();
        try
        {
            foreach (var currency in GameCurrency.All.Where(x => x.Preference != null))
            {
                File.WriteAllText(xml, $"<record><integer value='{currency.Preference}' id='value'/></record>");
                Check(GameCurrency.Detect(xml) == currency, "FM currency preference " + currency.Code);
            }
            File.WriteAllText(xml, "<record><integer id='value' value='999'/></record>");
            Check(GameCurrency.Detect(xml) == null, "unsupported currency");
            File.WriteAllText(xml, "<record>");
            Check(GameCurrency.Detect(xml) == null, "invalid currency preferences");
        }
        finally { File.Delete(xml); }
        var who = session.People.Single(p => p.Id == 10001);
        session.Refresh(who);
        session.Apply(who, wage, 56250);
        Check(session.Value(who, wage) == 56250 && (w.Money.Code == "GBP" || session.History.Last().Contains(w.Money.Exact(56250))), "converted wage in online log");
        session.Undo();
        Check(session.Value(who, wage) == 64000, "exact salary undo");
        Page("综合属性");
        find.Text = "10001";
        Check(list.Items.Count == 1, "search");
        fixture.ShowConditionExample();
        Page("竞技状态");
        View("condition", 1260, 910);
        var extra = (Panel)w.FindName("ExtraInfo");
        var scores = (Panel)extra.Children[0];
        var sharpness = (Button)scores.Children[0];
        Check(scores.Children.Count == 4 && System.Windows.Automation.AutomationProperties.GetName(sharpness) == "比赛锐度",
            "condition cards");
        Check(extra.Children.OfType<TextBlock>().Any(t => t.Text == "脚踝扭伤") &&
            session.PlayerCondition(who).Injuries is [{ RemainingDays: 6 }], "active injury shown by name with correct duration");
        int previous = session.PlayerCondition(who).Sharpness!.Value;
        w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            var dialog = w.OwnedWindows.OfType<LiveDialog>().Single();
            try
            {
                var input = (TextBox)dialog.FindName("NewValue");
                var confirm = (Button)dialog.FindName("Confirm");
                Check(!confirm.IsEnabled, "unchanged condition disabled");
                foreach (string invalid in new[] { "0.001", "100.01", "-1", "12%" })
                {
                    input.Text = invalid;
                    Check(!confirm.IsEnabled, "invalid condition " + invalid);
                }
                input.Text = "81,23";
                Check(confirm.IsEnabled, "decimal comma accepted for percentage");
                confirm.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            }
            finally { if (dialog.IsVisible) dialog.Close(); }
        });
        sharpness.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Check(session.PlayerCondition(who).Sharpness == 8123 && session.UndoPreview?.Field.Name == "竞技状态",
            "percentage committed in hundredths");
        w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            var dialog = w.OwnedWindows.OfType<LiveDialog>().Single();
            dialog.DialogResult = true;
        });
        Call("LiveHistory", session, false);
        Check(session.PlayerCondition(who).Sharpness == previous && extra.Children.Count > 0, "condition undo returns to condition page");
        Page("档案");
        View("player-facts");
        Check(((Panel)w.FindName("Bio")).Children.Count >= 15 && extra.Children.Count == 0, "extended player facts replace condition");
        Call("Switch", Role.Staff, null);
        Check(list.Items.Count == 3 && RowAge() == 45, "staff including coach and age");
        ((ComboBox)w.FindName("Department")).SelectedValue = StaffDirectory.Medical;
        Check(list.Items.Count == 1 && fields.Keys.Any(f => f.Name == "理疗"), "medical filter");
        Check(mode.Visibility == Visibility.Visible && mode.SelectedIndex == (int)AbilityMode.PreserveGap,
            "staff ability linking visible with preserve-gap default");
        foreach (int index in Enumerable.Range(1, 7).Append(0))
        {
            w.SetLanguage(index);
            var department = (MainWindow.Choice)((ComboBox)w.FindName("Department")).SelectedItem;
            Check(department.DisplayLabel == I18n.Catalog[StaffDirectory.Medical][index] && list.Items.Count == 1 &&
                fields.Keys.Any(field => field.Name == "理疗"), "staff filter preserved " + I18n.Codes[index]);
        }
        Call("Switch", Role.Manager, null);
        Page("执教倾向");
        View("staff-styles", 1330, 845);
        Check(fields.Count == 26 && fields.Single(x => x.Key.Name == "进攻倾向").Value.Text == "10" &&
            extra.Children[0] is Expander { Content: WrapPanel { Children.Count: 7 } },
            "24 style ratings, seven read-only reference values");
        foreach (int lang in Enumerable.Range(1, 7).Append(0))
        {
            w.SetLanguage(lang);
            Check(fields.Count == 26 && fields.Keys.All(x => I18n.Catalog.ContainsKey(x.Name)),
                "staff styles translated " + I18n.Codes[lang]);
        }
        Page("职员能力");
        var f = fields.Keys.Single(x => x.Name == "战术");
        Check(fields[f].IsTabStop && fields[f].Text == "14", "tactical editing available");
        new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
        w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            var dialog = w.OwnedWindows.OfType<LiveDialog>().Single();
            try
            {
                ((TextBox)dialog.FindName("NewValue")).Text = "20";
                var warning = ((TextBlock)dialog.FindName("Warning")).Text;
                Check(warning.Contains("CA 129 →") && warning.Contains("PA 越界") && session.Current(session.Manager!) == 129,
                    "linked edit previews CA and PA cap before confirmation");
                ((Button)dialog.FindName("Confirm")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            }
            finally { if (dialog.IsVisible) dialog.Close(); }
        });
        Call("EditLive", session, session.Manager!, f);
        int newCA = session.Current(session.Manager!);
        Check(newCA > 129 && fields.Single(x => x.Key.Index == -1).Value.Text == newCA.ToString() &&
            ((TextBlock)w.FindName("Estimate")).Text.Contains("PA 越界") && mode.Visibility == Visibility.Visible &&
            (int)list.SelectedItem!.GetType().GetProperty("CA")!.GetValue(list.SelectedItem)! == newCA,
            "staff dialog updates CA card, row and overflow note");
        View("linked-manager");
        int historySize = session.History.Count;
        w.SetLanguage(3);
        Check(fields[f].Text == "20" && Button("Undo").IsEnabled && session.History.Count == historySize, "switch keeps live history");
        var localizedLog = ((TextBlock)w.FindName("Status")).Text;
        Check(localizedLog.Contains("Taktik") && localizedLog.Contains(session.Manager!.Name) &&
            localizedLog.Contains("Geprüft"), "localized log keeps person name");
        View("manager-de");
        w.SetLanguage(0);
        View("manager");
        Check(fields[f].Text == "20" && Button("Undo").IsEnabled && Button("Changes").IsEnabled, "verified history");
        session.Undo();
        Call("Draw");
        Check(fields[f].Text == "14" && Button("Redo").IsEnabled, "exact undo");
        var adaptability = fields.Keys.Single(x => x.Name == "适应性");
        Check(fields[adaptability].Text == "12", "adaptability under management");
        session.Apply(session.Manager!, adaptability, 18);
        Page("个性");
        Check(fields[adaptability].Text == "18", "traits mirror management");
        session.Undo();
        Page("职员能力");
        Check(fields[adaptability].Text == "12", "management mirrors traits undo");
        Page("合同");
        View("contract", 1380, 855);
        Check(fields.Single(x => x.Key.Index == 123).Value.IsTabStop && fields.Single(x => x.Key.Index == 121).Value.IsTabStop,
            "signed and expiry editable");
        Page("档案");
        View("profile", 1380, 855);
        var cards = ((Panel)w.FindName("Bio")).Children.OfType<Button>()
            .Select(System.Windows.Automation.AutomationProperties.GetName).ToArray();
        Check(new[] { "出生日期", "全名", "所属球队", "签约日期", "合同到期", "周薪" }.All(cards.Contains),
            "manager editable profile cards");
        Page("语言");
        Check(fields.Single(x => x.Key.Name == "英语").Value.Text == "7", "language level");
        Check(((Panel)w.FindName("Values")).Children.OfType<Button>().Any(b => b.IsEnabled), "add language button");
        var language = session.Options(session.Manager!, false, default).Single();
        session.AddLanguage(session.Manager!, language, 9);
        Call("Draw");
        View("add-language", 1320, 810);
        Check(fields.Single(x => x.Key.Name == "法语").Value.Text == "9", "added language field");
        Page("岗位偏好");
        Check(fields.Count == 17 && fields.Single(x => x.Key.Name == "定位球教练").Value.Text == "14", "runtime role order");
        Call("RefreshLiveClick", null, new RoutedEventArgs());
        Check(((TextBlock)w.FindName("Status")).Text.Contains("已刷新"), "explicit refresh feedback");
        Call("Switch", Role.Staff, null);
        View("staff", 980, 650);
        ((ComboBox)w.FindName("Department")).SelectedValue = StaffDirectory.Medical;
        ((ComboBox)w.FindName("Job")).SelectedValue = "理疗师";
        find.Text = "刘";
        Page("个性");
        fixture.Advance(202);
        Poll();
        var workspace = (Grid)w.FindName("Workspace");
        Check(workspace.Visibility == Visibility.Visible && !workspace.IsEnabled && session.NeedsRefresh,
            "date change keeps current screen and blocks editing");
        Poll();
        Check(workspace.IsEnabled && session.CanEdit && ((TextBlock)w.FindName("FileInfo")).Text.Contains("2026-07-21"),
            "date change restores editor and header");
        Check(find.Text == "刘" && list.Items.Count == 1 && ((ComboBox)w.FindName("Job")).SelectedValue?.ToString() == "理疗师" &&
            fields[adaptability].Text == "12" && ((TextBlock)w.FindName("TitleName")).Text == "刘理疗", "staff search, filter, page and person preserved");
        Check(!Button("Redo").IsEnabled && !Button("Undo").IsEnabled && session.History.Count > 0, "old undo disabled, log retained");
        Call("Switch", Role.Manager, null);
        Page("职员能力");
        fixture.Advance(203);
        Poll(); Poll();
        Check(fields[adaptability].Text == "16" && fields[adaptability].IsTabStop, "manager remains editable after day change");
        var birthday = Career.Fields(session.Manager!).Single(f => f.Index == 105);
        session.Apply(session.Manager!, birthday, new DateOnly(1987, 7, 23).DayNumber);
        Call("Draw");
        Check(RowAge() == 38, "list reflects birthday edit");
        fixture.Advance(204);
        Poll(); Poll();
        Check(RowAge() == 39, "age increments on in-game birthday");
        Call("Switch", Role.Player, null);
        find.Text = "10001";
        Page("合同");
        Call("ApplyPlayerFilter", criteria with { CA = new(146, 150) });
        fixture.Advance(205, 147);
        Poll(); Poll();
        Check(fields.Keys.Any(k => k.Index == 121) && fields.Single(x => x.Key.Index == -1).Value.Text == "147" &&
            find.Text == "10001" && ((TextBlock)w.FindName("Criteria")).Text.Contains("146–150"), "day change preserves page and player filters");
        View("day-change", 1400, 850);
        find.Clear();
        fixture.Transfer();
        fixture.Advance(206);
        Poll(); Poll();
        Check(list.SelectedItem == null && workspace.IsEnabled, "no silent selection of another player");
        fixture.EndGame();
        Poll();
        Check(Button("LastLog").Visibility == Visibility.Visible, "report available after disconnect");
        Check(session.Invalidated && w.AllowDrop && !Button("Save").IsEnabled && list.Items.Count == 0, "disconnect");
        Check(((StackPanel)w.FindName("ProfileTools")).Visibility == Visibility.Collapsed, "no offline profile tracking");
        new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
        var edit = new LiveDialog(w, "金额", "", "", "确认");
        edit.PrepareMoney(GameCurrency.Euro, wage, 56250, true);
        var entry = (TextBox)edit.FindName("NewValue");
        var ok = (Button)edit.FindName("Confirm");
        Check(!ok.IsEnabled && entry.Text == GameCurrency.Euro.Amount(56250).ToString(), "salary editor preserves existing amount");
        entry.Text = "6.5万";
        Check(!ok.IsEnabled, "salary editor rejects abbreviated input");
        entry.Text = GameCurrency.Euro.Amount(55000).ToString();
        Check(ok.IsEnabled && ((TextBlock)edit.FindName("Warning")).Text.Contains($"£{55000:N0}"), "salary editor previews exact GBP");
        edit.Close();
        var picker = LiveDialog.PickerFor(w, "选择目标球队", "输入名称或编号搜索", "确认", "下一步",
            q => new[] { new LiveDialog.Option(524, "利兹联"), new LiveDialog.Option(602, "阿森纳") }.Where(x => x.Text.Contains(q)));
        var search = (TextBox)picker.FindName("Query");
        var results = (ListBox)picker.FindName("Options");
        var next = (Button)picker.FindName("Confirm");
        Check(!next.IsEnabled && results.Items.Count == 2, "transfer requires explicit destination");
        search.Text = "阿森";
        results.SelectedIndex = 0;
        Check(next.IsEnabled && results.Items.Count == 1 && ((LiveDialog.Option)results.SelectedItem).Key == 602, "club search and selection");
        search.Text = "不存在";
        Check(results.Items.Count == 0 && !next.IsEnabled, "stale selection cleared");
        picker.Close();

        var originalNames = new PersonNames("Abdellah", "Ouazane", "", "");
        w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            var dialog = w.OwnedWindows.OfType<LiveDialog>().Single();
            try
            {
                var inputs = ((Panel)dialog.FindName("NameInputs")).Children.OfType<DockPanel>()
                    .Select(row => row.Children.OfType<TextBox>().Single()).ToArray();
                var confirm = (Button)dialog.FindName("Confirm");
                Check(inputs.Length == 4 && !confirm.IsEnabled && inputs[0].Text == "Abdellah" &&
                    !((Panel)dialog.FindName("Picker")).IsVisible, "direct name entry replaces the name picker");
                inputs[0].Text = " ";
                Check(!confirm.IsEnabled, "empty first name cannot be submitted");
                inputs[0].Text = "新名字";
                inputs[1].Text = "Müller";
                inputs[2].Text = "Sora";
                inputs[3].Text = "新名字 Müller";
                Check(confirm.IsEnabled && ((TextBlock)dialog.FindName("Info")).Text.Contains("Sora"), "typed name preview");
                confirm.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            }
            finally { if (dialog.IsVisible) dialog.Close(); }
        });
        Check(LiveDialog.EditNames(w, primary, originalNames) == new PersonNames("新名字", "Müller", "Sora", "新名字 Müller"),
            "all four typed name fields submitted together");

        var firstGame = new GameInstance(100, DateTime.Today, "27.2.1");
        var secondGame = new GameInstance(101, DateTime.Today.AddHours(1), "27.2.1");
        static void DoubleClick(Control target, MouseButton button) =>
            target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button)
                { RoutedEvent = Control.PreviewMouseDoubleClickEvent });
        GameInstance? ChooseGame(GameInstance[] games, Action<LiveDialog, ListBox> interact)
        {
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
            {
                var d = w.OwnedWindows.OfType<LiveDialog>().Single();
                try
                {
                    d.UpdateLayout();
                    interact(d, (ListBox)d.FindName("Instances"));
                }
                finally { if (d.IsVisible) d.Close(); }
            });
            return LiveDialog.Choose(w, games);
        }
        var selectedGame = ChooseGame([firstGame, secondGame], (d, instances) =>
        {
            instances.SelectedIndex = 0;
            Check(d.IsVisible && ((Button)d.FindName("Confirm")).IsEnabled, "single selection waits for confirmation");
            DoubleClick(instances, MouseButton.Left);
            Check(d.IsVisible, "blank area double click ignored");
            var second = (ListBoxItem)instances.ItemContainerGenerator.ContainerFromIndex(1);
            DoubleClick(second, MouseButton.Right);
            Check(d.IsVisible, "right double click ignored");
            DoubleClick(second, MouseButton.Left);
        });
        Check(selectedGame == secondGame, "double click connects the clicked game instead of previous selection");
        Check(ChooseGame([firstGame], (_, instances) =>
            DoubleClick((ListBoxItem)instances.ItemContainerGenerator.ContainerFromIndex(0), MouseButton.Left)) == firstGame,
            "double click connects preselected single game");
        Check(ChooseGame([firstGame], (d, _) =>
            ((Button)d.FindName("Confirm")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))) == firstGame,
            "connect button still works");
        w.Close();
        foreach (bool contract in new[] { true, false })
        {
            using var youth = LiveFixture.YouthSample(contract);
            w = new MainWindow();
            Call("Attach", youth, null);
            find = (TextBox)w.FindName("Search");
            find.Text = "10001";
            Page("档案");
            View(contract ? "youth-transfer" : "youth-no-contract");
            foreach (int lang in Enumerable.Range(0, 8))
            {
                w.SetLanguage(lang);
                var buttons = ((Panel)w.FindName("Bio")).Children.OfType<Button>()
                    .Select(System.Windows.Automation.AutomationProperties.GetName).ToArray();
                Check(buttons.Contains(I18n.T("所属球队")) == contract && buttons.Contains(I18n.T("周薪")) == contract &&
                    (contract || ((TextBlock)w.FindName("FieldHint")).Text.Contains(I18n.T("没有可转移的合同，请先在游戏中签约。"))),
                    $"youth profile contract={contract} {I18n.Codes[lang]}");
            }
            w.Close();
        }
        app.Shutdown();
    }
}
