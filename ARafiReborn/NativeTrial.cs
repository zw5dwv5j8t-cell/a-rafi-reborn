using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;

namespace ARafiReborn;

public sealed partial class Plugin
{
    private Guid trial;
    private nint trialRat;
    private string trialStatus = "";
    private long nextTrialCheck;
    private bool cleanupPending;
    private bool standingOnly;
    private string animationDiagnostic = "";

    private static string ExtractTrial(string root, string file)
    {
        using var source = typeof(Plugin).Assembly.GetManifestResourceStream("ARafiReborn.Assets." + file)
            ?? throw new InvalidDataException();
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        return SyncAssets.Store(root, file, buffer.ToArray());
    }

    private bool IsIsolated(IGameObject rat)
    {
        var lookup = pi.GetIpcSubscriber<int, (bool Valid, bool Individual, (Guid Id, string Name) Collection)>("Penumbra.GetCollectionForObject.V5");
        Guid? Effective(IGameObject obj)
        {
            var match = lookup.InvokeFunc(obj.ObjectIndex);
            return match.Valid ? match.Collection.Id : null;
        }
        var others = objects.Where(other => other.Address != trialRat &&
            other.ObjectKind == Dalamud.Game.ClientState.Objects.Enums.ObjectKind.Companion &&
            other.BaseId == Preferences.TinyRat && other.IsValid()).Select(Effective);
        return TrialPaths.Isolated(trial, Effective(rat), Effective(objects.LocalPlayer!), others);
    }

    private void RedrawTrial(IGameObject rat)
        => pi.GetIpcSubscriber<int,int,object>("Penumbra.RedrawObject.V5").InvokeAction(rat.ObjectIndex,0);

    private void StopTrial(string message)
    {
        trialStatus = message;
        animationDiagnostic = "";
        if (trial == Guid.Empty) return;
        cleanupPending = true;
        try
        {
            var code = pi.GetIpcSubscriber<Guid,int>("Penumbra.DeleteTemporaryCollection.V5").InvokeFunc(trial);
            if (code is not (0 or 1 or 2)) throw new InvalidOperationException();
            trial = Guid.Empty;
            cleanupPending = false;
            if (OwnRat() is { } rat && rat.Address == trialRat) RedrawTrial(rat);
        }
        catch (Exception)
        {
            trialStatus = cleanupPending ? "Cleanup pending. Enable Penumbra and retry removal, or restart the game."
                : "Rafi removed. Dismiss and resummon Tiny Rat to refresh.";
        }
    }

    private void AddHoundMotion(Dictionary<string,string> files)
    {
        byte[] Read(string path) => data.GetFile(path)?.Data ?? throw new InvalidDataException("Missing minion resource");
        AnimationFiles.ValidateHoundSwap(Read(Skeleton.Path), Read(AnimationFiles.Path),
            Read(AnimationFiles.HoundSkeleton), Read(AnimationFiles.HoundMotion));
        files[AnimationFiles.Path] = AnimationFiles.HoundMotion;
        files[Skeleton.Path] = AnimationFiles.HoundSkeleton;
    }

