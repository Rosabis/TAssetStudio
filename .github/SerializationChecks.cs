using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AssetStudio;

internal static class SerializationChecks
{
    public static void Main()
    {
        CheckUnity6SkinLayouts();
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            foreach (bool large in new[] { false, true })
            foreach (bool big in new[] { false, true })
            {
                var manager = new AssetsManager();
                var original = Fixture(large, big);
                using var reader = new FileReader("fixture.assets", new MemoryStream(original));
                var file = new SerializedFile(reader, manager);
                if (large && !big)
                {
                    CheckGameLayout(file, GameProfile.CODM);
                    CheckGameLayout(file, GameProfile.DBLegends);
                    CheckProfileFields(file);
                    CheckCatalog(directory.FullName);
                    ModelCheck.Check(directory.FullName);
                    string sessionPath = Path.Combine(directory.FullName, "session.assets");
                    File.WriteAllBytes(sessionPath, original);
                    using var session = new AssetStudioCore.AssetSession();
                    session.Open([sessionPath]);
                    CheckHandles(sessionPath);
                    var badMap = Path.Combine(directory.FullName, "bad-map.json");
                    File.WriteAllText(badMap, "{\"cab\":\"../outside\"}");
                    try { DependencyMap.Load(badMap); throw new Exception("Escaping dependency accepted"); }
                    catch (InvalidDataException) { }
                    byte[] data = new byte[20];
                    if (session.Objects.Count != 2 || session.ReadRaw(1, data) != data.Length || !data.SequenceEqual(original.Skip(264)))
                        throw new Exception("Unexpected session data");
                    if (Environment.GetEnvironmentVariable("TAS_FIXTURE") is string fixture)
                        File.WriteAllBytes(fixture, original);
                }
                var prefix = Path.Combine(directory.FullName, $"{large}-{big}");
                file.SaveAs(prefix + ".copy");
                if (!File.ReadAllBytes(prefix + ".copy").SequenceEqual(original)) throw new Exception("Copy modified serialized data");
                long saved = reader.Position;
                using var replacement = new MemoryStream(new byte[15]);
                replacement.Position = 3;
                file.SaveAs(prefix, new Dictionary<long, Stream> { [1] = replacement });
                if (reader.Position != saved || replacement.Position != 3) throw new Exception("Source position changed");
                using var result = new FileReader(prefix);
                var reopened = new SerializedFile(result, manager);
                if (reopened.header.m_FileSize != result.BaseStream.Length || reopened.m_Objects[0].byteSize != 15 || reopened.m_Objects[1].byteStart != 272)
                    throw new Exception("Object table not relocated");
                var obj = new AssetStudio.Object(new ObjectReader(result, reopened, reopened.m_Objects[1]));
                if (!obj.GetRawData().SequenceEqual(original.Skip(264))) throw new Exception("Follow-on object changed");
                try { file.SaveAs(prefix); throw new Exception("Existing output overwritten"); }
                catch (IOException) { }
                string missing = prefix + ".missing";
                try { file.SaveAs(missing, new Dictionary<long, Stream> { [100] = replacement }); throw new Exception("Unknown PathID accepted"); }
                catch (InvalidDataException) { }
                if (File.Exists(missing)) throw new Exception("Partial output was published");
            }
        }
        finally { directory.Delete(true); }
        Console.WriteLine("TAssetStudio managed checks passed.");
    }

    private static unsafe void CheckHandles(string path)
    {
        delegate* unmanaged<byte*, int, long> open = &TAssetStudio.NativeExports.Open;
        delegate* unmanaged<long, int, TAssetStudio.NativeExports.Entry*, int, int> list = &TAssetStudio.NativeExports.List;
        delegate* unmanaged<long, int, byte*, int, int> read = &TAssetStudio.NativeExports.Read;
        delegate* unmanaged<long, int> close = &TAssetStudio.NativeExports.Close;
        var name = Encoding.UTF8.GetBytes(path);
        fixed (byte* pointer = name)
        {
            var first = open(pointer, name.Length);
            var second = open(pointer, name.Length);
            if (first == 0 || second == 0 || first == second) throw new Exception("Failed to open independent contexts");
            TAssetStudio.NativeExports.Entry entry;
            byte* data = stackalloc byte[20];
            foreach (var handle in new[] { first, second })
            {
                if (list(handle, 1, &entry, 1) != 1 || entry.PathId != 2 || entry.Size != 20 ||
                    read(handle, 1, data, 19) != -2 || read(handle, 1, data, 20) != 20 || data[16] != 7 ||
                    close(handle) != 0 || read(handle, 1, data, 20) != -1) throw new Exception("Native adapter check failed");
            }
        }
    }

    private static void CheckProfileFields(SerializedFile file)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        using var reader = new EndianBinaryReader(buffer, EndianType.LittleEndian);
        ObjectReader Read() => new(reader, file, new ObjectInfo { byteSize = (uint)buffer.Length });
        file.version = new UnityVersion(2020, 3);
        file.assetsManager.Options.Profile = GameProfile.ExAstris;
        writer.Write(new byte[16]); writer.Write(3); writer.Write(0L);
        buffer.Position = 0;
        if (new GLTextureSettings(Read()).m_WrapMode != 3 || buffer.Position != 28) throw new Exception("ExAstris sampler mismatch");
        buffer.SetLength(0);
        file.assetsManager.Options.Profile = GameProfile.ShiningNikki;
        writer.Write(new byte[16]); writer.Write(4); writer.Write(0);
        buffer.Position = 0;
        _ = new BlendShapeData(Read());
        if (buffer.Position != 24) throw new Exception("ShiningNikki blend-shape mismatch");
    }

    private static void CheckCatalog(string root)
    {
        var entry = new SerializedType { classID = 49, m_OldTypeHash = Enumerable.Repeat((byte)1, 16).ToArray(),
            m_Type = new TypeTree { m_Nodes = new() { new("TextAsset", "Base", 0, false), new("int", "value", 1, false) } } };
        var path = Path.Combine(root, "types.json");
        TypeTreeCatalog.Save(path, new[] { entry });
        TypeTreeCatalog.Load(path);
        if (TypeTreeCatalog.Resolve(entry)?.m_Nodes.Count != 2) throw new Exception("Type tree lookup failed");
        entry.m_OldTypeHash[0] = 2;
        if (TypeTreeCatalog.Resolve(entry) != null) throw new Exception("Matched wrong type hash");
        var rows = new[] { new ExportManifest("item", "foo", ClassIDType.TextAsset, -42, "source", 8, "things/TextAsset/000001", "Exported") };
        ExportManifest.Write(root, ManifestFormat.JSON, rows);
        ExportManifest.Write(root, ManifestFormat.XML, rows);
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "assets.json")));
        if (json.RootElement.GetProperty("Assets")[0].GetProperty("PathID").GetInt64() != -42 ||
            System.Xml.Linq.XDocument.Load(Path.Combine(root, "assets.xml")).Descendants("PathID").Single().Value != "-42")
            throw new Exception("Incorrect manifest ID");
    }

    private static void CheckUnity6SkinLayouts()
    {
        var type = typeof(SkinnedMeshRenderer);
        var analyzeA = type.GetMethod("AnalyzeLayoutA", BindingFlags.Static | BindingFlags.NonPublic);
        var analyzeB = type.GetMethod("AnalyzeLayoutB", BindingFlags.Static | BindingFlags.NonPublic);
        if (analyzeA == null || analyzeB == null) throw new Exception("Unity 6 layout analyzers missing");

        static byte[] Pointer(int fileId, long pathId)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(fileId);
            w.Write(pathId);
            return ms.ToArray();
        }

        static bool Flag(object info, string name) => (bool)info.GetType().GetField(name).GetValue(info);
        static int Number(object info, string name) => (int)info.GetType().GetField(name).GetValue(info);

        // Layout B: bone count, one bone PPtr, two blend weights, root PPtr, AABB, dirty flag.
        using (var b = new MemoryStream())
        {
            using (var w = new BinaryWriter(b)) { w.Write(1); w.Write(Pointer(0, 1)); w.Write(2); w.Write(1f); w.Write(2f); w.Write(Pointer(0, 2)); w.Write(new byte[24]); w.Write((byte)1); w.Write(new byte[3]); }
            var raw = b.ToArray();
            if (raw.Length != 68) throw new Exception("Layout B fixture size mismatch");
            object info = analyzeB.Invoke(null, new object[] { raw });
            if (!Flag(info, "Valid") || !Flag(info, "ExactEnd") || Number(info, "BoneCount") != 1 || Number(info, "BlendCount") != 2)
                throw new Exception("Unity 6 layout B not recognized");
        }

        // Layout A: root PPtr first, bone count, one bone PPtr, then a 44-byte tail.
        using (var a = new MemoryStream())
        {
            using (var w = new BinaryWriter(a)) { w.Write(Pointer(0, 3)); w.Write(1); w.Write(Pointer(0, 4)); w.Write(new byte[44]); }
            var raw = a.ToArray();
            object info = analyzeA.Invoke(null, new object[] { raw });
            if (!Flag(info, "Valid") || Number(info, "BoneCount") != 1 || Number(info, "RemainingBytes") != 44)
                throw new Exception("Unity 6 layout A not recognized");
        }

        // Malformed: implausible bone count must be rejected by B.
        var bad = new byte[] { 0xFF, 0xFF, 0xFF, 0x7F };
        object badB = analyzeB.Invoke(null, new object[] { bad });
        if ((bool)badB.GetType().GetField("Valid").GetValue(badB))
            throw new Exception("Implausible Unity 6 layout B accepted");
        // An implausible root pointer must be rejected by A.
        var badRoot = new byte[64];
        Array.Copy(new byte[] { 0xFF, 0xFF, 0xFF, 0x7F }, badRoot, 4);
        object badA = analyzeA.Invoke(null, new object[] { badRoot });
        if ((bool)badA.GetType().GetField("Valid").GetValue(badA))
            throw new Exception("Implausible Unity 6 layout A accepted");
    }

    private static void CheckGameLayout(SerializedFile file, GameProfile profile)
    {
        bool dbl = profile == GameProfile.DBLegends;
        file.version = new UnityVersion(dbl ? "6000.2.0f1" : "2020.3.1f1");
        file.assetsManager.Options.Profile = profile;
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        using var binary = new EndianBinaryReader(buffer, EndianType.LittleEndian);
        ObjectReader Reader(ClassIDType type) => new(binary, file, new ObjectInfo
        {
            classID = (int)type, byteSize = (uint)buffer.Length,
            serializedType = new SerializedType { m_OldTypeHash = new byte[16] }
        });

        writer.Write(new byte[12]); // GameObject pointer
        writer.Write(true);
        writer.Write(new byte[dbl ? 15 : 11]); // padded renderer flags
        if (dbl) writer.Write(new byte[8]); // aligned LOD and bias
        writer.Write(new byte[8]); // layer mask and priority
        writer.Write((ushort)7); writer.Write((ushort)0xffff);
        writer.Write(0.5f); writer.Write(new byte[dbl ? 28 : 12]);
        writer.Write(0); // materials
        writer.Write(new byte[4 + 3 * 12]); // batch, root, probe, volume
        writer.Write(new byte[dbl ? 12 : 8]); // sorting and mask
        writer.Write(0); writer.Write(42L);
        if (dbl) { writer.Write(0); writer.Write(43L); }
        var renderer = new MeshRenderer(Reader(ClassIDType.MeshRenderer));
        if (!renderer.m_Enabled || renderer.m_LightmapIndex != 7 || renderer.m_LightmapTilingOffset.X != 0.5f ||
            renderer.m_AdditionalVertexStreams.m_PathID != 42 || (dbl && renderer.m_EnlightenVertexStream?.m_PathID != 43) ||
            buffer.Position != buffer.Length) throw new Exception($"{profile} renderer layout mismatch");

    }

    private static byte[] Fixture(bool large, bool big)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        void I32(int value) => writer.Write(big ? BinaryPrimitives.ReverseEndianness(value) : value);
        void I64(long value) => writer.Write(big ? BinaryPrimitives.ReverseEndianness(value) : value);
        int headerSize = large ? 48 : 20;
        buffer.Position = headerSize;
        writer.Write(Encoding.ASCII.GetBytes("2020.3.1f1\0"));
        I32((int)BuildTarget.StandaloneWindows64);
        writer.Write(false);
        I32(1);
        I32((int)ClassIDType.TextAsset);
        writer.Write(false);
        writer.Write((short)-1);
        writer.Write(new byte[16]);
        I32(2);
        for (int i = 0; i < 2; i++)
        {
            while (buffer.Position % 4 != 0) writer.Write((byte)0);
            I64(i + 1);
            if (large) I64(i * 8); else I32(i * 8);
            I32(i == 0 ? 8 : 20);
            I32(0);
        }
        I32(0); I32(0);
        if (large) I32(0);
        writer.Write((byte)0);
        int metadata = (int)buffer.Position - headerSize;
        buffer.Position = 256;
        I64(0);
        I32(4);
        writer.Write(Encoding.ASCII.GetBytes("Test"));
        I32(8); I32(0); I32(7);
        buffer.Position = 0;
        bool metadataBig = big;
        big = true;
        I32(large ? 0 : metadata);
        I32(large ? 0 : (int)buffer.Length);
        I32(large ? 22 : 17);
        I32(large ? 0 : 256);
        writer.Write(metadataBig);
        writer.Write(new byte[3]);
        if (large) { I32(metadata); I64(buffer.Length); I64(256); I64(0); }
        return buffer.ToArray();
    }
}
