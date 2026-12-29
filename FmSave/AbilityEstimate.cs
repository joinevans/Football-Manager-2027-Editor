namespace FmSave;

public enum AbilityMode { PreserveGap, RaiseLimit, Manual }
public record Proposal(Change[] Edits, string Note, bool Overflow);

public sealed partial class Career
{
    AbilityEstimator? estimator;
    public Proposal Reestimate(Person p, AbilityMode mode)
    {
        if (!members.Contains(p)) throw new ArgumentException();
        return (estimator ??= new(this)).Reestimate(p, mode);
    }
    public Proposal Plan(Person p, Field field, int value, AbilityMode mode)
    {
        if (!members.Contains(p) || !Fields(p).Contains(field)) throw new ArgumentException();
        return (estimator ??= new(this)).Plan(p, field, value, mode);
    }
}

// One model cache per save or live roster. Read the source's fields so live
// staff estimates never reference the two offline-only goalkeeping ratings.
internal sealed class AbilityEstimator(IPersonSource source)
{
    static readonly Field CA = Career.Staff[0], PA = Career.Staff[1];
    int Original(Person p, Field f) => source.Original(p, f);
    int Value(Person p, Field f) => source.Value(p, f);
    int Current(Person p) => source.Current(p);
    int Potential(Person p) => source.Potential(p);
    readonly Dictionary<string, Dictionary<Field, double>> models = [];
    static bool Basic(Field f) => f.Index is >= 0 and < 54 && f is not Career.StyleField &&
        f.Name is not ("肮脏程度" or "受伤倾向" or "神经指数" or "击球倾向" or "出击倾向");

    record Model(Dictionary<Field, double> Weights, double? Intercept);
    // Use the original position/job so switching positions does not re-price earlier edits.
    Model Fit(Person p, bool absolute)
    {
        bool player = p.Role == Role.Player;
        var pos = player ? Career.PlayerPositions.MaxBy(f => absolute ? Value(p, f) : Original(p, f)) : null;
        string key = player ? "球员/" + pos!.Name : StaffDirectory.Specialty(p);
        if (!absolute && models.TryGetValue(key, out var cached)) return new(cached, null);
        var pool = source.People.Where(x => x.Role == (player ? Role.Player : Role.Staff) && (!absolute || x != p)).ToArray();
        var group = pool.Where(x => player ? Original(x, pos!) == 20 : StaffDirectory.Specialty(x) == key).ToArray();
        if (group.Length < 25 && !absolute) group = pool;
        Field[] fields = Career.Fields(p).Where(Basic).ToArray();
        // A tiny or constant sample cannot supply a regression slope.
        // Use equal shares of the 200-point scale instead of a zero model.
        Model Fallback() => absolute ? new([], null) : new(models[key] = fields.ToDictionary(f => f, _ => 10.0 / fields.Length), null);
        if (absolute && group.Length < 25 || group.Length == 0 || group.All(x => Original(x, CA) == Original(group[0], CA)))
            return Fallback();
        var scores = fields.Select(f => group.Select(x => (double)Original(x, f)).ToArray()).ToArray();
        double[] ability = group.Select(x => (double)Original(x, CA)).ToArray();
        double mean = ability.Average();
        var weights = new double[fields.Length];
        for (int j = 0; j < fields.Length; j++)
        {
            double avg = scores[j].Average(), variance = 0, cov = 0;
            for (int i = 0; i < group.Length; i++)
            {
                double d = scores[j][i] - avg;
                variance += d * d;
                cov += d * (ability[i] - mean);
            }
            weights[j] = Math.Max(0, cov) / Math.Sqrt(variance + 1);
        }
        double sum = weights.Sum();
        if (sum == 0) { Array.Fill(weights, 1); sum = weights.Length; }
        // Least squares slope of CA against the weighted average of attributes.
        double[] weighted = new double[group.Length];
        for (int j = 0; j < fields.Length; j++)
            for (int i = 0; i < group.Length; i++) weighted[i] += scores[j][i] * weights[j] / sum;
        double center = weighted.Average(), top = 0, bottom = 0;
        for (int i = 0; i < group.Length; i++)
        {
            double d = weighted[i] - center;
            top += d * (ability[i] - mean); bottom += d * d;
        }
        double slope = bottom > 0 ? Math.Clamp(top / bottom, 0, 30) : 0;
        if (slope == 0) return Fallback();
        Dictionary<Field, double> model = [];
        for (int j = 0; j < fields.Length; j++) model[fields[j]] = weights[j] / sum * slope;
        if (!absolute) models[key] = model;
        return new(model, mean - center * slope);
    }

    public Proposal Reestimate(Person p, AbilityMode mode)
    {
        if (p.Role != Role.Player) throw new ArgumentException();
        var model = Fit(p, true);
        if (model.Intercept is not double baseline) return new([], "", false);
        int ca = (int)Math.Round(baseline + model.Weights.Sum(w => w.Value * Value(p, w.Key)), MidpointRounding.AwayFromZero);
        int pa = mode == AbilityMode.PreserveGap ? Potential(p) + ca - Current(p) : Math.Max(Potential(p), ca);
        return Finish(p, [], ca, pa);
    }

    public Proposal Plan(Person p, Field field, int value, AbilityMode mode)
    {
        if (value < field.Min || value > field.Max) throw new ArgumentOutOfRangeException(nameof(value));
        int old = Value(p, field);
        if (value == old) return new([], "", false);
        List<Change> edits = [new(p, field, old, value)];
        if (!Basic(field) || mode == AbilityMode.Manual) return new(edits.ToArray(), "", false);
        var weights = Fit(p, false).Weights;
        int Delta(int input) => (int)Math.Round(weights.Sum(pair => pair.Value * ((pair.Key == field ? input : Value(p, pair.Key)) - Original(p, pair.Key))), MidpointRounding.AwayFromZero);
        int prior = Delta(old), next = Delta(value);
        int Predict(Field f, int d) => Original(p, f) + d;
        int nextCA = Current(p) == Limit(Predict(CA, prior)) ? Predict(CA, next) : Current(p) + next - prior;
        int nextPA = mode == AbilityMode.PreserveGap ?
            (Potential(p) == Limit(Predict(PA, prior)) ? Predict(PA, next) : Potential(p) + next - prior)
            : Math.Max(Potential(p), nextCA);
        return Finish(p, edits, nextCA, nextPA);
    }

    static int Limit(int n) => Math.Clamp(n, 1, 200);
    Proposal Finish(Person p, List<Change> edits, int nextCA, int nextPA)
    {
        int ca = Limit(nextCA), pa = Math.Max(ca, Limit(nextPA));
        if (ca != Current(p)) edits.Add(new(p, CA, Current(p), ca));
        if (pa != Potential(p)) edits.Add(new(p, PA, Potential(p), pa));
        List<string> warnings = [];
        if (nextCA > Potential(p)) warnings.Add($"CA 超出当前 PA {nextCA - Potential(p)} 点");
        if (nextCA != ca) warnings.Add($"CA 越界 {Math.Abs(nextCA - ca)} 点，限为 {ca}");
        if (nextPA != pa) warnings.Add($"PA 越界 {Math.Abs(nextPA - pa)} 点，限为 {pa}");
        string msg = $"估算联动   CA {Current(p)} → {ca}    PA {Potential(p)} → {pa}";
        if (warnings.Count > 0) msg += "   ·   " + string.Join("，", warnings);
        return new(edits.ToArray(), msg, warnings.Count > 0);
    }
}
