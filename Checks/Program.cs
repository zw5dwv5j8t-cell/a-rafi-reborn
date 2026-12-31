using System.Numerics;
using ARafiReborn;
using Newtonsoft.Json;
using System;
using System.IO;

int count = 0;
var idleGate=new IdleSitGate();
int rolls=0;
bool Sample(int second, float x=0, float z=0, int id=2)
    => idleGate.TrySit(second*1000,1,new Vector3(x,0,0),id,new Vector3(0,0,z),()=>++rolls>1);
for (int i=0;i<30;i++) Sample(i);
Check(rolls==0 && !Sample(30) && rolls==1,"idle waits then can skip");
for (int i=31;i<45;i++) Sample(i);
Check(rolls==1 && Sample(45),"skipped sit retries once");
Check(idleGate.OwnerStill(1,Vector3.Zero) && !idleGate.OwnerStill(2,Vector3.Zero)
    && !idleGate.OwnerStill(1,new Vector3(.06f,0,0)),"owner identity and movement interrupt");
for (int i=54;i<105;i++) Sample(i);
Check(rolls==2 && Sample(105),"minute between idle starts");
idleGate.Reset();
for (int i=200;i<230;i++) Sample(i);
Check(!Sample(230,0,1) && !Sample(231) && !Sample(232) && !Sample(233) && Sample(234),"wandering delays sit until paws settle");
for (int i=300;i<330;i++) Sample(i);
Check(!Sample(330,.1f),"owner movement restarts wait");
for (int i=331;i<360;i++) Sample(i,.1f);
Check(!Sample(360,.1f,0,3),"replacement dog restarts wait");
for (int i=361;i<390;i++) Sample(i,.1f,0,3);
Check(!Sample(392,.1f,0,3) && !Sample(393,float.NaN),"gap and invalid position reset");
var legacyPrefs=JsonConvert.DeserializeObject<Preferences>("{}")!;
Check(legacyPrefs.IdleSit,"existing settings opt into idle sit");
Check(!legacyPrefs.ObedientSit,"experimental mode off on upgrade");
legacyPrefs.ObedientSit=true;
Check(JsonConvert.DeserializeObject<Preferences>(JsonConvert.SerializeObject(legacyPrefs))!.ObedientSit,"experiment persists");
var movement=new SitOverride();
Check(movement.Step(false,true,true,false)==SitChange.None,"no write outside shared sit");
Check(movement.Step(true,false,true,false)==SitChange.None,"no write to another dog");
Check(movement.Step(true,true,false,true)==SitChange.None && movement.Step(false,true,false,true)==SitChange.None,"never claim existing obedient mode");
Check(movement.Step(true,true,false,false)==SitChange.None,"leave stationary alone");
Check(movement.Step(true,true,true,false)==SitChange.Apply && movement.Applied,"apply on confirmed sit");
Check(movement.Step(true,true,false,true)==SitChange.None && movement.Applied,"hold without repeated writes");
Check(movement.Step(false,true,false,true)==SitChange.Restore && !movement.Applied,"restore on stand or disable");
Check(movement.Step(false,true,false,true)==SitChange.None,"restore only once");
Check(movement.Step(true,true,true,false)==SitChange.Apply && movement.Step(true,true,true,false)==SitChange.Lost &&
    movement.Step(true,true,true,false)==SitChange.None,"do not fight game changes");
movement.Step(false,true,true,false);
Check(movement.Step(true,true,true,false)==SitChange.Apply && movement.Step(false,false,false,true)==SitChange.Lost &&
    !movement.Applied,"do not restore to replacement");
