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

    public static (byte[] Skeleton, byte[] Package) Prepare(byte[] sk, byte[] pap, byte[] rig, byte[] motion)
    {
        Require(sk.Length is > 144 and < 4194304 && BitConverter.ToUInt32(sk)==0x736b6c62 &&
            BitConverter.ToUInt32(sk,4)==0x31333030 && BitConverter.ToInt32(sk,12)==112,
            "Unexpected Tiny Rat skeleton");
        Require(pap.Length is > 14224 and < 16777216 && pap.AsSpan().StartsWith("pap "u8) &&
            BitConverter.ToInt32(pap,4)==0x20001 && BitConverter.ToUInt16(pap,8)==3 &&
            BitConverter.ToUInt16(pap,10)==8007 && pap[12]==1 && pap[13]==0 &&
            BitConverter.ToInt32(pap,14)==26 && BitConverter.ToInt32(pap,18)==146 &&
            BitConverter.ToInt32(pap,22)==14224, "Unexpected Tiny Rat animation package");
        for (int i=0;i<Clips.Length;i++)
        {
            var row=pap.AsSpan(26+i*40,40);
            Require(row.StartsWith(Encoding.ASCII.GetBytes(Clips[i]+"\0")) &&
                BinaryPrimitives.ReadUInt16LittleEndian(row[32..])==0 &&
                BinaryPrimitives.ReadUInt16LittleEndian(row[34..])==i &&
                BinaryPrimitives.ReadUInt32LittleEndian(row[36..])==0, "Tiny Rat clip layout changed");
        }
        var skTag = sk.AsSpan(112);
        var papTag = pap.AsSpan(146,14224-146);
        int version = Version(skTag);
        Require(version != 0 && version == Version(papTag),
            $"Unsupported Havok versions. Skeleton {Header(skTag)}, animation {Header(papTag)}");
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
