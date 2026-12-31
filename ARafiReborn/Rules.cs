#nullable enable annotations
using System.Numerics;
namespace ARafiReborn;

internal sealed class IdleSitGate
{
    internal static Reaction Pick(int draw) => draw==0 ? Reaction.Rest : Reaction.Sit;
    private nint owner, dog;
    private Vector3 ownerAnchor, dogAnchor;
    private long ownerSince, dogSince, last, next;

    internal void Reset() => owner=dog=0;

    internal bool OwnerStill(nint id, Vector3 position)
        => id!=0 && id==owner && Vector3.DistanceSquared(ownerAnchor,position)<0.0025f;

    internal bool TrySit(long now, nint player, Vector3 position, nint companion, Vector3 paws,
        System.Func<bool> choose)
    {
        if (player==0 || companion==0 || !float.IsFinite(position.LengthSquared()) ||
            !float.IsFinite(paws.LengthSquared()))
        {
            Reset();
            return false;
        }
        bool fresh=owner!=player || dog!=companion || now-last>1000;
        last=now;
        if (fresh || !OwnerStill(player,position))
        {
            owner=player;
            ownerAnchor=position;
            ownerSince=now;
        }
        if (fresh || Vector3.DistanceSquared(paws,dogAnchor)>=0.0025f)
        {
            dog=companion;
            dogAnchor=paws;
            dogSince=now;
        }
        if (now-ownerSince<30000 || now-dogSince<3000 || now<next) return false;
        bool sit=choose();
        next=now+(sit ? 60000 : 15000);
        return sit;
    }
}


public class Preferences
{
    public const int DefaultHeight = 58;
    public bool Enabled { get; set; } = true;
    public bool IdleSit { get; set; } = true;
    public bool ObedientSit { get; set; }
    public bool JoinSit { get; set; } = true;
    public bool JoinStretch { get; set; } = true;
    private int height = DefaultHeight;
    public int HeightCm
    {
        get => height;
        set => height = System.Math.Clamp(value, 29, 116);
    }

    public void Reset()
    {
        Enabled = true;
        IdleSit = true;
        JoinSit = true;
        ObedientSit = false;
        JoinStretch = true;
        HeightCm = DefaultHeight;
    }

    public const uint GallantShepherd = 572;
    public static bool ShowName(bool active, bool removing, nint applied, nint own, nint candidate)
        => active && !removing && applied != 0 && applied == own && candidate == own;

    public bool Matches(uint? summoned, nint companion, nint candidate, uint baseId, bool isCompanion)
        => Enabled && summoned == GallantShepherd && companion != 0 && candidate == companion
            && isCompanion && baseId == summoned;
}

public static class Report
{
    public const string ModelPath = "chara/monster/m8522/obj/body/b0001/model/m8522b0001.mdl";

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
    public static string Field(string label, System.Func<string> read)
    {
        try { return "\n" + label + ": " + read(); }
        catch (System.Exception ex) { return "\n" + label + ": unavailable (" + ex.GetType().Name + ")"; }
    }

    // Heuristic only. Report short identifier candidates, never arbitrary file strings.
    public static string Hints(byte[]? bytes)
    {
        if (bytes == null || bytes.Length < 4) return "no data";
        var found = new System.Collections.Generic.SortedSet<string>(System.StringComparer.Ordinal);
        int start = 0;
        for (int i = 0; i < System.Math.Min(bytes.Length, 65536) && found.Count < 96; i++)
        {
            if (bytes[i] != 0) continue;
            if (i - start is >= 4 and <= 48 && bytes[start + 1] == '_' &&
                (bytes[start] == 'j' || bytes[start] == 'n' || bytes[start] == 'i'))
            {
                var name = System.Text.Encoding.ASCII.GetString(bytes, start, i - start);
                if (System.Linq.Enumerable.All(name, c => char.IsAsciiLetterOrDigit(c) || c == '_'))
                    found.Add(name);
            }
            start = i + 1;
        }
        return $"Header {System.BitConverter.ToUInt32(bytes, 0):X8}, candidate bones {found.Count} " + string.Join(" ", found);
    }

