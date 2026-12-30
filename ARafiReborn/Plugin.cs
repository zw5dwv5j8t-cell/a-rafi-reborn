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
    private readonly Configuration config;
    private readonly bool registered;
    private bool open;
    private string penumbra = "Checking...";
    private long nextCheck;

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IObjectTable objects, ICondition conditions, IDataManager data)
    {
        this.pi = pi;
        this.commands = commands;
        this.objects = objects;
        this.conditions = conditions;
        this.data = data;
        config = pi.GetPluginConfig() as Configuration ?? new();
        registered = commands.AddHandler("/rafi", new CommandInfo((_, _) => Open()) { HelpMessage = "Open A Rafi Reborn settings." });
        pi.UiBuilder.OpenConfigUi += Open;
        pi.UiBuilder.OpenMainUi += Open;
        pi.UiBuilder.Draw += Draw;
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
        if (stretch != null) UpdateStretch();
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
            if (ImGui.Checkbox("Enable Rafi for Gallant Shepherd", ref enabled))
            {
                if (!enabled) StopTrial("Rafi removed.");
                config.Enabled = enabled;
                pi.SavePluginConfig(config);
            }
            ImGui.TextUnformatted("Penumbra: " + penumbra);
            TrialControls();
            ImGui.Separator();
            if (ImGui.Button("Reset to defaults"))
            {
                StopTrial("Rafi removed.");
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
        StopTrial("Rafi removed.");
        pi.UiBuilder.Draw -= Draw;
        pi.UiBuilder.OpenMainUi -= Open;
        pi.UiBuilder.OpenConfigUi -= Open;
        if (registered) commands.RemoveHandler("/rafi");
    }
}
