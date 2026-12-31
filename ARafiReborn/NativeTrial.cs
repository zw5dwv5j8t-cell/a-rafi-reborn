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
    private nint trialCompanion;
    private string trialStatus = "";
    private long nextTrialCheck;
    private bool cleanupPending;

    private static string ExtractTrial(string root, string file)
    {
        using var source = typeof(Plugin).Assembly.GetManifestResourceStream("ARafiReborn.Assets." + file)
            ?? throw new InvalidDataException();
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        return SyncAssets.Store(root, file, file == "Shepherd.mdl" ? TrialPaths.ShepherdAppearance(buffer.ToArray()) : buffer.ToArray());
    }

    private bool IsIsolated(IGameObject rat)
    {
        var lookup = pi.GetIpcSubscriber<int, (bool Valid, bool Individual, (Guid Id, string Name) Collection)>("Penumbra.GetCollectionForObject.V5");
        Guid? Effective(IGameObject obj)
        {
            var match = lookup.InvokeFunc(obj.ObjectIndex);
            return match.Valid ? match.Collection.Id : null;
        }
        var others = objects.Where(other => other.Address != trialCompanion &&
            other.ObjectKind == Dalamud.Game.ClientState.Objects.Enums.ObjectKind.Companion &&
            other.BaseId == Preferences.GallantShepherd && other.IsValid()).Select(Effective);
        return TrialPaths.Isolated(trial, Effective(rat), Effective(objects.LocalPlayer!), others);
    }

    private void RedrawTrial(IGameObject rat)
        => pi.GetIpcSubscriber<int,int,object>("Penumbra.RedrawObject.V5").InvokeAction(rat.ObjectIndex,0);

    private void StopTrial(string message)
    {
        renderGate.Cancel();
        trigger.Observe(0,0,0,false);
        petTrigger.Observe(0,0,0,false);
        sitTrigger.Observe(0,0,0,false);
        CancelWait();
        previewNextSit=false;
        if (stretch!=null) EndStretch("Trial stopped.");
        trialStatus = message;
        if (trial == Guid.Empty) return;
        if (!cleanupPending) plates.RequestRedraw();
        cleanupPending = true;
        try
        {
            var code = pi.GetIpcSubscriber<Guid,int>("Penumbra.DeleteTemporaryCollection.V5").InvokeFunc(trial);
            if (code is not (0 or 1 or 2)) throw new InvalidOperationException();
            trial = Guid.Empty;
            cleanupPending = false;
            if (OwnShepherd() is { } rat && rat.Address == trialCompanion) RedrawTrial(rat);
        }
        catch (Exception)
        {
            trialStatus = cleanupPending ? "Cleanup pending. Enable Penumbra and retry removal, or restart the game."
                : "Rafi removed. Dismiss and resummon your minion to refresh.";
        }
    }

    private void StartTrial(IGameObject rat)
    {
        report = "";
        string step = "resource lookup";
        try
        {
            if (rat.BaseId != Preferences.GallantShepherd) return;
            var tree = pi.GetIpcSubscriber<ushort[], Dictionary<string,HashSet<string>>?[]>(
                "Penumbra.GetGameObjectResourcePaths.V5").InvokeFunc(new ushort[]{rat.ObjectIndex}).Single();
            if (tree == null) { trialStatus = "Wait for the minion to load."; return; }
            var paths = tree.Keys.Concat(tree.Values.SelectMany(x=>x)).ToHashSet(StringComparer.Ordinal);
            if (!paths.Contains(Report.ModelPath) || !paths.Contains(TrialPaths.SkeletonPath))
            { trialStatus = "Expected minion resources unavailable."; return; }
            if (!paths.Any(path => TrialPaths.Asset(path) == "Coat.tex"))
            {
                trialStatus = "The minion’s coat is unavailable. Wait for it to load and try again.";
                return;
            }
            summonGate.Pause();
            step = "Shepherd compatibility check";
            var rig = LoadedSkeleton.Describe(rat.Address, out var compatible);
            var material = paths.Any(p => p.StartsWith("chara/monster/m8522/obj/body/b0001/material/", StringComparison.Ordinal)
                && p.EndsWith("/" + TrialPaths.Material, StringComparison.Ordinal));
            if (!compatible || !material)
            {
                report = "Gallant Shepherd m8522 | compatible joints: " + compatible +
                    " | expected material: " + material +
                    "\n" + rig + Report.Field("Model", () => ModelV6.Describe(data.GetFile(Report.ModelPath)?.Data));
                trialStatus = "Could not verify the Shepherd model. No changes applied. Open Diagnostics to copy the check.";
                return;
            }
            step = "Penumbra mod directory lookup";
            var root = pi.GetIpcSubscriber<string>("Penumbra.GetModDirectory").InvokeFunc();
            step = "Preparing Rafi in the Penumbra mod folder";
            var files = new Dictionary<string,string> { [Report.ModelPath] = ExtractTrial(root, "Shepherd.mdl") };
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
            trial = created.Id;
            trialCompanion = rat.Address;
            step = "minion assignment";
            var code = pi.GetIpcSubscriber<Guid,int,bool,int>("Penumbra.AssignTemporaryCollection.V5")
                .InvokeFunc(trial,rat.ObjectIndex,false);
            if (code != 0) { StopTrial($"Assignment refused ({code}). Existing assignments kept."); return; }
            step = "collection isolation";
            if (OwnShepherd()?.Address != trialCompanion || rat.BaseId != Preferences.GallantShepherd || !IsIsolated(rat)) { StopTrial("Could not isolate the minion. Rafi was not applied."); return; }
            step = "temporary model";
            code = pi.GetIpcSubscriber<string,Guid,Dictionary<string,string>,string,int,int>("Penumbra.AddTemporaryMod.V5")
                .InvokeFunc("ARafiReborn",trial,files,"",10000);
            if (code != 0) { StopTrial($"Model registration failed ({code})."); return; }
            step = "redraw";
            RedrawTrial(rat);
            plates.RequestRedraw();
            trialStatus = "";
        }
        catch (Exception ex) { StopTrial($"{step} failed ({ex.GetType().Name})."); }
    }

    private readonly SummonGate summonGate = new();
    private long nextSummonCheck;

    private void AutoShow()
    {
        long now = Environment.TickCount64;
        if (!config.Enabled || trial != Guid.Empty || cleanupPending || now < nextSummonCheck) return;
        nextSummonCheck = now + 500;
        try
        {
            var dog = OwnShepherd();
            if (dog == null || !dog.IsTargetable || CheckPenumbra() != "Enabled")
            {
                summonGate.Reset();
                return;
            }
            if (summonGate.Ready(dog.Address, now)) StartTrial(dog);
        }
        catch (Exception) { trialStatus = "Waiting for Gallant Shepherd."; }
    }

    private void MonitorTrial()
    {
        if (trial == Guid.Empty || Environment.TickCount64 < nextTrialCheck) return;
        nextTrialCheck = Environment.TickCount64 + 1000;
        try
        {
            var rat = OwnShepherd();
            if (cleanupPending || rat == null || rat.Address != trialCompanion || rat.BaseId != Preferences.GallantShepherd || CheckPenumbra() != "Enabled" || !IsIsolated(rat))
            {
                if (rat == null || rat.Address != trialCompanion || CheckPenumbra() != "Enabled")
                    summonGate.Reset();
                StopTrial("Rafi is no longer active.");
            }
        }
        catch (Exception) { StopTrial("Rafi was interrupted."); }
    }

    private void TrialControls()
    {
        if (cleanupPending) { ImGui.TextWrapped(trialStatus); return; }
        if (trial != Guid.Empty)
        {
            ImGui.TextWrapped("Rafi is active. Gallant Shepherd keeps its normal movements.");

            if (trial != Guid.Empty && !cleanupPending) StretchControls();
        }
        else if (config.Enabled)
        {
            var rat = OwnShepherd();
            if (rat == null || !rat.IsTargetable || penumbra != "Enabled")
                ImGui.TextWrapped("Enable Penumbra and summon Gallant Shepherd on foot outside combat.");
            else if (ImGui.Button("Retry now")) StartTrial(rat);
        }
        if (trialStatus.Length > 0) ImGui.TextWrapped(trialStatus);
    }
}
