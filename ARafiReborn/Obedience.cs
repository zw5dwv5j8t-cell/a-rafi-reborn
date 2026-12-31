using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using PoseType = FFXIVClientStructs.FFXIV.Client.Game.Control.EmoteController.PoseType;

namespace ARafiReborn;

public sealed partial class Plugin
{
    private readonly SitOverride obedience=new();
    private string movementResult="No change requested.", movementSample="Inactive.";
    private nint movementOwner;
    private ulong movementId;

    private unsafe void UpdateObedience(bool stopping=false)
    {
        bool requested=!stopping && config.Enabled && config.ObedientSit && config.JoinSit &&
            trial!=Guid.Empty && !cleanupPending && observedPose is (PoseType.Sit or PoseType.GroundSit) &&
            ((JoiningSit && shared is { Leaving:false }) || pendingSit!=null);
        if (!requested && !obedience.Applied)
        {
            obedience.Step(false,false,false,false);
            return;
        }
        try
        {
            var player=objects.LocalPlayer;
            var dog=OwnShepherd(restoring:obedience.Applied);
            bool same=player!=null && dog!=null && dog.Address==trialCompanion &&
                (obedience.Applied ? player.Address==movementOwner && dog.GameObjectId==movementId :
                    player.Address==sitOwner && player.IsTargetable && dog.IsTargetable);
            var native=same ? (Companion*)dog!.Address : null;
            bool matched=same;
            same=same && native->CompanionType==CompanionType.Companion &&
                (nint)native->Owner==player!.Address && native->SpawnState==CompanionSpawnState.Active;
            if (same && requested && (!player!.IsTargetable || !dog!.IsTargetable ||
                player.Address!=sitOwner || conditions[ConditionFlag.Mounted] || conditions[ConditionFlag.InCombat])) requested=false;
            var before=same ? native->Behavior : CompanionMove.None;
            var change=obedience.Step(requested,same,before==CompanionMove.Independent,before==CompanionMove.Obedient);
            switch (change)
            {
                case SitChange.Apply:
                    movementOwner=player!.Address;
                    movementId=dog!.GameObjectId;
                    native->Behavior=CompanionMove.Obedient;
                    movementResult="Changed Independent to Obedient.";
                    break;
                case SitChange.Restore:
                    native->Behavior=CompanionMove.Independent;
                    movementResult="Restored Independent.";
                    break;
                case SitChange.Lost:
                    movementResult=same ? "Game changed behaviour. No further writes this sit." :
                        "Lost companion identity. No restore attempted.";
                    break;
            }
            if (change!=SitChange.None || Environment.TickCount64>=nextMovementSample)
            {
                nextMovementSample=Environment.TickCount64+250;
                movementSample=same ? $"{native->Behavior}, {native->BehaviorState}, cooldown {native->MoveCooldown:F2}" :
                    matched ? $"Guard blocked: {native->CompanionType}, {native->SpawnState}, owner matches {(nint)native->Owner==player!.Address}." :
                    "Active companion or owner not confirmed.";
            }
        }
        catch (Exception ex) { movementResult=$"Movement check failed ({ex.GetType().Name})."; }
    }

    private long nextMovementSample;
    private void ObedienceControls()
    {
        var enabled=config.ObedientSit;
        if (ImGui.Checkbox("Experimental: Obedient while seated",ref enabled))
        {
            config.ObedientSit=enabled;
            pi.SavePluginConfig(config);
        }
        if (enabled) ImGui.TextWrapped($"Requires Join /sit. Last movement sample: {movementSample}");
        if (ImGui.Button("Copy movement result"))
            ImGui.SetClipboardText($"Rafi movement {typeof(Plugin).Assembly.GetName().Version} | enabled {enabled} | join {config.JoinSit} | pose {observedPose} | applied {obedience.Applied} | waiting {pendingSit!=null}\nLast sample: {movementSample}\n{movementResult}");
    }
}
