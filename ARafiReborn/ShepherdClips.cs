#nullable enable
using System;
using System.Text;

namespace ARafiReborn;

internal static class ShepherdClips
{
    internal const string Path = "chara/monster/m8522/animation/a0001/bt_common/resident/monster.pap";

    internal static string Describe(byte[]? file)
    {
        const string invalid = "Unrecognized Shepherd PAP";
        if (file == null) return "Resident PAP unavailable";
        if (file.Length < 26 || !file.AsSpan().StartsWith("pap "u8) ||
            BitConverter.ToInt32(file,4) != 0x20001 || BitConverter.ToUInt16(file,10) != 8522 ||
            file[12] != 1) return invalid;
        int count = BitConverter.ToUInt16(file,8), info = BitConverter.ToInt32(file,14),
            motion = BitConverter.ToInt32(file,18), end = BitConverter.ToInt32(file,22);
        if (count is < 1 or > 64 || info < 26 || motion <= 0 || info > motion - count*40 ||
            motion >= end || end > file.Length) return invalid;
        var names = new string[count];
        for (int i=0; i<count; i++)
        {
            int offset = info + i*40;
            var name = file.AsSpan(offset,32);
            int length = name.IndexOf((byte)0);
            if (length <= 0) return invalid;
            foreach (byte b in name[..length])
                if (!char.IsAsciiLetterOrDigit((char)b) && b != '_') return invalid;
            names[i] = $"{BitConverter.ToUInt16(file,offset+34)} {Encoding.ASCII.GetString(name[..length])}";
        }
        return "Resident tracks: " + string.Join(", ",names);
    }
}
