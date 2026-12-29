using System.Security.Cryptography;

namespace FmSave;

public record Change(Person Person, Field Field, int Before, int After)
{
    public override string ToString() => $"{Person.Name}  ·  {Field.Name}     {Field.Format(Before)} → {Field.Format(After)}";
}

public sealed partial class Career : IPersonSource
{
    static readonly Field CA = new("能力", "当前能力 CA", -1, 1), PA = new("能力", "潜在能力 PA", -2, 1);
    static Field[] Group(string group, string names, string slots) => names.Split().Zip(slots.Split(),
        (name, slot) => new Field(group, name, int.Parse(slot))).ToArray();
    static readonly Field[] Positions = FmSave.People.Positions.Select((name, i) => new Field("位置", name, 54 + i, 1)).ToArray();
    public static IReadOnlyList<Field> PlayerPositions { get; } = Array.AsReadOnly(Positions);
    public string Position(Person p)
    {
        if (p.Role != Role.Player) return p.Position;
        int best = Positions.Max(f => Value(p, f));
        if (best == 1) return "未分配位置";
        return string.Join(" / ", Positions.Where(f => Value(p, f) == best).Select(f => f.Name));
    }

    internal static readonly Field[] Players = [CA,PA,
        ..Positions,
        ..Group("技术","传中 盘带 射门 头球 远射 盯人 传球 点球 抢断 停球 技术 角球 界外球 任意球","0 1 2 3 4 5 7 8 9 22 23 27 30 35"),
        ..Group("精神","无球跑动 视野 预判 决断 防守站位 想象力 团队合作 工作投入 领导力 勇敢 侵略性 决心 镇定 集中","6 10 17 18 20 26 28 29 40 43 45 51 52 53"),
        ..Group("身体","爆发力 强壮 耐力 速度 弹跳 平衡 灵活 体质","34 36 37 38 39 42 46 50"),
        ..Group("门将","手控球 制空能力 禁区指挥 沟通 大脚开球 手抛球 一对一 反应 神经指数 出击倾向 击球倾向","11 12 13 14 15 16 19 21 31 32 33"),
        ..Group("其他","左脚 右脚 肮脏程度 稳定性 大赛发挥 受伤倾向 多面性","24 25 41 44 47 48 49")];
    internal static readonly Field[] Staff = [CA,PA,
        ..Group("执教","进攻 防守 体能 控球 技术 战术 定位球 门将扑救 门将手控球 门将分球","34 35 36 37 38 39 51 27 41 42"),
        ..Group("管理","战术知识 人员管理 激励 决心","33 30 31 13"),new("管理","权威",4,1),new("管理","培养年轻球员",12,1),
        ..Group("评估","判断球员能力 判断球员潜力 判断职员能力 谈判","28 29 50 49"),
        ..Group("分析与医疗","数据分析 理疗 运动科学","44 32 47"),
        ..Style("进攻风格","进攻倾向 传球直接性 自由角色 使用组织核心 比赛节奏 进攻宽度","0 3 5 17 24 25"),
        ..Style("防守风格","盯人偏好 造越位 逼抢强度 回收防守 防线深度 容忍粗野动作","7 8 10 16 19 40"),
        ..Style("临场与训练","换人倾向 华丽风格 战术灵活性 训练强度 阵容轮换 战术多样性","18 20 21 22 23 43"),
        ..Style("经营与管理","商业能力 干预程度 耐心 资源 引援倾向 心理战","1 6 9 11 14 15")];

    // Indices are relative to the staff ratings block. See docs/FIELDS.md.
    internal sealed record StyleField : Field
    {
        internal StyleField(string group, string name, int index)
            : base(group, name, index, index is 40 or 43 ? 5 : 1) { }
    }
    static IEnumerable<Field> Style(string group, string names, string slots) =>
        names.Split().Zip(slots.Split(), (name, slot) => new StyleField(group, name, int.Parse(slot)));

    // Keep tentative labels outside Fields(), the allowlist for both write paths.
    // The two separate GK ratings are already displayed in offline files.
    static readonly Field[] ReferenceRatings = [
        ..Group("未确认字段", "球员指导 门将手控球 门将分球 球队数据评估 数据呈现", "26 41 42 45 46"),
        new("未确认字段", "未确认字段", 2, 1), new("未确认字段", "未确认字段", 48)];
    public static IEnumerable<(Field Field, int Value)> StaffReferences(IPersonSource source, Person p)
    {
        if (p.Role == Role.Player) yield break;
        foreach (var f in ReferenceRatings)
            if (!Fields(p).Any(x => x.Index == f.Index))
                yield return (f, source.Value(p, f));
    }

    private readonly Archive archive;
    private readonly byte[] hash;
    private readonly Dictionary<(Person, Field), Change> changes = [];
    private readonly HashSet<Person> members;
    public string Source { get; }
    public string Version => archive.Version;
    public string Club => archive.Club;
    public DateOnly? GameDate => archive.Date;
    public int? Age(Person p)
    {
        if (GameDate is not DateOnly now || p.Birthday is not DateOnly birth) return null;
        int years = now.Year - birth.Year;
        if (birth.AddYears(years) > now) years--;
        return years is >= 10 and <= 110 ? years : null;
    }
    public IReadOnlyList<Person> People { get; }
    public IReadOnlyCollection<Change> Changes => changes.Values;
    public static IReadOnlyList<Field> Fields(Person p) => p.AllFields ??= (p.Role == Role.Player ? Players : Staff).Concat(p.Details.Keys).ToArray();

