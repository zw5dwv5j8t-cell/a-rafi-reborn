using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ARafiReborn;

// Narrow revision-3 reader. Keep native animation objects opaque, including their
// compressed sample buffers. Only replace the object referenced by binding 2.
internal sealed class HoundStretch
{
    private const int Bones = 29, Frames = 223;
    private const string Interleaved = "hkaInterleavedUncompressedAnimation";
    private readonly byte[] data;
    private int pos = 10;
    private readonly List<string> strings = ["", ""];
    private readonly record struct Field(string Name, int Kind, string Target);
    private sealed record Schema(string Name, List<Field> Fields);
    private sealed record Item(int Start, int End, string Name, Dictionary<string,int[]> Values);
    private readonly List<Schema> classes = [new("", [])];
    private readonly List<Item> items = [new(0,0,"",new())];
    private int schemaEnd, schemaStrings;
    private bool bodyStringReference;

    private static void Need(bool ok, string why)
    {
        if (!ok) throw new InvalidDataException(why);
    }

    private ReadOnlySpan<byte> Take(int size)
    {
        Need(size >= 0 && size <= data.Length-pos, "Truncated tag");
        pos += size;
        return data.AsSpan(pos-size,size);
    }

    private int Number()
    {
        long value=0;
        for(int shift=0;shift<=28;shift+=7)
        {
            byte b=Take(1)[0];
            value |= (long)(b&127)<<shift;
            if (b<128)
            {
                Need(value<=uint.MaxValue,"Large integer");
                return (int)(value>>1)*((value&1)==0?1:-1);
            }
        }
        throw new InvalidDataException("Invalid integer");
    }

    private int Count(int max)
    {
        int n=Number();
        Need(n>=0 && n<=max,"Unexpected array size");
        return n;
    }

    private string Text()
    {
        int n=Number();
        if (n<0)
        {
            Need(-n<strings.Count,"Bad string reference");
            if (schemaStrings!=0 && -n>=schemaStrings) bodyStringReference=true;
            return strings[-n];
        }
        Need(n<=4096 && strings.Count<8192,"String limit");
        var text=Encoding.UTF8.GetString(Take(n));
        strings.Add(text);
        return text;
    }

    private void Definition()
    {
        Need(classes.Count<128,"Class limit");
        var name=Text();
        Count(256);
        var parent=classes[Count(classes.Count-1)];
        var fields=new List<Field>(parent.Fields);
        int n=Count(64-fields.Count);
        for(int i=0;i<n;i++)
        {
            var key=Text();
            int type=Count(31);
            fields.Add(new(key,type,(type&15) is 8 or 9 ? Text() : ""));
        }
        classes.Add(new(name,fields));
    }

    private void Fields(Schema schema, Dictionary<string,int[]> values, int depth=0)
    {
        Need(depth<4,"Nested structure");
        var flags=Take((schema.Fields.Count+7)/8).ToArray();
        for(int i=0;i<schema.Fields.Count;i++)
        {
            if ((flags[i/8]&(1<<(i%8)))==0) continue;
            var field=schema.Fields[i];
            bool array=field.Kind>=16;
            int kind=field.Kind&15;
            int count=array?Count(1048576):1;
            int start=pos;
            switch(kind)
            {
                case 1: Take(count); break;
                case 2:
                case 8:
                    if(array && kind==2) Need(Number()==4,"Integer array width");
                    Need(count<=65536,"Reference limit");
                    var numbers=new int[count];
                    for(int j=0;j<count;j++) numbers[j]=Number();
                    values[field.Name]=numbers;
                    continue;
                case 3: Take(4*count); break;
                case >=4 and <=7: Take((kind-3)*16*count); break;
                case 9:
                    Need(count==1,"Multiple inline records");
                    var sub=classes.FindIndex(c=>c.Name==field.Target);
                    Need(sub>0,"Unknown structure");
                    Fields(classes[sub],new(),depth+1);
                    break;
                case 10:
                    Need(count<=128,"String array limit");
                    for(int j=0;j<count;j++) Text();
                    break;
                default: throw new InvalidDataException("Unsupported field");
            }
            values[field.Name]=[start,pos-start];
        }
    }

