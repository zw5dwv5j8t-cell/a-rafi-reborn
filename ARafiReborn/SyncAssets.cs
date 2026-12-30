using System;
using System.IO;
using System.Security.Cryptography;

namespace ARafiReborn;

// Lightless indexes local replacements under the Penumbra mod root. Keep files
// available after redraw/removal, since paired clients may still be fetching them.
public static class SyncAssets
{
    public static string Store(string root, string name, byte[] bytes)
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root) || !Directory.Exists(root))
            throw new DirectoryNotFoundException();
        if (name is not ("Rafi.mdl" or "Shepherd.mdl" or "Coat.tex" or "Flat.tex" or "Matte.tex" or "FurMask.tex") || bytes.Length == 0)
            throw new InvalidDataException();
        var folder = Directory.CreateDirectory(Path.Combine(root, "ARafiReborn.Generated"));
        if ((folder.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException();
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var path = Path.Combine(folder.FullName, hash + Path.GetExtension(name));
        if (!File.Exists(path))
        {
            var temp = Path.Combine(folder.FullName, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    stream.Write(bytes);
                File.Move(temp, path);
            }
            finally { File.Delete(temp); }
        }
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
            new FileInfo(path).Length != bytes.Length || !File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
            throw new InvalidDataException();
        return path;
    }
}
