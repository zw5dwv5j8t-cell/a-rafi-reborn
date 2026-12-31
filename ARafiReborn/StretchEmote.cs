using System;
using PoseType = FFXIVClientStructs.FFXIV.Client.Game.Control.EmoteController.PoseType;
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
    private ushort? stretchEmote, petEmote, sitEmote, groundSitEmote;
    private readonly StretchTrigger sitTrigger=new();
    private nint sitOwner;
    private System.Numerics.Vector3 sitOrigin;
    private bool JoiningSit => stretch!=null && stretchSource=="/sit";

    private SharedSit? shared, pendingSit;
    private SettleWait? settling;
    private bool manualRetried;

    private void CancelWait()
    {
        if (settling!=null) stretchStatus="Stopped waiting for Rafi.";
        settling=null;
        pendingSit=null;
    }
    private long lastSeat, firstSit;
    private bool sawPose;
    private bool previewNextSit;
    private string sitReport="No shared sit detected.", lastSitError="None";
    private ushort observedEmote;
    private PoseType observedPose;

    private ushort FindSit()
    {
        var id=FindEmote("/sit");
        return id!=0 ? id : FindEmote("/lounge");
    }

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
        if (trial==Guid.Empty || cleanupPending || !config.Enabled) { CancelWait(); CancelIdle(); return; }
        try
        {
            stretchEmote ??= FindEmote("/stretch");
            petEmote ??= FindEmote("/pet");
            sitEmote ??= FindSit();
            groundSitEmote ??= FindEmote("/groundsit");
            var player=objects.LocalPlayer;
            if (player==null || !player.IsValid() || player.Address==0)
            {
                CancelIdle();
                CancelWait();
                trigger.Observe(0,0,0,false);
                petTrigger.Observe(0,0,0,false);
                sitTrigger.Observe(0,0,0,false);
                if (JoiningSit) EndStretch("Owner unavailable.");
                return;
            }
            ref var controller=ref ((NativeCharacter*)player.Address)->EmoteController;
            var current=observedEmote=controller.EmoteId;
            observedPose=controller.CurrentPoseType;
            bool seated=observedPose is PoseType.Sit or PoseType.GroundSit;
            long tick=Environment.TickCount64;
            bool sitting=StretchTrigger.IsSit(current,sitEmote.Value,groundSitEmote.Value);
            if (JoiningSit && (!config.JoinSit || player.Address!=sitOwner || !player.IsTargetable ||
                !(System.Numerics.Vector3.DistanceSquared(player.Position,sitOrigin)<0.0025f) ||
                (current!=0 && !sitting && (current==stretchEmote || current==petEmote))))
                EndStretch("Shared sit interrupted.");
            if (JoiningSit && shared!=null)
            {
                sawPose |= seated;
                if (seated || (!sawPose && tick-stretchStart<2000)) lastSeat=tick;
                if (tick-lastSeat>300 && !shared.Leaving)
                {
                    shared.Release((tick-stretchStart)/1000d);
                    sitReport+=sawPose ? " Owner stood up." : " No seated pose confirmed.";
                }
            }
            if (sitTrigger.ObserveSit(player.Address,sitting || seated,
                config.JoinSit && pendingSit==null && player.IsTargetable && (stretch==null || SittingIdle)))
            {
                sitOwner=player.Address;
                sitOrigin=player.Position;
                firstSit=lastSeat=tick;
                sawPose=seated;
                StartStretch("/sit",Reaction.Rest);
                if (stretch!=null)
                {
                    shared=new SharedSit(previewNextSit || Random.Shared.Next(4)==0,previewNextSit);
                    previewNextSit=false;
                    sitReport=$"Started via {current}, pose {observedPose}, rest selected {shared.WillRest}.";
                }
                else lastSitError=sitReport=stretchStatus;
            }
            if (trigger.Observe(player.Address,current,stretchEmote.Value,config.JoinStretch && (stretch==null || SittingIdle)))
                StartStretch("/stretch");
            if (petTrigger.Observe(player.Address,current,petEmote.Value,(stretch==null || SittingIdle)) &&
                PetRules.Targeted(trialCompanion,player.TargetObject?.Address ?? 0))
                StartStretch("/pet",PetRules.Pick(Random.Shared.Next(4)));

            if (settling!=null)
            {
                if (pendingSit!=null && seated)
                {
                    sawPose=true;
                    lastSeat=tick;
                }
                var dogNow=OwnShepherd();
                if (settling.Expired(tick) || player.Address!=sitOwner || !player.IsTargetable ||
                    !(System.Numerics.Vector3.DistanceSquared(player.Position,sitOrigin)<.0025f) ||
                    dogNow==null || !dogNow.IsTargetable || dogNow.Address!=trialCompanion ||
                    (pendingSit==null ? current!=0 && !sitting :
                        !config.JoinSit || (!seated && (sawPose ? tick-lastSeat>300 : tick-firstSit>2000))))
                    CancelWait();
                else if ((pendingSit==null || seated) && settling.Ready(tick,dogNow.Position))
                {
                    var resume=pendingSit;
                    StartStretch(stretchSource,reaction);
                    manualRetried=true;
                    if (stretch!=null)
                    {
                        resume?.Rejoin((tick-firstSit)/1000d);
                        shared=resume;
                        lastSeat=tick;
                        sitReport="Restarted after Rafi settled.";
                    }
                    else lastSitError=stretchStatus;
                }
                idleSit.Reset();
                return;
            }

            if (!config.IdleSit || seated || watchDog!=0 || current!=0 || !player.IsTargetable)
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
        catch (Exception ex)
        {
            CancelWait();
            CancelIdle();
            if (JoiningSit) EndStretch("Owner unavailable.");
            lastSitError=stretchStatus=$"Emote detection unavailable ({ex.GetType().Name}).";
        }
    }

    private void CancelIdle()
    {
        idleSit.Reset();
        if (SittingIdle) EndStretch("Idle sit interrupted.");
    }

    private void StartStretch(string source, Reaction selected=Reaction.Stretch)
    {
        CancelWait();
        manualRetried=false;
        if (SittingIdle) EndStretch("Joining emote.");
        shared=null;
        reaction=selected;
        stretchSource=source;
        renderCalls=otherThreads=0;
        try { stretchStatus=BeginStretch(); }
        catch (Exception ex) { stretch=null; stretchStatus=$"Preparation failed ({ex.GetType().Name})."; }
    }
}
