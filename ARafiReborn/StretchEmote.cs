using System;
using Dalamud.Game;
using Lumina.Excel.Sheets;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace ARafiReborn;

public sealed partial class Plugin
{
    private readonly IdleSitGate idleSit=new();
    private long nextIdleSample;
    private bool SittingIdle => stretch!=null && stretchSource=="Idle";
    private readonly StretchTrigger trigger=new();
    private ushort? stretchEmote, petEmote;
    private readonly StretchTrigger petTrigger=new();
    private Reaction reaction;
    private string stretchSource="None";

    private ushort FindEmote(string command)
    {
        foreach (var row in data.GetExcelSheet<Emote>(ClientLanguage.English))
        {
            if (row.TextCommand.RowId==0) continue;
            var text=row.TextCommand.Value;
            if (PetRules.MatchesCommand(command,text.Command.ToString(),text.Alias.ToString()))
                return checked((ushort)row.RowId);
        }
        return 0;
    }

    private unsafe void ObserveStretch()
    {
        if (trial==Guid.Empty || cleanupPending || !config.Enabled) { CancelIdle(); return; }
        try
        {
            stretchEmote ??= FindEmote("/stretch");
            petEmote ??= FindEmote("/pet");
            var player=objects.LocalPlayer;
            if (player==null || !player.IsValid() || player.Address==0)
            {
                CancelIdle();
                trigger.Observe(0,0,0,false);
                petTrigger.Observe(0,0,0,false);
                return;
            }
            var current=((NativeCharacter*)player.Address)->EmoteController.EmoteId;
            if (trigger.Observe(player.Address,current,stretchEmote.Value,config.JoinStretch && (stretch==null || SittingIdle)))
                StartStretch("/stretch");
            if (petTrigger.Observe(player.Address,current,petEmote.Value,(stretch==null || SittingIdle)) &&
                PetRules.Targeted(trialCompanion,player.TargetObject?.Address ?? 0))
                StartStretch("/pet",PetRules.Pick(Random.Shared.Next(4)));

            if (!config.IdleSit || watchDog!=0 || current!=0 || !player.IsTargetable)
            {
                CancelIdle();
                return;
            }
            if (SittingIdle)
            {
                if (!idleSit.OwnerStill(player.Address,player.Position)) CancelIdle();
                return;
            }
            if (stretch!=null) { idleSit.Reset(); return; }
            long now=Environment.TickCount64;
            if (now<nextIdleSample) return;
            nextIdleSample=now+200;
            var dog=OwnShepherd();
            if (dog==null || !dog.IsTargetable || dog.Address!=trialCompanion)
            {
                idleSit.Reset();
                return;
            }
            if (idleSit.TrySit(now,player.Address,player.Position,dog.Address,dog.Position,
                static () => Random.Shared.Next(5)<3))
                StartStretch("Idle",IdleSitGate.Pick(Random.Shared.Next(4)));
        }
        catch (Exception) { CancelIdle(); stretchStatus="Emote detection unavailable."; }
    }

    private void CancelIdle()
    {
        idleSit.Reset();
        if (SittingIdle) EndStretch("Idle sit interrupted.");
    }

    private void StartStretch(string source, Reaction selected=Reaction.Stretch)
    {
        if (SittingIdle) EndStretch("Joining emote.");
        reaction=selected;
        stretchSource=source;
        renderCalls=otherThreads=0;
        try { stretchStatus=BeginStretch(); }
        catch (Exception ex) { stretch=null; stretchStatus=$"Preparation failed ({ex.GetType().Name})."; }
    }
}
