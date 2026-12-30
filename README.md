# A Rafi Reborn · Windows trial 0.0.9.0

This experimental build adds an optional 3D Rafi model for your own Tiny Rat. It requires Penumbra. The previous build folded Rafi’s body during animation. This build attaches him only to the root so he holds a standing pose and glides when moving.

1. In Dalamud Settings → Experimental → Custom Plugin Repositories, add and enable `https://raw.githubusercontent.com/zw5dwv5j8t-cell/a-rafi-reborn/testing/repo.json`. Enable **Get plugin testing builds** and save.
2. Open `/xlplugins`, find **A Rafi Reborn** and install the testing build. Unload any development copy first.
3. Enable Penumbra and summon Tiny Rat on foot outside combat. Wait for it to appear.
4. Open `/rafi`, enable Rafi and select **Try 3D Rafi**. Check whether Rafi stays upright and all four paws meet the ground. If nothing changes, note the status under the button. No diagnostic report is needed.
5. Select **Remove 3D trial** to restore Tiny Rat. If needed, dismiss and resummon. If removal stays pending, enable Penumbra and retry removal or restart the game.

The trial requests a temporary collection without forcing an existing assignment. It cancels if it cannot verify a separate collection. Dismissing, mounting, entering combat or unloading the plugin ends the trial. Closing the window leaves it running.

The 3D model has fixed size. The height slider only changes the flat guide. The original texture may appear if the coat path is unknown. Posture, ground contact and isolation are unverified in-game. Custom animations, sounds and Lightless visibility are outside this trial.

## Local checks

With .NET 10 and DALAMUD_HOME set to the API 15 assembly directory, run from this directory:

    dotnet restore ARafiReborn --locked-mode
    dotnet build ARafiReborn -c Release --no-restore
    dotnet run --project Checks -c Release
    python3 Checks/package.py
