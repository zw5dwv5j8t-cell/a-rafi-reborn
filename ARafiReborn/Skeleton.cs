#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ARafiReborn;

// Read serialized data only. Never dereference a live draw object or load Havok code.
public static class Skeleton
{
    public const string Path = "chara/monster/m8007/skeleton/base/b0001/skl_m8007b0001.sklb";
    public const string ModelBones = "j_tail_a j_tail_b j_tail_c j_r_leg j_r_calf j_l_leg j_l_calf j_spine j_l_hand j_r_hand j_head j_r_ear j_l_ear n_hara";
    public static string Describe(byte[]? file)
    {
        if (file == null || file.Length < 64 || file.Length > 4194304) return "missing or unexpected size";
        int I(int i) => BitConverter.ToInt32(file, i);
        int pack = file.AsSpan(0, Math.Min(file.Length,4096)).IndexOf(
            new byte[] { 0x57,0xe0,0xe0,0x57,0x10,0xc0,0xc0,0x10 });
        if (pack < 0 || pack > file.Length-64) return $"unsupported container {I(0):X8} {I(4):X8}";
        int width = file[pack+16];
        string info = $"pack {I(pack+12)}, {width * 8} bit";
        if (width is not (4 or 8) || file[pack+17] != 1) return info + ", unsupported layout";
        int section = file.AsSpan(pack,Math.Min(4096,file.Length-pack)).IndexOf("__data__\0"u8);
        if (section < 0 || section > file.Length-pack-48) return info + ", no data section";
        section += pack;
        int offset = I(section+20), size = I(section+24), end = I(section+28);
        if (offset < section+48-pack || offset > file.Length-pack || size < 64 ||
            end < size || end > file.Length-pack-offset || (end-size)%8 != 0 || end-size > 131072)
            return info + ", invalid section";
        int start = pack+offset;
        var links = new Dictionary<int,int>();
        for (int i=size; i<end; i+=8)
        {
            int from=I(start+i), to=I(start+i+4);
            if (from == -1) continue;
            if (from < 0 || from > size-width || to < 0 || to >= size || !links.TryAdd(from,to))
                return info + ", invalid fixups";
        }
        // hkaSkeleton has three consecutive hkArrays. Their data pointers are local fixups.
        int stride=width+8;
        string failure="no matching arrays";
        foreach (var (key,parents) in links)
        {
            if (key > size-3*stride || !links.TryGetValue(key+stride,out int bones) ||
                !links.TryGetValue(key+2*stride,out int pose)) continue;
            int n=I(start+key+width);
            if (n is <14 or >256 || I(start+key+stride+width)!=n || I(start+key+2*stride+width)!=n ||
                parents>size-2*n || bones>size-2*width*n || pose>size-48*n) continue;
            var labels = new string[n];
            for (int j=0;j<n;j++)
            {
                if (!links.TryGetValue(bones+2*width*j,out int name)) break;
                int length=file.AsSpan(start+name,Math.Min(65,size-name)).IndexOf((byte)0);
                if (length<1) break;
                labels[j]=Encoding.ASCII.GetString(file,start+name,length);
            }
            if (labels[n-1] == null) continue;
            failure = Reference(labels, file.AsSpan(start+parents,n*2).ToArray(), file.AsSpan(start+pose,n*48).ToArray());
            if (failure.Contains("local rest pose")) return info + ", " + failure;
        }
        return $"{info}, {links.Count} fixups, {failure}";
    }

    private const string RafiPalette = "n_root n_hara j_koshi j_sebo j_ashi_a_l j_ashi_a_r j_kubi j_shippo_a j_ude_a_l j_ude_a_r j_ashi_b_l j_ashi_b_r j_kao j_shippo_b j_ude_b_l j_ude_b_r j_ashi_c_l j_ashi_c_r j_eye_l j_eye_r j_mimi_a_l j_mimi_a_r j_te_l j_te_r n_ago j_ashi_d_l j_ashi_d_r j_mimi_b_l j_mimi_b_r";
    public static bool SupportsRafi(string[] labels)
        => RafiPalette.Split(' ').All(name => labels.Contains(name, StringComparer.Ordinal));

    public static string Reference(string[] labels, byte[] parents, byte[] pose, bool shepherd = false)
    {
        int n = labels.Length;
        if (n is <14 or >256 || parents.Length != 2*n || pose.Length != 48*n) return "invalid array size";
        var names = new HashSet<string>(StringComparer.Ordinal);
        var rows = new StringBuilder();
        int roots=0;
        for (int j=0;j<n;j++)
        {
            string label=labels[j];
            if (string.IsNullOrEmpty(label) || label.Length>64) return "invalid joint name";
            if (!label.All(c=>char.IsAsciiLetterOrDigit(c) || c is '_' or '-') || !names.Add(label)) return "invalid joint table";
            int parent=BitConverter.ToInt16(parents,2*j);
            if (parent < -1 || parent >= j) return "invalid joint table";
            if (parent==-1) roots++;
            int at=48*j;
            float F(int k)=>BitConverter.ToSingle(pose,at+4*k);
            float norm=F(4)*F(4)+F(5)*F(5)+F(6)*F(6)+F(7)*F(7);
            if (!(Math.Abs(norm-1)<0.01f) || !new[]{0,1,2,4,5,6,7,8,9,10}.All(k=>float.IsFinite(F(k))) ||
                F(8)==0 || F(9)==0 || F(10)==0) return "invalid reference transform";
            rows.Append(FormattableString.Invariant($"\n{j} {parent} {label} {F(0):R} {F(1):R} {F(2):R} {F(4):R} {F(5):R} {F(6):R} {F(7):R} {F(8):R} {F(9):R} {F(10):R}"));
            if (j==n-1 && roots==1 && (shepherd || ModelBones.Split(' ').All(names.Contains)))
                return $"{n} joints, local rest pose (index parent name Txyz Qxyzw Sxyz)" + rows;
        }
        return shepherd ? "unexpected root count" : "unexpected roots or missing Tiny Rat joints";
    }
}