    private void StartTrial(IGameObject rat, bool standing = false)
    {
        animationDiagnostic = "";
        string step = "resource lookup";
        try
        {
            var tree = pi.GetIpcSubscriber<ushort[], Dictionary<string,HashSet<string>>?[]>(
                "Penumbra.GetGameObjectResourcePaths.V5").InvokeFunc(new ushort[]{rat.ObjectIndex}).Single();
            if (tree == null) { trialStatus = "Wait for Tiny Rat to load."; return; }
            var paths = tree.Keys.Concat(tree.Values.SelectMany(x=>x)).ToHashSet(StringComparer.Ordinal);
            if (!paths.Contains(Report.ModelPath) || !paths.Contains(Skeleton.Path))
            { trialStatus = "Expected Tiny Rat resources unavailable."; return; }
            if (!paths.Any(path => TrialPaths.Asset(path) == "Coat.tex"))
            {
                trialStatus = "Tiny Rat’s coat is unavailable. Wait for it to load and try again.";
                return;
            }
            step = "Penumbra mod directory lookup";
            var root = pi.GetIpcSubscriber<string>("Penumbra.GetModDirectory").InvokeFunc();
            step = "Preparing Rafi in the Penumbra mod folder";
            var files = new Dictionary<string,string> { [Report.ModelPath] = ExtractTrial(root, standing ? "Rafi.mdl" : "Hound.mdl") };
            step = "animation preparation";
            try { if (!standing) AddHoundMotion(files); }
            catch (InvalidDataException)
            {
                animationDiagnostic = "Royal Hound or Tiny Rat resources missing or incompatible.";
                trialStatus = animationDiagnostic;
                return;
            }
            step = "Preparing textures in the Penumbra mod folder";
            foreach (var path in paths)
            {
                var asset = TrialPaths.Asset(path);
                if (asset.Length == 0) continue;
                files[path] = ExtractTrial(root, asset);
            }
            step = "temporary collection";
            var created = pi.GetIpcSubscriber<string,string,(int Code,Guid Id)>("Penumbra.CreateTemporaryCollection.V6")
                .InvokeFunc("ARafiReborn","Rafi native trial");
            if (created.Code != 0 || created.Id == Guid.Empty) { trialStatus = $"Collection error {created.Code}."; return; }
            standingOnly = standing;
            trial = created.Id;
            trialRat = rat.Address;
            step = "minion assignment";
            var code = pi.GetIpcSubscriber<Guid,int,bool,int>("Penumbra.AssignTemporaryCollection.V5")
                .InvokeFunc(trial,rat.ObjectIndex,false);
            if (code != 0) { StopTrial($"Assignment refused ({code}). Existing assignments kept."); return; }
            step = "collection isolation";
            if (OwnRat()?.Address != trialRat || !IsIsolated(rat)) { StopTrial("Could not isolate Tiny Rat. Rafi was not applied."); return; }
            step = "temporary model";
            code = pi.GetIpcSubscriber<string,Guid,Dictionary<string,string>,string,int,int>("Penumbra.AddTemporaryMod.V5")
                .InvokeFunc("ARafiReborn",trial,files,"",10000);
            if (code != 0) { StopTrial($"Model registration failed ({code})."); return; }
            step = "redraw";
            RedrawTrial(rat);
            trialStatus = "";
        }
        catch (Exception ex) { StopTrial($"{step} failed ({ex.GetType().Name})."); }
    }

    private void MonitorTrial()
    {
        if (trial == Guid.Empty || Environment.TickCount64 < nextTrialCheck) return;
        nextTrialCheck = Environment.TickCount64 + 1000;
        try
        {
            var rat = OwnRat();
            if (cleanupPending || rat == null || rat.Address != trialRat || CheckPenumbra() != "Enabled" || !IsIsolated(rat))
                StopTrial("Rafi is no longer active.");
        }
        catch (Exception) { StopTrial("Rafi was interrupted."); }
    }

    private void TrialControls()
    {
        if (trial != Guid.Empty)
        {
            if (standingOnly) ImGui.TextWrapped("Standing pose for Lightless. Rafi glides while moving.");
            ImGui.TextWrapped("Rafi is active until dismissal, mounting, combat or plugin unload.");
            if (ImGui.Button("Restore Tiny Rat")) StopTrial("Rafi removed.");
        }
        else if (config.Enabled)
        {
            var rat = OwnRat();
            if (rat == null || !rat.IsTargetable || penumbra != "Enabled")
                ImGui.TextWrapped("Enable Penumbra and summon Tiny Rat on foot outside combat.");
            else
            {
                if (ImGui.Button("Show Rafi")) StartTrial(rat);
                else if (ImGui.Button("Show standing Rafi")) StartTrial(rat, true);
                ImGui.TextWrapped("If friends see a twisted Rafi, try the standing pose. It disables walking for everyone, including you.");
            }
        }
        if (trialStatus.Length > 0) ImGui.TextWrapped(trialStatus);
        if (animationDiagnostic.Length > 0 && ImGui.Button("Copy animation check"))
            ImGui.SetClipboardText(animationDiagnostic);
    }
}