Check(movement.Step(true,true,true,false)==SitChange.Apply && movement.Step(false,true,false,false)==SitChange.Lost,"preserve external changes on release");
legacyPrefs.IdleSit=false;
Check(!JsonConvert.DeserializeObject<Preferences>(JsonConvert.SerializeObject(legacyPrefs))!.IdleSit,"idle switch persists");
legacyPrefs.Reset();
Check(!legacyPrefs.ObedientSit,"reset disables experiment");
Check(legacyPrefs.IdleSit,"reset idle preference");
var summon = new SummonGate();
Check(!summon.Ready(0,0) && !summon.Ready(10,500) && !summon.Ready(10,1499),"wait for stable summon");
Check(summon.Ready(10,1500) && !summon.Ready(10,4499),"throttle load retries");
for (int i=1;i<5;i++) Check(summon.Ready(10,1500+3000*i),"retry incomplete resources");
Check(!summon.Ready(10,20000),"bound retries");
Check(!summon.Ready(11,21000) && summon.Ready(11,22000),"new Shepherd");
summon.Pause();
Check(!summon.Ready(11,30000),"avoid repeated assignment");
summon.Reset();
Check(!summon.Ready(11,31000) && summon.Ready(11,32000),"resume at reused address");
Check(JsonConvert.DeserializeObject<Preferences>("{}")!.Enabled,"automatic by default");
{
    byte[] sample = new byte[120];
    "pap "u8.CopyTo(sample);
    void Put(int at, int value) => BitConverter.GetBytes(value).CopyTo(sample,at);
    Put(4,0x20001); Put(8,2 | (8522 << 16)); sample[12]=1;
    Put(14,26); Put(18,106); Put(22,119);
    "walk"u8.CopyTo(sample.AsSpan(26)); "idle"u8.CopyTo(sample.AsSpan(66)); sample[100]=1;
    Check(ShepherdClips.Describe(sample)=="Resident tracks: 0 walk, 1 idle","Shepherd track order");
    Check(ShepherdClips.Describe(null).Contains("unavailable"),"missing resident file");
    for (int length=0; length<119; length++)
        Check(ShepherdClips.Describe(sample[..length]).StartsWith("Unrecognized"),"truncated PAP");
    foreach (var (offset,value) in new[]{(14,int.MaxValue),(18,int.MinValue),(22,121),(18,105),(8,1 | (8007<<16)),(26,47)})
    {
        int original=BitConverter.ToInt32(sample,offset);
        Put(offset,value);
        Check(ShepherdClips.Describe(sample).StartsWith("Unrecognized"),"invalid clip metadata");
        Put(offset,original);
    }
}
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    count++;
}

string Lookup(int count,int address) => RenderLookup.Validate(count,address,0x10000,0x1000,0x2000);
Check(Lookup(1,0x11000)=="" && Lookup(1,0x12fff)=="","live code boundaries accepted");
Check(Lookup(1,0x91000).Length>0,"copy address rejected");
Check(Lookup(1,0x10fff).Length>0 && Lookup(1,0x13000).Length>0,"outside live text rejected");
Check(Lookup(0,0).Contains("not found") && Lookup(2,0).Contains("ambiguous"),"distinct signature failures");
Check(Lookup(1,0).Contains("resolved"),"unresolved call rejected");
var gate=new StretchRenderGate();
Check(!gate.Take(1,1),"no render before activation");
gate.Arm(1,10);
Check(!gate.Take(2,11) && gate.Take(1,12),"only framework thread consumes frame");
Check(!gate.Take(1,13),"no repeat render");
gate.Arm(1,20);
Check(!gate.Take(1,270),"stale frame rejected");
gate.Arm(1,300);
gate.Cancel();
Check(!gate.Take(1,301),"cancelled render");
Check(Preferences.ShowName(true,false,7,7,7), "active Rafi name");
Check(!Preferences.ShowName(true,false,7,7,8) && !Preferences.ShowName(true,false,7,8,7), "other or replaced minion retains name");
Check(!Preferences.ShowName(false,false,7,7,7) && !Preferences.ShowName(true,true,7,7,7), "restore native name on removal");
var trigger=new StretchTrigger();
Check(!trigger.Observe(1,9,9,true),"ignore already running emote on activation");
Check(!trigger.Observe(1,4,9,true),"ignore different emote");
Check(trigger.Observe(1,9,9,true),"join on start");
Check(!trigger.Observe(1,9,9,true),"no repeat after manual stop");
Check(!trigger.Observe(1,0,9,true) && !trigger.Observe(1,9,9,false) &&
      !trigger.Observe(1,9,9,true),"no queued stretch while busy");
