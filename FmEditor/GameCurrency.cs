using FmSave;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Xml;
using System.Xml.Linq;

namespace FmEditor;

// FM27 preference indices and amounts observed for the same GBP balance. See docs/USAGE.md.
internal sealed record GameCurrency(string Code, string Name, string Symbol, int? Preference, long Units)
{
    const decimal BaseAmount = 19_414_984m;
    public static readonly GameCurrency Euro = new("EUR", "欧元", "€", 7, 22_601_005);
    public static readonly GameCurrency[] All =
    [
        Euro, new("GBP", "英镑", "£", 0, 19_414_984), new("USD", "美元", "$", 24, 26_164_002),
        new("CNY", "人民币", "¥", null, 175_876_378), new("HKD", "港币", "HK$", 35, 205_268_885),
        new("INR", "印度卢比", "₹", 38, 248_149_186), new("VND", "越南盾", "₫", 64, 682_962_047_353)
    ];
    public static GameCurrency? Detect(string path)
    {
        try
        {
            using var reader = XmlReader.Create(path, new XmlReaderSettings { MaxCharactersInDocument = 65536, DtdProcessing = DtdProcessing.Prohibit });
            var node = XElement.Load(reader).DescendantsAndSelf().FirstOrDefault(x => (string?)x.Attribute("id") == "value");
            return int.TryParse((string?)node?.Attribute("value"), out int key) ? All.FirstOrDefault(c => c.Preference == key) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException) { return null; }
    }

    public long Amount(int pounds) => (long)decimal.Round(pounds * (decimal)Units / BaseAmount, 0, MidpointRounding.AwayFromZero);
    public bool Parse(Field field, string text, out int pounds)
    {
        pounds = 0;
        if (!long.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long amount) ||
            amount < Amount(field.Min) || amount > Amount(field.Max)) return false;
        pounds = (int)decimal.Round(amount * BaseAmount / Units, 0, MidpointRounding.AwayFromZero);
        return pounds >= field.Min && pounds <= field.Max;
    }

    public string Exact(int pounds) => Symbol + Amount(pounds).ToString("N0", CultureInfo.InvariantCulture);
    public string Detail(int pounds) => Exact(pounds) + (Code == "GBP" ? "" : $"    ·    £{pounds:N0}");
    public string Compact(Field f, int pounds)
    {
        long n = Amount(pounds);
        if (!Chinese)
        {
            string compact = n >= 1_000_000_000 ? $"{n / 1_000_000_000m:0.##}B" : n >= 1_000_000 ? $"{n / 1_000_000m:0.##}M" : n.ToString("N0");
            return Symbol + compact + (f.Index == 122 ? T("/周") : "");
        }
        string number = n switch
        {
            >= 99_999_500 => (n / 100_000_000m).ToString("0.#", CultureInfo.InvariantCulture) + "亿",
            >= 10_000 => (n / 10_000m).ToString("0.#", CultureInfo.InvariantCulture) + "万",
            _ => n.ToString("N0", CultureInfo.InvariantCulture)
        };
        return Symbol + number + (f.Index == 122 ? "/周" : "");
    }
}

public partial class MainWindow
{
    static readonly string LocalData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string CurrencyFile = Path.Combine(LocalData, "FmEditor", "currency.txt");
    static readonly string GameFile = Path.Combine(LocalData, "Sports Interactive", "Football Manager 27",
        "Preferences", "version 6", "selected_currency.xml");
    GameCurrency? currencyOverride;
    internal GameCurrency Money { get; private set; } = GameCurrency.Euro;
    void InitCurrency()
    {
        try
        {
            if (File.Exists(CurrencyFile))
            {
                string code = File.ReadAllText(CurrencyFile).Trim();
                currencyOverride = GameCurrency.All.FirstOrDefault(c => c.Code == code);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        UpdateCurrency();
    }
    void UpdateCurrency()
    {
        var detected = GameCurrency.Detect(GameFile);
        Money = currencyOverride ?? detected ?? GameCurrency.Euro;
        if (Live != null) Live.MoneyForLog = Money.Code == "GBP" ? null : Money.Exact;
        CurrencyButton.Content = Money.Symbol + "  " + (Chinese ? Money.Name : Money.Code) + "  ▾";
        CurrencyButton.ToolTip = !Chinese ? T(Money.Name) + " · " + T(currencyOverride == null ? detected == null ? "未识别，默认欧元" : "跟随游戏" : "手动选择") : (currencyOverride != null ? "手动选择" : detected == null ? "未识别游戏币种，默认欧元" : "跟随游戏") +
            "    ·    使用游戏参考汇率，点击切换";
    }
    void CurrencyClick(object sender, RoutedEventArgs e)
    {
        CommitFocused();
        var menu = new ContextMenu { PlacementTarget = CurrencyButton, Placement = PlacementMode.Bottom, MinWidth = 208, FontSize = 14 };
        void Add(GameCurrency? option, string title)
        {
            var item = new MenuItem { Header = title, IsChecked = option == currencyOverride, Padding = new Thickness(6, 5, 12, 5) };
            item.Click += (_, _) =>
            {
                currencyOverride = option;
                UpdateCurrency();
                if (Live?.NeedsRefresh != true) Draw();
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(CurrencyFile)!);
                    File.WriteAllText(CurrencyFile, option?.Code ?? "auto");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Status.Text = "货币设置仅本次有效，无法保存到本机。";
                }
            };
            menu.Items.Add(item);
        }
        Add(null, T("跟随游戏") + "   ·   " + T(GameCurrency.Detect(GameFile)?.Name ?? "未识别，默认欧元"));
        menu.Items.Add(new Separator());
        foreach (var c in GameCurrency.All) Add(c, $"{c.Symbol}   {T(c.Name)}   {c.Code}");
        menu.IsOpen = true;
    }

    void BindMoney(Person p, Field f, TextBox box)
    {
        box.IsReadOnly = true;
        box.IsTabStop = Live?.ReadOnlyReason(p, f) == null;
        box.Cursor = box.IsTabStop ? Cursors.Hand : Cursors.Arrow;
        if (!box.IsTabStop) return;
        void Edit()
        {
            if (person == p) EditProfile(p, f);
        }
        box.PreviewMouseLeftButtonDown += (_, e) => { e.Handled = true; Edit(); };
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Edit(); } };
    }

    string ChangeText(Change c) => c.Field.Kind == Storage.Money
        ? $"{c.Person.Name}  ·  {FieldLabel(c.Field)}    {Money.Detail(c.Before)} → {Money.Detail(c.After)}"
        : Chinese ? c.ToString() : $"{c.Person.Name} · {FieldLabel(c.Field)}    {c.Field.Format(c.Before)} → {c.Field.Format(c.After)}";
}
