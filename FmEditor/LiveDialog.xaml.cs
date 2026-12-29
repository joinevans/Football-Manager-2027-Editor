using FmLive;
using FmSave;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace FmEditor;

public partial class LiveDialog : Window
{
    Field? field;
    public LiveDialog(Window owner, string title, string info, string warning, string button)
    {
        InitializeComponent();
        Owner = owner;
        Title = "FM27   " + title;
        Heading.Text = title;
        Info.Text = info;
        Warning.Text = warning;
        Confirm.Content = button;
    }

    public static GameInstance? Choose(Window owner, IReadOnlyList<GameInstance> games)
    {
        var dialog = new LiveDialog(owner, T("连接正在运行的游戏"),
            T("请先备份并载入单人生涯，暂停日期推进。双击下方游戏进程即可连接。"),
            !Chinese ? "FM27 27.2.1 · Steam 27314995 / Game Pass 0.9.2701.0" : "当前仅适配 FM27 27.2.1 的 Steam 27314995 和 Game Pass 0.9.2701.0。连接后请先核对日期、球队和主教练。", T("连接游戏"));
        dialog.Confirm.IsEnabled = false;
        dialog.Instances.Visibility = Visibility.Visible;
        dialog.Instances.ItemsSource = games;
        if (games.Count == 1) dialog.Instances.SelectedIndex = 0;
        return dialog.ShowDialog() == true ? dialog.Instances.SelectedItem as GameInstance : null;
    }

    public static int? Edit(MainWindow owner, IPersonSource session, Person person, Field field,
        AbilityMode mode = AbilityMode.Manual)
    {
        bool live = session is LiveSession;
        var dialog = new LiveDialog(owner, $"{T("修改")} {MainWindow.FieldLabel(field)}",
            $"{person.Name}    {T(live ? "游戏 UID" : "存档 ID")} {person.Id}\n{person.TeamName}    CA {session.Current(person)}    PA {session.Potential(person)}",
            RangeText(field) + "  " + (live ? T("请确认人物和当前数值与暂停的游戏一致。") : T("另存新档后生效。")),
            live ? T("应用到游戏") : T("确认修改"));
        if (field.Kind == Storage.Money)
        {
            int original = session.Value(person, field);
            var money = owner.Money;
            dialog.PrepareMoney(money, field, original, live);
            dialog.Loaded += (_, _) => { dialog.NewValue.Focus(); dialog.NewValue.SelectAll(); };
            return dialog.ShowDialog() == true && money.Parse(field, dialog.NewValue.Text, out int raw) && raw != original ? raw : null;
        }
        dialog.field = field;
        dialog.EditArea.Visibility = Visibility.Visible;
        dialog.FieldSummary.Text = $"{MainWindow.FieldLabel(field)}    {field.Format(session.Value(person, field))}    →";
        dialog.NewValue.MaxLength = field.Kind == Storage.Date ? 10 : Math.Max(3, field.Max.ToString().Length);
        if (dialog.NewValue.MaxLength > 4) dialog.NewValue.Width = 148;
        dialog.NewValue.Text = field.Format(session.Value(person, field));
        if (session is LiveSession game && field.Index is >= 0 and < 54 && mode != AbilityMode.Manual)
        {
            int revision = game.Revision;
            var hint = dialog.Warning.Text;
            dialog.NewValue.TextChanged += (_, _) =>
            {
                if (revision != game.Revision || game.ReadOnlyReason(person, field) != null)
                {
                    dialog.Confirm.IsEnabled = false;
                    dialog.Warning.Text = T("游戏状态已变化，未应用原输入。请核对刷新后的数值。");
                    return;
                }
                dialog.Confirm.IsEnabled = field.TryParse(dialog.NewValue.Text, out int proposed);
                var estimate = dialog.Confirm.IsEnabled ? MainWindow.EstimateText(game.Plan(person, field, proposed, mode)) : "";
                dialog.Warning.Text = estimate.Length == 0 ? hint : hint + "\n" + estimate;
            };
        }
        dialog.Loaded += (_, _) => { dialog.NewValue.Focus(); dialog.NewValue.SelectAll(); };
        return dialog.ShowDialog() == true && field.TryParse(dialog.NewValue.Text, out int v) ? v : null;
    }

    internal void PrepareMoney(GameCurrency money, Field field, int original, bool live)
    {
        EditArea.Visibility = Visibility.Visible;
        FieldSummary.Text = $"{MainWindow.FieldLabel(field)} ({T(money.Name)})\n{money.Detail(original)}";
        NewValue.Width = 190;
        NewValue.FontSize = 17;
        NewValue.MaxLength = 18;
        NewValue.TextChanged += (_, _) =>
        {
            bool valid = money.Parse(field, NewValue.Text, out int pounds);
            Confirm.IsEnabled = valid && original != pounds;
            Warning.Text = !Chinese ? $"{T("金额提示")} ({money.Code})  {money.Exact(field.Min)} – {money.Exact(field.Max)}" +
                (valid ? $"\n£{pounds:N0} ≈ {money.Exact(pounds)}" : "") : $"请输入{money.Name}整数，范围 {money.Exact(field.Min)} 至 {money.Exact(field.Max)}，不带单位或分隔符。" +
                (valid ? $"\n{(live ? "游戏将写入" : "另存时写入")} £{pounds:N0}，折合 {money.Exact(pounds)}。" : "");
        };
        NewValue.Text = money.Amount(original).ToString();
    }