Check(!trigger.Observe(1,0,9,true) && trigger.Observe(1,9,9,true),"join next stretch");
Check(!trigger.Observe(1,0,9,true) && !trigger.Observe(2,9,9,true),"no stale character trigger");
Check(!trigger.Observe(0,0,0,false) && !trigger.Observe(2,9,9,true),"no replay on resummon");
var p = new Preferences();
var wait=new SettleWait(100);
for(int t=100;t<=1600;t+=100) Check(!wait.Ready(t,new Vector3(t*.001f,0,0)),"never retry while moving");
for(int t=1700;t<3100;t+=100) Check(!wait.Ready(t,new Vector3(1.6f,0,0)),"settle before retry");
Check(wait.Ready(3100,new Vector3(1.6f,0,0)),"retry after stationary interval");
Check(!wait.Ready(3800,new Vector3(1.6f,0,0)) && !wait.Ready(15100,Vector3.Zero),"gap and timeout");
var waitingTogether=new SettleWait(100,true);
Check(!waitingTogether.Expired(3600100),"shared wait has no timeout");
for(int tick=3600100;tick<3601600;tick+=100)
    Check(!waitingTogether.Ready(tick,Vector3.Zero),"still require quiet interval after long wander");
Check(waitingTogether.Ready(3601600,Vector3.Zero),"rejoin after long wander");
var resumed=new SharedSit(true);
resumed.Rejoin(20);
Check(resumed.Sample(9)==5 && resumed.Sample(11)==6,"retain original rest deadline");
resumed.Rejoin(3600);
Check(resumed.Sample(0)==0 && resumed.Sample(5)==5 && resumed.Sample(8)==8,"ease back into rest after repeated wandering");
var stay=new SharedSit(false);
stay.Rejoin(3600);
Check(stay.Sample(90)==5,"no extra random draw on rejoin");
Check(stay.Sample(4)==4 && stay.Sample(3600)==5,"remain seated for long sessions");
stay.Release(3600);
Check(stay.Sample(3600)==5 && stay.Sample(3602.1)<0,"stand from hold");
var longRest=new SharedSit(true);
Check(longRest.Sample(29)==5 && longRest.Sample(31)==6 && longRest.Sample(3600)==10,"delayed rest holds");
longRest.Release(3600);
Check(longRest.Sample(3600)==15 && longRest.Sample(3603)==18,"rise from rest");
var fast=new SharedSit(true,true);
Check(fast.Sample(6)==5 && fast.Sample(7)==6,"forced test accelerates rest");
fast.Release(7);
fast.Release(8);
Check(fast.Sample(7)==6 && fast.Sample(8)==3 && fast.Sample(9.1)<0,"interrupt descent once");
var sitEdge=new StretchTrigger();
Check(p.JoinSit && legacyPrefs.JoinSit,"join sit by default");
bool Join(nint actor,ushort id,bool enabled=true) =>
    sitEdge.ObserveSit(actor,StretchTrigger.IsSit(id,50,52),enabled);
Check(PetRules.MatchesCommand("/sit","/lounge","/sit") && PetRules.MatchesCommand("/lounge","/lounge","/sit"),"sit aliases");
Check(!Join(1,0) && Join(1,50),"join sit on entry");
Check(!Join(1,50) && !Join(1,52) && !Join(2,52),"no restart or actor transfer");
Check(!Join(2,157) && !Join(2,50,false) && !Join(2,50),"ignore other emotes and disabled entry");
Check(!Join(2,0) && Join(2,52) && !Join(2,50),"ground sit after release");
Check(!StretchTrigger.IsSit(0,0,0) && StretchTrigger.IsSit(52,0,52) && StretchTrigger.IsSit(50,50,0),"independent sit lookups");
p.JoinSit=false;
Check(!JsonConvert.DeserializeObject<Preferences>(JsonConvert.SerializeObject(p))!.JoinSit,"persist join sit off");
Check(p.JoinStretch,"join by default");
p.JoinStretch=false;
p.Reset();
Check(p.JoinStretch && p.JoinSit,"restore join defaults");
Check(p.Enabled && p.HeightCm == 58, "defaults");
Check(!p.Matches(13,1,1,13,true) && !p.Matches(549,1,1,549,true),"previous hosts unchanged");
var sourceModel=Asset("Shepherd.mdl");
var nativeModel=TrialPaths.ShepherdAppearance(sourceModel);
var materialOffset=sourceModel.AsSpan().IndexOf("mt_m8007b0001_a.mtrl"u8);
Check(materialOffset>0 && sourceModel.Length==nativeModel.Length &&
    sourceModel.AsSpan(0,materialOffset).SequenceEqual(nativeModel.AsSpan(0,materialOffset)) &&
    sourceModel.AsSpan(materialOffset+TrialPaths.Material.Length).SequenceEqual(nativeModel.AsSpan(materialOffset+TrialPaths.Material.Length)),
    "geometry, skinning, UVs and other model data unchanged");
