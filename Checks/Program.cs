using ARafiReborn;
using Newtonsoft.Json;
using System;

int count = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    count++;
}

var p = new Preferences();
Check(p.Enabled && p.HeightCm == 58, "defaults");
Check(p.Matches(13, 1, 1, 13, true), "own Tiny Rat");
Check(!p.Matches(13, 1, 2, 13, true), "someone else's Tiny Rat");
Check(!p.Matches(13, 0, 0, 13, true), "hidden");
Check(!p.Matches(null, 1, 1, 13, true), "dismissed");
Check(!p.Matches(12, 1, 1, 13, true), "different summon");
Check(!p.Matches(13, 1, 1, 12, true), "stale object");
Check(!p.Matches(13, 1, 1, 13, false), "other object kind");
p.Enabled = false;
Check(!p.Matches(13, 1, 1, 13, true), "disabled");
p.HeightCm = 71;
var restored = JsonConvert.DeserializeObject<Preferences>(JsonConvert.SerializeObject(p));
Check(!restored.Enabled && restored.HeightCm == 71, "round trip");
restored.HeightCm = -1;
Check(restored.HeightCm == 29, "lower limit");
restored.HeightCm = 999;
Check(restored.HeightCm == 116, "upper limit");
restored.Reset();
Check(restored.Enabled && restored.HeightCm == 58, "reset");
Check(Report.SafePath("chara/monster/m8007/obj/body/b0001/model/m8007b0001.mdl"), "model");
Check(Report.SafePath("chara/monster/m8007/skeleton/base/b0001/skl_m8007b0001.sklb"), "skeleton");
Check(!Report.SafePath("C:/Users/private/file.mdl"), "local path");
Check(!Report.SafePath("chara/monster/../private.mdl"), "traversal");
Check(Report.Names("root\0leg\0"u8.ToArray(), [5,0]) == "2 leg root", "offset order");
Check(Report.Names([65], [0]) == "invalid name", "missing terminator");
Check(Report.Names([], [uint.MaxValue]) == "invalid offset", "offset range");
Check(Report.Names("C:/private\0"u8.ToArray(), [0]) == "unsupported name", "exclude filesystem");
Check(Report.Bounds([0,0,0],[1,2,3]).Contains("2.0000"), "model dimensions");
Check(Report.Field("bounds", () => throw new Exception("sensitive")).EndsWith("unavailable (Exception)"), "private failure");
Check(Report.Hints(null) == "no data", "missing raw data");
var hints = Report.Hints("head\0j_neck\0n_tail\0j_neck\0j_path/private\0i_unterminated"u8.ToArray());
Check(hints.EndsWith("candidate bones 2 j_neck n_tail"), "only distinct complete identifiers");

// A synthetic one-mesh v6 file with a variable-length bone table and two bones.
var fixture = new byte[68 + 136 + 8 + 24 + 56 + 180 + 36 + 12 + 8 + 8 + 192];
void U32(int at, int value) => BitConverter.GetBytes(value).CopyTo(fixture, at);
U32(0, 0x01000006);
U32(4, 136);
U32(8, fixture.Length - 204);
U32(12, 0x10001);
U32(204, 3);
U32(208, 24);
"/a.mtrl\0j_tail\0j_head\0"u8.CopyTo(fixture.AsSpan(212));
int header = 236;
U32(header + 4, 1);
U32(header + 8, 1 << 16);
U32(header + 12, 0x10002);
U32(header + 44, 2);
int names = header + 56 + 180 + 36;
U32(names + 4, 15);
U32(names + 8, 8);
U32(names + 12, 0x20001);
U32(names + 16, 0x10000);
fixture[names + 24] = 3;
U32(names + 28 + 32 + 20, BitConverter.SingleToInt32Bits(0.58f));
var report = ModelV6.Describe(fixture);
Check(report.Contains("Materials: 1 a.mtrl") && report.Contains("2 j_head j_tail"), "indexed names in model order");
Check(report.Contains("0.5800") && report.Contains("Bone 1 XYZ"), "v6 variable bone table bounds");
Check(ModelV6.Describe(fixture[..^1]).Contains("Incomplete"), "truncated runtime");
U32(names + 20, -1);
Check(ModelV6.Describe(fixture).Contains("Incomplete at bone tables"), "invalid map length");
U32(names + 4, 9);
Check(ModelV6.Describe(fixture).Contains("Incomplete at name offsets"), "reject interior string offset");
Check(ModelV6.Describe(null) == "Unsupported header", "missing model");
Console.WriteLine($"{count} checks passed");
