using System.Text.Json;

namespace AssetStudio
{
    public sealed class MeshRenderer : Renderer
    {
        public PPtr<Mesh> m_AdditionalVertexStreams;
        public PPtr<Mesh> m_EnlightenVertexStream;
        public MeshRenderer() { }

        public MeshRenderer(ObjectReader reader, JsonSerializerOptions jsonOptions)
        {
            this.CopyObjectDataFromReader(reader);
            var parsedAsset = JsonSerializer.Deserialize<MeshRenderer>(TypeTreeHelper.ReadTypeByteArray(reader), jsonOptions);
            m_GameObject = parsedAsset.m_GameObject;
            m_AdditionalVertexStreams = parsedAsset.m_AdditionalVertexStreams;
            m_EnlightenVertexStream = parsedAsset.m_EnlightenVertexStream;
            m_Materials = parsedAsset.m_Materials;
            m_Enabled = parsedAsset.m_Enabled;
            m_LightmapIndex = parsedAsset.m_LightmapIndex;
            m_LightmapTilingOffset = parsedAsset.m_LightmapTilingOffset;
            m_StaticBatchInfo = parsedAsset.m_StaticBatchInfo;
            m_SubsetIndices = parsedAsset.m_SubsetIndices;
        }

        public MeshRenderer(ObjectReader reader) : base(reader)
        {
            if (version >= 2018 && reader.Remaining >= 12) m_AdditionalVertexStreams = new PPtr<Mesh>(reader);
            if (version >= 6000 && reader.Remaining >= 12) m_EnlightenVertexStream = new PPtr<Mesh>(reader);

        }
    }
}