Check(Report.ModelPath=="chara/monster/m8522/obj/body/b0001/model/m8522b0001.mdl" &&
    TrialPaths.Asset("chara/monster/m8522/animation/a0001/bt_common/resident/monster.pap")=="",
    "Shepherd model only, no resident motion");
Check(nativeModel.AsSpan().IndexOf("mt_m8522b0001_a.mtrl"u8)>=0 && nativeModel.AsSpan().IndexOf("mt_m8007"u8)<0,"native material");
Check(TrialPaths.Asset(TrialPaths.SkeletonPath)=="" && TrialPaths.Asset(AnimationFiles.HoundMotion)=="","no motion overrides");
Check(TrialPaths.Asset("chara/monster/m8007/obj/body/b0001/texture/v01_m8007b0001_d.tex")=="","no rat textures");
var palette=ModelV6.Describe(nativeModel).Split("Bones in model order: 29 ")[1].Split('\n')[0].Trim().Split(' ');
Check(Skeleton.SupportsRafi(palette) && !Skeleton.SupportsRafi(palette[1..]),"Shepherd palette check");
var liveShepherd="n_root n_hara j_koshi j_sebo j_ashi_a_l j_ashi_a_r j_kubi j_shippo_a j_ude_a_l j_ude_a_r j_ashi_b_l j_ashi_b_r j_kao j_shippo_b j_ude_b_l j_ude_b_r j_ago j_ashi_c_l j_ashi_c_r j_eye_l j_eye_r j_mimi_l j_mimi_r j_shippo_c j_te_l j_te_r j_ashi_d_l j_ashi_d_r j_shita_a j_shita_b".Split(' ');
Check(Skeleton.SupportsRafi(liveShepherd) && Array.TrueForAll(palette, name => Array.IndexOf(liveShepherd,name)>=0), "reported Shepherd rig accepts every exported joint");
Check(!Skeleton.SupportsRafi(Array.FindAll(liveShepherd,name=>name!="j_mimi_l")), "missing Shepherd ear rejected");
Check(p.Matches(572, 1, 1, 572, true), "own Gallant Shepherd");
Check(!p.Matches(572, 1, 2, 572, true), "someone else's Gallant Shepherd");
Check(!p.Matches(572, 0, 0, 572, true), "hidden");
Check(!p.Matches(null, 1, 1, 572, true), "dismissed");
Check(!p.Matches(12, 1, 1, 572, true), "different summon");
Check(!p.Matches(572, 1, 1, 12, true), "stale object");
Check(!p.Matches(572, 1, 1, 572, false), "other object kind");
p.Enabled = false;
Check(!p.Matches(572, 1, 1, 572, true), "disabled");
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

