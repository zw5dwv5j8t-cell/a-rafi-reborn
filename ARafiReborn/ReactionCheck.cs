using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace ARafiReborn;

public sealed partial class Plugin
{
    private nint watchDog;
    private long watchStart, nextSample;
    private readonly StringBuilder reactions = new();
    private string lastReaction = "";

    private void ReactionControls(IGameObject? dog)
    {
        ImGui.TextWrapped("90s reaction check records owner emote IDs and Shepherd timeline IDs locally. Stand still, target Rafi and try /handover, /pet, /poke and /beckon about 10 seconds apart.");
        if (watchDog != 0)
        {
            if (ImGui.Button("Stop reaction check")) EndWatch("Stopped");
        }
        else if (dog != null && ImGui.Button("Start reaction check"))
        {
            reactions.Clear().AppendLine($"Rafi reactions {typeof(Plugin).Assembly.GetName().Version}");
            try { reactions.AppendLine(ShepherdClips.Describe(data.GetFile(ShepherdClips.Path)?.Data)); }
            catch (Exception) { reactions.AppendLine("PAP read failed"); }
            try
            {
                var tree = pi.GetIpcSubscriber<ushort[], Dictionary<string, HashSet<string>>?[]>(
                    "Penumbra.GetGameObjectResourcePaths.V5").InvokeFunc([dog.ObjectIndex]).Single();
                bool listed = tree != null && tree.Any(p => p.Key == ShepherdClips.Path || p.Value.Contains(ShepherdClips.Path));
                reactions.AppendLine("Resident PAP in resource tree: " + (tree == null ? "unknown" : listed.ToString()));
            }
            catch (Exception) { reactions.AppendLine("Resource tree unavailable"); }
            watchDog = dog.Address;
            watchStart = nextSample = Environment.TickCount64;
            lastReaction = "";
        }
        if (watchDog == 0 && reactions.Length > 0 && ImGui.Button("Copy reaction report"))
            ImGui.SetClipboardText(reactions.ToString());
    }

    private void EndWatch(string reason)
    {
        watchDog = 0;
        reactions.AppendLine(reason);
    }

    private unsafe void ObserveReaction()
    {
        long now = Environment.TickCount64;
        if (now < nextSample) return;
        nextSample = now + 50;
        if (now - watchStart >= 90000) { EndWatch("Finished"); return; }
        try
        {
            var dog = OwnShepherd();
            var owner = objects.LocalPlayer;
            if (dog == null || dog.Address != watchDog || owner == null || !owner.IsValid() || owner.Address == 0)
            { EndWatch("Shepherd unavailable"); return; }
            var emote = ((NativeCharacter*)owner.Address)->EmoteController.EmoteId;
            var slots = ((NativeCharacter*)dog.Address)->Timeline.TimelineSequencer.TimelineIds;
            string state = $"emote {emote} slots {string.Join(",",slots.ToArray())}";
            if (state == lastReaction) return;
            lastReaction = state;
            reactions.AppendLine($"{now-watchStart}ms {state}");
            if (reactions.Length >= 8192) EndWatch("Report full");
        }
        catch (Exception) { EndWatch("Timeline unavailable"); }
    }
}