    public Career(string file)
    {
        Source = Path.GetFullPath(file);
        var bytes = File.ReadAllBytes(Source);
        hash = SHA256.HashData(bytes);
        archive = new Archive(bytes);
        People = new People(archive.Db, archive.Manager).Read();
        members = People.ToHashSet();
        if (People.Count == 0) throw new InvalidDataException("未识别出可编辑记录。");
    }

    static int Offset(Person p, Field f) => f.Index switch { >= 100 => p.Details[f], -1 => p.Ability, -2 => p.Ability + 2, >= 54 => p.Attributes - 15 + f.Index - 54, _ => p.Attributes + f.Index };
    public int Original(Person p, Field f) => ReadValue(archive.Db, p, f);
    static int ReadValue(byte[] db, Person p, Field f)
    {
        if (f is FullNameField) return 0;
        int at = Offset(p, f);
        if (at < 0) return 0;
        return f.Kind switch
        {
            Storage.Money => BitConverter.ToInt32(db, at),
            Storage.Date => FootballDate.Decode(BitConverter.ToUInt16(db, at), BitConverter.ToUInt16(db, at + 2))!.Value.DayNumber,
            Storage.Word => BitConverter.ToUInt16(db, at),
            _ => Math.Max(f.Min, (db[at] + f.Scale / 2) / f.Scale)
        };
    }
    public int Value(Person p, Field f) => changes.GetValueOrDefault((p, f))?.After ?? Original(p, f);
    public int Current(Person p) => Value(p, CA);
    public int Potential(Person p) => Value(p, PA);
    public void Set(Person p, Field f, int value)
    {
        if (!members.Contains(p) || !Fields(p).Contains(f)) throw new ArgumentException("字段与当前档案不匹配");
        if (value < f.Min || value > f.Max) throw new ArgumentOutOfRangeException(nameof(value));
        var key = (p, f); int old = Original(p, f);
        if (f is FullNameField full) p.FullName = full.Format(value);
        if (f.Index == 105) p.Birthday = DateOnly.FromDayNumber(value);
        if (old == value) changes.Remove(key);
        else changes[key] = new(p, f, old, value);
    }
    public void Reset()
    {
        foreach (var c in changes.Values.Where(x => x.Field.Index == 105))
            c.Person.Birthday = DateOnly.FromDayNumber(c.Before);
        foreach (var c in changes.Values.Where(x => x.Field is FullNameField))
            c.Person.FullName = c.Field.Format(c.Before);
        changes.Clear();
    }
    public void SaveAs(string target)
    {
        target = Path.GetFullPath(target);
        if (!target.EndsWith(".fm", StringComparison.OrdinalIgnoreCase) || File.Exists(target) || target.Equals(Source, StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择尚不存在的 .fm 文件名。");
        if (changes.Count == 0) throw new InvalidOperationException("没有待保存的修改。");
        using var original = File.OpenRead(Source);
        if (!SHA256.HashData(original).SequenceEqual(hash)) throw new IOException("原档已发生变化，请重新打开。");
        var edited = archive.Db.ToArray();
        var additions = new List<Change>();
        var names = new List<Change>();
        foreach (var change in changes.Values)
        {
            if (Current(change.Person) > Potential(change.Person)) throw new InvalidOperationException(change.Person.Name + " 的 CA 超过了 PA。");
            if (ContractError(change.Person) is { } error) throw new InvalidOperationException(change.Person.Name + " " + error);
            int at = Offset(change.Person, change.Field);
            if (change.Field is FullNameField) names.Add(change);
            else if (at < 0) additions.Add(change);
            else WriteValue(edited, at, change.Field, change.After);
        }
        edited = ReplaceVariableData(edited, additions, names);
        string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                archive.Write(stream, edited);
            var saved = new Archive(File.ReadAllBytes(temp));
            archive.Verify(saved, edited);
            if (changes.Values.Any(c => c.Field.Index >= 100))
            {
                var after = new People(saved.Db, saved.Manager).Read().ToDictionary(p => p.Id);
                if (after.Count != People.Count || People.Any(p => !after.TryGetValue(p.Id, out var other) || other.Name != p.Name || other.Team != p.Team || other.JobCode != p.JobCode))
                    throw new InvalidDataException("另存回读时人物索引校验失败，未生成新档。");
                foreach (var change in changes.Values)
                {
                    var person = after[change.Person.Id];
                    var field = Fields(person).SingleOrDefault(f => f.Index == change.Field.Index);
                    if (field == null || field.Format(ReadValue(saved.Db, person, field)) != change.Field.Format(change.After))
                        throw new InvalidDataException("另存回读时字段校验失败，未生成新档。");
                }
            }
            File.Move(temp, target, false);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