foreach (int width in new[]{4,8})
{
    const int pack=32, section=pack+128, start=pack+256, size=2048;
    var file=new byte[start+size+18*8];
    void Put(int pos,int value)=>BitConverter.GetBytes(value).CopyTo(file,pos);
    new byte[]{0x57,0xe0,0xe0,0x57,0x10,0xc0,0xc0,0x10}.CopyTo(file,pack);
    file[pack+16]=(byte)width;
    file[pack+17]=1;
    "__data__"u8.CopyTo(file.AsSpan(section));
    Put(section+20,256);
    Put(section+24,size);
    Put(section+28,size+18*8);
    int cursor=start+size;
    void Link(int from,int to)
    {
        Put(cursor,from);
        Put(cursor+4,to);
        cursor+=8;
    }
    string[] labels=("n_root "+Skeleton.ModelBones).Split(' ');
    for(int k=0;k<3;k++)
    {
        int field=3*width+k*(width+8);
        Link(field,new[]{128,192,512}[k]);
        Put(start+field+width,labels.Length);
    }
    for(int j=0;j<labels.Length;j++)
    {
        Link(192+2*width*j,1280+32*j);
        System.Text.Encoding.ASCII.GetBytes(labels[j]).CopyTo(file,start+1280+32*j);
        BitConverter.GetBytes((short)(j==0 ? -1 : (j-1)/2)).CopyTo(file,start+128+2*j);
        int at=start+512+48*j;
        foreach(int k in new[]{7,8,9,10}) Put(at+4*k,BitConverter.SingleToInt32Bits(1));
        Put(at,BitConverter.SingleToInt32Bits(j*0.25f));
    }
    var rest=Skeleton.Describe(file);
    var parents = file.AsSpan(start+128,2*labels.Length).ToArray();
    var pose = file.AsSpan(start+512,48*labels.Length).ToArray();
    Check(rest.EndsWith(Skeleton.Reference(labels, parents, pose), StringComparison.Ordinal), "loaded and serialized poses match");
    Check(Skeleton.Reference(labels, parents, pose[..^1]) == "invalid array size", "partial pose");
    BitConverter.GetBytes(float.NaN).CopyTo(pose, 0);
    Check(Skeleton.Reference(labels, parents, pose) == "invalid reference transform", "nonfinite translation");
    Check(rest.Contains("15 joints") && rest.Contains("\n3 1 j_tail_c 0.75 0 0 0 0 0 1 1 1 1"),"rest and parent");
    Check(Skeleton.Describe(file[..^1]).Contains("invalid section"),"short fixup table");
    file[start+130]=1;
    Check(!Skeleton.Describe(file).Contains("local rest"),"self parent");
    file[start+130]=0;
    Put(start+512+28,0);
    Check(Skeleton.Describe(file).Contains("invalid reference"),"zero quaternion");
    Put(start+512+28,BitConverter.SingleToInt32Bits(1));
    file[start+1280+32]=(byte)'x';
    Check(!Skeleton.Describe(file).Contains("local rest"),"missing required joint");
    Put(start+size+4,int.MaxValue);
    Check(Skeleton.Describe(file).Contains("invalid fixups"),"unsafe offset");
}
Check(Skeleton.Describe(null).Contains("missing"),"missing skeleton");
const string prefix = "chara/monster/m8522/obj/body/b0001/texture/";
Check(TrialPaths.Asset(prefix+"v01_m8522b0001_d.tex")=="Coat.tex","coat path");
Check(TrialPaths.Asset(prefix+"m8522b0001_n.tex")=="Flat.tex","normal path");
Check(TrialPaths.Asset(prefix+"v01_m8522b0001_s.tex")=="Matte.tex","specular path");
Check(TrialPaths.Asset(prefix+"m8522b0001_spec.tex")=="Matte.tex","specular alias");
Check(TrialPaths.Asset("chara/common/m8522b0001_s.tex")=="","leave shared specular alone");
Check(TrialPaths.Asset(prefix+"m8522b0001_mask.tex")=="FurMask.tex","Shepherd mask");
Check(TrialPaths.Asset(prefix+"v01_m8522b0001_m.tex")=="FurMask.tex","short mask suffix");
Check(TrialPaths.Asset(prefix+"m8522b0001_normal.tex")=="Flat.tex","long normal suffix");
Check(TrialPaths.Asset(prefix+"m8522b0001_specular.tex")=="Matte.tex","long specular suffix");
Check(TrialPaths.Asset("chara/common/m8522b0001_mask.tex")=="" && TrialPaths.Asset(prefix+"m8007b0001_mask.tex")=="","mask isolation");
var fur=Asset("FurMask.tex");
for (int i=80;i<fur.Length;i+=4)
    if (BitConverter.ToUInt32(fur,i)!=0xff0cb0ff) throw new Exception("inconsistent mask mip");
foreach (var bad in new[]{"C:/private/m8522b0001_d.tex","chara/common/m8522b0001_d.tex",prefix+"../m8522b0001_d.tex",prefix+"m8522b0001_index.tex",prefix+"m8008b0001_d.tex"})
    Check(TrialPaths.Asset(bad)=="","reject unrelated texture");
