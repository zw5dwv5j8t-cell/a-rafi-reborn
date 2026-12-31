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
    internal static bool Resolve(nint actor, out Target target, out string reason)
    {
        target=default;
        reason="Cannot read the minion skeleton.";
        if (!Copy(actor,out GameObject obj) || !Copy((nint)obj.DrawObject,out CharacterBase draw) ||
            !Copy((nint)draw.Skeleton,out RenderSkeleton skeleton)) return false;
        if (skeleton.PartialSkeletonCount!=1)
        {
            reason=$"Expected one skeleton part, found {skeleton.PartialSkeletonCount}.";
            return false;
        }
        reason="Skeleton part or resource mismatch.";
        if (
            !Copy((nint)skeleton.PartialSkeletons,out PartialSkeleton part) ||
            part.Skeleton!=draw.Skeleton || !Copy((nint)skeleton.SkeletonResourceHandles,out nint handle) ||
            !Copy(handle,out SkeletonResourceHandle resource) || resource.HavokSkeleton==null) return false;
        reason="Primary pose missing or linked to another skeleton.";
        if (
            !Copy((nint)part.HavokPoses[0],out hkaPose pose) || pose.Skeleton!=resource.HavokSkeleton) return false;
        if (pose.ModelInSync!=1 || pose.ModelPose.Length!=StretchClip.Bones)
        {
            reason=$"Pose sync {pose.ModelInSync}, model joints {pose.ModelPose.Length}, local joints {pose.LocalPose.Length}.";
            return false;
        }
        reason="Pose storage failed safety checks.";
        if (
            pose.ModelPose.Data==null ||
            sizeof(StretchClip.Transform)!=48 || sizeof(FFXIVClientStructs.Havok.Common.Base.Math.QsTransform.hkQsTransformf)!=48 ||
            pose.ModelPose.Data==pose.LocalPose.Data || !Copy((nint)resource.HavokSkeleton,out hkaSkeleton rig) || rig.Bones.Length!=StretchClip.Bones || rig.ReferencePose.Length!=StretchClip.Bones ||
            pose.ModelPose.Data==rig.ReferencePose.Data || (nint)pose.ModelPose.Data<65536 || ((nint)pose.ModelPose.Data&15)!=0)
            return false;
        reason="";
        target=new((nint)obj.DrawObject,(nint)pose.Skeleton,(nint)part.HavokPoses[0],(nint)pose.ModelPose.Data);
        return true;
    }

    internal static string Play(nint actor, Target expected, StretchClip clip, double seconds, float turn,
        ref byte[]? lastHead, ref int changes)
    {
        if (!Resolve(actor,out var now,out var reason)) return reason;
        if (now!=expected) return "The minion pose buffer changed.";
        if (!SafeMemory.ReadBytes(now.Buffer,48*StretchClip.Bones,out var bytes)) return "Pose read failed.";
        var head=bytes.AsSpan(12*48,12);
        if (lastHead!=null && !head.SequenceEqual(lastHead)) changes++;
        if (!clip.Apply(seconds,MemoryMarshal.Cast<byte,StretchClip.Transform>(bytes.AsSpan()),turn))
            return "Unexpected pose transform.";
        if (!Resolve(actor,out var current,out reason)) return reason;
        if (current!=now) return "Pose buffer changed during sampling.";
        if (!SafeMemory.WriteBytes(current.Buffer+48,bytes[48..])) return "Pose update failed.";
        lastHead=head.ToArray();
        return "";
    }
}

public sealed partial class Plugin
{
    private StretchClip? stretch;
    private LoadedSkeleton.Target stretchTarget;
    private long stretchStart;
    private Vector3 stretchOrigin;
    private float stretchTurn;
    private string stretchStatus="";
    private byte[]? lastHead;
    private int stretchFrames, headChanges;

    private string stretchCheck="";

