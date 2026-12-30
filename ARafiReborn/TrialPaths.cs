using System;
using System.Linq;

namespace ARafiReborn;

public static class TrialPaths
{
    public static bool Isolated(Guid trial, Guid? rat, Guid? owner, System.Collections.Generic.IEnumerable<Guid?> others)
        => trial != Guid.Empty && rat == trial && owner.HasValue && owner != trial
            && others.All(id => id.HasValue && id != trial);

    public static byte[] ShepherdAppearance(byte[] model)
    {
        var oldName = "mt_m8007b0001_a.mtrl"u8;
        var index = model.AsSpan().IndexOf(oldName);
        if (index < 0 || model.AsSpan(index+oldName.Length).IndexOf(oldName) >= 0)
            throw new System.IO.InvalidDataException();
        var copy = model.ToArray();
        "mt_m8522b0001_a.mtrl"u8.CopyTo(copy.AsSpan(index));
        return copy;
    }

    public const string SkeletonPath = "chara/monster/m8522/skeleton/base/b0001/skl_m8522b0001.sklb";
    public const string Material = "mt_m8522b0001_a.mtrl";

    // Only the Shepherd's own textures. Never override shared materials or motion.
    public static string Asset(string path)
    {
        const string prefix = "chara/monster/m8522/obj/body/b0001/texture/";
        if (!path.StartsWith(prefix, StringComparison.Ordinal)) return "";
        var file = path[prefix.Length..];
        if (!file.Contains("m8522b0001") || file.Length > 96 ||
            !file.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '-') || file.Contains("..")) return "";
        if (file.EndsWith("_d.tex") || file.EndsWith("_base.tex") || file.EndsWith("_dif.tex")) return "Coat.tex";
        if (file.EndsWith("_n.tex") || file.EndsWith("_norm.tex") || file.EndsWith("_normal.tex")) return "Flat.tex";
        if (file.EndsWith("_s.tex") || file.EndsWith("_spec.tex") || file.EndsWith("_specular.tex")) return "Matte.tex";
        // Preserve occlusion brightness and limit specular response across UV islands.
        if (file.EndsWith("_m.tex") || file.EndsWith("_mask.tex")) return "FurMask.tex";
        return "";
    }
}
