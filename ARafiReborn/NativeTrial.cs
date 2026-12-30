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
    private string animationDiagnostic = "";

    private string ExtractTrial(string file)
    {
        var folder = Path.Combine(pi.GetPluginConfigDirectory(), "NativeTrial-0013");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, file);
        using var source = typeof(Plugin).Assembly.GetManifestResourceStream("ARafiReborn.Assets." + file)
            ?? throw new InvalidDataException();
        using var output = File.Create(path);
        source.CopyTo(output);
        return path;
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
                : "Trial removed. Dismiss and resummon Tiny Rat to refresh.";
        }
    }

    private void AddMotion(Dictionary<string,string> files)
    {
        static byte[] Embedded(string name)
        {
            using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("ARafiReborn.Assets." + name)
                ?? throw new InvalidDataException("Animation asset missing");
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
        var sk = data.GetFile(Skeleton.Path)?.Data ?? throw new InvalidDataException("Skeleton unavailable");
        var version = sk.Length >= 112 ? AnimationFiles.Version(sk.AsSpan(112)) : 0;
        var result = AnimationFiles.Prepare(sk,
            data.GetFile(AnimationFiles.Path)?.Data ?? throw new InvalidDataException("Animation package unavailable"),
            Embedded(version is 10 or 14 ? $"skel-{version}.hkx" : "rafi-skel.hkx"),
            Embedded(version is 10 or 14 ? $"anim-{version}.hkx" : "rafi-anim.hkx"));
        var folder = Path.GetDirectoryName(files[Report.ModelPath])!;
        string Write(string name, byte[] bytes)
        {
            var path = Path.Combine(folder, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }
        files[AnimationFiles.Path] = Write("Rafi.pap", result.Package);
        files[Skeleton.Path] = Write("Rafi.sklb", result.Skeleton);
    }

    private void AddHoundMotion(Dictionary<string,string> files)
    {
        byte[] Read(string path) => data.GetFile(path)?.Data ?? throw new InvalidDataException("Missing minion resource");
        AnimationFiles.ValidateHoundSwap(Read(Skeleton.Path), Read(AnimationFiles.Path),
            Read(AnimationFiles.HoundSkeleton), Read(AnimationFiles.HoundMotion));
        files[AnimationFiles.Path] = AnimationFiles.HoundMotion;
        files[Skeleton.Path] = AnimationFiles.HoundSkeleton;
    }

    private void StartTrial(IGameObject rat, bool animated, bool hound)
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
            step = "asset preparation";
            var files = new Dictionary<string,string> { [Report.ModelPath] = ExtractTrial(hound ? "Hound.mdl" : animated ? "Canine.mdl" : "Rafi.mdl") };
            if (animated || hound)
            {
                step = "animation preparation";
                try
                {
                    if (hound) AddHoundMotion(files);
                    else AddMotion(files);
                }
                catch (InvalidDataException ex)
                {
                    animationDiagnostic = hound ? "Royal Hound or Tiny Rat resources missing or incompatible" : ex.Message.StartsWith("Unsupported Havok versions.", StringComparison.Ordinal)
                        ? ex.Message : "Tiny Rat animation data unavailable or incompatible";
                    trialStatus = animationDiagnostic + ". Animation cancelled. Standing trial available.";
                    return;
                }
            }
            bool coat = false;
            foreach (var path in paths)
            {
                var asset = TrialPaths.Asset(path);
                if (asset.Length == 0) continue;
                files[path] = ExtractTrial(asset);
                coat |= asset == "Coat.tex";
            }
            step = "temporary collection";
            var created = pi.GetIpcSubscriber<string,string,(int Code,Guid Id)>("Penumbra.CreateTemporaryCollection.V6")
                .InvokeFunc("ARafiReborn","Rafi native trial");
            if (created.Code != 0 || created.Id == Guid.Empty) { trialStatus = $"Collection error {created.Code}."; return; }
            trial = created.Id;
            trialRat = rat.Address;
            step = "minion assignment";
            var code = pi.GetIpcSubscriber<Guid,int,bool,int>("Penumbra.AssignTemporaryCollection.V5")
                .InvokeFunc(trial,rat.ObjectIndex,false);
            if (code != 0) { StopTrial($"Assignment refused ({code}). Existing assignments kept."); return; }
            step = "collection isolation";
            if (OwnRat()?.Address != trialRat || !IsIsolated(rat)) { StopTrial("Could not isolate Tiny Rat. Trial cancelled."); return; }
            step = "temporary model";
            code = pi.GetIpcSubscriber<string,Guid,Dictionary<string,string>,string,int,int>("Penumbra.AddTemporaryMod.V5")
                .InvokeFunc("ARafiReborn",trial,files,"",10000);
            if (code != 0) { StopTrial($"Model registration failed ({code})."); return; }
            step = "redraw";
            RedrawTrial(rat);
            trialStatus = hound ? "Royal Hound motion requested. Check idle, then move and check all four paws." : animated ? "Animation requested. Check movement, paw height and idle." : coat ? "Model and coat requested. Check coat and highlights." : "Model requested with original texture. Coat path unknown.";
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
                StopTrial("Trial ended.");
        }
        catch (Exception) { StopTrial("Trial interrupted."); }
    }

    private void TrialControls()
    {
        ImGui.TextWrapped("Temporary until dismissal, mounting, combat or plugin unload. Standing Rafi glides. Experimental animation may distort or crash the game.");
        if (trial != Guid.Empty)
        {
            if (ImGui.Button("Remove 3D trial")) StopTrial("Trial removed.");
        }
        else
        {
            var standing = ImGui.Button("Try 3D Rafi");
            var animated = ImGui.Button("Try animated Rafi");
            ImGui.TextWrapped("Royal Hound trial uses a smaller Rafi. Walking may not trigger.");
            var hound = ImGui.Button("Try Royal Hound motion");
            if (standing || animated || hound)
            {
                var rat = OwnRat();
                if (rat == null || !rat.IsTargetable || CheckPenumbra() != "Enabled")
                    trialStatus = "Enable Penumbra and Rafi, then summon Tiny Rat on foot outside combat.";
                else { preview = false; StartTrial(rat, animated, hound); }
            }
        }
        if (trialStatus.Length > 0) ImGui.TextWrapped(trialStatus);
        if (animationDiagnostic.Length > 0 && ImGui.Button("Copy animation check"))
            ImGui.SetClipboardText(animationDiagnostic);
    }
}
