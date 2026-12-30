namespace ARafiReborn;

public class Preferences
{
    public const int DefaultHeight = 58;
    public bool Enabled { get; set; } = true;
    private int height = DefaultHeight;
    public int HeightCm
    {
        get => height;
        set => height = System.Math.Clamp(value, 29, 116);
    }

    public void Reset()
    {
        Enabled = true;
        HeightCm = DefaultHeight;
    }

    public const uint TinyRat = 13;
    public bool Matches(uint? summoned, nint companion, nint candidate, uint baseId, bool isCompanion)
        => Enabled && summoned == TinyRat && companion != 0 && candidate == companion
            && isCompanion && baseId == TinyRat;
}

public static class Report
{
    public const string ModelPath = "chara/monster/m8007/obj/body/b0001/model/m8007b0001.mdl";

    public static string Bounds(float[] min, float[] max)
    {
        for (int j = 0; j < 3; j++)
            if (!float.IsFinite(min[j]) || !float.IsFinite(max[j]) || max[j] < min[j])
                return "bounds unavailable";
        return System.FormattableString.Invariant($"XYZ [{min[0]:F4},{min[1]:F4},{min[2]:F4}] to [{max[0]:F4},{max[1]:F4},{max[2]:F4}]");
    }

    public static string Names(byte[] table, uint[] offsets)
    {
        if (offsets.Length > 256) return "unexpected count";
        var names = new System.Collections.Generic.List<string>();
        foreach (var offset in offsets)
        {
            if (offset >= table.Length) return "invalid offset";
            int start = (int)offset;
            int end = System.Array.IndexOf(table, (byte)0, start);
            if (end <= start || end - start > 100) return "invalid name";
            var name = System.Text.Encoding.UTF8.GetString(table, start, end - start).TrimStart('/');
            if (name.Length == 0 || !System.Linq.Enumerable.All(name, c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.'))
                return "unsupported name";
            names.Add(name);
        }
        return $"{names.Count} " + string.Join(" ", names);
    }
    public static bool SafePath(string path)
        => path.StartsWith("chara/monster/", System.StringComparison.Ordinal)
        && path.Length < 160 && !path.Contains("..")
        && (path.EndsWith(".mdl", System.StringComparison.Ordinal) || path.EndsWith(".sklb", System.StringComparison.Ordinal))
        && System.Linq.Enumerable.All(path, c => char.IsAsciiLetterOrDigit(c) || c is '/' or '.' or '_');
}