    private HoundStretch(byte[] bytes)
    {
        data=bytes;
        Need(bytes.Length<=2097152 && AnimationFiles.Version(bytes)==10,"Unexpected revision");
        try
        {
            while(pos<data.Length && data[pos]==4) { pos++; Definition(); }
            schemaEnd=pos;
            schemaStrings=strings.Count;
            while(pos<data.Length && data[pos]==8)
            {
                int start=pos++;
                Need(items.Count<512,"Object limit");
                var schema=classes[Count(classes.Count-1)];
                var values=new Dictionary<string,int[]>();
                Fields(schema,values);
                items.Add(new(start,pos,schema.Name,values));
            }
            Need(Number()==7 && data.Length-pos<16 && data.AsSpan(pos).IndexOfAnyExcept((byte)0)<0,"Unexpected tag end");
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"{ex.Message} at byte {pos}, class {classes.Count-1}, object {items.Count-1}");
        }
    }

    private static void Write(Stream stream,int n)
    {
        uint u=checked((uint)n*2);
        while(u>=128) { stream.WriteByte((byte)(u|128)); u>>=7; }
        stream.WriteByte((byte)u);
    }

    private static void Name(Stream stream,string name)
    {
        Write(stream,name.Length);
        stream.Write(Encoding.ASCII.GetBytes(name));
    }

    private static int[] Get(Item item,string key,int count)
    {
        var result=item.Values.GetValueOrDefault(key);
        Need(result!=null && result.Length==count,"Missing or invalid "+key);
        return result!;
    }

    private Item At(int id)
    {
        Need(id>0 && id<items.Count,"Missing object");
        return items[id];
    }

    private Item[] Actions()
    {
        var containers=items.Where(o=>o.Name=="hkaAnimationContainer").ToArray();
        Need(containers.Length==1,"Animation container count");
        var ids=Get(containers[0],"animations",3);
        var refs=Get(containers[0],"bindings",3);
        Need(ids.Distinct().Count()==3 && refs.Distinct().Count()==3,"Shared clips");
        for(int i=0;i<3;i++)
        {
            var binding=At(refs[i]);
            Need(binding.Name=="hkaAnimationBinding" && Get(binding,"animation",1)[0]==ids[i],"Binding order");
            if(i!=2) continue;
            Need(!binding.Values.ContainsKey("floatTrackToFloatSlotIndices") &&
                !binding.Values.ContainsKey("blendHint"),"Extra binding channels");
            if(binding.Values.ContainsKey("transformTrackToBoneIndices"))
                Need(Get(binding,"transformTrackToBoneIndices",Bones).SequenceEqual(Enumerable.Range(0,Bones)),"Bone mapping");
        }
        return ids.Select(At).ToArray();
    }

    private byte[] Replace(byte[] poses)
    {
        Need(poses.Length==Frames*Bones*48,"Pose size");
        var original=Actions();
        var action=original[2];
        Need(action.Name is Interleaved or "hkaSplineCompressedAnimation" or "hkaDeltaCompressedAnimation",
            "Unsupported action type");
        Need(Get(action,"numberOfTransformTracks",1)[0]==Bones &&
            !action.Values.ContainsKey("numberOfFloatTracks") && !action.Values.ContainsKey("extractedMotion"),"Action channels");
        int duration=Get(action,"duration",2)[0];
        Need(BitConverter.ToSingle(data,duration) is >0 and <120,"Action duration");
        var annotations=action.Values.GetValueOrDefault("annotationTracks") ?? [];
        Need(annotations.Length<=Bones && annotations.All(id=>At(id).Name=="hkaAnnotationTrack"),"Annotation layout");
        int baseId=classes.FindIndex(c=>c.Name=="hkaAnimation");
        Need(baseId>0 && classes[baseId].Fields.Select(f=>f.Name).SequenceEqual(new[]{
            "memSizeAndFlags","referenceCount","type","duration","numberOfTransformTracks",
            "numberOfFloatTracks","extractedMotion","annotationTracks"}),"Animation schema");
        using var output=new MemoryStream();
        output.Write(data,0,schemaEnd);
        int type=classes.FindIndex(c=>c.Name==Interleaved);
        if(type<0)
        {
            // Adding three literals would shift any later object-to-object string references.
            Need(!bodyStringReference,"Shared object strings");
            type=classes.Count;
            Write(output,2); Name(output,Interleaved); Write(output,0); Write(output,baseId); Write(output,2);
            Name(output,"transforms"); Write(output,22); Name(output,"floats"); Write(output,19);
        }
        output.Write(data,schemaEnd,action.Start-schemaEnd);
        Write(output,4); Write(output,type);
        output.WriteByte(annotations.Length==0?(byte)0x1c:(byte)0x9c);
        output.WriteByte(1);
        Write(output,1);
        output.Write(data,duration,4); // Keep the original action window and PAP timeline.
        Write(output,Bones);
        if(annotations.Length>0)
        {
            Write(output,annotations.Length);
            foreach(int id in annotations) Write(output,id);
        }
        Write(output,Frames*Bones);
        output.Write(poses);
        output.Write(data,action.End,pos-action.End);
        var result=output.ToArray();
        var verify=new HoundStretch(result).Actions();
        for(int i=0;i<2;i++)
            Need(data.AsSpan(original[i].Start,original[i].End-original[i].Start)
                .SequenceEqual(result.AsSpan(verify[i].Start,verify[i].End-verify[i].Start)),"Motion changed");
        Need(verify[2].Name==Interleaved && Get(verify[2],"transforms",2)[1]==poses.Length,"Stretch verification");
        return result;
    }

    internal static byte[] Merge(byte[] tag,byte[] poses)
    {
        var reader=new HoundStretch(tag);
        try { return reader.Replace(poses); }
        catch (InvalidDataException ex)
        {
            // Fixed schema metadata only. Never include binding names or paths.
            throw new InvalidDataException($"{ex.Message} ({reader.classes.Count-1} classes, {reader.items.Count-1} objects)");
        }
    }
}
