#nullable enable annotations
using System;
using System.IO;
using System.Text;

namespace ARafiReborn;

// Read only the metadata region of a Windows v6 MDL. Layout reference:
// https://github.com/Ottermandias/Penumbra.GameData/tree/main/Files/Models
public static class ModelV6
{
    public static string Describe(byte[]? bytes)
    {
        if (bytes == null || bytes.Length < 68 || BitConverter.ToUInt32(bytes) != 0x01000006)
            return "Unsupported header";
        var stage = "header";
        var result = new StringBuilder("MDL v6");
        try
        {
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream);
            stream.Position = 4;
            long end = 68L + reader.ReadUInt32() + reader.ReadUInt32();
            void Skip(long count)
            {
                if (count < 0 || stream.Position + count > end) throw new InvalidDataException();
                stream.Position += count;
            }
            if (end > bytes.Length || end <= 68) throw new InvalidDataException();
            int declarations = reader.ReadUInt16();
            int materials = reader.ReadUInt16();
            stream.Position = 68;
            Skip(136 * declarations);
            stage = "string table";
            Skip(4);
            var length = reader.ReadUInt32();
            if (length > 1048576 || stream.Position + length + 56 > end) throw new InvalidDataException();
            var strings = reader.ReadBytes((int)length);
            var header = reader.ReadBytes(56);
            int Count(int offset) => BitConverter.ToUInt16(header, offset);
            int bones = Count(12), tables = Count(14);
            if (bones is < 1 or > 256 || materials != Count(10) || materials > 64)
                throw new InvalidDataException();
            stage = "name offsets";
            // Element IDs, three LODs, optional extra LODs, meshes and submeshes.
            Skip(32 * Count(24) + 180 + ((header[27] & 16) != 0 ? 120 : 0));
            Skip(36 * Count(4) + 4 * Count(6) + 20 * header[26] + 16 * Count(8) + 12 * Count(38));
            string Names(int count)
            {
                var offsets = new uint[count];
                for (int i = 0; i < count; i++)
                {
                    uint offset = reader.ReadUInt32();
                    if (stream.Position > end || offset >= strings.Length || (offset > 0 && strings[offset - 1] != 0))
                        throw new InvalidDataException();
                    offsets[i] = offset;
                }
                return Report.Names(strings, offsets);
            }
            result.Append("\nMaterials: ").Append(Names(materials));
            result.Append("\nBones in model order: ").Append(Names(bones));
            stage = "bone tables";
            // Each v6 entry points into a shared pool of 16-bit indices.
            Skip(4 * tables + 2 * Count(44));
            Skip(16 * Count(16) + 12 * Count(18) + 4 * Count(20));
            Skip(reader.ReadUInt32());
            Skip(reader.ReadByte());
            stage = "bounds";
            if (stream.Position + 32L * (4 + bones) > end) throw new InvalidDataException();
            string Box()
            {
                float[] vector() => [reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()];
                return Report.Bounds(vector(), vector());
            }
            Skip(32);
            result.Append("\nModel ").Append(Box());
            Skip(64);
            for (int i = 0; i < Math.Min(32, bones); ++i)
                result.Append("\nBone ").Append(i).Append(' ').Append(Box());
            return result.ToString();
        }
        catch (IOException) { }
        catch (InvalidDataException) { }
        return result.Append("\nIncomplete at ").Append(stage).ToString();
    }
}
