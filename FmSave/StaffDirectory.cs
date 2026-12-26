namespace FmSave;

/// <summary>Current assignments and inactive contracts are separate filters.</summary>
public static class StaffDirectory
{
    public const string Main = "三大团队", Coaching = "教练团队", Recruitment = "招募团队",
        Medical = "医疗团队", Board = "管理层", Other = "其他职员", Pending = "待确认合同",
        All = "全部职员", AnyJob = "全部岗位";
    public static readonly string[] Teams = [Coaching, Recruitment, Medical];
    public static readonly string[] Filters = [Main, .. Teams, Board, Pending, Other, All];

    // The codes identify the job on this contract, not the preferred-job ratings.
    static readonly (int Code, string Group, string Title)[] Jobs =
    [
        (16,Coaching,"主教练"), (64,Coaching,"青训主管"), (20,Coaching,"助理教练"),
        (2,Coaching,"教练"), (34,Coaching,"门将教练"), (26,Coaching,"体能教练"),
        (22,Coaching,"定位球教练"), (62,Coaching,"首席表现分析师"), (60,Coaching,"表现分析师"),
        (10,Recruitment,"足球总监"), (44,Recruitment,"首席球探"), (88,Recruitment,"技术总监"),
        (14,Recruitment,"球探"), (58,Recruitment,"招募分析师"), (86,Recruitment,"外租总监"),
        (50,Medical,"首席理疗师"), (38,Medical,"首席医生"), (40,Medical,"运动科学团队主管"),
        (12,Medical,"理疗师"), (46,Medical,"队医"), (48,Medical,"运动科学顾问"),
        (4,Board,"主席"), (70,Board,"主席"), (6,Board,"董事"), (8,Board,"总经理")
    ];

    public static string Group(int code) => Jobs.FirstOrDefault(j => j.Code == code).Group ?? Other;
    public static string Title(int code) => Jobs.FirstOrDefault(j => j.Code == code).Title ??
        (code == 0 ? "未识别岗位" : "其他职员");

    public static bool Includes(Person p, string group)
    {
        if (p.Role == Role.Player) return false;
        if (group == All) return true;
        if (p.Pending) return group == Pending;
        return group == Main ? Teams.Contains(p.Department) : group == p.Department;
    }

    public static IEnumerable<string> Titles(string group, IEnumerable<Person> records)
    {
        var fixedTitles = Jobs.Where(x => x.Group == group || (group == Main && Teams.Contains(x.Group)) || group == All)
            .Select(x => x.Title);
        return fixedTitles.Concat(records.Where(p => Includes(p, group)).Select(p => p.Position)).Distinct();
    }

    // Retain enough observations for estimates when a new title splits a former group.
    public static string Specialty(Person p) => p.JobCode switch
    {
        58 or 60 or 62 => "分析师",
        12 or 50 => "理疗师",
        14 or 44 => "球探",
        40 or 48 => "运动科学家",
        38 or 46 => "医生",
        _ => p.Position
    };
}

internal static class FootballDate
{
    internal static DateOnly? Decode(int day, int year)
    {
        day &= 511;
        if (year is <= 1900 or > 2199 || day is < 1 or > 366 || (day == 366 && !DateTime.IsLeapYear(year))) return null;
        return new DateOnly(year, 1, 1).AddDays(day - 1);
    }
}
