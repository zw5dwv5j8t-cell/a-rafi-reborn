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
    public static bool SafePath(string path)
        => path.StartsWith("chara/monster/", System.StringComparison.Ordinal)
        && path.Length < 160 && !path.Contains("..")
        && (path.EndsWith(".mdl", System.StringComparison.Ordinal) || path.EndsWith(".sklb", System.StringComparison.Ordinal))
        && System.Linq.Enumerable.All(path, c => char.IsAsciiLetterOrDigit(c) || c is '/' or '.' or '_');
}