    private string CheckStretch()
    {
        var dog=OwnShepherd();
        if (trial==Guid.Empty || cleanupPending || dog==null || dog.Address!=trialCompanion || !dog.IsTargetable)
            return "Show Rafi and wait for him to appear.";
        if (!IsIsolated(dog)) return "Collection isolation failed.";
        if (!LoadedSkeleton.Resolve(dog.Address,out _,out var reason)) return reason;
        var description=LoadedSkeleton.Describe(dog.Address,out var compatible);
        if (!compatible || !StretchClip.MatchesRig(description)) return "Skeleton mismatch.";
        var error=renderHook==null ? FindRenderTarget(out _) : "";
        return error.Length==0 ? "Pose, skeleton and render target found." : error;
    }

    private void StretchReportControls()
    {
        if (stretch==null && ImGui.Button("Check stretch"))
        {
            try { stretchCheck=CheckStretch(); }
            catch (Exception ex) { stretchCheck=$"Check failed ({ex.GetType().Name})."; }
        }
        if (stretch==null) ImGui.SameLine();
        if (ImGui.Button("Copy stretch result"))
            ImGui.SetClipboardText($"Rafi stretch {typeof(Plugin).Assembly.GetName().Version} | Penumbra {penumbra} | Scanner copy {scanner.IsCopy}\n"+
                $"Check: {(stretchCheck.Length==0 ? "Not run" : stretchCheck)}\n"+
                $"Join: {config.JoinStretch}, emote ID: {stretchEmote?.ToString() ?? "unchecked"}, source: {stretchSource}, reaction: {reaction}, pet ID: {petEmote}, join sit: {config.JoinSit}, sit ID: {sitEmote}, groundsit ID: {groundSitEmote}\n"+
                $"Last test: {(stretchStatus.Length==0 ? "Not run" : stretchStatus)}\n"+
                $"Render calls: {renderCalls}, off framework thread: {otherThreads}");
        if (ImGui.Button("Copy sit result"))
            ImGui.SetClipboardText($"Rafi sit {typeof(Plugin).Assembly.GetName().Version} | Penumbra {penumbra} | join {config.JoinSit} | active {trial!=Guid.Empty && !cleanupPending}\n"+
                $"Sit {sitEmote}, ground {groundSitEmote}, current {observedEmote}, pose {observedPose}\n"+
                $"{sitReport} Last issue: {lastSitError}\n"+
                $"Playback: {stretchSource} {reaction}, updates {stretchFrames}, off thread {otherThreads}. {stretchStatus}");
        if (stretchCheck.Length>0) ImGui.TextWrapped(stretchCheck);
        if (stretchStatus.Length>0) ImGui.TextWrapped(stretchStatus);
    }

    private string BeginStretch()
    {
        var dog=OwnShepherd();
        if (dog==null || dog.Address!=trialCompanion || !dog.IsTargetable) return "Rafi is not ready.";
        if (!IsIsolated(dog)) return "Rafi's collection is no longer isolated.";
        if (!LoadedSkeleton.Resolve(dog.Address,out stretchTarget,out var reason)) return reason;
        var description=LoadedSkeleton.Describe(dog.Address,out var compatible);
        if (!compatible) return "Cannot verify the active skeleton.";
        if (!StretchClip.MatchesRig(description)) return "Joint order or parents differ from the stretch.";
        using var stream=typeof(Plugin).Assembly.GetManifestResourceStream($"ARafiReborn.Assets.Shepherd{reaction}.bin")
            ?? throw new InvalidDataException();
        using var buffer=new MemoryStream();
        stream.CopyTo(buffer);
        stretchOrigin=dog.Position;
        if (stretchSource=="Manual" && reaction is Reaction.Sit or Reaction.Lie or Reaction.Rest)
        {
            var player=objects.LocalPlayer;
            if (player==null || !player.IsValid()) return "Owner unavailable.";
            sitOwner=player.Address;
            sitOrigin=player.Position;
        }
        stretchTurn=stretchSource is "/stretch" or "/pet" && objects.LocalPlayer is { } owner && owner.IsValid()
            ? StretchClip.FacingDelta(owner.Position-stretchOrigin,dog.Rotation) : 0;
        lastHead=null;
        stretchFrames=headChanges=0;
        var clip=new StretchClip(buffer.ToArray(),reaction);
        var renderError=EnableStretchRender();
        if (renderError.Length!=0) return renderError;
        stretch=clip;
        stretchStart=Environment.TickCount64;
        return "Waiting for local pre-render callback.";
    }