    public static bool SafePath(string path)
        => path.StartsWith("chara/monster/", System.StringComparison.Ordinal)
        && path.Length < 160 && !path.Contains("..")
        && (path.EndsWith(".mdl", System.StringComparison.Ordinal) || path.EndsWith(".sklb", System.StringComparison.Ordinal))
        && System.Linq.Enumerable.All(path, c => char.IsAsciiLetterOrDigit(c) || c is '/' or '.' or '_');
}

internal sealed class StretchTrigger
{
    internal static bool IsSit(ushort current, ushort sit, ushort ground)
        => current!=0 && (current==sit || current==ground);

    internal bool ObserveSit(nint player, bool sitting, bool available)
        => Observe(player,sitting ? (ushort)1 : (ushort)0,1,available);
    private nint owner;
    private ushort previous;
    internal bool Observe(nint player, ushort current, ushort stretchId, bool available)
    {
        bool start=player!=0 && owner==player && stretchId!=0 && current==stretchId && previous!=current;
        owner=player;
        previous=current;
        return start && available;
    }
}

// Wait for a stable summon. Only incomplete resource loads get automatic retries.
internal sealed class SummonGate
{
    private nint candidate;
    private long due;
    private int attempts;

    internal void Reset() => candidate = 0;

    internal bool Ready(nint address, long now)
    {
        if (address == 0) { Reset(); return false; }
        if (candidate != address)
        {
            candidate = address;
            due = now + 1000;
            attempts = 0;
        }
        if (now < due || attempts >= 5) return false;
        due = now + 3000;
        attempts++;
        return true;
    }

    internal void Pause() => attempts = 5;
}

internal enum Reaction { Stretch, Pet, Belly, Sit, Lie, Rest }
internal static class PetRules
{
    internal static bool MatchesCommand(string requested, string primary, string alias) =>
        requested.Length != 0 && (requested == primary || requested == alias);
    internal static Reaction Pick(int draw) => draw == 0 ? Reaction.Belly : Reaction.Pet;
    internal static bool Targeted(nint active, nint target) => active != 0 && active == target;
}

// Map a shared sit onto the existing 18-second sit-to-rest clip.
internal sealed class SharedSit(bool rest, bool preview=false)
{
    private double? released;
    private double restAt=preview ? 6 : 30;

    // Replay the descent from standing, keeping the original rest decision and deadline.
    internal void Rejoin(double secondsSinceFirstSit)
        => restAt=System.Math.Max(5,(preview ? 6 : 30)-secondsSinceFirstSit);
    private double from;
    public bool WillRest => rest;
    public bool Leaving => released.HasValue;
    public double Sample(double seconds)
    {
        if (released is double start)
            return from>=8 ? 15+seconds-start : from-(seconds-start)*System.Math.Max(1,from/2);
        if (seconds<5) return seconds;
        return rest ? System.Math.Clamp(seconds-restAt+5,5,10) : 5;
    }
    public void Release(double seconds)
    {
        if (Leaving) return;
        from=Sample(seconds);
        released=seconds;
    }
}

internal sealed class SettleWait(long start, bool sharedSit=false)
{
    private Vector3 anchor;
    private long since, last;
    internal bool Expired(long now) => !sharedSit && now-start>=15000;
    internal bool Ready(long now, Vector3 position)
    {
        if (Expired(now) || !float.IsFinite(position.LengthSquared())) return false;
        if (last==0 || now-last>500 || Vector3.DistanceSquared(anchor,position)>=.0004f)
        {
            anchor=position;
            since=now;
        }
        last=now;
        return now-since>=1500;
    }
}

internal enum SitChange { None, Apply, Restore, Lost }

internal sealed class SitOverride
{
    internal bool Applied { get; private set; }
    private bool attempted;

    internal SitChange Step(bool requested, bool sameDog, bool independent, bool obedient)
    {
        if (!requested) attempted=false;
        if (Applied && (!sameDog || !obedient || !requested))
        {
            Applied=false;
            return sameDog && obedient ? SitChange.Restore : SitChange.Lost;
        }
        if (!requested || attempted || !sameDog || !independent) return SitChange.None;
        attempted=Applied=true;
        return SitChange.Apply;
    }
}
