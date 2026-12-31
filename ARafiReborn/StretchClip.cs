using System;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;

namespace ARafiReborn;

internal sealed class StretchClip
{
    internal const int Bones = 30, Frames = 223, Fps = 24;
    internal const double Duration = (Frames - 1) / (double)Fps;
    internal const string Names = "n_root n_hara j_koshi j_sebo j_ashi_a_l j_ashi_a_r j_kubi j_shippo_a j_ude_a_l j_ude_a_r j_ashi_b_l j_ashi_b_r j_kao j_shippo_b j_ude_b_l j_ude_b_r j_ago j_ashi_c_l j_ashi_c_r j_eye_l j_eye_r j_mimi_l j_mimi_r j_shippo_c j_te_l j_te_r j_ashi_d_l j_ashi_d_r j_shita_a j_shita_b";
    internal static bool MatchesRig(string report)
    {
        var lines=report.Split('\n');
        var names=Names.Split(' ');
        int[] parents=[-1,0,1,1,2,2,3,2,3,3,4,5,6,7,8,9,12,10,11,12,12,12,12,13,14,15,17,18,16,28];
        if (lines.Length!=Bones+1) return false;
        for(int i=0;i<Bones;i++)
            if (!lines[i+1].StartsWith($"{i} {parents[i]} {names[i]} ",StringComparison.Ordinal)) return false;
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Transform
    {
        public Vector3 Position;
        public float Padding;
        public Quaternion Rotation;
        public Vector4 Scale;
        public readonly bool Valid => Position.LengthSquared() < 4 && Math.Abs(Rotation.LengthSquared()-1)<0.01f;
    }
    private readonly Transform[] samples = new Transform[Bones*Frames];

    internal readonly double Length;
    internal StretchClip(byte[] data, Reaction reaction=Reaction.Stretch)
    {
        Length=reaction switch { Reaction.Rest=>18, Reaction.Lie=>12, Reaction.Pet=>4.5, Reaction.Belly=>14, Reaction.Sit=>8, _=>Duration };
        if (data.Length != samples.Length*28) throw new InvalidDataException();
        for (int i=0;i<samples.Length;i++)
        {
            samples[i].Position = MemoryMarshal.Read<Vector3>(data.AsSpan(i*28));
            samples[i].Rotation = MemoryMarshal.Read<Quaternion>(data.AsSpan(i*28+12));
            if (!samples[i].Valid) throw new InvalidDataException();
        }
    }

    // Snapshot one horizontal heading at emote start. Avoid jitter when nearly coincident.
    internal static float FacingDelta(Vector3 toOwner, float heading)
    {
        if (!float.IsFinite(heading) || !float.IsFinite(toOwner.X) || !float.IsFinite(toOwner.Z) ||
            toOwner.X*toOwner.X+toOwner.Z*toOwner.Z<0.04f) return 0;
        return MathF.IEEERemainder(MathF.Atan2(toOwner.X,toOwner.Z)-heading,MathF.Tau);
    }

    // Retain the game's root placement, scale and unused vector components.
    internal bool Apply(double seconds, Span<Transform> pose, float turn=0)
    {
        if (!float.IsFinite(turn) || !(seconds>=0 && seconds<Length) || pose.Length!=Bones) return false;
        foreach (var t in pose) if (!t.Valid) return false;
        var root=pose[0];
        // Rotate the complete sampled pose as one unit, never lerp across a half turn.
        // Leave the native blend windows unrotated to keep the feet and spine intact.
        if (turn!=0)
        {
            float t=(float)Math.Clamp((Math.Min(seconds,Length-seconds)-0.35)/0.70,0,1);
            root.Rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitY,turn*t*t*(3-2*t))*root.Rotation;
        }
        var frame=seconds*(Frames-1)/Length;
        int first=Math.Min((int)frame,Frames-2);
        float fraction=(float)(frame-first);
        float blend=(float)Math.Min(1,Math.Min(seconds,Length-seconds)/0.35);
        blend=blend*blend*(3-2*blend);
        for(int i=1;i<Bones;i++)
        {
            var a=samples[first*Bones+i];
            var b=samples[(first+1)*Bones+i];
            var pos=Vector3.Transform(Vector3.Lerp(a.Position,b.Position,fraction),root.Rotation)+root.Position;
            var rot=root.Rotation*Quaternion.Slerp(a.Rotation,b.Rotation,fraction);
            pose[i].Position=Vector3.Lerp(pose[i].Position,pos,blend);
            pose[i].Rotation=Quaternion.Normalize(Quaternion.Slerp(pose[i].Rotation,rot,blend));
        }
        return true;
    }
}