    private void StretchControls()
    {
        if (settling!=null)
        {
            if (ImGui.Button("Cancel retry")) CancelWait();
        }
        else if (stretch!=null)
        {
            if (ImGui.Button("Stop animation")) EndStretch("Stopped manually.");
        }
        else
        {
            if (ImGui.Button("Test stretch")) StartStretch("Manual");
            ImGui.SameLine();
            if (ImGui.Button("Test normal pet")) StartStretch("Manual",Reaction.Pet);
            ImGui.SameLine();
            if (ImGui.Button("Test belly rubs")) StartStretch("Manual",Reaction.Belly);
            if (ImGui.Button("Test sit")) StartStretch("Manual",Reaction.Sit);
            ImGui.SameLine();
            if (ImGui.Button("Test lie down")) StartStretch("Manual",Reaction.Lie);
            ImGui.SameLine();
            if (ImGui.Button("Test sit to rest")) StartStretch("Manual",Reaction.Rest);
            if (config.JoinSit)
            {
                if (ImGui.Button(previewNextSit ? "Cancel shared sit test" : "Test next shared sit"))
                    previewNextSit=!previewNextSit;
                if (previewNextSit) ImGui.TextWrapped("Stand up, then use /sit or /groundsit. Rafi will lie down after six seconds.");
            }
        }
        ImGui.TextWrapped("Target Rafi and use /pet to interact.");
        ImGui.TextWrapped("Local only. Experimental render hook may crash the game. Keep Rafi still. If he gets stuck, restore the Shepherd and resummon.");
    }

    private void EndStretch(string reason)
    {
        renderGate.Cancel();
        if (JoiningSit)
        {
            sitReport+=$" {reason} Updates {stretchFrames}, confirmed pose {sawPose}.";
            if (reason!="Shared sit finished." || !sawPose) lastSitError=sitReport;
        }
        shared=null;
        stretch=null;
        stretchStatus=$"{reason} Pre-render updates: {stretchFrames}. Head position changed between updates: {headChanges}.";
    }

    private void UpdateStretch()
    {
        try
        {
            double elapsed=(Environment.TickCount64-stretchStart)/1000d;
            double sample=shared?.Sample(elapsed) ?? elapsed;
            if (shared!=null && (sample<0 || sample>=stretch!.Length)) { EndStretch("Shared sit finished."); return; }
            if (shared==null && elapsed>=stretch!.Length) { EndStretch("Test ended."); return; }
            var dog=OwnShepherd();
            if (trial==Guid.Empty || cleanupPending || dog==null || !dog.IsTargetable || dog.Address!=trialCompanion)
            { EndStretch("Rafi is no longer available."); return; }
            if (!(Vector3.DistanceSquared(stretchOrigin,dog.Position)<0.0025f))
            {
                bool rejoin=JoiningSit && sawPose && shared is { Leaving:false };
                bool retry=stretchSource=="Manual" && !manualRetried &&
                    reaction is Reaction.Sit or Reaction.Lie or Reaction.Rest;
                if ((rejoin || retry) && float.IsFinite(dog.Position.LengthSquared()))
                {
                    pendingSit=shared;
                    settling=new SettleWait(Environment.TickCount64);
                }
                EndStretch("Rafi moved.");
                if (settling!=null) stretchStatus="Waiting for Rafi to settle before restarting.";
                return;
            }
            var error=LoadedSkeleton.Play(dog.Address,stretchTarget,stretch!,sample,stretchTurn,ref lastHead,ref headChanges);
            if (error.Length!=0) { EndStretch(error); return; }
            stretchFrames++;
            stretchStatus=shared!=null ? $"Together {elapsed:F1}s - {(shared.Leaving ? "getting up" : sample>=8 ? "resting" : sample>5 ? "lying down" : "sitting")}" : $"Local {reaction} {elapsed:F1} / {stretch!.Length:F2} s";
        }
        catch (Exception ex) { EndStretch($"Playback failed ({ex.GetType().Name})."); }
    }
}
