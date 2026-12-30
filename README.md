# A Rafi Reborn · Windows trial 0.0.13.0

Rafi’s spotted front paws are back in all three trials. The new Royal Hound trial uses a smaller Rafi and keeps Tiny Rat as the summon. **Motion is unverified in-game. Walking may fail, the model may distort or the game may crash.** Start somewhere quiet where a restart is safe.

1. In Dalamud Settings → Experimental → Custom Plugin Repositories, add and enable `https://raw.githubusercontent.com/zw5dwv5j8t-cell/a-rafi-reborn/testing/repo.json`. Enable **Get plugin testing builds** and save.
2. Open `/xlplugins`, find **A Rafi Reborn** and install the testing build. Unload any development copy first.
3. Enable Penumbra and summon Tiny Rat on foot outside combat. Wait for it to appear.
4. Open `/rafi`, enable Rafi and select **Try Royal Hound motion**. Watch him idle, walk a few steps and stop. **Try animated Rafi** runs the earlier custom animation trial. **Try 3D Rafi** runs the standing version.
5. Select **Remove 3D trial** to restore Tiny Rat. If needed, dismiss and resummon. If removal stays pending, enable Penumbra and retry removal or restart the game.

The trial requests a temporary collection without forcing an existing assignment. It cancels if it cannot verify a separate collection. Dismissing, mounting, entering combat or unloading the plugin ends the trial. Closing the window leaves it running.

The Royal Hound trial references skeleton and animation files in your local game installation through Penumbra. The earlier custom trial builds animation files locally using headers and timing data from your installation. Neither changes game files. Isolation and Lightless visibility remain unverified. The height slider changes only the flat guide.

## Local checks

With .NET 10 and DALAMUD_HOME set to the API 15 assembly directory, run from this directory:

    dotnet restore ARafiReborn --locked-mode
    dotnet build ARafiReborn -c Release --no-restore
    dotnet run --project Checks -c Release
    python3 Checks/package.py
