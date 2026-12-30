# A Rafi Reborn · Windows trial 0.0.16.0

Royal Hound walking works locally. If Lightless friends see a distorted Rafi, try the standing pose. It skips skeleton and animation swaps and glides for everyone. Paired visibility still needs testing.

1. In Dalamud Settings → Experimental → Custom Plugin Repositories, add and enable `https://raw.githubusercontent.com/zw5dwv5j8t-cell/a-rafi-reborn/testing/repo.json`. Enable **Get plugin testing builds** and save.
2. Open `/xlplugins`, find **A Rafi Reborn** and install the testing build. Unload any development copy first.
3. Enable Penumbra and summon Tiny Rat on foot outside combat. Wait for it to appear.
4. Open /rafi, enable Rafi and select **Show standing Rafi**. Let Lightless finish syncing and ask a friend to check his posture. To test walking, select **Restore Tiny Rat**, then **Show Rafi**. Walk a few steps and stop. Under **Diagnostics**, select **Check Rafi motion**, then **Copy last check**.
5. Select **Restore Tiny Rat** and confirm the original minion returns for both players. If needed, dismiss and resummon. If removal stays pending, enable Penumbra and retry removal or restart the game.

The trial requests a temporary collection without forcing an existing assignment. It cancels if it cannot verify a separate collection. Dismissing, mounting, entering combat or unloading the plugin ends the trial. Closing the window leaves it running.

Animated Rafi uses the Royal Hound skeleton and animations from the local game installation. The plugin saves its generated model and textures in `ARafiReborn.Generated` inside the configured Penumbra mod folder so Lightless can index them. These files remain available after dismissal for pending transfers. They are reused on subsequent summons. The plugin leaves game files untouched.

## Local checks

With .NET 10 and DALAMUD_HOME set to the API 15 assembly directory, run from this directory:

    dotnet restore ARafiReborn --locked-mode
    dotnet build ARafiReborn -c Release --no-restore
    dotnet run --project Checks -c Release
    python3 Checks/package.py