    public record Option(int Key, string Text);
    public static LiveDialog PickerFor(Window owner, string title, string info, string hint, string action,
        Func<string, IEnumerable<Option>> search)
    {
        var d = new LiveDialog(owner, title, info, hint, action);
        d.Picker.Visibility = Visibility.Visible;
        d.Confirm.IsEnabled = false;
        d.Query.TextChanged += (_, _) => d.Options.ItemsSource = search(d.Query.Text.Trim()).ToArray();
        d.Options.SelectionChanged += (_, _) => d.Confirm.IsEnabled = d.Options.SelectedItem != null;
        d.Options.ItemsSource = search("").ToArray();
        d.Loaded += (_, _) => d.Query.Focus();
        return d;
    }

    public Option? Pick() => ShowDialog() == true ? Options.SelectedItem as Option : null;

    public static int? ConfirmAddition(Window owner, Person p, LiveOption option, bool transfer)
    {
        string action = transfer ? T("确认转会") : T("确认添加语言");
        string target = transfer ? $"{p.TeamName}  →  {option.Name}（UID {option.Id}）" : T(option.Name);
        string note = transfer
            ? T("沿用原合同薪资和到期日，任职日期更新为今天。不会处理转会费、注册、阵容或战术。")
                + (p.Role == Role.Player ? T("请先移出比赛阵容，转会后重新分配号码。") :
                    p.Role == Role.Manager ? T("玩家执教控制权能否随合同转移尚未实测。") : T("保留现有岗位。"))
            : !Chinese ? T("添加语言") + " 1–10" : "将新增一条独立的语言记录，熟练度范围 1–10。";
        var d = new LiveDialog(owner, action + T("（实验）"), $"{p.Name}    UID {p.Id}\n{target}",
            note + (!Chinese ? " " + T("警告") + " " + T("成功清空历史") : "此操作将直接写入游戏，成功后清空撤销和重做。尚未实机验证，可能导致游戏崩溃或存档异常。仅在已备份的暂停副本中继续。"), action);
        if (!transfer)
        {
            d.field = new Field("语言", option.Name, 200, 1, 1, 10);
            d.EditArea.Visibility = Visibility.Visible;
            d.FieldSummary.Text = T("语言") + "    1–10";
            d.NewValue.Text = "10";
            d.Loaded += (_, _) => { d.NewValue.Focus(); d.NewValue.SelectAll(); };
        }
        if (d.ShowDialog() != true) return null;
        return transfer ? 1 : int.Parse(d.NewValue.Text);
    }

    internal static PersonNames? EditNames(Window owner, Person person, PersonNames original)
    {
        var d = new LiveDialog(owner, T("修改姓名") + T("（实验）"), $"{person.Name}    UID {person.Id}", "", T("应用到游戏"));
        d.NameInputs.Visibility = Visibility.Visible;
        TextBox Input(string label, string value, bool visible = true)
        {
            var box = new TextBox { Text = value, Height = 35, VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(9, 0, 9, 0), BorderBrush = (System.Windows.Media.Brush)d.FindResource("Line") };
            if (!visible) return box;
            System.Windows.Automation.AutomationProperties.SetName(box, T(label));
            var panel = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            panel.Children.Add(new TextBlock { Width = 136, Text = T(label), VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(box);
            d.NameInputs.Children.Add(panel);
            return box;
        }
        var first = Input("名字", original.First, original.First.Length != 0);
        var last = Input("姓氏", original.Last, original.Last.Length != 0);
        var common = Input("常用名", original.Common, original.Common.Length != 0 || original.Last.Length != 0);
        var full = Input("全名", original.Full);
        PersonNames Read() => new PersonNames(first.Text, last.Text, common.Text, full.Text).Trimmed();
        void Validate()
        {
            var text = Read();
            bool valid = text.ValidChange(original);
            d.Confirm.IsEnabled = valid && text != original;
            d.Info.Text = $"{T("当前显示")}    {text.Display}    ·    UID {person.Id}";
            d.Warning.Text = !valid ? T("请检查姓名，单项最多 80 个 UTF-8 字节。") : Chinese
                ? "直接输入姓名，列表优先显示常用名，档案全名单独保存。请先备份并暂停游戏。"
                : T("姓名输入说明");
        }
        foreach (var box in new[] { first, last, common, full }) box.TextChanged += (_, _) => Validate();
        Validate();
        d.Loaded += (_, _) =>
        {
            var box = new[] { first, last, common, full }.First(x => x.IsVisible);
            box.Focus();
            box.SelectAll();
        };
        return d.ShowDialog() == true ? Read() : null;
    }

    public static int? FullName(Window owner, Person person, FullNameField name)
    {
        var d = new LiveDialog(owner, T("修改档案全名"), person.Name, !Chinese ? T("仅全名") : "仅修改档案全名，列表姓名、常用名和存档摘要保持不变。", T("确认修改"));
        d.Picker.Visibility = Visibility.Visible;
        d.Options.Visibility = Visibility.Collapsed;
        d.Query.Text = string.IsNullOrEmpty(person.FullName) ? person.Name : person.FullName;
        d.Query.MaxLength = 320;
        d.Loaded += (_, _) => { d.Query.Focus(); d.Query.SelectAll(); };
        return d.ShowDialog() == true ? name.Register(d.Query.Text) : null;
    }

    void ConnectInstance(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || sender is not ListBoxItem { Content: GameInstance game }) return;
        e.Handled = true;
        Instances.SelectedItem = game;
        DialogResult = true;
    }

    void Selection(object sender, RoutedEventArgs e) =>
        Confirm.IsEnabled = Instances.SelectedItem != null;

    void Accept(object sender, RoutedEventArgs e)
    {
        if (field != null && !field.TryParse(NewValue.Text, out _))
        {
            Warning.Text = RangeText(field) + "  ";
            NewValue.Focus();
            NewValue.SelectAll();
            return;
        }
        DialogResult = true;
    }
}
