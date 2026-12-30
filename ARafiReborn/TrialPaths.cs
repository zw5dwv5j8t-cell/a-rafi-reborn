using System;
using System.Linq;

namespace ARafiReborn;

public static class TrialPaths
{
    public static bool Isolated(Guid trial, Guid? rat, Guid? owner, System.Collections.Generic.IEnumerable<Guid?> others)
        => trial != Guid.Empty && rat == trial && owner.HasValue && owner != trial
            && others.All(id => id.HasValue && id != trial);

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
