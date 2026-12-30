using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace ARafiReborn;

public sealed partial class Plugin
{
    private readonly IDataManager data;
    private readonly ICondition conditions;
    private readonly IGameGui gui;
    private readonly ISharedImmediateTexture portrait;
    private bool preview;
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

    private void PreviewControls()
    {
        ImGui.Checkbox("Show size beside Tiny Rat while open", ref preview);
        var rat = OwnRat();
        if (preview && rat != null && rat.IsTargetable)
        {
            var pos = rat.Position;
            if (gui.WorldToScreen(pos, out Vector2 feet) &&
                gui.WorldToScreen(pos + Vector3.UnitY * (config.HeightCm / 100f), out Vector2 shoulder))
            {
                var pixels = (feet.Y - shoulder.Y) / 0.58f;
                if (pixels is > 4 and < 900 && portrait.GetWrapOrDefault() is { } texture)
                {
                    var top = feet + new Vector2(.08f, -.92f) * pixels;
                    ImGui.GetBackgroundDrawList().AddImage(texture.Handle, top, top + new Vector2(1.4f, 1) * pixels);
                }
            }
        }
        if (rat == null) ImGui.TextWrapped("Enable Rafi and summon Tiny Rat on foot outside combat.");
        if (ImGui.Button("Check Tiny Rat"))
            report = rat == null ? "Own Tiny Rat unavailable." : Inspect(rat);
        if (report.Length == 0) return;
        ImGui.TextWrapped(report);
        if (ImGui.Button("Copy last check")) ImGui.SetClipboardText(report);
    }

    private string Inspect(IGameObject rat)
    {
        var result = "Rafi 0.0.4.0 | Own Tiny Rat matched | Penumbra " + CheckPenumbra();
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
        var model = ReadBaseModel(out var status);
        result += "\nBase model: " + status;
        if (model != null)
        {
            result += Report.Field("XYZ bounds", () => Report.Bounds(model.ModelBoundingBoxes.Min, model.ModelBoundingBoxes.Max));
            result += Report.Field("Bones", () => Report.Names(model.Strings, model.BoneNameOffsets));
            result += Report.Field("Materials", () => Report.Names(model.Strings, model.MaterialNameOffsets));
        }
        if (model == null || model.BoneNameOffsets is not { Length: > 0 } || model.ModelBoundingBoxes.Min == null)
            result += Report.Field("Raw model hints", () => Report.Hints(data.GetFile(Report.ModelPath)?.Data));
        return result;
    }

    private Lumina.Data.Files.MdlFile? ReadBaseModel(out string status)
    {
        try
        {
            var model = data.GetFile<Lumina.Data.Files.MdlFile>(Report.ModelPath);
            status = model == null ? "missing" : "loaded";
            return model;
        }
        catch (Exception ex)
        {
            status = "read failed (" + ex.GetType().Name + ")";
            return null;
        }
    }
}
