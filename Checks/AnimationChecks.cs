using System;
using System.IO;
using System.Text;
using ARafiReborn;

static class AnimationChecks
{
    internal static void Run(Action<bool,string> check, Func<string,byte[]> asset)
    {
        var dog=asset("Canine.mdl");
        var desc=ModelV6.Describe(dog);
        check(desc.Contains("Bones in model order: 29 n_root j_rafi_pelvis") &&
              desc.Contains("Bone 28 XYZ"),"canine palette");
        int start=BitConverter.ToInt32(dog,16);
        for(int i=0;i<9431;i++)
        {
            int sum=0;
            for(int j=0;j<4;j++)
            {
                sum+=dog[start+i*20+12+j];
                if(dog[start+i*20+16+j]>=29) throw new Exception("Invalid canine index");
            }
            if(sum!=255) throw new Exception("Invalid canine weights");
        }
        foreach(var v in new[]{10,12,14})
        {
            var rig=asset(v==12?"rafi-skel.hkx":$"skel-{v}.hkx");
            var anim=asset(v==12?"rafi-anim.hkx":$"anim-{v}.hkx");
            check(AnimationFiles.Version(rig)==v && AnimationFiles.Version(anim)==v,"Havok SDK pair");
            if(v==10)
            {
                var reported=Convert.FromHexString("02060428686B526F6F744C6576656C436F");
                check(rig.AsSpan(8,17).SequenceEqual(reported) && anim.AsSpan(8,17).SequenceEqual(reported),
                    "both legacy assets match reported Tiny Rat headers");
                var original=Convert.FromHexString("1E0DB0CACEFA11D002060428686B526F6F744C6576656C436F6E7461696E6572");
                check(AnimationFiles.Version(original)==10,"legacy root class recognized");
                original[^1]^=1;
                check(AnimationFiles.Version(original)==0,"reject unrelated class after shared prefix");
            }
            var sk=new byte[512];
            var pap=new byte[14400];
            void Write(byte[] buffer,int pos,int value)=>BitConverter.GetBytes(value).CopyTo(buffer,pos);
            Write(sk,0,0x736b6c62); Write(sk,4,0x31333030); Write(sk,12,112);
            rig.AsSpan(0,32).CopyTo(sk.AsSpan(112));
            "pap "u8.CopyTo(pap);Write(pap,4,0x20001);Write(pap,8,3+(8007<<16));pap[12]=1;
            Write(pap,14,26);Write(pap,18,146);Write(pap,22,14224);
            string[] names=["cbnm_02f_lp0","cbnm_id0","cbnm_idact1"];
            for(int i=0;i<3;i++){
                Encoding.ASCII.GetBytes(names[i]).CopyTo(pap,26+i*40);
                pap[60+i*40]=(byte)i;
            }
            anim.AsSpan(0,32).CopyTo(pap.AsSpan(146));
            pap.AsSpan(14224).Fill(99);
            var (s,a)=AnimationFiles.Prepare(sk,pap,rig,anim);
            int t=BitConverter.ToInt32(a,22);
            check(s.AsSpan(0,112).SequenceEqual(sk.AsSpan(0,112)) && s.AsSpan(112).SequenceEqual(rig),"local skeleton header");
            check(a.AsSpan(0,22).SequenceEqual(pap.AsSpan(0,22)) && a.AsSpan(26,120).SequenceEqual(pap.AsSpan(26,120)) &&
                a.AsSpan(146,anim.Length).SequenceEqual(anim) && t%16==0 && t>=146+anim.Length &&
                a.AsSpan(t).SequenceEqual(pap.AsSpan(14224)),"local timeline and clips preserved");
            void Reject(byte[] skeleton,byte[] pack,byte[] hk)
            {
                try { AnimationFiles.Prepare(skeleton,pack,rig,hk); }
                catch(InvalidDataException){check(true,"incompatible template rejected");return;}
                throw new Exception("Invalid native trial accepted");
            }
            Reject(sk[..112],pap,anim);Reject(sk,pap[..14224],anim);Reject(sk,pap,anim[..^1]);
            Reject(sk,pap,asset(v==14?"rafi-anim.hkx":"anim-14.hkx"));
            foreach(int offset in new[]{0,4,8,10,12,13,14,18,22,26,60,66,100,106,140,146,155,160})
            {
                pap[offset]^=1;Reject(sk,pap,anim);pap[offset]^=1;
            }
            foreach(int offset in new[]{0,4,12,112,121,125}){
                sk[offset]^=1;Reject(sk,pap,anim);sk[offset]^=1;
            }
        }
    }
}