byte[] Asset(string file)=>System.IO.File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory,"Assets",file));
{
    var clip=new StretchClip(Asset("ShepherdStretch.bin"));
    var sit=new StretchClip(Asset("ShepherdSit.bin"),Reaction.Sit);
    var seated=new StretchClip.Transform[30];
    for(int i=0;i<30;i++) seated[i].Rotation=Quaternion.Identity;
    Check(sit.Apply(.35,seated),"sit starts");
    var paw=seated[24].Position;
    var hip=seated[4].Position.Y;
    Check(sit.Apply(4,seated) && seated[4].Position.Y<hip-.12f && Vector3.Distance(paw,seated[24].Position)<.001f,"sit lowers hips with planted forepaw");
    Check(sit.Apply(7.65,seated) && Math.Abs(seated[4].Position.Y-hip)<.001f && !sit.Apply(8,seated),"stand and finish");
    var lie=new StretchClip(Asset("ShepherdLie.bin"),Reaction.Lie);
    Check(lie.Apply(.35,seated) && seated[12].Position.Y>.39f,"lie starts standing");
    Check(lie.Apply(3,seated) && seated[12].Position.Y<.075f && seated[3].Position.Y<.11f,"lower head and chest");
    var rest=(StretchClip.Transform[])seated.Clone();
    Check(lie.Apply(9,seated) && seated[0].Position==Vector3.Zero,"rest preserves root");
    foreach(int bone in new[]{12,13,24,25,26,27})
        Check(Vector3.Distance(rest[bone].Position,seated[bone].Position)<.0001f,"stable head, tail and paws");
    Check(lie.Apply(11.65,seated) && seated[12].Position.Y>.39f && !lie.Apply(12,seated),"rise and finish");
    Check(IdleSitGate.Pick(0)==Reaction.Rest && IdleSitGate.Pick(1)==Reaction.Sit &&
        IdleSitGate.Pick(2)==Reaction.Sit && IdleSitGate.Pick(3)==Reaction.Sit,"one extended rest per four choices");
    var settle=new StretchClip(Asset("ShepherdRest.bin"),Reaction.Rest);
    Check(settle.Apply(5,seated) && seated[4].Position.Y<hip-.12f && seated[12].Position.Y>.39f,"start from seated hold");
    for(int tick=101;tick<=290;tick++)
    {
        var oldHead=seated[12].Position;
        var oldHip=seated[4].Position;
        Check(settle.Apply(tick/20d,seated) && seated[0].Position==Vector3.Zero &&
            seated[12].Position.Y<=oldHead.Y+.0001f && Vector3.Distance(oldHead,seated[12].Position)<.013f &&
            Vector3.Distance(oldHip,seated[4].Position)<.008f && seated[4].Position.Y<hip-.10f,
            "continuous descent and hold without standing");
    }
    foreach(int bone in new[]{12,13,24,25,26,27})
        Check(Vector3.Distance(rest[bone].Position,seated[bone].Position)<.0001f,"match lying pose");
    Check(settle.Apply(17.65,seated) && seated[12].Position.Y>.39f && !settle.Apply(18,seated),"rest rises and releases");
    Check(PetRules.MatchesCommand("/pet","/stroke","/pet") &&
          PetRules.MatchesCommand("/stretch","/stretch","") &&
          !PetRules.MatchesCommand("/pet","/poke",""),"Pet alias, stretch primary and unrelated command");
    var petGate=new StretchTrigger();
    Check(!petGate.Observe(1,0,105,true) && petGate.Observe(1,105,105,true) &&
        !petGate.Observe(1,105,105,true),"Pet emote 105 triggers once");
    Check(PetRules.Targeted(45,45) && !PetRules.Targeted(45,44) && !PetRules.Targeted(0,0),"only active Rafi targeted");
    Check(PetRules.Pick(0)==Reaction.Belly && PetRules.Pick(1)==Reaction.Pet && PetRules.Pick(2)==Reaction.Pet && PetRules.Pick(3)==Reaction.Pet,"one belly draw out of four");
    foreach(var kind in new[]{Reaction.Pet,Reaction.Belly})
    {
        var petClip=new StretchClip(Asset($"Shepherd{kind}.bin"),kind);
        var sample=new StretchClip.Transform[30];
        for(int i=0;i<30;i++) sample[i].Rotation=Quaternion.Identity;
        Check(petClip.Length==(kind==Reaction.Pet ? 4.5 : 14),"reaction length");
        Check(petClip.Apply(petClip.Length/2,sample) && sample[0].Position==Vector3.Zero,"stable reaction root");
        Check(kind==Reaction.Pet ? sample[12].Position.Y>.405f : sample[24].Position.Y>sample[3].Position.Y,"head raised or paws up");
        if (kind==Reaction.Belly)
        {
            var hold=new StretchClip.Transform[30];
            for(int i=0;i<30;i++) hold[i].Rotation=Quaternion.Identity;
            Check(petClip.Apply(2.2,hold) && hold[24].Position.Y<hold[3].Position.Y,"chest down before rolling");
            for(int i=0;i<=22;i++)
                Check(petClip.Apply(4.25+.25*i,hold) && hold[24].Position.Y>hold[3].Position.Y && hold[25].Position.Y>hold[3].Position.Y,"both paws up throughout belly rub");
        }
        var headStart=sample[12].Position;
        float headTravel=0,tailTravel=0;
        var tailStart=sample[23].Position;
        for(int frame=0;frame<422;frame++)
        {
            if (!petClip.Apply(frame*petClip.Length/422,sample)) throw new Exception("Interrupted playback");
            headTravel=Math.Max(headTravel,Vector3.Distance(sample[12].Position,headStart));
            tailTravel=Math.Max(tailTravel,Vector3.Distance(sample[23].Position,tailStart));
        }
        Console.WriteLine($"{kind}: head displacement {headTravel:F3}, tail displacement {tailTravel:F3} model units");
        Check(headTravel>.015f && tailTravel>.04f,"visible motion in sampled pose");
        Check(!petClip.Apply(petClip.Length,sample),"reaction finishes");
    }
    int[] parents=[-1,0,1,1,2,2,3,2,3,3,4,5,6,7,8,9,12,10,11,12,12,12,12,13,14,15,17,18,16,28];
    var rig="30 joints";
    for (int i=0;i<30;i++) rig+=$"\n{i} {parents[i]} {liveShepherd[i]} 0";
    Check(StretchClip.MatchesRig(rig) && !StretchClip.MatchesRig(rig.Replace("21 12","21 11")), "exact stretch joint hierarchy");
    var pose=new StretchClip.Transform[30];
    for(int i=0;i<30;i++) { pose[i].Rotation=System.Numerics.Quaternion.Identity; pose[i].Scale=System.Numerics.Vector4.One; }
    Check(!clip.Apply(-1,pose) && !clip.Apply(StretchClip.Duration,pose) && !clip.Apply(1,pose[..29]), "one shot and exact buffer");
    for(int i=0;i<444;i++)
        if (!clip.Apply(i/48d,pose) || !Array.TrueForAll(pose,t=>t.Valid && t.Scale==System.Numerics.Vector4.One))
            throw new Exception("Invalid interpolated stretch");
    clip.Apply(44/24d,pose);
    float bow=pose[12].Position.Y;
    clip.Apply(124/24d,pose);
    Check(pose[12].Position.Y>bow+0.1f && pose[0].Position==System.Numerics.Vector3.Zero,"front bow then rear stretch");
    Check(StretchClip.FacingDelta(Vector3.UnitY,1)==0 && StretchClip.FacingDelta(Vector3.UnitZ,float.NaN)==0,"ignore overlapping or invalid headings");
    Check(Math.Abs(StretchClip.FacingDelta(Vector3.UnitX,0)-MathF.PI/2)<1e-5f,"face owner to right");
    Check(Math.Abs(StretchClip.FacingDelta(new Vector3(-.01f,0,-1),MathF.PI-.01f)-.02f)<.001f,"short turn across heading wrap");
    var baseline=(StretchClip.Transform[])pose.Clone();
    var turned=(StretchClip.Transform[])pose.Clone();
    foreach (var time in new[]{0d,.35,.7,1.05,3,8.55,9.24})
    {
        // Each render starts with the same freshly evaluated native animation.
        pose.CopyTo(baseline,0);
        pose.CopyTo(turned,0);
        Check(clip.Apply(time,baseline) && clip.Apply(time,turned,MathF.PI),"turn sample");
        Check(turned[0].Equals(baseline[0]) && Math.Abs(turned[12].Position.Y-baseline[12].Position.Y)<1e-5f,"preserve game root and bow height");
        for (int j=1;j<30;j++)
            if (Math.Abs(Vector3.Distance(turned[j].Position,turned[parents[j]].Position)-Vector3.Distance(baseline[j].Position,baseline[parents[j]].Position))>1e-5f)
                throw new Exception("Turn changed joint spacing");
        if (time==3) Check(turned[12].Position.Z<0 && baseline[12].Position.Z>0,"face behind");
        if (time==9.24) Check(turned[12].Equals(baseline[12]),"return to native heading");
    }
    for (int frame=0;frame<555;frame++)
    {
        double time=frame/60d;
        if (!clip.Apply(time,baseline) || !clip.Apply(time,turned,MathF.PI) ||
            Math.Abs(Vector3.Distance(turned[12].Position,turned[24].Position)-Vector3.Distance(baseline[12].Position,baseline[24].Position))>1e-5f)
            throw new Exception("Continuous half-turn distorted stretch");
    }
    Check(turned[12].Equals(baseline[12]),"continuous playback returns to original heading");
    pose[1].Position.X=float.NaN;
    Check(!clip.Apply(1,pose),"reject invalid pose");
}
var mdl=Asset("Rafi.mdl");
var desc=ModelV6.Describe(mdl);
Check(desc.Contains("Bones in model order: 1 n_root") && desc.Contains("Bone 0 XYZ"),"rigid root binding");
Check(desc.Contains("Materials: 1 mt_m8007b0001_a.mtrl"),"native material");
int startV=BitConverter.ToInt32(mdl,16),startI=BitConverter.ToInt32(mdl,28);
Check(startI-startV==9431*48 && startI+BitConverter.ToInt32(mdl,52)==mdl.Length,"native buffers");
for(int k=0;k<9431;k++)
{
    int pos=startV+k*20;
    int sum=0;
    for(int l=0;l<4;l++)
    {
        sum+=mdl[pos+12+l];
        if(mdl[pos+16+l]!=0 || mdl[pos+12+l]!=(l==0 ? 255 : 0)) throw new Exception("Bone index");
    }
    if(sum!=255) throw new Exception("Weight sum");
}
for(int k=0;k<45900;k++)
    if(BitConverter.ToUInt16(mdl,startI+2*k)>=9431) throw new Exception("Vertex index");
