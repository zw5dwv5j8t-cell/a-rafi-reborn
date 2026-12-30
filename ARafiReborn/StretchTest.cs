using System;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.System.Resource.Handle;
using FFXIVClientStructs.Havok.Animation.Rig;
using RenderSkeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;

namespace ARafiReborn;

internal static unsafe partial class LoadedSkeleton
{
    internal record struct Target(nint Draw, nint Rig, nint Pose, nint Buffer);

    // Re-resolve on every frame. Never write via a pointer retained from the last frame.
    internal static bool Resolve(nint actor, out Target target)
    {
        target=default;
        if (!Copy(actor,out GameObject obj) || !Copy((nint)obj.DrawObject,out CharacterBase draw) ||
            !Copy((nint)draw.Skeleton,out RenderSkeleton skeleton) || skeleton.PartialSkeletonCount!=1 ||
            !Copy((nint)skeleton.PartialSkeletons,out PartialSkeleton part) ||
            part.Skeleton!=draw.Skeleton || !Copy((nint)skeleton.SkeletonResourceHandles,out nint handle) ||
            !Copy(handle,out SkeletonResourceHandle resource) || resource.HavokSkeleton==null ||
            !Copy((nint)part.HavokPoses[0],out hkaPose pose) || pose.Skeleton!=resource.HavokSkeleton ||
            pose.ModelInSync!=1 || pose.ModelPose.Length!=StretchClip.Bones || pose.ModelPose.Data==null ||
            sizeof(StretchClip.Transform)!=48 || sizeof(FFXIVClientStructs.Havok.Common.Base.Math.QsTransform.hkQsTransformf)!=48 ||
            pose.ModelPose.Data==pose.LocalPose.Data || !Copy((nint)resource.HavokSkeleton,out hkaSkeleton rig) || rig.Bones.Length!=StretchClip.Bones || rig.ReferencePose.Length!=StretchClip.Bones ||
            pose.ModelPose.Data==rig.ReferencePose.Data || (nint)pose.ModelPose.Data<65536 || ((nint)pose.ModelPose.Data&15)!=0)
            return false;
        target=new((nint)obj.DrawObject,(nint)pose.Skeleton,(nint)part.HavokPoses[0],(nint)pose.ModelPose.Data);
        return true;
    }

    internal static bool Play(nint actor, Target expected, StretchClip clip, double seconds)
    {
        if (!Resolve(actor,out var now) || now!=expected ||
            !SafeMemory.ReadBytes(now.Buffer,48*StretchClip.Bones,out var bytes) ||
            !clip.Apply(seconds,MemoryMarshal.Cast<byte,StretchClip.Transform>(bytes.AsSpan())) ||
            !Resolve(actor,out var current) || current!=now) return false;
        return SafeMemory.WriteBytes(current.Buffer+48,bytes[48..]);
    }
}

public sealed partial class Plugin
{
    private StretchClip? stretch;
    private LoadedSkeleton.Target stretchTarget;
    private long stretchStart;
    private Vector3 stretchOrigin;
    private string stretchStatus="";

    private void StretchControls()
    {
        ImGui.TextWrapped("Experimental local pose test. Keep Rafi still. If he gets stuck, restore the Shepherd and resummon.");
        if (stretch!=null)
        {
            if (ImGui.Button("Stop stretch")) { stretch=null; stretchStatus=""; }
        }
        else if (ImGui.Button("Test stretch"))
        {
            stretchStatus="Stretch unavailable. Wait for Rafi to stand still and try again.";
            try
            {
                var dog=OwnShepherd();
                if (dog==null || dog.Address!=trialCompanion || !dog.IsTargetable || !IsIsolated(dog) ||
                    !LoadedSkeleton.Resolve(dog.Address,out stretchTarget)) return;
                var description=LoadedSkeleton.Describe(dog.Address,out var compatible);
                if (!compatible || !StretchClip.MatchesRig(description)) return;
                using var stream=typeof(Plugin).Assembly.GetManifestResourceStream("ARafiReborn.Assets.ShepherdStretch.bin")
                    ?? throw new InvalidDataException();
                using var buffer=new MemoryStream();
                stream.CopyTo(buffer);
                stretchOrigin=dog.Position;
                stretchStart=Environment.TickCount64;
                stretch=new StretchClip(buffer.ToArray());
                stretchStatus="Local stretch test only. Movement stops playback.";
            }
            catch (Exception) { stretch=null; stretchStatus="Unable to prepare the stretch."; }
        }
        if (stretchStatus.Length>0) ImGui.TextWrapped(stretchStatus);
    }

    private void UpdateStretch()
    {
        try
        {
            double elapsed=(Environment.TickCount64-stretchStart)/1000d;
            if (elapsed>=StretchClip.Duration) { stretch=null; stretchStatus=""; return; }
            var dog=OwnShepherd();
            if (trial!=Guid.Empty && !cleanupPending && dog!=null && dog.IsTargetable &&
                dog.Address==trialCompanion && Vector3.DistanceSquared(stretchOrigin,dog.Position)<0.0025f &&
                LoadedSkeleton.Play(dog.Address,stretchTarget,stretch!,elapsed)) return;
        }
        catch (Exception) { }
        stretch=null;
        stretchStatus="Stretch stopped. Rafi moved or his pose became unavailable.";
    }
}
