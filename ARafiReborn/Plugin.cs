using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.Command;
using Dalamud.Game.Gui.NamePlate;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace ARafiReborn;

[Serializable]
public sealed class Configuration : Preferences, IPluginConfiguration
{
    public int Version { get; set; } = 1;
}

public sealed partial class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IObjectTable objects;
    private readonly INamePlateGui plates;
    private readonly Configuration config;
    private readonly bool registered;
    private bool open;
    private string penumbra = "Checking...";
    private long nextCheck;

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IObjectTable objects, INamePlateGui plates, ITextureProvider textures, IGameGui gui, ICondition conditions, IDataManager data)
    {
        this.pi = pi;
        this.commands = commands;
        this.objects = objects;
        this.plates = plates;
        this.gui = gui;
        this.conditions = conditions;
        this.data = data;
        portrait = textures.GetFromManifestResource(typeof(Plugin).Assembly, "ARafiReborn.Assets.Rafi.png");
        config = pi.GetPluginConfig() as Configuration ?? new();
        registered = commands.AddHandler("/rafi", new CommandInfo((_, _) => Open()) { HelpMessage = "Open A Rafi Reborn settings." });
        pi.UiBuilder.OpenConfigUi += Open;
        pi.UiBuilder.OpenMainUi += Open;
        pi.UiBuilder.Draw += Draw;
        plates.OnNamePlateUpdate += UpdatePlates;
        if (config.Enabled) plates.RequestRedraw();
    }

    private void Open()
    {
        open = true;
        nextCheck = 0;
    }

    private unsafe void UpdatePlates(INamePlateUpdateContext context, IReadOnlyList<INamePlateUpdateHandler> handlers)
    {
        if (!config.Enabled) return;
        var player = objects.LocalPlayer;
        if (player == null || !player.IsValid() || player.Address == 0) return;
        var summoned = player.CurrentMinion?.RowId;
        if (summoned != Preferences.TinyRat) return;
        // CurrentMinion can persist while mounted. Only match the spawned object in this callback.
        var companion = (nint)((NativeCharacter*)player.Address)->CompanionData.CompanionObject;
        if (companion == 0) return;
        foreach (var handler in handlers)
        {
            var obj = handler.GameObject;
            if (obj != null && obj.Address == companion && obj.IsValid() &&
                config.Matches(summoned, companion, obj.Address, obj.BaseId, obj.ObjectKind == ObjectKind.Companion))
                handler.Name = "Rafi";
        }
    }

    private string CheckPenumbra()
    {
        try
        {
            return pi.GetIpcSubscriber<bool>("Penumbra.GetEnabledState").InvokeFunc() ? "Enabled" : "Disabled";
        }
        catch (Exception) { return "Unavailable"; }
    }

    private void Draw()
    {
        MonitorTrial();
        if (!open) return;
        ImGui.SetNextWindowSize(new(490, 460), ImGuiCond.FirstUseEver);
        var visible = ImGui.Begin("A Rafi Reborn###ARafiReborn", ref open);
        try
        {
            if (!visible) return;
            if (Environment.TickCount64 >= nextCheck)
            {
                nextCheck = Environment.TickCount64 + 3000;
                penumbra = CheckPenumbra();
            }
            ImGui.TextUnformatted("Nameplate preview");
            ImGui.TextWrapped("Only your own Tiny Rat is renamed. The size guide is a flat local preview and can appear over scenery.");
            ImGui.Separator();
            var enabled = config.Enabled;
            var height = config.HeightCm;
            if (ImGui.Checkbox("Enable Rafi and rename Tiny Rat", ref enabled))
            {
                if (!enabled) StopTrial("Trial removed.");
                config.Enabled = enabled;
                Save(true);
            }
            if (ImGui.SliderInt("Height (cm)", ref height, 29, 116))
                config.HeightCm = height;
            if (ImGui.IsItemDeactivatedAfterEdit()) Save(false);
            if (ImGui.Button("Reset to defaults"))
            {
                StopTrial("Trial removed.");
                config.Reset();
                preview = false;
                report = "";
                Save(true);
            }
            ImGui.Separator();
            ImGui.TextUnformatted("Penumbra: " + penumbra);
            TrialControls();
            PreviewControls();
        }
        finally { ImGui.End(); }
    }

    private void Save(bool redraw)
    {
        pi.SavePluginConfig(config);
        if (redraw) plates.RequestRedraw();
    }

    public void Dispose()
    {
        StopTrial("Trial removed.");
        plates.OnNamePlateUpdate -= UpdatePlates;
        pi.UiBuilder.Draw -= Draw;
        pi.UiBuilder.OpenMainUi -= Open;
        pi.UiBuilder.OpenConfigUi -= Open;
        if (registered) commands.RemoveHandler("/rafi");
        if (config.Enabled) plates.RequestRedraw();
    }
}
