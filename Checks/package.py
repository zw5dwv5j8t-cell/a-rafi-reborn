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
    assert manifest["AssemblyVersion"] == "0.0.16.0"
    assert b"/home/" not in archive.read("ARafiReborn.deps.json")
    for asset in ["Rafi.mdl", "Coat.tex", "Flat.tex", "Matte.tex", "Canine.mdl", "Hound.mdl", "HoundStretch.bin", "rafi-skel.hkx", "rafi-anim.hkx", "skel-10.hkx", "anim-10.hkx", "skel-14.hkx", "anim-14.hkx"]:
        assert (base.parents[1] / "Assets" / asset).read_bytes() in archive.read("ARafiReborn.dll")
    print("Archive files, bytes and manifest verified")