foreach(var file in new[]{"Coat.tex","Flat.tex","Matte.tex","FurMask.tex"})
{
    var tex=Asset(file);
    int size=BitConverter.ToUInt16(tex,8),offset=80;
    Check(BitConverter.ToInt32(tex,4)==0x1450 && size==BitConverter.ToUInt16(tex,10),"BGRA texture");
    for(int k=0;k<tex[14];k++)
    {
        if(BitConverter.ToInt32(tex,28+k*4)!=offset) throw new Exception("Mip offset");
        offset+=size*size*4;
        size/=2;
    }
    Check(size==0 && offset==tex.Length,"complete mip chain");
}
var trialId=Guid.NewGuid();
var ownerId=Guid.NewGuid();
Check(TrialPaths.Isolated(trialId,trialId,ownerId,[]),"dedicated collection");
Check(!TrialPaths.Isolated(trialId,trialId,trialId,[]),"reject owner sharing");
Check(!TrialPaths.Isolated(trialId,trialId,ownerId,[trialId]),"reject other minion sharing");
Check(!TrialPaths.Isolated(trialId,trialId,ownerId,[null]),"reject unresolved minion");
Check(!TrialPaths.Isolated(trialId,ownerId,ownerId,[]),"reject ignored assignment");
Check(!TrialPaths.Isolated(Guid.Empty,Guid.Empty,ownerId,[]),"reject empty assignment");
var mods = Directory.CreateTempSubdirectory("Rafi mods ");
try
{
    foreach (var name in new[] { "Rafi.mdl", "Shepherd.mdl", "Coat.tex", "Flat.tex", "Matte.tex", "FurMask.tex" })
    {
        var bytes = Asset(name);
        var path = SyncAssets.Store(mods.FullName, name, bytes);
        Check(Path.GetDirectoryName(path) == Path.Combine(mods.FullName, "ARafiReborn.Generated")
            && Path.GetExtension(path) == Path.GetExtension(name), "inside Penumbra with original type");
        Check(File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes), "exact native bytes");
        Check(SyncAssets.Store(mods.FullName, name, bytes) == path, "repeated summons reuse file");
    }
    var old = SyncAssets.Store(mods.FullName, "Coat.tex", [1]);
    Check(old != SyncAssets.Store(mods.FullName, "Coat.tex", [2]), "new coat gets new path");
    File.WriteAllBytes(old, [3]);
    try { SyncAssets.Store(mods.FullName, "Coat.tex", [1]); Check(false, "conflict"); }
    catch (InvalidDataException) { Check(File.ReadAllBytes(old)[0] == 3, "preserve conflicting file"); }
    try { SyncAssets.Store(mods.FullName, "../other.tex", [1]); Check(false, "unknown file"); }
    catch (InvalidDataException) { Check(true, "reject unexpected asset"); }
    try { SyncAssets.Store("", "Coat.tex", [1]); Check(false, "missing root"); }
    catch (DirectoryNotFoundException) { Check(true, "no fallback outside Penumbra"); }
}
finally { mods.Delete(true); }
AnimationChecks.Run(Check,Asset);
Console.WriteLine($"{count} checks passed");
