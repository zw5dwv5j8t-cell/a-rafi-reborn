# A Rafi Reborn · Windows trial 0.0.22.0

This trial replaces the appearance of your own Gallant Shepherd. It keeps the original skeleton and normal movement. While the replacement is active, your own minion’s nameplate reads Rafi locally. Local appearance, walking and running worked in 0.0.18.0. Lightless visibility still needs confirmation.

1. In Dalamud Settings → Experimental → Custom Plugin Repositories, add and enable `https://raw.githubusercontent.com/zw5dwv5j8t-cell/a-rafi-reborn/testing/repo.json`. Enable **Get plugin testing builds** and save.
2. Open `/xlplugins`, find **A Rafi Reborn** and install the testing build. Unload any development copy first.
3. Enable Penumbra and summon Gallant Shepherd on foot outside combat. Wait for it to appear.
4. Open `/rafi`, enable Rafi and select **Show Rafi**. Let Lightless finish syncing. Ask a paired friend to check his coat and posture while standing, walking and stopping. If the model does not apply, open **Diagnostics** and select **Check Gallant Shepherd**, then **Copy last check**.
5. Select **Restore Gallant Shepherd** and confirm the original minion returns for both players. If needed, dismiss and resummon. If removal stays pending, enable Penumbra and retry removal or restart the game.

The trial requests a temporary collection without forcing an existing assignment. It cancels if it cannot verify a separate collection. Dismissing, mounting, entering combat or unloading the plugin ends the trial. Closing the window leaves it running.

The plugin saves its generated model and textures in `ARafiReborn.Generated` inside the configured Penumbra mod folder so Lightless can index them. These files remain available after dismissal for pending transfers. They are reused on subsequent summons. The plugin leaves game files untouched.

## Manual stretch

Optional local stretch test. Open /rafi, choose Show Rafi, wait until he stands still, then select Test stretch. This experimental pose change may flicker or crash the game. Playback now runs just before rendering. Check stretch inspects readiness without starting playback. Copy stretch result includes the last test and render counters even after removal. Use Stop stretch to interrupt. After the test, select Copy stretch result to share the outcome. If stuck, restore Gallant Shepherd and resummon. The button plays once for about nine seconds by writing to the minion’s live pose buffer. It adds no automatic triggers or animation files to Lightless.

## Local checks

With .NET 10 and DALAMUD_HOME set to the API 15 assembly directory, run from this directory:

    dotnet restore ARafiReborn --locked-mode
    dotnet build ARafiReborn -c Release --no-restore
    dotnet run --project Checks -c Release
    python3 Checks/package.py
