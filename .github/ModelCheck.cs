using System;
using System.Collections.Generic;
using System.IO;
using AssetStudio;
using AssetStudioGUI;

internal sealed class ModelCheck : IImported
{
    public ImportedFrame RootFrame { get; } = new() { Name = "Root", LocalScale = Vector3.One, LocalPosition = new Vector3(3, 0, 0) };
    public List<ImportedMesh> MeshList { get; } = new();
    public List<ImportedMaterial> MaterialList { get; } = new();
    public List<ImportedTexture> TextureList { get; } = new();
    public List<ImportedKeyframedAnimation> AnimationList { get; } = new();
    public List<ImportedMorph> MorphList { get; } = new();

    public static void Check(string temp)
    {
        var model = new ModelCheck();
        model.RootFrame.AddChild(new ImportedFrame { Name = "Child", LocalScale = new Vector3(2, 1, 1) });
        var mesh = new ImportedMesh
        {
            Path = "Root/Child",
            VertexList = [new() { Vertex = new Vector3(1, 0, 0) }, new() { Vertex = new Vector3(0, 1, 0) }, new()],
            SubmeshList = [new() { FaceList = [new() { VertexIndices = [0, 1, 2] }] }]
        };
        model.MeshList.Add(mesh);
        var path = Path.Combine(temp, "obj");
        SceneObj.ExportObj(path, model);
        var result = File.ReadAllText(Path.Combine(path, "model.obj"));
        if (!result.Contains("v 5 0 0") || !result.Contains("f 1/1 2/2 3/3") || !File.Exists(Path.Combine(path, "model.mtl")))
            throw new Exception("OBJ transform or index mismatch");
        var asset = new AssetItem(new AssetStudio.Object { type = ClassIDType.TextAsset, m_PathID = -42, byteSize = 12 }) { Text = "foo[1]" };
        if (!AssetSearch.Compile("query:type=TextAsset;id=-42;minsize=12;-name=icon")(asset) ||
            !AssetSearch.Compile("text:foo[1]")(asset) || AssetSearch.Compile("-regex:foo")(asset))
            throw new Exception("Asset search mismatch");
        try { AssetSearch.Compile("query:width=bad"); throw new Exception("Bad query accepted"); }
        catch (ArgumentException) { }
    }
}
