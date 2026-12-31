# A Rafi Reborn · Windows trial 0.0.38.0

This trial replaces the appearance of your own Gallant Shepherd. It keeps the original skeleton and normal movement by default. While the replacement is active, your own minion’s nameplate reads Rafi locally. Local appearance, walking and running worked in 0.0.18.0. A paired Lightless player confirmed the appearance in an earlier build.

1. In Dalamud Settings → Experimental → Custom Plugin Repositories, add and enable `https://raw.githubusercontent.com/zw5dwv5j8t-cell/a-rafi-reborn/testing/repo.json`. Enable **Get plugin testing builds** and save.
2. Open `/xlplugins`, find **A Rafi Reborn** and install the testing build. Unload any development copy first.
3. Enable Penumbra and summon Gallant Shepherd on foot outside combat. Wait for it to appear.
4. Rafi appears automatically by default. If previously disabled, enable **Automatically show Rafi for Gallant Shepherd** in `/rafi`. Let Lightless finish syncing. Ask a paired friend to check his coat and posture while standing, walking and stopping. If the model does not apply, open **Diagnostics** and select **Check Gallant Shepherd**, then **Copy last check**.
5. To disable Rafi, clear that checkbox and confirm the original minion returns for both players. If needed, dismiss and resummon. If removal stays pending, enable Penumbra and retry removal or restart the game.

The trial requests a temporary collection without forcing an existing assignment. It cancels if it cannot verify a separate collection. Dismissing, mounting, entering combat or unloading removes the temporary collection. With automatic display enabled, the plugin reapplies Rafi when the Shepherd is available again. Closing the window leaves it running.

The plugin saves its generated model and textures in `ARafiReborn.Generated` inside the configured Penumbra mod folder so Lightless can index them. These files remain available after dismissal for pending transfers. They are reused on subsequent summons. The plugin leaves game files untouched.

## Sitting together

With **Join /sit** enabled in `/rafi` (default), use `/sit`, `/lounge` or `/groundsit` while Rafi is still. He stays seated with you without targeting and has one 25% chance to lie down after 30 seconds. He gets up when you stand. Moving interrupts the sit. This local reaction works independently of automatic idle sitting.

Choose **Test next shared sit** while standing, then use `/sit` or `/groundsit`. Rafi starts lying down after six seconds for this test. If he misses the emote or stops early, use **Copy sit result** before another test.

**Experimental: Obedient while seated** is off by default. Enable it with **Join /sit** in `/rafi`, then use `/sit` or `/groundsit`. During a confirmed shared sit the plugin tries changing your active Shepherd from Independent to Obedient locally. It leaves movement and collision to the game. Use **Copy movement result** while seated and again after standing. The plugin restores Independent only if it still recognizes the same companion and its change is intact. If following looks wrong, turn the option off and dismiss and resummon the Shepherd. Wandering prevention is unverified in game.

If Rafi wanders during a shared sit, he sits again after 1.5 seconds of stillness. He can rejoin as often as needed while you remain seated, keeping the original rest decision and timing. Manual sit, lie down and sit-to-rest previews can retry once within 15 seconds. Select **Cancel retry** in `/rafi` to stop waiting.

## Test sitting

Use **Test lie down** in `/rafi` while stationary for a 12-second local preview. Rafi rests his chin on the ground before rising. Use **Test sit to rest** for the full 18-second sequence from standing through sitting and resting to standing again.

While Rafi is standing still, open `/rafi` and select **Test sit**. He sits down, rests his tail on the ground and stands again over eight seconds. Movement interrupts the pose.

**Sit occasionally while idle** is on by default. After you stand still for 30 seconds and Rafi stays put for at least three seconds, he has a 60% chance to sit. Each automatic sit has a 25% chance to continue into a head-down rest. A skipped opportunity retries after 15 seconds. Sits are at least a minute apart. Moving or starting an emote interrupts an automatic sit. Following and wandering remain under game control. Sitting is local to your screen.

## Pet Rafi

Target your own Rafi while he is standing still and use `/pet` or `/stroke`. He turns toward you for a normal pet (75%) or belly rubs (25%). The belly rub lasts 14 seconds. Rafi lowers his chest, rolls onto his back and stays there for about six seconds before getting up. These reactions only appear on your screen. In `/rafi`, use **Test normal pet** or **Test belly rubs** to preview either animation in his current direction. Movement interrupts playback. Use **Stop animation** to end it early.

## Optional reaction check

In `/rafi` open **Diagnostics** and start the reaction check. Target Rafi and try `/handover`, `/pet`, `/poke` and `/beckon` about ten seconds apart. Ask a paired friend which reactions they see. Stop the check or wait 90 seconds, then copy the report. It records local emote and timeline IDs and animation metadata in memory.

## Coat check

The plugin uses a fur mask intended to reduce shiny patches. Compare Rafi’s head, hip and back leg under the same lighting as before. If patches remain, open **Diagnostics**, select **Check Gallant Shepherd**, then **Copy last check**. The Texture lines show which replacements the plugin associates with the reported game paths.

## Stretch together

Open `/rafi`, leave **Join /stretch** enabled (the default). Wait for Rafi to stand still, then use `/stretch`. You can close the window and leave Rafi untargeted. Rafi turns in place toward where you stood when the emote began, then turns back as he finishes. The manual test keeps his original direction. The animation lasts about nine seconds and is local only. Disable **Join /stretch** to keep playback manual.

**Check stretch** checks readiness. **Test stretch** plays the animation manually. If the emote fails, select **Copy stretch result** before trying the manual button so the report keeps the emote result. This experimental render hook may cause flicker or a crash. Use **Stop animation** to interrupt playback. If Rafi gets stuck, restore Gallant Shepherd and resummon.

## How Rafi stretches with you

The trick was timing. Our first version updated Rafi’s bones during the normal Dalamud framework update. We could see the values change in memory, but the stretch never appeared on screen. Moving the pose update to a [pre-render hook](ARafiReborn/StretchRender.cs) made it visible.

When [the plugin detects `/stretch`](ARafiReborn/StretchEmote.cs), it checks your own Gallant Shepherd’s skeleton and records the direction to your character. We authored a 9.25-second clip for that rig, with 223 poses sampled at 24 Hz across 30 joints. At most once per framework frame, [the animation code](ARafiReborn/StretchClip.cs) interpolates joint positions and rotations, turns Rafi toward you and [writes the pose](ARafiReborn/StretchTest.cs) while preserving the game’s root transform.

The stretch blends back into normal movement. If Rafi starts walking, playback stops. Lightless can share his appearance, but these live pose changes stay on your client.

## Local checks

With .NET 10 and DALAMUD_HOME set to the API 15 assembly directory, run from this directory:

    dotnet restore ARafiReborn --locked-mode
    dotnet build ARafiReborn -c Release --no-restore
    dotnet run --project Checks -c Release
    python3 Checks/package.py
