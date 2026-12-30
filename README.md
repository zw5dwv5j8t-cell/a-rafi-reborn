# A Rafi Reborn · Windows trial 0.0.6.0

This local Dalamud API 15 test keeps the original Tiny Rat visible. Rafi's name and optional flat size guide are visible only on this computer. The guide uses the v7 expression. It faces one direction, can overlap scenery and is most useful on level ground with the camera near shoulder height.

1. In Dalamud Settings → Experimental → Custom Plugin Repositories, add and enable `https://raw.githubusercontent.com/zw5dwv5j8t-cell/a-rafi-reborn/testing/repo.json`. Enable **Get plugin testing builds** and save.
2. Open `/xlplugins`, find **A Rafi Reborn** and install the testing build. Unload any development copy first.
3. On foot outside combat, summon Tiny Rat with minion nameplates visible. Open `/rafi`. Your minion should say **Rafi**. If another player's Tiny Rat is nearby, theirs should keep its usual name.
4. Tick **Show size beside Tiny Rat while open**. Try changing shoulder height, then reset to return to 58 cm. Reset also switches off the guide. Closing the window hides it.
5. With Penumbra enabled, click **Check Tiny Rat**, then **Copy last check**. Paste the result back in chat. Ideally repeat with another Tiny Rat nearby. Zero other rats compared is inconclusive. The check reads collection relationships, game model paths, version 6 model and bone bounds, ordered bone names and material names. The Base skeleton section attempts to read parent indices and local resting transforms from the original game file. Copy the full report even if extraction fails. If model data is missing, the check may show candidate bone names. These are unverified. It changes no mods and sends nothing automatically.
6. Dismiss, switch minions, mount and change zones. Watch for the name or guide transferring to another minion. Disable Rafi and check that Tiny Rat returns. If anything goes wrong, disable the plugin and dismiss and resummon. Uninstall it and remove the custom repository to end the trial.

No native model replacement, animation, sounds or Lightless sharing yet. This build has passed local checks and still needs its first game test.
## Local checks

With .NET 10 and DALAMUD_HOME set to the API 15 assembly directory, run from this directory:

    dotnet restore ARafiReborn --locked-mode
    dotnet build ARafiReborn -c Release --no-restore
    dotnet run --project Checks -c Release
    python3 Checks/package.py
