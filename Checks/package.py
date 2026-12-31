from pathlib import Path
import json, zipfile
base = Path(__file__).resolve().parents[1] / "ARafiReborn/bin/Release"
with zipfile.ZipFile(base / "ARafiReborn/latest.zip") as archive:
    expected = ["ARafiReborn.deps.json", "ARafiReborn.dll", "ARafiReborn.json"]
    assert sorted(archive.namelist()) == expected
    for name in expected:
        assert archive.read(name) == (base / name).read_bytes()
    manifest = json.loads(archive.read("ARafiReborn.json"))
    assert manifest["DalamudApiLevel"] == 15
    assert manifest["InternalName"] == "ARafiReborn"
    assert manifest["AssemblyVersion"] == "0.0.36.0"
    assert b"/home/" not in archive.read("ARafiReborn.deps.json")
    assert b"HoundStretch.bin" not in archive.read("ARafiReborn.dll")
    for asset in ["Coat.tex", "Flat.tex", "Matte.tex", "FurMask.tex", "Shepherd.mdl", "ShepherdStretch.bin", "ShepherdPet.bin", "ShepherdBelly.bin", "ShepherdSit.bin", "ShepherdLie.bin", "ShepherdRest.bin"]:
        assert (base.parents[1] / "Assets" / asset).read_bytes() in archive.read("ARafiReborn.dll")
    print("Archive files, bytes and manifest verified")
