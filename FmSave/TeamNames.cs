using System.Text;

namespace FmSave;

// FM27.2.1 uses a one-based team reference in contracts. Only show names backed
// by both the club row and the repeated UID of a matching first team.
internal static class TeamNames
{
    internal static Dictionary<int, string> Read(byte[] db, int end)
    {
        int I(int at) => BitConverter.ToInt32(db, at);
        var names = new Dictionary<(int, int), string>();
        var result = new Dictionary<int, string>();
        int prev = -1;
        for (int i = 0; i < end - 48; i++)
        {
            if (db[i + 12] is not (0 or 10) || db[i + 2] != 0 || db[i + 3] != 0 || I(i + 4) <= 0 || I(i + 4) != I(i + 8)) continue;
            if (db[i + 12] == 10)
            {
                if (prev >= 0 && i - prev >= 86 && I(prev) + 1 == I(i) && I(i - 14) > 0 &&
                    names.TryGetValue((I(i - 14), I(prev + 4)), out var name))
                    result[I(i)] = name;
                prev = i;
                continue;
            }
            if (I(i + 13) is < 0 or > 2000 || I(i + 39) is <= 0 or > 256) continue;
            int at = i + 43 + I(i + 39);
            if (at + 4 > end || I(at) is <= 0 or > 180 || at + 4 + I(at) > end) continue;
            var shortName = Encoding.UTF8.GetString(db, at + 4, I(at));
            if (!shortName.Contains('\uFFFD') && !string.IsNullOrWhiteSpace(shortName) && !shortName.Any(char.IsControl))
                names.TryAdd((I(i) + 1, I(i + 4)), shortName);
        }
        return result;
    }
}
