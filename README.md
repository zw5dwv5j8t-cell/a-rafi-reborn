# A Rafi Reborn · Windows trial 0.0.12.0

This update supports the older Havok format reported for Tiny Rat. The optional animation trial includes walking, idle wagging and stretching. It requires Penumbra. **The animated trial is unverified in-game and may distort the model or crash the game.** Start somewhere quiet where a restart is safe.

1. In Dalamud Settings → Experimental → Custom Plugin Repositories, add and enable `https://raw.githubusercontent.com/zw5dwv5j8t-cell/a-rafi-reborn/testing/repo.json`. Enable **Get plugin testing builds** and save.
2. Open `/xlplugins`, find **A Rafi Reborn** and install the testing build. Unload any development copy first.
3. Enable Penumbra and summon Tiny Rat on foot outside combat. Wait for it to appear.
4. Open `/rafi`, enable Rafi and select **Try animated Rafi**. Walk a few steps and stop. Check his paws and posture. If the trial refuses to start, select **Copy animation check** if available. **Try 3D Rafi** runs the previous standing version.
5. Select **Remove 3D trial** to restore Tiny Rat. If needed, dismiss and resummon. If removal stays pending, enable Penumbra and retry removal or restart the game.

The trial requests a temporary collection without forcing an existing assignment. It cancels if it cannot verify a separate collection. Dismissing, mounting, entering combat or unloading the plugin ends the trial. Closing the window leaves it running.

The plugin builds the animation files locally using headers and timing data from your installation. It leaves the game installation untouched. Clip timing, isolation and Lightless visibility remain unverified. The model has a fixed size. The height slider changes only the flat guide.

## Local checks

With .NET 10 and DALAMUD_HOME set to the API 15 assembly directory, run from this directory:

    dotnet restore ARafiReborn --locked-mode
    dotnet build ARafiReborn -c Release --no-restore
    dotnet run --project Checks -c Release
    python3 Checks/package.py
