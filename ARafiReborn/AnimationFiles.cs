using System;
using System.IO;
using System.Text;
using System.Buffers.Binary;

namespace ARafiReborn;

// Keep resource-specific headers and the timeline local to this installation.
public static class AnimationFiles
{
    public const string Path = "chara/monster/m8007/animation/a0001/bt_common/resident/monster.pap";
    private static readonly string[] Clips = ["cbnm_02f_lp0", "cbnm_id0", "cbnm_idact1"];
    private static ReadOnlySpan<byte> Magic => [0x1e,0x0d,0xb0,0xca,0xce,0xfa,0x11,0xd0];

    private static void Require(bool valid, string message)
    {
        if (!valid) throw new InvalidDataException(message);
    }

    public static int Version(ReadOnlySpan<byte> tag)
    {
        if (tag.Length < 32 || !tag.StartsWith(Magic)) return 0;
        // Tagfile revision 3 starts with a class definition instead of an SDK string.
        if (tag[8..].StartsWith("\x02\x06\x04(hkRootLevelContainer"u8)) return 10;
        if (tag[8..].StartsWith("\x02\x08\x1chk_2012.2.0-r1"u8)) return 12;
        if (tag[8..].StartsWith("\x02\x0a\x1chk_2014.1.0-r1"u8)) return 14;
        return 0;
    }

    private static string Header(ReadOnlySpan<byte> tag) =>
        tag.Length >= 25 && tag.StartsWith(Magic) ? Convert.ToHexString(tag[8..25]) : "unknown";

    public const string HoundSkeleton = "chara/monster/m8504/skeleton/base/b0001/skl_m8504b0001.sklb";
    public const string HoundMotion = "chara/monster/m8504/animation/a0001/bt_common/resident/monster.pap";

    // Only the rat's paths are overridden. Both targets remain in the local game archives.
    public static void ValidateHoundSwap(byte[] ratSk, byte[] ratPap, byte[] dogSk, byte[] dogPap)
    {
        int rat = Validate(ratSk, ratPap, 8007, 112, 14224, Clips[0]);
        int dog = Validate(dogSk, dogPap, 8504, 128, 26720, "cbbm_02f_lp0");
        Require(rat == 10 && dog == 10, "Unrecognized Royal Hound or Tiny Rat revision");
    }

    // Offline probe only. No registration, disk writes or transfer of the local PAP.
    internal static byte[] StretchProbe(byte[] sk, byte[] pap, byte[] poses)
    {
        Require(Validate(sk,pap,8504,128,26720,"cbbm_02f_lp0")==10,"Hound revision");
        var motion=HoundStretch.Merge(pap[146..26720],poses);
        int timeline=(146+motion.Length+15)&~15;
        var result=new byte[timeline+pap.Length-26720];
        pap.AsSpan(0,146).CopyTo(result);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(22),timeline);
        motion.CopyTo(result,146);
        pap.AsSpan(26720).CopyTo(result.AsSpan(timeline));
        return result;
    }

    private static int Validate(byte[] sk, byte[] pap, int model, int offset, int end, string movement)
    {
        Require(sk.Length is > 144 and < 4194304 && BitConverter.ToUInt32(sk)==0x736b6c62 &&
            BitConverter.ToUInt32(sk,4)==0x31333030 && BitConverter.ToInt32(sk,12)==offset,
            "Unexpected minion skeleton");
        Require(pap.Length > end && pap.Length < 16777216 && pap.AsSpan().StartsWith("pap "u8) &&
            BitConverter.ToInt32(pap,4)==0x20001 && BitConverter.ToUInt16(pap,8)==3 &&
            BitConverter.ToUInt16(pap,10)==model && pap[12]==1 && pap[13]==0 &&
            BitConverter.ToInt32(pap,14)==26 && BitConverter.ToInt32(pap,18)==146 &&
            BitConverter.ToInt32(pap,22)==end, "Unexpected minion animation package");
        for (int i=0;i<Clips.Length;i++)
        {
            var row=pap.AsSpan(26+i*40,40);
            Require(row.StartsWith(Encoding.ASCII.GetBytes((i==0 ? movement : Clips[i])+"\0")) &&
                BinaryPrimitives.ReadUInt16LittleEndian(row[32..])==0 &&
                BinaryPrimitives.ReadUInt16LittleEndian(row[34..])==i &&
                BinaryPrimitives.ReadUInt32LittleEndian(row[36..])==0, "Minion clip layout changed");
        }
        var skTag = sk.AsSpan(offset);
        var papTag = pap.AsSpan(146,end-146);
        int version = Version(skTag);
        Require(version != 0 && version == Version(papTag),
            $"Unsupported Havok versions. Skeleton {Header(skTag)}, animation {Header(papTag)}");
        return version;
    }

    public static (byte[] Skeleton, byte[] Package) Prepare(byte[] sk, byte[] pap, byte[] rig, byte[] motion)
    {
        int version = Validate(sk, pap, 8007, 112, 14224, Clips[0]);
        Require(Version(rig)==version && Version(motion)==version && rig[^1]==14 && motion[^1]==14,
            "Incompatible embedded animation data");
        var skeleton=new byte[112+rig.Length];
        sk.AsSpan(0,112).CopyTo(skeleton);
        rig.CopyTo(skeleton,112);
        int timeline=(146+motion.Length+15)&~15;
        var package=new byte[timeline+pap.Length-14224];
        pap.AsSpan(0,146).CopyTo(package);
        BinaryPrimitives.WriteInt32LittleEndian(package.AsSpan(22),timeline);
        motion.CopyTo(package,146);
        pap.AsSpan(14224).CopyTo(package.AsSpan(timeline));
        return (skeleton,package);
    }
}
