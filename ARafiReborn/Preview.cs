using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace ARafiReborn;

public sealed partial class Plugin
{
    private readonly IDataManager data;
    private readonly ICondition conditions;
    private string report = "";

    private unsafe IGameObject? OwnRat()
    {
        var player = objects.LocalPlayer;
        if (!config.Enabled || player == null || !player.IsValid() || player.Address == 0 ||
            player.CurrentMinion?.RowId != Preferences.TinyRat || conditions[ConditionFlag.Mounted] ||
            conditions[ConditionFlag.InCombat]) return null;
        var address = (nint)((NativeCharacter*)player.Address)->CompanionData.CompanionObject;
        if (address == 0) return null;
        var rat = objects.CreateObjectReference(address);
        return rat != null && rat.IsValid() && config.Matches(player.CurrentMinion?.RowId, address,
            rat.Address, rat.BaseId, rat.ObjectKind == ObjectKind.Companion) ? rat : null;
    }

    private string MotionCheck(IGameObject rat)
    {
        var result = "Rafi motion check " + typeof(Plugin).Assembly.GetName().Version;
        try
        {
            var actor = pi.GetIpcSubscriber<string,int,string>("Penumbra.ResolveGameObjectPath");
            var player = pi.GetIpcSubscriber<string,string>("Penumbra.ResolvePlayerPath");
            var tree = pi.GetIpcSubscriber<ushort[], Dictionary<string,HashSet<string>>?[]>(
                "Penumbra.GetGameObjectResourcePaths.V5").InvokeFunc([rat.ObjectIndex])[0];
            string Describe(string path, string target)
            {
                string Kind(string value) => TrialPaths.MotionKind(value,path,target);
                var listed = tree == null ? "unavailable" : string.Join(", ",tree
                    .Where(pair=>pair.Value.Any(source=>source.Equals(path,StringComparison.OrdinalIgnoreCase)))
                    .Select(pair=>Kind(pair.Key)).Distinct().DefaultIfEmpty("absent"));
                return $"minion {Kind(actor.InvokeFunc(path,rat.ObjectIndex))}, player {Kind(player.InvokeFunc(path))}, swap listed {listed}";
            }
            result += "\nSkeleton: " + Describe(Skeleton.Path,AnimationFiles.HoundSkeleton);
            result += "\nMotion: " + Describe(AnimationFiles.Path,AnimationFiles.HoundMotion);
        }
        catch (Exception) { result += "\nPenumbra comparison unavailable."; }
        try
        {
            var sk = data.GetFile(AnimationFiles.HoundSkeleton)?.Data;
            var pap = data.GetFile(AnimationFiles.HoundMotion)?.Data;
            using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("ARafiReborn.Assets.HoundStretch.bin");
            if (stream == null || sk == null || pap == null) return result + "\nMissing stretch input.";
            var poses = new byte[223*29*48];
            stream.ReadExactly(poses);
            var candidate = AnimationFiles.StretchProbe(sk,pap,poses);
            result += $"\nStretch dry run passed ({candidate.Length} bytes). Walk and idle preserved. No playback.";
        }
        catch (System.IO.InvalidDataException ex) { result += "\nStretch dry run stopped: " + ex.Message; }
        catch (Exception ex) { result += "\nStretch check unavailable: " + ex.GetType().Name; }
        return result;
    }

    private void DiagnosticControls()
    {
        var rat = OwnRat();
        if (rat == null) ImGui.TextWrapped("Enable Rafi and summon Tiny Rat on foot outside combat.");
        if (trial != Guid.Empty && !standingOnly && rat != null && rat.Address == trialRat && ImGui.Button("Check Rafi motion"))
            report = MotionCheck(rat);
        if (ImGui.Button("Check Tiny Rat"))
            report = rat == null ? "Own Tiny Rat unavailable." : Inspect(rat);
        if (report.Length == 0) return;
        if (ImGui.Button("Copy last check")) ImGui.SetClipboardText(report);
        ImGui.TextWrapped(report);
    }

    private string Inspect(IGameObject rat)
    {
        var result = $"Rafi {typeof(Plugin).Assembly.GetName().Version} | Own Tiny Rat matched | Penumbra " + CheckPenumbra();
        try
        {
            var lookup = pi.GetIpcSubscriber<int, (bool Valid, bool Individual, (Guid Id, string Name) Collection)>("Penumbra.GetCollectionForObject.V5");
            var own = lookup.InvokeFunc(rat.ObjectIndex);
            var player = lookup.InvokeFunc(objects.LocalPlayer!.ObjectIndex);
            result += "\nOwner collection: " + (!own.Valid || !player.Valid ? "unknown" :
                own.Collection.Id == player.Collection.Id ? "same" : "different");
            int shared = 0, distinct = 0;
            foreach (var other in objects)
            {
                if (other.Address == rat.Address || other.ObjectKind != ObjectKind.Companion ||
                    other.BaseId != Preferences.TinyRat || !other.IsValid()) continue;
                var match = lookup.InvokeFunc(other.ObjectIndex);
                if (!own.Valid || !match.Valid) continue;
                if (own.Collection.Id == match.Collection.Id) shared++;
                else distinct++;
            }
            result += $"\nOther Tiny Rats compared: {shared} shared, {distinct} different.";
        }
        catch (Exception) { result += "\nCollection check unavailable."; }
        try
        {
            var resources = pi.GetIpcSubscriber<ushort[], Dictionary<string, HashSet<string>>?[]>(
                "Penumbra.GetGameObjectResourcePaths.V5").InvokeFunc(new ushort[] { rat.ObjectIndex });
            var paths = new SortedSet<string>(StringComparer.Ordinal);
            if (resources.Length == 1 && resources[0] is { } tree)
                foreach (var pair in tree)
                {
                    if (Report.SafePath(pair.Key)) paths.Add(pair.Key);
                    foreach (var path in pair.Value)
                        if (Report.SafePath(path)) paths.Add(path);
                }
            result += paths.Count == 0 ? "\nNo monster model or skeleton paths found." : "\n" + string.Join("\n", paths);
        }
        catch (Exception) { result += "\nResource check unavailable."; }
        var loaded = Report.Field("Loaded reference skeleton", () =>
            OwnRat() is { } current && current.Address == rat.Address && current.IsTargetable
                ? LoadedSkeleton.Describe(current.Address) : "summon Tiny Rat and wait for it to appear");
        result += loaded;
        if (!loaded.Contains("local rest pose"))
            result += Report.Field("Base skeleton", () => Skeleton.Describe(data.GetFile(Skeleton.Path)?.Data));
        return result + Report.Field("Base model", () =>
        {
            var bytes = data.GetFile(Report.ModelPath)?.Data;
            var metadata = ModelV6.Describe(bytes);
            if (!metadata.Contains("Bones in model order: ") || metadata.Contains("Incomplete at ") ||
                metadata.Contains("invalid name") || metadata.Contains("unsupported name"))
                metadata += "\nRaw model hints: " + Report.Hints(bytes);
            return metadata;
        });
    }
}
