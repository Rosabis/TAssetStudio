#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
namespace AssetStudio
{
    public sealed partial class SkinnedMeshRenderer
    {
        private const int PPtrSize = 12;
        private const int MaxBones = 10000;
        private const int MaxBlendWeights = 100000;

        private sealed class LayoutAInfo
        {
            public bool Valid;
            public int BoneCount;
            public int BonesEnd;
            public int RemainingBytes;
            public bool RootPPtrPlausible;
            public bool AllBonePPtrsPlausible;
        }

        private static LayoutAInfo AnalyzeLayoutA(byte[] raw)
        {
            var r = new LayoutAInfo();
            if (raw == null || raw.Length < 16) return r;
            r.RootPPtrPlausible = IsPPtrPlausible(raw, 0);
            int numBones = ReadInt32LE(raw, 12);
            r.BoneCount = numBones;
            if (numBones < 0 || numBones > MaxBones) return r;
            long bonesEnd = 16L + (long)numBones * PPtrSize;
            if (bonesEnd > raw.Length) return r;
            r.BonesEnd = (int)bonesEnd;
            bool all = true;
            for (int i = 0; i < numBones; i++)
                if (!IsPPtrPlausible(raw, 16 + i * PPtrSize)) { all = false; break; }
            r.AllBonePPtrsPlausible = all;
            r.RemainingBytes = raw.Length - r.BonesEnd;
            // Known Unity 6 tails are 4-byte aligned but vary in size (44, 48, 52, ...).
            if ((r.RemainingBytes & 3) != 0) return r;
            r.Valid = r.RootPPtrPlausible && r.AllBonePPtrsPlausible;
            return r;
        }

        private sealed class LayoutBInfo
        {
            public bool Valid;
            public bool ExactEnd;
            public int BoneCount;
            public int BlendCount;
            public int FinalOffset;
            public bool RootPPtrPlausible;
            public bool AllBonePPtrsPlausible;
        }

        private static LayoutBInfo AnalyzeLayoutB(byte[] raw)
        {
            var r = new LayoutBInfo();
            if (raw == null || raw.Length < 4) return r;
            int cursor = 0;
            int numBones = ReadInt32LE(raw, cursor);
            r.BoneCount = numBones;
            cursor += 4;
            if (numBones < 0 || numBones > MaxBones) return r;
            long bonesEnd = cursor + (long)numBones * PPtrSize;
            if (bonesEnd > raw.Length) return r;
            bool all = true;
            for (int i = 0; i < numBones; i++)
                if (!IsPPtrPlausible(raw, cursor + i * PPtrSize)) { all = false; break; }
            r.AllBonePPtrsPlausible = all;
            cursor = (int)bonesEnd;
            if (!CanRead(raw, cursor, 4)) return r;
            int blendCount = ReadInt32LE(raw, cursor);
            r.BlendCount = blendCount;
            cursor += 4;
            if (blendCount < 0 || blendCount > MaxBlendWeights) return r;
            long blendEnd = cursor + (long)blendCount * 4;
            if (blendEnd > raw.Length) return r;
            cursor = (int)blendEnd;
            if (!CanRead(raw, cursor, PPtrSize)) return r;
            r.RootPPtrPlausible = IsPPtrPlausible(raw, cursor);
            cursor += PPtrSize;
            if (!CanRead(raw, cursor, 24)) return r; // AABB
            cursor += 24;
            if (!CanRead(raw, cursor, 1)) return r; // DirtyAABB
            cursor++;
            cursor = (cursor + 3) & ~3;
            if (cursor > raw.Length) return r;
            r.FinalOffset = cursor;
            r.ExactEnd = cursor == raw.Length;
            r.Valid = r.RootPPtrPlausible && r.AllBonePPtrsPlausible;
            return r;
        }

        private static bool IsPPtrPlausible(byte[] data, int offset)
        {
            if (!CanRead(data, offset, 4)) return false;
            int fileId = ReadInt32LE(data, offset);
            return fileId >= -1 && fileId <= 100000;
        }

        private static bool CanRead(byte[] data, int offset, int count)
        {
            return data != null && offset >= 0 && count >= 0 && (long)offset + count <= data.Length;
        }

        private static int Align4(int value) => (value + 3) & ~3;

        private static uint ReadUInt32LE(byte[] data, int offset) =>
            (uint)data[offset] | ((uint)data[offset + 1] << 8) | ((uint)data[offset + 2] << 16) | ((uint)data[offset + 3] << 24);

        private static int ReadInt32LE(byte[] data, int offset) => unchecked((int)ReadUInt32LE(data, offset));

        private static byte[] ReadRange(ObjectReader reader, long start, long end)
        {
            if (end < start || end - start > 4 * 1024 * 1024 || end > reader.BaseStream.Length)
                throw new InvalidDataException("Invalid SkinnedMeshRenderer payload range.");
            var result = new byte[(int)(end - start)];
            long saved = reader.Position;
            try
            {
                reader.Position = start;
                reader.BaseStream.ReadExactly(result);
            }
            finally { reader.Position = saved; }
            return result;
        }

        private void ParseUnity6LayoutA(ObjectReader reader, long objectEnd)
        {
            m_RootBone = new PPtr<Transform>(reader);
            int numBones = reader.ReadInt32();
            if (numBones < 0 || numBones > MaxBones)
                throw new InvalidDataException("Invalid Unity 6 Layout A bone count.");
            m_Bones = new List<PPtr<Transform>>(numBones);
            for (int i = 0; i < numBones; i++) m_Bones.Add(new PPtr<Transform>(reader));
            if (reader.Position > objectEnd)
                throw new InvalidDataException("Unity 6 Layout A exceeded ObjectEnd.");
            // Layout A has a variable, undocumented tail. Preserve proven data and consume the object.
            m_BlendShapeWeights = Array.Empty<float>();
            reader.Position = objectEnd;
        }

        private void ParseUnity6LayoutB(ObjectReader reader, long objectEnd)
        {
            int numBones = reader.ReadInt32();
            if (numBones < 0 || numBones > MaxBones)
                throw new InvalidDataException("Invalid Unity 6 Layout B bone count.");
            m_Bones = new List<PPtr<Transform>>(numBones);
            for (int i = 0; i < numBones; i++) m_Bones.Add(new PPtr<Transform>(reader));
            int blendCount = reader.ReadInt32();
            if (blendCount < 0 || blendCount > MaxBlendWeights)
                throw new InvalidDataException("Invalid Unity 6 Layout B blend count.");
            m_BlendShapeWeights = new float[blendCount];
            for (int i = 0; i < blendCount; i++) m_BlendShapeWeights[i] = reader.ReadSingle();
            m_RootBone = new PPtr<Transform>(reader);
            m_AABB = new AABB(reader);
            m_DirtyAABB = reader.ReadBoolean();
            reader.AlignStream();
            if (reader.Position != objectEnd)
                throw new InvalidDataException("Unity 6 Layout B did not close at ObjectEnd.");
        }

    }
}
#endif
