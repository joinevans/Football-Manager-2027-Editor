using FmLive;
using FmSave;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace FmEditor;

public partial class MainWindow
{
    static string ConditionText(string name, int value) => name switch
    {
        "体力" or "比赛锐度" => $"{value / 100m:0.##}%",
        "伤病" => $"{value} {T("天")}",
        "士气" => $"{value}/20",
        _ => value.ToString()
    };

    void DrawCondition(LiveSession session, Person target)
    {
        void Note(string text) => ExtraInfo.Children.Add(new TextBlock { Text = text,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 6, 12, 6), Foreground = ColorOf("#51677B") });
        PlayerConditionInfo state;
        try { state = session.PlayerCondition(target); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException)
        {
            Note(Diagnostic(ex.Message));
            return;
        }
        var cards = new UniformGrid { Columns = 2 };
        string? blocked = session.ReadOnlyReason(target, Career.Fields(target)[0]);
        void Score(int index, string label, int? current) =>
            cards.Children.Add(FactCard(target, session, label, current is int n ? ConditionText(label, n) : null,
                blocked == null && current.HasValue ? () => EditCondition(session, target, index, current.Value) : null,
                current == null ? "无法确认" : blocked));
        Score(0, "比赛锐度", state.Sharpness);
        Score(1, "体力", state.Condition);
        Score(2, "疲劳", state.Fatigue);
        Score(3, "士气", state.Morale);
        ExtraInfo.Children.Add(cards);
        ExtraInfo.Children.Add(new TextBlock { Text = T("伤病记录"), FontSize = 16, FontWeight = FontWeights.Bold,
            Foreground = ColorOf("#14364B"), Margin = new Thickness(12, 16, 12, 6) });
        if (state.Injuries is not { Count: > 0 } injuries)
            Note(T(state.Injuries == null ? "无法确认" : "没有当前伤病"));
        else
            foreach (var injury in injuries)
            {
                if (injury.Name.Length != 0) Note(injury.Name);
                var row = new UniformGrid { Columns = 2 };
                void Detail(string key, string text) => row.Children.Add(FactCard(target, session, key, text, null, null));
                Detail("受伤日期", injury.Start.ToString("yyyy-MM-dd"));
                Detail("预计恢复", injury.RecoveryDate.ToString("yyyy-MM-dd"));
                Detail("总天数", injury.TotalDays.ToString());
                Detail("剩余天数", injury.RemainingDays.ToString());
                ExtraInfo.Children.Add(new Border { Child = row, Margin = new Thickness(0, 0, 0, 8),
                    BorderBrush = ColorOf("#D8E4EA"), BorderThickness = new Thickness(0, 0, 0, 1) });
            }
        Note(T("仅显示可核实的伤病。请在游戏暂停时调整状态。"));
    }

    static bool TryConditionValue(RecoveryOption option, string input, out int value)
    {
        value = 0;
        if (option.Name is "比赛锐度" or "体力")
        {
            string text = input.Trim().Replace(',', '.');
            int dot = text.IndexOf('.');
            if (dot >= 0 && text.Length - dot > 3) return false;
            if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal percent) ||
                percent is < 0 or > 100) return false;
            value = (int)(percent * 100);
        }
        else if (!int.TryParse(input, out value)) return false;
        return option.Available && value >= option.Min && value <= option.Max && value != option.Current;
    }

    void EditCondition(LiveSession session, Person target, int index, int displayed)
    {
        if (Live != session || person != target || !session.CanEdit) return;
        try
        {
            int revision = session.Revision;
            var plan = session.PreviewRecovery(target);
            var option = plan.Options[index];
            if (!option.Available || option.Current != displayed)
            {
                Draw();
                Status.Text = T("游戏状态已变化，未应用原输入。请核对刷新后的数值。");
                return;
            }
            bool percent = index < 2;
            var range = percent ? "0–100%   " + T("请输入百分比数值，最多两位小数。") : $"{option.Min}–{option.Max}";
            var d = new LiveDialog(this, $"{T("修改")} {T(option.Name)}", $"{target.Name}    UID {target.Id}",
                range + "\n" + T("请确认人物和当前数值与暂停的游戏一致。"), T("应用到游戏"));
            d.EditArea.Visibility = Visibility.Visible;
            d.FieldSummary.Text = $"{T(option.Name)}    {ConditionText(option.Name, displayed)}    →";
            d.NewValue.Width = 120;
            d.NewValue.MaxLength = percent ? 6 : 5;
            d.NewValue.TextChanged += (_, _) => d.Confirm.IsEnabled =
                revision == session.Revision && TryConditionValue(option, d.NewValue.Text, out _);
            d.NewValue.Text = percent ? (displayed / 100m).ToString("0.##") : displayed.ToString();
            d.Loaded += (_, _) => { d.NewValue.Focus(); d.NewValue.SelectAll(); };
            if (d.ShowDialog() != true || !TryConditionValue(option, d.NewValue.Text, out int value)) return;
            if (session != Live || target != person || !session.CanEdit || session.Revision != revision)
            {
                Status.Text = T("游戏状态已变化，未应用原输入。请核对刷新后的数值。");
                return;
            }
            session.AdjustCondition(plan, index, value);
            Draw();
        }
        catch (Exception ex) { if (Live == session) LiveError(session, ex); }
    }
}
