using FmSave;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FmEditor;

public partial class MainWindow
{
    static string PageFor(string group) => group switch
    {
        "位置" or "技术" or "精神" or "身体" => "综合属性",
        "其他" or "门将" => "门将与其他",
        "执教" or "管理" or "评估" or "分析与医疗" => "职员能力",
        "进攻风格" or "防守风格" or "临场与训练" or "经营与管理" => "执教倾向",
        _ => group
    };

    bool IsGrouped => section is "综合属性" or "门将与其他" or "职员能力" or "执教倾向";

    static string ShortLabel(Field f) => f.Name switch
    {
        "想象力" => "才华",
        "决心" => "意志力",
        "权威" => "威严",
        "培养年轻球员" => "青训培养",
        _ => FieldLabel(f)
    };

    void DrawGroups(Person p, IReadOnlyList<Field> fields)
    {
        string[] groups = section switch
        {
            "综合属性" => ["位置", "技术", "精神", "身体"],
            "门将与其他" => ["门将", "其他"],
            "执教倾向" => ["进攻风格", "防守风格", "临场与训练", "经营与管理"],
            _ => ["执教", "管理", "评估", "分析与医疗"]
        };
        foreach (var group in groups)
        {
            var items = fields.Where(f => f.Group == group || group == "管理" && f.Name == "适应性").ToArray();
            var panel = new StackPanel();
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
            var count = new TextBlock
            {
                Text = items.Length + (Chinese ? " 项" : ""), Foreground = ColorOf("#617389"),
                VerticalAlignment = VerticalAlignment.Center, FontSize = 12
            };
            DockPanel.SetDock(count, Dock.Right);
            header.Children.Add(count);
            header.Children.Add(new TextBlock
            {
                Text = T(group == "位置" ? "位置熟练度" : group), TextWrapping = TextWrapping.Wrap,
                Foreground = ColorOf("#14364B"), FontWeight = FontWeights.Bold, FontSize = 16
            });
            panel.Children.Add(new Border
            {
                Child = header, BorderBrush = ColorOf("#6BC5B3"), BorderThickness = new Thickness(0, 0, 0, 2),
                Margin = new Thickness(0, 0, 0, 4)
            });
            foreach (var f in items) panel.Children.Add(Input(p, f, true));
            GroupBoard.Children.Add(new Border
            {
                Child = panel, BorderBrush = ColorOf("#D8E4EA"), Padding = new Thickness(12, 6, 12, 6)
            });
        }
        LayoutGroups(GroupBoard.ActualWidth, true);
        if (section == "执教倾向")
        {
            var panel = new WrapPanel { Margin = new Thickness(6, 3, 6, 6) };
            foreach (var (field, value) in Career.StaffReferences(career!, p))
            {
                string text = value is >= 1 and <= 20 ? $"{value}/20" : "—";
                panel.Children.Add(new TextBlock { Text = $"{T(field.Name)}  #{field.Index}    {text}",
                    Margin = new Thickness(8, 5, 14, 5), Foreground = ColorOf("#51677B") });
            }
            ExtraInfo.Children.Add(new Expander { Header = T("以下字段含义待核实，仅供查看。"),
                Margin = new Thickness(12), Content = panel });
        }
    }

    void ReflowGroups(object sender, SizeChangedEventArgs e) => LayoutGroups(e.NewSize.Width);

    void LayoutGroups(double width, bool force = false)
    {
        int count = GroupBoard.Children.Count;
        if (count == 0) return;
        int columns = Math.Min(count, width >= (Chinese ? 780 : 1040) ? 4 : width >= (Chinese ? 390 : 490) ? 2 : 1);
        if (!force && GroupBoard.ColumnDefinitions.Count == columns) return;
        GroupBoard.ColumnDefinitions.Clear();
        GroupBoard.RowDefinitions.Clear();
        for (int i = 0; i < columns; ++i)
            GroupBoard.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < count; ++i)
        {
            if (i % columns == 0) GroupBoard.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var group = (Border)GroupBoard.Children[i];
            Grid.SetRow(group, i / columns);
            Grid.SetColumn(group, i % columns);
            group.BorderThickness = new Thickness(i % columns == 0 ? 0 : 1, 0, 0, 0);
            group.Margin = new Thickness(0, i < columns ? 0 : 14, 0, 0);
        }
    }
}
