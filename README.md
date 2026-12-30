# A Rafi Reborn · Windows trial 0.0.14.0

This testing build addresses the distorted minion seen by Lightless pairs. Royal Hound walking worked locally in the previous build. Paired visibility still needs in-game confirmation. The settings now use a single model and keep technical checks under **Diagnostics**.

1. In Dalamud Settings → Experimental → Custom Plugin Repositories, add and enable `https://raw.githubusercontent.com/zw5dwv5j8t-cell/a-rafi-reborn/testing/repo.json`. Enable **Get plugin testing builds** and save.
2. Open `/xlplugins`, find **A Rafi Reborn** and install the testing build. Unload any development copy first.
3. Enable Penumbra and summon Tiny Rat on foot outside combat. Wait for it to appear.
4. Open `/rafi`, enable Rafi and select **Show Rafi**. Let Lightless finish syncing. Ask a paired friend to check his shape, coat and movement while you stand still and walk a few steps.
5. Select **Restore Tiny Rat** and confirm the original minion returns for both players. If needed, dismiss and resummon. If removal stays pending, enable Penumbra and retry removal or restart the game.

The trial requests a temporary collection without forcing an existing assignment. It cancels if it cannot verify a separate collection. Dismissing, mounting, entering combat or unloading the plugin ends the trial. Closing the window leaves it running.

Rafi uses the Royal Hound skeleton and animations from the local game installation. The plugin saves its generated model and textures in `ARafiReborn.Generated` inside the configured Penumbra mod folder so Lightless can index them. These files remain available after dismissal for pending transfers. They are reused on subsequent summons. The plugin leaves game files untouched.

## Local checks

With .NET 10 and DALAMUD_HOME set to the API 15 assembly directory, run from this directory:

    dotnet restore ARafiReborn --locked-mode
    dotnet build ARafiReborn -c Release --no-restore
    dotnet run --project Checks -c Release
    python3 Checks/package.py
