# Rafi Check 2.0

Standalone unsigned Windows x64 diagnostic for A Rafi Reborn. No installation, admin access, game login, minion unlock or plugin required.

1. Download **RafiCheck-v2.exe** from the [release](https://github.com/zw5dwv5j8t-cell/a-rafi-reborn/releases/tag/rafi-check-v2.0.0). Run it after any game updates finish.
2. If asked, select **ffxiv_dx11.exe** in the game's **game** folder.
3. Choose **Yes** to copy the report, then paste with **Ctrl+V**. Alternatively send **Rafi-Check-v2.txt** from the Desktop. Repeat runs add a number. Partial reports are useful too.

The checker reads local SqPack metadata for Tiny Rat and Royal Hound. It writes only a new Desktop report and replaces clipboard contents only on request. No uploads, credentials, player identifiers, local paths or game files are included. Delete the executable and reports to remove it. This does not update the Dalamud plugin.

The comparison checks the resident monster.pap clip table and supported inline Havok joint arrays, including local pose components with a 0.00001 tolerance. Unknown layouts, other animation folders and runtime playback require separate verification. Matching fields do not guarantee interchangeable rigs.

Build from this directory with MinGW-w64 using `sh build.sh`. With Wine installed, run `python3 -B test.py` for synthetic fixtures. The optional workflow.c harness requires a dedicated test prefix with synthetic installed data and a disposable Desktop. Inflate uses Mark Adler's puff from zlib, with license in puff.h.
