using FmSave;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace FmEditor;

internal readonly record struct Bounds(int? Min, int? Max)
{
    public bool Matches(int? value) => this == default ||
        value.HasValue && (Min == null || value >= Min) && (Max == null || value <= Max);
    public override string ToString() => (Min, Max) switch
    {
        (null, _) => $"≤{Max}",
        (_, null) => $"≥{Min}",
        _ when Min == Max => $" {Min}",
        _ => $" {Min}–{Max}"
    };
}

internal sealed record PlayerFilter(Field[] Positions, int Skill = 15, Bounds Age = default, Bounds CA = default, Bounds PA = default)
{
    public static readonly PlayerFilter Empty = new([]);
    public bool Active => Positions.Length > 0 || Age != default || CA != default || PA != default;
    public bool Matches(IPersonSource data, Person p)
    {
        if ((CA != default && !CA.Matches(data.Current(p))) || (PA != default && !PA.Matches(data.Potential(p))) ||
            (Age != default && !Age.Matches(data.Age(p)))) return false;
        if (Positions.Length == 0) return true;
        foreach (var position in Positions)
            if (data.Value(p, position) >= Skill) return true;
        return false;
    }

    public string Summary(bool compact = false)
    {
        var parts = new List<string>();
        if (Positions.Length != 0)
        {
            string names = compact && Positions.Length > 3 ? $"{Positions.Length} {T("位置")}" : string.Join("、", Positions.Select(f => T(f.Name)));
            parts.Add(names + $" ≥{Skill}");
        }
        if (Age != default) parts.Add(compact ? Age.ToString().TrimStart() + (Chinese ? "岁" : " " + T("岁")) : T("年龄") + Age);
        if (CA != default) parts.Add("CA" + CA);
        if (PA != default) parts.Add("PA" + PA);
        if (compact && Positions.Length > 0 && parts.Count > 1)
            return parts[0] + "\n" + string.Join("  ", parts.Skip(1).Select(s => s.Replace(" ", "")));
        return string.Join(compact ? "  " : "  ·  ", parts);
    }
}

public partial class PlayerFilterDialog : Window
{
    readonly Func<PlayerFilter, int> count;
    internal PlayerFilter Result { get; private set; } = PlayerFilter.Empty;
    internal PlayerFilterDialog(PlayerFilter initial, Func<PlayerFilter, int> count)
    {
        InitializeComponent();
        Title = "FM27   " + T("球员筛选");
        this.count = count;
        foreach (var f in Career.PlayerPositions)
            Positions.Children.Add(new ToggleButton { Content = T(f.Name), Tag = f });
        Fill(initial);
        foreach (var toggle in Positions.Children.OfType<ToggleButton>()) toggle.Click += (_, _) => UpdatePreview();
        foreach (var box in new[] { Skill, MinAge, MaxAge, MinCA, MaxCA, MinPA, MaxPA })
        {
            box.TextChanged += (_, _) => UpdatePreview();
            box.GotKeyboardFocus += (_, _) => box.SelectAll();
        }
    }

    bool filling;
    void Fill(PlayerFilter filter)
    {
        filling = true;
        foreach (var b in Positions.Children.OfType<ToggleButton>()) b.IsChecked = filter.Positions.Contains((Field)b.Tag);
        Skill.Text = filter.Skill.ToString();
        MinAge.Text = filter.Age.Min.ToString(); MaxAge.Text = filter.Age.Max.ToString();
        MinCA.Text = filter.CA.Min.ToString(); MaxCA.Text = filter.CA.Max.ToString();
        MinPA.Text = filter.PA.Min.ToString(); MaxPA.Text = filter.PA.Max.ToString();
        filling = false;
        UpdatePreview();
    }
    static Bounds Read(string name, TextBox low, TextBox high, int min, int max)
    {
        int? Parse(TextBox box)
        {
            string text = box.Text.Trim();
            if (text.Length == 0) return null;
            if (int.TryParse(text, out var n) && n >= min && n <= max) return n;
            throw new FormatException(!Chinese ? $"{T(name)} · {T("范围无效")} ({min}–{max})" : $"{name}请填写 {min}–{max} 的整数，或留空。");
        }
        var bounds = new Bounds(Parse(low), Parse(high));
        if (bounds.Min > bounds.Max) throw new FormatException(!Chinese ? $"{T(name)} · {T("最低")} > {T("最高")}" : $"{name}的最低值不能高于最高值。");
        return bounds;
    }
    void UpdatePreview()
    {
        if (filling) return;
        var positions = Positions.Children.OfType<ToggleButton>().Where(b => b.IsChecked == true).Select(b => (Field)b.Tag).ToArray();
        try
        {
            if (!int.TryParse(Skill.Text, out int level) || level is < 2 or > 20)
            {
                if (positions.Length > 0) throw new FormatException(!Chinese ? T("最低熟练度") + " 2–20" : "最低熟练度请填写 2–20 的整数。");
                level = 15;
            }
            Result = new(positions, level, Read("年龄", MinAge, MaxAge, 0, 120),
                Read("CA", MinCA, MaxCA, 1, 200), Read("PA", MinPA, MaxPA, 1, 200));
            Preview.Text = !Chinese ? $"{T("符合条件")}  {count(Result):N0}" : $"符合条件  {count(Result):N0} 人";
            Hint.Text = T("已计入关键词和本队条件。范围包含两端，未选位置时不限。");
            Hint.Foreground = (Brush)FindResource("Muted");
            Apply.IsEnabled = true;
        }
        catch (FormatException ex)
        {
            Hint.Foreground = Brushes.Firebrick;
            Hint.Text = ex.Message;
            Preview.Text = "";
            Apply.IsEnabled = false;
        }
    }
    void Reset(object sender, RoutedEventArgs e) => Fill(PlayerFilter.Empty);
    void Accept(object sender, RoutedEventArgs e) => DialogResult = true;
}

public partial class MainWindow
{
    PlayerFilter playerFilter = PlayerFilter.Empty;
    void UpdateFilterBar()
    {
        bool active = playerFilter.Active;
        PlayerFilters.Visibility = ShowIf(role == Role.Player);
        RemovePlayerFilter.Visibility = ShowIf(active);
        Criteria.Text = active ? playerFilter.Summary(true) : T("位置多选、年龄、CA、PA");
        Criteria.ToolTip = active ? playerFilter.Summary() : Criteria.Text;
        Criteria.Foreground = (Brush)FindResource(active ? "Teal" : "Muted");
    }
    void ApplyPlayerFilter(PlayerFilter next)
    {
        playerFilter = next;
        UpdateFilterBar();
        Filter(person?.Id);
    }
    void PlayerFilterClick(object sender, RoutedEventArgs e)
    {
        if (career == null || role != Role.Player) return;
        var source = career;
        var dialog = new PlayerFilterDialog(playerFilter, f => career == source && role == Role.Player ? Query(source, f).Count() : 0)
            { Owner = this };
        if (dialog.ShowDialog() == true && career == source && role == Role.Player && Live?.NeedsRefresh != true) ApplyPlayerFilter(dialog.Result);
    }
    void RemovePlayerFilterClick(object sender, RoutedEventArgs e) => ApplyPlayerFilter(PlayerFilter.Empty);
}
