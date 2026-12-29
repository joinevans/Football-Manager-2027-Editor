using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using FmLive;
using FmSave;

namespace FmEditor;

public partial class MainWindow
{
    readonly DispatcherTimer watcher = new() { Interval = TimeSpan.FromSeconds(2) };
    CancellationTokenSource? connecting, syncing;
    string? previousLog;

    void CancelConnectClick(object sender, RoutedEventArgs e) => connecting?.Cancel();

    async void OnlineClick(object sender, RoutedEventArgs e)
    {
        if (working) return;
        if (Live != null)
        {
            if (ConfirmDisconnect()) Disconnect(T("已断开游戏连接。已应用的修改不会自动恢复。"));
            return;
        }
        CommitFocused();
        if (career is Career { Changes.Count: > 0 })
        {
            var answer = MessageBox.Show(this, !Chinese ? T("切换确认") : "离线存档有未保存的修改。是否先另存？\n选择“否”会在连接成功后放弃这些改动。",
                T("切换到在线编辑"), MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            if (answer == MessageBoxResult.Cancel) return;
            if (answer == MessageBoxResult.Yes)
            {
                await SaveCopy();
                if (career is Career { Changes.Count: > 0 }) return;
            }
        }

        using var cancel = new CancellationTokenSource();
        connecting = cancel;
        SetBusy(T("正在查找 FM27…"));
        try
        {
            var games = await Task.Run(GameInstance.Find);
            if (games.Count == 0)
            {
                MessageBox.Show(this, T("未检测到正在运行的 FM27（fm.exe）。请先在本机启动游戏，载入单人生涯并暂停日期推进，再点“在线编辑”。"),
                    T("等待游戏启动"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var selected = LiveDialog.Choose(this, games);
            if (selected == null) return;
            CancelConnect.Visibility = Visibility.Visible;
            Progress.Text = T("正在核对版本和生涯…");
            var progress = new Progress<string>(text => { if (connecting == cancel) Progress.Text = Chinese ? text : text.Replace("读取球员", T("球员")).Replace("读取职员", T("职员")); });
            var result = await Task.Run(() => LiveSession.Connect(selected, cancel.Token, progress));
            if (cancel.IsCancellationRequested) { result.Dispose(); return; }
            Progress.Text = T("正在显示人物名单…");
            try { Attach(result, null); }
            catch { result.Dispose(); Disconnect("无法初始化在线视图。"); throw; }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error(ex); }
        finally
        {
            connecting = null;
            CancelConnect.Visibility = Visibility.Collapsed;
            SetBusy(null);
        }
    }

    void ShowMode()
    {
        watcher.Stop();
        watcher.Tick -= PollGame;
        Workspace.IsEnabled = true;
        bool online = Live != null;
        ConfigureProfileFollow(Live);
        OpenButton.Visibility = Reset.Visibility = ShowIf(!online);
        LiveRefresh.Visibility = ShowIf(online);
        AllowDrop = !online;
        ConnectButton.Content = online ? T("断开游戏") : T("在线编辑");
        ConnectButton.Tag = online ? "\uE711" : "\uE968";
        ModeTitle.Text = online ? T("在线编辑") : T("存档编辑器");
        Title = "FM27  " + ModeTitle.Text;
        Save.Content = online ? T("保存说明") : T("另存新档");
        Save.Tag = online ? "\uE946" : "\uE792";
        Save.IsEnabled = online;
        LastLog.Visibility = ShowIf(!online && previousLog != null);
        Status.ToolTip = null;
        if (Live is not { } session) return;
        UpdateLiveHeader(session);
        watcher.Tick += PollGame;
        watcher.Start();
    }

    void UpdateLiveHeader(LiveSession session)
    {
        FileInfo.Text = $"{session.Club}   /   {session.Manager?.Name ?? T("未确认主教练")}   /   {session.GameDate:yyyy-MM-dd}";
        FileInfo.ToolTip = $"{FileInfo.Text}\n{session.Version}   {session.Summary.Replace("球员", T("球员")).Replace("职员", T("职员"))}";
        Version.Text = $"FM 27.2.1   {session.Version}    ·    {session.Summary.Replace("球员", T("球员")).Replace("职员", T("职员"))}";
        Version.ToolTip = ScanReport(session);
    }

    static string ScanReport(LiveSession session)
    {
        static string Group(string title, RosterStats stats)
        {
            var text = $"{T(title)}   ·   {T("已扫描")} {stats.Slots:N0}   ·   {T("已识别")} {stats.Recognized:N0}   ·   {T("已跳过")} {stats.Skipped:N0}";
            if (stats.Skipped == 0) return text;
            return text + $"\n{T("空槽或读取失败")} {stats.Unreadable:N0}   ·   {T("出生日期")} / UID {stats.Identity:N0}" +
                $"\nCA / PA {stats.Ability:N0}   ·   {T("属性异常")} {stats.Attributes:N0}   ·   {T("姓名缺失")} {stats.NoName:N0}";
        }
        return Group("球员", session.PlayerStats) + "\n\n" + Group("职员", session.StaffStats);
    }

    bool ConfirmDisconnect() => Live is not { History.Count: > 0 } ||
        MessageBox.Show(this, T("断开后无法使用本次撤销记录。已写入的修改仍在游戏中，保存请在 FM 内另存。确定断开吗？"),
            T("断开游戏"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    async void PollGame(object? sender, EventArgs args) => await PollGameAsync();

    void Waiting(string message)
    {
        Workspace.IsEnabled = false;
        Undo.IsEnabled = Redo.IsEnabled = false;
        StateIcon.Text = "\uE72C";
        Status.Foreground = StateIcon.Foreground = ColorOf("#98530B");
        Status.Text = LiveHint.Text = Chinese ? message : Diagnostic(message).Split('\n')[0];
        Status.ToolTip = message;
    }

    async Task PollGameAsync()
    {
        if (Live is not { } session || syncing != null || working) return;
        if (!session.IsAlive) { Disconnect(T("游戏已退出。")); return; }
        if (session.ReconnectReason != null) return;
        using var cancel = new CancellationTokenSource();
        syncing = cancel;
        try
        {
            if (!session.NeedsRefresh)
            {
                try { session.CheckSession(); return; }
                catch (Exception) when (session.NeedsRefresh) { }
            }
            Waiting(T("游戏正在更新，已暂停编辑。日期和名单稳定后自动刷新。"));
            var selected = (Roster.SelectedItem as Row)?.Item ?? person;
            double offset = Scroll.VerticalOffset;
            string oldPage = section;
            if (!await session.ReloadAsync(cancel.Token))
            {
                if (Live == session && session.ReconnectReason is { } reason) Waiting(reason);
                return;
            }
            if (Live != session || cancel.IsCancellationRequested) return;

            if (currencyOverride == null) UpdateCurrency();
            home = session.Manager?.Team ?? -1;
            UpdateLiveHeader(session);
            if (role == Role.Staff) UpdateMenus(SelectedTeam, SelectedJob);
            else staff = [];
            Filter(restore: selected);
            if (session.NeedsRefresh || Live != session) return;
            Workspace.IsEnabled = true;
            RefreshOnline(session);
            if (person != null && section == oldPage) Scroll.ScrollToVerticalOffset(offset);
            Status.Text = !Chinese ? $"{session.GameDate:yyyy-MM-dd}   {T("已同步")}" : $"{session.GameDate:yyyy-MM-dd}   已自动同步   ·   " +
                (session.WriteBlock ?? "保留修改记录，已重置撤销和重做");
            Status.ToolTip = Status.Text;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (Live != session) return;
            if (!session.IsAlive) Disconnect(T("游戏已退出。"));
            else if (session.NeedsRefresh) Waiting($"等待游戏稳定，稍后自动重试。{ex.Message}");
            else Waiting($"更新界面失败，请断开并重新连接。{ex.Message}");
        }
        finally { if (syncing == cancel) syncing = null; }
    }

    void Disconnect(string message)
    {
        syncing?.Cancel();
        if (Live != null)
        {
            previousLog = Report(Live) + "\n\n" + message;
            Live.Dispose();
        }
        career = null;
        staff = [];
        person = null;
        ShowMode();
        Roster.ItemsSource = null;
        StateIcon.Text = "\uE7BA";
        StateIcon.Foreground = ColorOf("#98530B");
        Navigation.Children.Clear();
        GroupBoard.Children.Clear();
        Values.Children.Clear();
        Abilities.Children.Clear();
        Tabs.Children.Clear();
        boxes.Clear();
        meters.Clear();
        FileInfo.Text = "";
        FileInfo.ToolTip = Version.ToolTip = null;
        Version.Text = "Windows   /   FM 27.2.1";
        Status.Text = message;
        Status.ToolTip = message;
        Status.Foreground = ColorOf("#98530B");
        Welcome.Visibility = Visibility.Visible;
        Workspace.Visibility = Visibility.Collapsed;
    }

    bool ReadLive(LiveSession session, Person target)
    {
        try { session.Refresh(target); return true; }
        catch (Exception ex)
        {
            if (!session.IsAlive) Disconnect(ex.Message);
            else Waiting(session.ReconnectReason ?? T("游戏正在更新，等待自动同步。"));
            return false;
        }
    }

    async void ChangeList(Person target, bool transfer)
    {
        if (Live is not { } session || person != target || !session.CanEdit || working || syncing != null) return;
        using var cancel = new CancellationTokenSource();
        try
        {
            IReadOnlyList<LiveOption> options;
            try
            {
                connecting = cancel;
                CancelConnect.Content = T("取消读取");
                CancelConnect.Visibility = Visibility.Visible;
                SetBusy(transfer ? T("正在读取可转入的球队…") : T("正在读取生涯语言库…"));
                options = await Task.Run(() => session.Options(target, transfer, cancel.Token), cancel.Token);
            }
            finally
            {
                SetBusy(null);
                CancelConnect.Content = T("取消连接");
                CancelConnect.Visibility = Visibility.Collapsed;
                connecting = null;
            }
            if (cancel.IsCancellationRequested || Live != session || target != person) return;
            if (options.Count == 0) throw new InvalidOperationException(transfer ?
                T("未找到符合条件的目标球队。主教练、足球总监只可转入对应岗位空缺的球队。") : T("未发现可添加的其他语言。"));
            var dialog = LiveDialog.PickerFor(this, transfer ? T("选择目标球队") : T("添加语言"),
                $"{target.Name}    ·    {options.Count:N0}    ·    {T("搜索或输入")}",
                !Chinese ? T(transfer ? "转会目标" : "添加语言") : transfer ? "只显示可识别的一线队。主教练、足球总监仅显示空缺岗位。下一步核对转会信息。" :
                    "仅列出本生涯中已识别、此人尚未记录的语言。下一步设置熟练度。", T("下一步"),
                q => options.Where(o => (transfer ? o.Name : T(o.Name)).Contains(q, StringComparison.CurrentCultureIgnoreCase) || o.Id.ToString() == q)
                    .Select(o => new LiveDialog.Option(o.Id, !Chinese ? (transfer ? o.Name : T(o.Name)) + "  ·  " + o.Id : o.Name + "     ·     " + o.Description)));
            var picked = dialog.Pick();
            if (picked == null || Live != session || target != person || !session.CanEdit) return;
            var selected = options.Single(o => o.Id == picked.Key);
            int? level = LiveDialog.ConfirmAddition(this, target, selected, transfer);
            if (!level.HasValue || Live != session || target != person || !session.CanEdit) return;
            if (transfer)
            {
                session.Transfer(target, selected);
                // Follow the moved person even when they leave the home squad or a search by old club name.
                switching = true;
                try
                {
                    if (role != Role.Manager) Mine.IsChecked = onlyHome[(int)role] = false;
                    Search.Text = target.Id.ToString();
                }
                finally { switching = false; }
                Waiting(T("转会记录已回读，正在重新加载名单…"));
                await PollGameAsync();
            }
            else
            {
                session.AddLanguage(target, selected, level.Value);
                Draw();
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex) { if (Live == session) LiveError(session, ex); }
    }

    void RefreshLiveClick(object sender, RoutedEventArgs e)
    {
        if (Live is not { } session || person == null) return;
        var offset = Scroll.VerticalOffset;
        var oldPage = section;
        if (!ReadLive(session, person)) return;
        if (currencyOverride == null) UpdateCurrency();
        Draw();
        if (section == oldPage) Scroll.ScrollToVerticalOffset(offset);
        Status.Text = !Chinese ? $"{session.LastChecked:HH:mm:ss}  {T("已刷新")}  {person.Name}  CA {session.Current(person)} / PA {session.Potential(person)}" : $"{session.LastChecked:HH:mm:ss}    已刷新  {person.Name}（{person.Id}）   ·   CA {session.Current(person)} / PA {session.Potential(person)}";
        Status.ToolTip = Status.Text;
    }

    void RefreshOnline(LiveSession session)
    {
        Undo.IsEnabled = session.CanEdit && session.UndoPreview != null;
        Redo.IsEnabled = session.CanEdit && session.RedoPreview != null;
        Reset.IsEnabled = false;
        LiveRefresh.IsEnabled = person != null;
        Changes.IsEnabled = true;
        Changes.Content = Chinese ? $"修改记录（{session.History.Count}）" : $"{T("修改记录")} ({session.History.Count})";
        LiveHint.Text = session.WriteBlock is string warning ? Diagnostic(warning).Split('\n')[0] : T("暂停后点击数值修改，跨天自动刷新。");
        Status.Foreground = StateIcon.Foreground = ColorOf(session.CanEdit ? "#007767" : "#98530B");
        StateIcon.Text = session.CanEdit ? "\uE73E" : "\uE72E";
        Status.Text = session.WriteBlock != null ? LiveHint.Text : (session.History.LastOrDefault() is { } last &&
            last.StartsWith($"{session.GameDate:yyyy-MM-dd} ", StringComparison.Ordinal)
            ? LogLine(last) : $"{session.LastChecked:HH:mm:ss}    {T("已连接")}");
        Status.ToolTip = Status.Text;
    }

    void ConfigureLiveField(LiveSession session, Person p, Field f, TextBox box)
    {
        box.IsReadOnly = true;
        string? reason = session.ReadOnlyReason(p, f);
        var original = session.Original(p, f);
        var current = session.Value(p, f);
        string displayed = current == 0 && f.Min > 0 ? T("未设置") : f.Format(current);
        string prior = current == original ? "" : $"    {T("原值")} {f.Format(original)}";
        box.ToolTip = $"{FieldLabel(f)}    {displayed}{prior}\n" +
            (reason != null ? Diagnostic(reason) : RangeText(f) + "  " + T("编辑提示"));
        box.IsTabStop = reason == null;
        if (reason != null) { box.Cursor = Cursors.Arrow; return; }
        box.Cursor = Cursors.Hand;
        box.PreviewMouseLeftButtonDown += (_, e) => { e.Handled = true; EditLive(session, p, f); };
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; EditLive(session, p, f); } };
    }

    void EditLive(LiveSession session, Person target, Field field)
    {
        if (Live != session || person != target || !session.CanEdit) return;
        var mode = (AbilityMode)Mode.SelectedIndex;
        var value = LiveDialog.Edit(this, session, target, field, mode);
        if (!value.HasValue || Live != session) return;
        if (person != target || !session.CanEdit)
        {
            Status.Text = T("游戏状态已变化，未应用原输入。请核对刷新后的数值。");
            return;
        }
        try
        {
            double scrollTop = Scroll.VerticalOffset;
            var plan = session.Apply(target, field, value.Value, mode);
            if ((field.Index < 0 || plan.Edits.Length > 1 || field.Index == 105 && sortKey == nameof(Row.Age)) && Roster.Items.IsLiveSorting == false)
            {
                Filter(restore: target);
            }
            else Draw();
            if (person == target) ShowEstimate(plan);
            Scroll.ScrollToVerticalOffset(scrollTop);
        }
        catch (Exception ex) { LiveError(session, ex); }
    }

    static string RecoveryText(RecoveryOption item, bool reverse = false)
    {
        string label = T(item.Name);
        if (!string.IsNullOrWhiteSpace(item.InjuryName)) label += " · " + item.InjuryName;
        if (!item.Available) return label + "    —";
        string Format(int value) => ConditionText(item.Name, value);
        var (a, b) = reverse ? (item.Target, item.Current) : (item.Current, item.Target);
        return label + "    " + Format(a) + (a == b ? "" : "   →   " + Format(b));
    }

    void RecoverClick(object sender, RoutedEventArgs e)
    {
        if (Live is not { CanEdit: true } session || person is not { Role: Role.Player } target) return;
        int revision = session.Revision;
        try
        {
            var plan = session.PreviewRecovery(target);
            var dialog = new LiveDialog(this, T("恢复状态") + T("（实验）"), $"{target.Name}    UID {target.Id}",
                T("伤病恢复时间缩短至今天，士气不清除不满。请先备份并暂停游戏。"), T("应用到游戏"));
            dialog.NameInputs.Visibility = Visibility.Visible;
            var boxes = new List<CheckBox>();
            void Update() => dialog.Confirm.IsEnabled = boxes.Any(b => b.IsChecked == true);
            var rows = new StackPanel();
            dialog.NameInputs.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            foreach (var option in plan.Options)
            {
                bool can = option.Available && option.Current != option.Target;
                var box = new CheckBox { Content = RecoveryText(option), IsEnabled = can, IsChecked = can,
                    Margin = new Thickness(4, 7, 4, 7), FontSize = 15 };
                boxes.Add(box);
                rows.Children.Add(box);
                box.Click += (_, _) => Update();
            }
            Update();
            if (dialog.ShowDialog() != true || Live != session || person != target || revision != session.Revision || !session.CanEdit) return;
            session.Recover(plan, Enumerable.Range(0, boxes.Count).Where(i => boxes[i].IsChecked == true));
            Draw();
        }
        catch (Exception ex) { LiveError(session, ex); }
    }

    void LiveHistory(LiveSession session, bool redo)
    {
        if (!session.CanEdit || (redo ? session.RedoPreview : session.UndoPreview) is not { } change) return;
        int revision = session.Revision;
        string linked = session.LinkedPreview(redo);
        var recovery = session.RecoveryHistory(redo);
        string summary = recovery != null ? change.Person.Name + "\n" + string.Join("\n", recovery.Select(x => RecoveryText(x, !redo)))
            : ChangeText(change) + (linked.Length == 0 ? "" : "\n" + linked);
        var dialog = new LiveDialog(this, redo ? T("重做游戏修改") : T("撤销游戏修改"),
            $"UID {change.Person.Id}\n{summary}", T("此操作将直接写入游戏。请确认仍是暂停的同一份生涯。"), redo ? T("重做") : T("撤销"));
        if (dialog.ShowDialog() != true || Live != session || revision != session.Revision || !session.CanEdit) return;
        try
        {
            if (redo) session.Redo(); else session.Undo();
            var who = change.Person;
            if (who.Team != home) onlyHome[(int)who.Role] = false;
            if (person != who) Switch(who.Role, who.Id);
            else if ((linked.Length != 0 || change.Field.Index < 0 || change.Field.Index == 105 && sortKey == nameof(Row.Age)) && Roster.Items.IsLiveSorting == false) Filter(restore: who);
            if (change.Field.Name == "竞技状态") section = "竞技状态";
            if (recovery == null && change.Field.Index >= 0 && !(section == "档案" && change.Field.Group == "合同")) section = PageFor(change.Field.Group);
            Draw();
        }
        catch (Exception ex) { LiveError(session, ex); }
    }

    void LiveError(LiveSession session, Exception ex)
    {
        if (!session.IsAlive) Disconnect(ex.Message);
        else if (session.NeedsRefresh) Waiting(T("游戏状态变化，已暂停编辑，等待自动同步。"));
        else Draw();
        Error(ex);
    }

    void SaveHelp() => MessageBox.Show(this, !Chinese ? T("保存在线") : "已确认的修改会直接应用到当前游戏。请在 FM27 内另存为新文件，保留原档。\n\n游戏可能缓存或重算部分属性。请重新进入人物页面，并在重载新档、推进日期后核对。断开不会撤销修改。",
        T("如何保存在线修改"), MessageBoxButton.OK, MessageBoxImage.Information);

    static string Report(LiveSession session) =>
        $"FM 27.2.1   {session.Version}   {session.GameDate:yyyy-MM-dd}\n{ScanReport(session)}\n" +
        $"{(Chinese ? "最后核对" : "FM27")} {session.LastChecked:HH:mm:ss}   {(session.WriteBlock is string reason ? Diagnostic(reason) : T("已识别执教球队"))}\n\n" +
        string.Join("\n\n", session.History.Reverse().Select(LogLine)) + "\n\n" + (Chinese ? "回读只代表当前游戏的数值。请在游戏中另存并重载核对。" : T("保存在线"));

    void LastLogClick(object sender, RoutedEventArgs e) => ShowLog(previousLog ?? "");
    void ShowLiveLog(LiveSession session) => ShowLog(Report(session));
    void ShowLog(string text)
    {
        var box = new TextBox
        {
            IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(14), BorderThickness = new Thickness(0),
            Text = text
        };
        new Window { Content = box, Owner = this, Title = T("在线修改记录（Ctrl+A 全选，Ctrl+C 复制）"), Width = 645, Height = 410,
            FontFamily = FontFamily, FontSize = 14, WindowStartupLocation = WindowStartupLocation.CenterOwner }.ShowDialog();
    }
}
