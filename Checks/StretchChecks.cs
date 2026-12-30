using ARafiReborn;
using System;
using System.IO;
using System.Text;
using System.Linq;

static class StretchChecks
{
    internal static void Run(Action<bool,string> check, Func<string,byte[]> asset, byte[] sk, byte[] header)
    {
        var poses=asset("HoundStretch.bin");
        check(poses.Length==223*29*48,"223 Hound poses");
        for(int i=0;i<poses.Length;i+=48)
        {
            float F(int j)=>BitConverter.ToSingle(poses,i+j*4);
            if(!Enumerable.Range(0,12).All(j=>float.IsFinite(F(j))) ||
                Math.Abs(Enumerable.Range(4,4).Sum(j=>F(j)*F(j))-1)>1e-5 ||
                F(8)!=1 || F(9)!=1 || F(10)!=1) throw new Exception("Invalid Hound pose");
        }
        var original=asset("anim-10.hkx");
        var merged=HoundStretch.Merge(original,poses);
        check(merged.AsSpan().IndexOf(poses)>0,"insert stretch");
        check(HoundStretch.Merge(merged,poses).SequenceEqual(merged),"repeat merge stable");
        check(original.AsSpan(0,original.AsSpan().IndexOf(Convert.FromHexString("08409C0102"))).SequenceEqual(
            merged.AsSpan(0,merged.AsSpan().IndexOf(Convert.FromHexString("08409C0102")))),"keep original bindings");

        // Synthetic spline-shaped records. Opaque bytes exercise skipping, not decompression.
        using var tag=new MemoryStream();
        void Num(int n)
        {
            n*=2;
            while(n>=128) {tag.WriteByte((byte)(n|128));n>>=7;}
            tag.WriteByte((byte)n);
        }
        void Text(string s){ Num(s.Length); tag.Write(Encoding.ASCII.GetBytes(s)); }
        int schema=original.AsSpan().IndexOf("hkaInterleavedUncompressedAnimation"u8)-2;
        tag.Write(original,0,schema);
        Num(2); Text("hkaSplineCompressedAnimation"); Num(0); Num(10); Num(1); Text("data"); Num(17);
        int root=original.AsSpan().IndexOf("floats"u8)+7;
        int first=original.AsSpan().IndexOf(Convert.FromHexString("08409C0102"));
        tag.Write(original,root,first-root);
        int body=(int)tag.Position;
        for(int k=0;k<3;k++)
        {
            tag.Write([8,64,28,1,6]);
            tag.Write(BitConverter.GetBytes(2f+k));
            Num(29);
            int bytes=k==2 ? 26720-146-(int)tag.Position-4 : 512;
            Num(bytes);
            tag.Write(Enumerable.Repeat((byte)(30+k),bytes).ToArray());
        }
        tag.WriteByte(14);
        var fixture=tag.ToArray();
        check(fixture.Length==26720-146,"fixture size");
        var pap=header.ToArray();
        fixture.CopyTo(pap,146);
        pap.AsSpan(26720).Fill(81);
        var before=pap.ToArray();
        var result=AnimationFiles.StretchProbe(sk,pap,poses);
        int end=BitConverter.ToInt32(result,22);
        check(before.SequenceEqual(pap),"dry run leaves input untouched");
        check(result.AsSpan(0,22).SequenceEqual(pap.AsSpan(0,22)) &&
            result.AsSpan(26,120).SequenceEqual(pap.AsSpan(26,120)),"all three PAP names preserved");
        check(end%16==0 && result.AsSpan(end).SequenceEqual(pap.AsSpan(26720)),"native timeline preserved");
        check(result.AsSpan().IndexOf(fixture.AsSpan(body,2*(512+12)))>0,"walk and idle unchanged");
        check(result.AsSpan().IndexOf(poses)>0,"stretch in third slot");
        void Reject(byte[] bytes,byte[] pose)
        {
            try { HoundStretch.Merge(bytes,pose); }
            catch(InvalidDataException){check(true,"unsupported input rejected");return;}
            throw new Exception("Accepted invalid stretch input");
        }
        Reject(fixture,poses[..^1]);
        Reject(fixture[..^1],poses);
        Reject(fixture[..body],poses);
        fixture[body+9]=56;
        fixture[body+2*(512+12)+9]=56;
        Reject(fixture,poses);
    }
}
