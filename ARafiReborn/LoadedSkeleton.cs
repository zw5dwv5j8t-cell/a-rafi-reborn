using System;
using System.Runtime.InteropServices;
using Dalamud;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.System.Resource.Handle;
using FFXIVClientStructs.Havok.Animation.Rig;
using RenderSkeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;

namespace ARafiReborn;

// Only on explicit check. Copy through SafeMemory, never follow pointers by direct dereference.
internal static unsafe partial class LoadedSkeleton
{
    private static bool Copy<T>(nint address, out T value) where T : unmanaged
    {
        value = default;
        if (address < 65536 || !SafeMemory.ReadBytes(address, sizeof(T), out var bytes) ||
            bytes.Length != sizeof(T)) return false;
        value = MemoryMarshal.Read<T>(bytes);
        return true;
    }

    private static bool Find(nint rat, out nint resource)
    {
        resource = 0;
        return Copy(rat, out GameObject obj) &&
            Copy((nint)obj.DrawObject, out CharacterBase draw) &&
            Copy((nint)draw.Skeleton, out RenderSkeleton skeleton) &&
            skeleton.PartialSkeletonCount is > 0 and <= 16 &&
            Copy((nint)skeleton.SkeletonResourceHandles, out resource) && resource >= 65536;
    }

    public static string Describe(nint rat, out bool compatible)
    {
        compatible = false;
        if (!Find(rat, out var address) || !Copy(address, out SkeletonResourceHandle handle) ||
            !Copy((nint)handle.HavokSkeleton, out hkaSkeleton rig)) return "base rig unavailable";
        int n = rig.Bones.Length;
        if (n is < 14 or > 256 || rig.ParentIndices.Length != n || rig.ReferencePose.Length != n ||
            rig.Bones.Data == null || rig.ParentIndices.Data == null || rig.ReferencePose.Data == null)
            return "unexpected rig arrays";
        if (!SafeMemory.ReadBytes((nint)rig.ParentIndices.Data, n*2, out var parents) ||
            !SafeMemory.ReadBytes((nint)rig.ReferencePose.Data, n*48, out var pose) ||
            !SafeMemory.ReadBytes((nint)rig.Bones.Data, n*sizeof(hkaBone), out var bones))
            return "rig unavailable";
        var names = new string[n];
        for (int i=0; i<n; i++)
        {
            var bone = MemoryMarshal.Read<hkaBone>(bones.AsSpan(i*sizeof(hkaBone)));
            var ptr = (nint)bone.Name.StringAndFlag & ~(nint)1;
            if (ptr < 65536 || !SafeMemory.ReadBytes(ptr, 65, out var bytes)) return "name unavailable";
            int length = Array.IndexOf(bytes, (byte)0);
            if (length < 1) return "invalid name";
            names[i] = System.Text.Encoding.ASCII.GetString(bytes, 0, length);
        }
        if (!Find(rat, out var current) || current != address ||
            !Copy(current, out SkeletonResourceHandle check) || check.HavokSkeleton != handle.HavokSkeleton)
            return "rig changed, retry";
        var result = Skeleton.Reference(names, parents, pose, true);
        compatible = result.Contains("local rest pose") && Skeleton.SupportsRafi(names);
        return result;
    }
}
