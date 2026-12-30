using System;
using Dalamud.Game;
using Lumina.Excel.Sheets;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace ARafiReborn;

public sealed partial class Plugin
{
    private readonly StretchTrigger trigger=new();
    private ushort? stretchEmote;
    private string stretchSource="None";

    private ushort FindStretchEmote()
    {
        foreach (var row in data.GetExcelSheet<Emote>(ClientLanguage.English))
            if (row.TextCommand.RowId!=0 && row.TextCommand.Value.Command.ToString()=="/stretch")
                return checked((ushort)row.RowId);
        return 0;
    }

    private unsafe void ObserveStretch()
    {
        if (trial==Guid.Empty || cleanupPending || !config.Enabled || !config.JoinStretch) return;
        try
        {
            stretchEmote ??= FindStretchEmote();
            if (stretchEmote==0) return;
            var player=objects.LocalPlayer;
            if (player==null || !player.IsValid() || player.Address==0)
            {
                trigger.Observe(0,0,0,false);
                return;
            }
            var current=((NativeCharacter*)player.Address)->EmoteController.EmoteId;
            if (trigger.Observe(player.Address,current,stretchEmote.Value,stretch==null))
                StartStretch("/stretch");
        }
        catch (Exception) { stretchEmote=0; }
    }

    private void StartStretch(string source)
    {
        stretchSource=source;
        renderCalls=otherThreads=0;
        try { stretchStatus=BeginStretch(); }
        catch (Exception ex) { stretch=null; stretchStatus=$"Preparation failed ({ex.GetType().Name})."; }
    }
}
