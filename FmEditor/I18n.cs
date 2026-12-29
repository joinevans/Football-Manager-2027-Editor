global using static FmEditor.I18n;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using FmSave;

namespace FmEditor;

// Only display strings are localized. Save fields, menu keys and game data stay unchanged.
internal static class I18n
{
    internal static readonly string[] Names = ["简体中文", "English", "Français", "Deutsch", "日本語", "한국어", "Italiano", "Español"];
    internal static readonly string[] Codes;
    internal static readonly Dictionary<string,string[]> Catalog = new(StringComparer.Ordinal);
    internal static int LocaleIndex { get; private set; }
    internal static bool Chinese => LocaleIndex == 0;
    static I18n()
    {
        using var reader = new StreamReader(typeof(I18n).Assembly.GetManifestResourceStream("FmEditor.Translations.tsv")!);
        Codes = reader.ReadLine()!.Split('\t');
        while (reader.ReadLine() is { Length: > 0 } line)
        {
            var cells = line.Split('\t');
            if (cells.Length != Names.Length || cells.Any(string.IsNullOrWhiteSpace)) throw new InvalidDataException(cells[0]);
            Catalog.Add(cells[0], cells);
        }
    }
    static ResourceDictionary? currentDictionary;
    internal static void SelectLanguage(int index)
    {
        LocaleIndex = index;
        var resources = new ResourceDictionary();
        foreach (var pair in Catalog) resources["UI." + pair.Key.Replace(' ', '_')] = pair.Value[index];
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        if (currentDictionary != null) dictionaries.Remove(currentDictionary);
        dictionaries.Add(currentDictionary = resources);
    }
    internal static string T(string key) => Chinese ? key : Catalog.TryGetValue(key, out var row) ? row[LocaleIndex] : key;
    internal static string PositionText(string position) => Chinese ? position : string.Join(" / ", position.Split(" / ").Select(T));
    // Only translate the fixed columns in the log. Names and before/after values are user data.
    internal static string LogLine(string line)
    {
        if (Chinese) return line;
        var parts = line.Split("  ");
        if (parts.Length < 6) return line;
        bool experiment = parts[2] == "实验";
        parts[2] = experiment ? T("（实验）").Trim() : T(parts[2]);
        if (parts[4] is "恢复状态" or "竞技状态")
            for (int i = 5; i < parts.Length - 1; i += 2) parts[i] = T(parts[i]);
        if (!experiment) parts[4] = T(parts[4]);
        else if (parts[4].StartsWith("添加") && parts[5].StartsWith("熟练度 "))
        {
            parts[4] = T("添加语言") + " " + T(parts[4][2..]);
            parts[5] = T("熟练度") + parts[5][3..];
        }
        if (parts.Length > 6 && parts[^2] == "操作失败") parts[^2] = T(parts[^2]);
        else parts[^1] = T(parts[^1]);
        return string.Join("  ", parts);
    }
    internal static string RangeText(Field field) => Chinese ? field.Range : field.Kind == Storage.Date ? "yyyy-MM-dd" : $"{field.Min}–{field.Max}";
    internal static string Diagnostic(string text)
    {
        if (Chinese || Catalog.ContainsKey(text)) return T(text);
        if (Catalog.Values.Any(row => row[LocaleIndex] == text)) return text;
        if (!text.Any(c => c is >= '\u4e00' and <= '\u9fff')) return text;
        string key = text switch
        {
            _ when text.Contains("账户") || text.Contains("权限") || text.Contains("管理员") => "权限不足",
            _ when text.Contains("只读") || text.Contains("浏览") => "仅供查看",
            _ when text.Contains("构建") || text.Contains("版本") || text.Contains("格式") => "不兼容",
            _ when text.Contains("覆盖") || text.Contains("原档") => "原档保护",
            _ when text.Contains("变化") || text.Contains("刷新") || text.Contains("重连") => "状态变化",
            _ when text.Contains("合同") && text.Contains("日期") => "合同日期",
            _ when text.Contains("另存") || text.Contains("保存") => "保存失败",
            _ when text.Contains("游戏") || text.Contains("连接") => "状态变化",
            _ => "未知错误"
        };
        return T(key) + "\n\n" + text;
    }
}

public partial class MainWindow
{
    static readonly string LanguageFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FmEditor", "language.txt");

    void InitLanguage()
    {
        int index = 0;
        try
        {
            if (Application.Current is App && File.Exists(LanguageFile))
                index = Math.Max(0, Array.IndexOf(Codes, File.ReadAllText(LanguageFile).Trim()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        SetLanguage(index);
    }

    void LanguageClick(object sender, RoutedEventArgs e)
    {
        CommitFocused();
        var menu = new ContextMenu { PlacementTarget = LanguageButton, Placement = PlacementMode.Bottom, MinWidth = 164 };
        foreach (var (name, index) in Names.Select((n, i) => (n, i)))
        {
            var item = new MenuItem { Header = name, IsChecked = index == LocaleIndex, Padding = new Thickness(6, 5, 12, 5) };
            item.Click += (_, _) =>
            {
                if (Live?.NeedsRefresh == true) return;
                SetLanguage(index);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(LanguageFile)!);
                    File.WriteAllText(LanguageFile, Codes[index]);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Error(ex); }
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    internal void SetLanguage(int index)
    {
        SelectLanguage(index);
        LanguageButton.Content = Codes[index].ToUpperInvariant() + " ▾";
        LanguageButton.ToolTip = Names[index] + " / Language";
        ModeTitle.Visibility = ShowIf(Chinese || ActualWidth >= 1200);
        UpdateCurrency();
        ShowMode();
        int priorMode = Mode.SelectedIndex;
        Mode.ItemsSource = Modes;
        Mode.SelectedIndex = Math.Max(0, priorMode);
        if (career == null)
        {
            Status.Text = T("本地编辑    ·    始终保留原始存档");
            return;
        }
        if (role == Role.Staff) UpdateMenus(SelectedTeam, SelectedJob);
        BuildNavigation();
        if (career is Career file) SetFileVersion(file);
        // Redraw in place. Re-querying the roster here would reread live memory and
        // drop a selected person whose edited values no longer meet the filter.
        foreach (Row row in Roster.Items) row.UpdateLanguage();
        UpdateCount(Roster.Items.Count);
        Estimate.Visibility = Visibility.Collapsed;
        if (person != null) Draw();
        else
        {
            EmptyMessage.Text = T("未找到匹配记录");
            Refresh();
        }
    }

    string PageHint(string hint)
    {
        if (Chinese || hint.Length == 0) return hint;
        return section switch
        {
            "档案" => T("档案说明") + (Live == null ? "" : " " + T("选择目标球队") + T("（实验）")),
            "岗位" => T("岗位说明"),
            "合同" => Values.Children.Count == 0 ? T("未识别") : "yyyy-MM-dd  ·  " + T("合同日期") + " " + T("金额提示"),
            "语言" => Values.Children.Count == 0 ? T("未识别") : T("语言") + " 1–10   ·   " + T("添加语言") + T("（实验）"),
            "个性" => T("个性") + "  1–20",
            "资料" => T("声誉") + "  0–10,000",
            _ => T(hint)
        };
    }
}
