using System.Collections.Generic;

namespace AssetStudio
{
    public class StaticBatchInfo
    {
        public ushort firstSubMesh;
        public ushort subMeshCount;

        public StaticBatchInfo() { }

        public StaticBatchInfo(ObjectReader reader)
        {
            firstSubMesh = reader.ReadUInt16();
            subMeshCount = reader.ReadUInt16();
        }
    }

    public abstract class Renderer : Component
    {
        public bool m_Enabled = true;
        public ushort m_LightmapIndex = ushort.MaxValue;
        public Vector4 m_LightmapTilingOffset;
        public List<PPtr<Material>> m_Materials;
        public StaticBatchInfo m_StaticBatchInfo;
        public uint[] m_SubsetIndices;

        protected Renderer() { }

        private bool newHeader;
        private static bool CheckHeader(ObjectReader reader, int offset)
        {
            var pos = reader.Position;
            short value = 0;
            while (value != -1 && reader.Position <= pos + offset) value = reader.ReadInt16();
            bool result = reader.Position - pos == offset;
            reader.Position = pos;
            return result;
        }

        protected Renderer(ObjectReader reader) : base(reader)
        {
            var renderProfile = reader.assetsFile.assetsManager.Options.Profile;
            if (version < 5) //5.0 down
            {
                if (version >= (1, 5))
                {
                    m_Enabled = reader.ReadBoolean();
                    if (version >= (2, 0))
                    {
                        var m_CastShadows = reader.ReadBoolean();
                        var m_ReceiveShadows = reader.ReadBoolean();
                        if (version >= (2, 1))
                        {
                            m_LightmapIndex = reader.ReadByte();
                        }
                    }
                }
            }
            else //5.0 and up
            {
                if (version >= (5, 4)) //5.4 and up
                {
                    if (renderProfile.IsGIGroup()) newHeader = CheckHeader(reader, 0x1A);
                    if (renderProfile.IsBH3()) newHeader = CheckHeader(reader, 0x12);
                    m_Enabled = reader.ReadBoolean();
                    var m_CastShadows = reader.ReadByte();
                    var m_ReceiveShadows = reader.ReadByte();
                    if (renderProfile == GameProfile.CODM)
                    {
                        reader.ReadByte(); // m_ReceiveNoSSShadows
                        reader.ReadByte(); // m_DynamicShadows
                    }
                    if (version >= (2017, 2)) //2017.2 and up
                    {
                        var m_DynamicOccludee = reader.ReadByte();
                    }
                    if (renderProfile.IsBH3())
                    {
                        reader.ReadByte(); // m_AllowHalfResolution
                        reader.ReadByte(); // m_EnableGpuQuery
                    }
                    if (renderProfile.IsGIGroup())
                    {
                        reader.ReadByte(); // m_ReceiveDecals
                        reader.ReadByte(); // m_EnableShadowCulling
                        reader.ReadByte(); // m_EnableGpuQuery
                        reader.ReadByte(); // m_AllowHalfResolution
                        reader.ReadByte(); // m_IsRainOccluder
                        reader.ReadByte(); // m_IsDynamicAOOccluder
                        if (renderProfile == GameProfile.GenshinImpact)
                        {
                            reader.ReadByte(); // HQ dynamic AO
                            reader.ReadByte(); // cloud object
                            reader.ReadByte(); // interior volume
                            if (newHeader)
                            {
                                reader.ReadByte(); reader.ReadByte(); reader.ReadByte();
                            }
                            else
                            {
                                reader.ReadByte(); // use tessellation
                            }
                        }
                    }
                    if (version >= 2021) //2021.1 and up
                    {
                        var m_StaticShadowCaster = reader.ReadByte();
                        if (reader.assetsFile.assetsManager.Options.Profile == GameProfile.ArknightsEndfield)
                        {
                            reader.ReadByte(); // realtime shadow caster
                            reader.ReadByte(); // submesh mode
                            reader.ReadByte(); // character index
                        }
                    }
                    var m_MotionVectors = reader.ReadByte();
                    var m_LightProbeUsage = reader.ReadByte();
                    var m_ReflectionProbeUsage = reader.ReadByte();
                    if (version >= (2019, 3)) //2019.3 and up
                    {
                        var m_RayTracingMode = reader.ReadByte();
                    }
                    if (version >= 2020 && renderProfile != GameProfile.ZenlessZoneZero) //2020.1 and up
                    {
                        var m_RayTraceProcedural = reader.ReadByte();
                    }
                    if (version.IsTuanjie) //2022.3.2t3(1.0.0) and up
                    {
                        var m_virtualGeometry = reader.ReadByte();
                        if (version < (2022, 3, 62, 2)) //2022.3.62t2(1.8.0) down
                        {
                            var m_virtualGeometryShadow = reader.ReadByte();
                        }
                        if (version >= (2022, 3, 48, 3)) //2022.3.48t3(1.4.0) and up
                        {
                            reader.AlignStream();
                            var m_ShadingRate = reader.ReadByte();
                            if (version >= (2022, 3, 61)) //2022.3.61t1(1.6.0) and up
                            {
                                var m_ForceDisableGRD = reader.ReadByte();
                            }
                            if (version >= (2022, 3, 62, 12)) //2022.3.62t12(1.10.0) and up
                            {
                                var m_ForceDisableSmallMeshCull = reader.ReadByte();
                            }
                        }
                    }
                    if (version >= (2023, 2)) //2023.2 and up
                    {
                        var m_RayTracingAccelStructBuildFlagsOverride = reader.ReadByte();
                        var m_RayTracingAccelStructBuildFlags = reader.ReadByte();
                    }
                    if (version >= (2023, 3)) //2023.3 and up
                    {
                        var m_SmallMeshCulling = reader.ReadByte();
                    }
                    reader.AlignStream();
                    if (version >= (6000, 2)) //6000.2 and up
                    {
                        var m_ForceMeshLod = reader.ReadInt16();
                        reader.AlignStream();
                        var m_MeshLodSelectionBias = reader.ReadSingle();
                    }
                    if (renderProfile.IsGIGroup()) reader.ReadByte(); // m_MeshShowQuality
                }
                else
                {
                    m_Enabled = reader.ReadBoolean();
                    reader.AlignStream();
                    var m_CastShadows = reader.ReadByte();
                    var m_ReceiveShadows = reader.ReadBoolean();
                    reader.AlignStream();
                }

                if (version >= 2018 || version >= 5 && renderProfile.IsBH3() && newHeader) //2018 and up
                {
                    var m_RenderingLayerMask = reader.ReadUInt32();
                }

                if (version >= (2018, 3)) //2018.3 and up
                {
                    var m_RendererPriority = reader.ReadInt32();
                }

                m_LightmapIndex = reader.ReadUInt16();
                var m_LightmapIndexDynamic = reader.ReadUInt16();
            }

            if (version >= 3) //3.0 and up
            {
                m_LightmapTilingOffset = reader.ReadVector4();
            }

            if (version >= 5 && reader.assetsFile.assetsManager.Options.Profile != GameProfile.CODM)
            {
                var m_LightmapTilingOffsetDynamic = reader.ReadVector4();
            }

            if (renderProfile.IsGIGroup())
            {
                reader.ReadSingle(); // view distance ratio
                reader.ReadSingle(); // shader lod distance ratio
            }

            var m_MaterialsSize = reader.ReadInt32();
            m_Materials = new List<PPtr<Material>>();
            for (var i = 0; i < m_MaterialsSize; i++)
            {
                m_Materials.Add(new PPtr<Material>(reader));
            }
            if (reader.version < (2, 1)) //2.1 down
                return;

            if (version < 3) //3.0 down
            {
                //var unk = reader.ReadVector3(); //unity-iphone 1.7
                m_LightmapTilingOffset = reader.ReadVector4();
                if (m_LightmapTilingOffset.W > 0) //if unity-iphone 1.7
                    m_LightmapTilingOffset = reader.ReadVector3();
            }
            else //3.0 and up
            {
                if (version >= (5, 5)) //5.5 and up
                {
                    m_StaticBatchInfo = new StaticBatchInfo(reader);
                }
                else
                {
                    m_SubsetIndices = reader.ReadUInt32Array();
                }

                var m_StaticBatchRoot = new PPtr<Transform>(reader);
            }

            if (renderProfile.IsGIGroup()) reader.ReadInt32(); // m_MatLayers

            if (version >= (5, 4)) //5.4 and up
            {
                var m_ProbeAnchor = new PPtr<Transform>(reader);
                var m_LightProbeVolumeOverride = new PPtr<GameObject>(reader);
            }
            else if (version >= (3, 5)) //3.5 - 5.3
            {
                var m_UseLightProbes = reader.ReadBoolean();
                reader.AlignStream();

                if (version >= 5) //5.0 and up
                {
                    var m_ReflectionProbeUsage = reader.ReadInt32();
                }

                var m_LightProbeAnchor = new PPtr<Transform>(reader); //5.0 and up m_ProbeAnchor
            }

            if (version >= (4, 3)) //4.3 and up
            {
                if (version == (4, 3) //4.3.x
                    || (version == (5, 6, 0) && version.IsBeta) //5.6.0bx
                    || (version == (5, 6, 0) && version.Build < 3)) //5.6.0f1 - 5.6.0f2
                {
                    var m_SortingLayer = reader.ReadInt16();
                }
                else
                {
                    var m_SortingLayerID = reader.ReadInt32();
                }

                if (version > (5, 6, 0) || (version >= (5, 6, 0, 3) && !version.IsBeta)) //5.6.0f3 and up
                {
                    var m_SortingLayer = reader.ReadInt16();
                }

                var m_SortingOrder = reader.ReadInt16();
                reader.AlignStream();
                if (renderProfile == GameProfile.LoveAndDeepspace &&
                    (serializedType.MatchHex("452B962AFB9E0E6E86A3CB4017CFDB79") ||
                     serializedType.MatchHex("0442BB7C00A4467611FB547EC15733")))
                {
                    _ = new PPtr<Object>(reader); // RuntimeVirtualTexture
                }
                if (renderProfile.IsGIGroup() || renderProfile.IsBH3())
                {
                    reader.ReadBoolean(); // m_UseHighestMip
                    reader.AlignStream();
                }
                if (renderProfile.IsSR())
                {
                    reader.ReadUInt32(); // RenderFlag
                }
            }

            if (version >= (6000, 3) || version >= 6000 && reader.assetsFile.assetsManager.Options.Profile == GameProfile.DBLegends)
            {
                var m_MaskInteraction = reader.ReadInt32();
            }
        }
    }
}
