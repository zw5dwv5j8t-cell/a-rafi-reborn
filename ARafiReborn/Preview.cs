using System;
using System.Collections.Generic;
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

    private unsafe IGameObject? OwnShepherd(bool restoring=false)
    {
        var player = objects.LocalPlayer;
        if (!config.Enabled || player == null || !player.IsValid() || player.Address == 0 ||
            player.CurrentMinion?.RowId != Preferences.GallantShepherd || (!restoring && (conditions[ConditionFlag.Mounted] ||
            conditions[ConditionFlag.InCombat]))) return null;
        var address = (nint)((NativeCharacter*)player.Address)->CompanionData.CompanionObject;
        if (address == 0) return null;
        var rat = objects.CreateObjectReference(address);
        return rat != null && rat.IsValid() && config.Matches(player.CurrentMinion?.RowId, address,
            rat.Address, rat.BaseId, rat.ObjectKind == ObjectKind.Companion) ? rat : null;
    }

    private void DiagnosticControls()
    {
        var rat = OwnShepherd();
        ReactionControls(rat);
        if (rat == null) ImGui.TextWrapped("Summon Gallant Shepherd on foot outside combat.");
        else if (ImGui.Button("Check Gallant Shepherd")) report = (stretchStatus.Length == 0 ? "" : $"Stretch: {stretchStatus}\n") + (trialStatus.Length == 0 ? "" : $"Last trial: {trialStatus}\n") + Inspect(rat);
        if (report.Length == 0) return;
        if (ImGui.Button("Copy last check")) ImGui.SetClipboardText(report);
        ImGui.TextWrapped(report);
    }

    private string Inspect(IGameObject rat)
    {
        var result = $"Rafi {typeof(Plugin).Assembly.GetName().Version} | Own Gallant Shepherd matched | Penumbra " + CheckPenumbra();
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
                    other.BaseId != Preferences.GallantShepherd || !other.IsValid()) continue;
                var match = lookup.InvokeFunc(other.ObjectIndex);
                if (!own.Valid || !match.Valid) continue;
                if (own.Collection.Id == match.Collection.Id) shared++;
                else distinct++;
            }
            result += $"\nOther Gallant Shepherds compared: {shared} shared, {distinct} different.";
        }
        catch (Exception) { result += "\nCollection check unavailable."; }
        try
        {
            var resources = pi.GetIpcSubscriber<ushort[], Dictionary<string, HashSet<string>>?[]>(
                "Penumbra.GetGameObjectResourcePaths.V5").InvokeFunc(new ushort[] { rat.ObjectIndex });
            var paths = new SortedSet<string>(StringComparer.Ordinal);
            void AddResource(string path)
            {
                if (Report.SafePath(path)) paths.Add(path);
                const string prefix="chara/monster/m8522/obj/body/b0001/texture/";
                if (!path.StartsWith(prefix,StringComparison.Ordinal)) return;
                var file=path[prefix.Length..];
                if (file.Length>96 || !file.Contains("m8522b0001") || !file.EndsWith(".tex",StringComparison.Ordinal)
                    || file.Contains("..") || !System.Linq.Enumerable.All(file,c=>char.IsAsciiLetterOrDigit(c) || c is '_' or '.')) return;
                var asset=TrialPaths.Asset(path);
                paths.Add($"Texture {file} -> {(asset.Length==0 ? "native" : asset)}");
            }
            if (resources.Length == 1 && resources[0] is { } tree)
                foreach (var pair in tree)
                {
                    AddResource(pair.Key);
                    foreach (var path in pair.Value) AddResource(path);
                }
            result += paths.Count == 0 ? "\nNo monster model or skeleton paths found." : "\n" + string.Join("\n", paths);
        }
        catch (Exception) { result += "\nResource check unavailable."; }
        var loaded = Report.Field("Loaded reference skeleton", () =>
            OwnShepherd() is { } current && current.Address == rat.Address && current.IsTargetable
                ? LoadedSkeleton.Describe(current.Address, out _) : "summon Gallant Shepherd and wait for it to appear");
        result += loaded;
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
