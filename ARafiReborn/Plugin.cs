using Dalamud.Game.Gui.NamePlate;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System;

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
    private readonly IFramework framework;
    private readonly Configuration config;
    private readonly bool registered;
    private bool open;
    private string penumbra = "Checking...";
    private long nextCheck;

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IObjectTable objects, ICondition conditions, IDataManager data, INamePlateGui plates, IFramework framework, ISigScanner scanner, IGameInteropProvider interop)
    {
        this.pi = pi;
        this.commands = commands;
        this.objects = objects;
        this.plates = plates;
        this.framework = framework;
        this.scanner = scanner;
        this.interop = interop;
        this.conditions = conditions;
        this.data = data;
        config = pi.GetPluginConfig() as Configuration ?? new();
        registered = commands.AddHandler("/rafi", new CommandInfo((_, _) => Open()) { HelpMessage = "Open A Rafi Reborn settings." });
        pi.UiBuilder.OpenConfigUi += Open;
        pi.UiBuilder.OpenMainUi += Open;
        pi.UiBuilder.Draw += Draw;
        plates.OnNamePlateUpdate += UpdatePlates;
        framework.Update += OnFrame;
    }

    private void OnFrame(IFramework _)
    {
        if (watchDog != 0) ObserveReaction();
        ObserveStretch();
        PrepareRenderFrame();
        UpdateObedience();
    }

    private void UpdatePlates(INamePlateUpdateContext context, IReadOnlyList<INamePlateUpdateHandler> handlers)
    {
        if (trial == Guid.Empty || cleanupPending) return;
        var dog = OwnShepherd();
        if (dog == null) return;
        foreach (var handler in handlers)
        {
            var obj = handler.GameObject;
            if (obj != null && Preferences.ShowName(trial != Guid.Empty, cleanupPending, trialCompanion, dog.Address, obj.Address) &&
                obj.IsValid() &&
                obj.ObjectIndex == dog.ObjectIndex && obj.BaseId == Preferences.GallantShepherd)
                handler.Name = "Rafi";
        }
    }

    private void Open()
    {
        open = true;
        nextCheck = 0;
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
        AutoShow();
        if (!open) return;
        ImGui.SetNextWindowSize(new(430, 280), ImGuiCond.FirstUseEver);
        var visible = ImGui.Begin("A Rafi Reborn###ARafiReborn", ref open);
        try
        {
            if (!visible) return;
            if (Environment.TickCount64 >= nextCheck)
            {
                nextCheck = Environment.TickCount64 + 3000;
                penumbra = CheckPenumbra();
            }
            var enabled = config.Enabled;
            if (ImGui.Checkbox("Automatically show Rafi for Gallant Shepherd", ref enabled))
            {
                if (!enabled) StopTrial("Rafi removed.");
                summonGate.Reset();
                config.Enabled = enabled;
                pi.SavePluginConfig(config);
            }
            ImGui.TextUnformatted("Penumbra: " + penumbra);
            var join=config.JoinStretch;
            if (ImGui.Checkbox("Join /stretch",ref join))
            {
                config.JoinStretch=join;
                trigger.Observe(0,0,0,false);
                stretchEmote=null;
                pi.SavePluginConfig(config);
            }
            if (join && stretchEmote==0) ImGui.TextWrapped("Emote lookup unavailable. Toggle Join /stretch to retry.");
            var joinSit=config.JoinSit;
            if (ImGui.Checkbox("Join /sit",ref joinSit))
            {
                config.JoinSit=joinSit;
                previewNextSit=false;
                sitTrigger.Observe(0,0,0,false);
                sitEmote=groundSitEmote=null;
                pi.SavePluginConfig(config);
            }
            if (joinSit && (sitEmote==0 || groundSitEmote==0)) ImGui.TextWrapped("One or more sit commands unavailable. Toggle Join /sit to retry.");
            ObedienceControls();
            var idle=config.IdleSit;
            if (ImGui.Checkbox("Sit occasionally while idle",ref idle))
            {
                config.IdleSit=idle;
                pi.SavePluginConfig(config);
            }
            TrialControls();
            StretchReportControls();
            ImGui.Separator();
            if (ImGui.Button("Reset to defaults"))
            {
                summonGate.Reset();
                config.Reset();
                report = "";
                pi.SavePluginConfig(config);
            }
            if (ImGui.CollapsingHeader("Diagnostics")) DiagnosticControls();
        }
        finally { ImGui.End(); }
    }

    public void Dispose()
    {
        framework.Update -= OnFrame;
        renderGate.Cancel();
        renderHook?.Dispose();
        plates.OnNamePlateUpdate -= UpdatePlates;
        StopTrial("Rafi removed.");
        pi.UiBuilder.Draw -= Draw;
        pi.UiBuilder.OpenMainUi -= Open;
        pi.UiBuilder.OpenConfigUi -= Open;
        if (registered) commands.RemoveHandler("/rafi");
    }
}
