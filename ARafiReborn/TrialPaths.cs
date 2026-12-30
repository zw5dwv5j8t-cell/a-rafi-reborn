using System;
using System.Linq;

namespace ARafiReborn;

public static class TrialPaths
{
    public static bool Isolated(Guid trial, Guid? rat, Guid? owner, System.Collections.Generic.IEnumerable<Guid?> others)
        => trial != Guid.Empty && rat == trial && owner.HasValue && owner != trial
            && others.All(id => id.HasValue && id != trial);

    // Only return fixed labels, never local file names or collection identifiers.
    internal static string MotionKind(string value, string path, string target)
    {
        if (string.IsNullOrEmpty(value)) return "empty";
        var normalized = value.Replace((char)92, '/');
        var prefix = "";
        if (normalized.StartsWith('|') && normalized.IndexOf('|', 1) is int end && end > 0)
        {
            prefix = "prefixed ";
            normalized = normalized[(end+1)..];
        }
        if (normalized.Equals(target, StringComparison.OrdinalIgnoreCase)) return prefix+"hound";
        if (normalized.Equals(path, StringComparison.OrdinalIgnoreCase)) return prefix+"rat";
        return prefix+(normalized.StartsWith('/') || normalized.Contains(':') ? "local" : "other");
    }

    // Do not redirect shared/common textures or local paths from a resource tree.
    public static string Asset(string path)
    {
        const string prefix = "chara/monster/m8007/obj/body/b0001/texture/";
        if (!path.StartsWith(prefix, StringComparison.Ordinal)) return "";
        var file = path[prefix.Length..];
        if (!file.Contains("m8007b0001") || file.Length > 96 ||
            !file.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '-') || file.Contains("..")) return "";
        if (file.EndsWith("_d.tex") || file.EndsWith("_base.tex") || file.EndsWith("_dif.tex")) return "Coat.tex";
        if (file.EndsWith("_n.tex") || file.EndsWith("_norm.tex")) return "Flat.tex";
        if (file.EndsWith("_s.tex") || file.EndsWith("_spec.tex")) return "Matte.tex";
        return "";
    }
}
