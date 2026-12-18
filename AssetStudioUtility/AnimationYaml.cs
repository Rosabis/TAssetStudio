#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace AssetStudio;

public static class AnimationYaml
{
    private static string Quote(string text) => JsonSerializer.Serialize(text ?? "");
    private static string Number(float n) => float.IsFinite(n) ? n.ToString("R", CultureInfo.InvariantCulture) :
        float.IsNaN(n) ? ".nan" : n < 0 ? "-.inf" : ".inf";
    private static string Value<T>(T value) => value switch
    {
        float n => Number(n),
        Vector3 v => $"{{x: {Number(v.X)}, y: {Number(v.Y)}, z: {Number(v.Z)}}}",
        Quaternion q => $"{{x: {Number(q.X)}, y: {Number(q.Y)}, z: {Number(q.Z)}, w: {Number(q.W)}}}",
        _ => throw new NotSupportedException()
    };

    public static string Convert(AnimationClip clip)
    {
        // Do not write an apparently valid clip with missing references or unsupported tracks.
        if (clip.m_PPtrCurves?.Count > 0 || clip.m_DiscreteCurves?.Count > 0 ||
            clip.m_FloatCurves?.Any(c => c.script is { m_PathID: not 0 }) == true ||
            clip.m_Events?.Any(e => e.objectReferenceParameter is { m_PathID: not 0 }) == true) return null;
        var rotations = clip.m_RotationCurves?.ToList() ?? [];
        var positions = clip.m_PositionCurves?.ToList() ?? [];
        var scales = clip.m_ScaleCurves?.ToList() ?? [];
        var eulers = clip.m_EulerCurves?.ToList() ?? [];
        var floats = clip.m_FloatCurves?.ToList() ?? [];
        foreach (var packed in clip.m_CompressedRotationCurves ?? [])
        {
            if (packed.m_Times.m_NumItems != packed.m_Values.m_NumItems || packed.m_Times.m_NumItems > 1000000) return null;
            var delta = packed.m_Times.UnpackInts();
            var values = packed.m_Values.UnpackQuats();
            var rotation = new AnimationCurve<Quaternion> { m_Curve = [], m_PreInfinity = packed.m_PreInfinity,
                m_PostInfinity = packed.m_PostInfinity, m_RotationOrder = 4 };
            int time = 0;
            for (int i = 0; i < delta.Length; i++)
            {
                time = checked(time + delta[i]);
                rotation.m_Curve.Add(new() { time = time * 0.01f, value = values[i] });
            }
            rotations.Add(new() { path = packed.m_Path, curve = rotation });
        }
        if (clip.m_MuscleClip?.m_Clip?.data is Clip data)
        {
            if (!ReadBindings(clip, data, positions, rotations, scales, eulers, floats)) return null;
        }
        else if (clip.m_MuscleClipSize != 0) return null;
        if (rotations.Count + positions.Count + scales.Count + eulers.Count + floats.Count == 0) return null;
        var output = new StringBuilder();
        void Line(string line) => output.Append(line).Append('\n');
        Line("%YAML 1.1"); Line("%TAG !u! tag:unity3d.com,2011:"); Line("--- !u!74 &7400000"); Line("AnimationClip:");
        Line("  m_ObjectHideFlags: 0"); Line("  m_Name: " + Quote(clip.m_Name)); Line("  serializedVersion: 6");
        Line("  m_Legacy: " + (clip.m_Legacy ? 1 : 0)); Line("  m_Compressed: 0"); Line("  m_UseHighQualityCurve: 1");
        float stop = clip.m_MuscleClip?.m_StopTime ?? 0;
        void Curve<T>(AnimationCurve<T> curve, string path, FloatCurve binding = null)
        {
            Line("  - curve:"); Line("      serializedVersion: 2"); Line("      m_Curve:" + (curve.m_Curve.Count == 0 ? " []" : ""));
            foreach (var key in curve.m_Curve)
            {
                Line("      - serializedVersion: 3"); Line("        time: " + Number(key.time));
                Line("        value: " + Value(key.value)); Line("        inSlope: " + Value(key.inSlope));
                Line("        outSlope: " + Value(key.outSlope)); Line("        tangentMode: 0");
                Line("        weightedMode: " + key.weightedMode); Line("        inWeight: " + Value(key.inWeight));
                Line("        outWeight: " + Value(key.outWeight));
                stop = Math.Max(stop, key.time);
            }
            Line("      m_PreInfinity: " + curve.m_PreInfinity); Line("      m_PostInfinity: " + curve.m_PostInfinity);
            Line("      m_RotationOrder: " + curve.m_RotationOrder);
            if (binding != null) Line("    attribute: " + Quote(binding.attribute));
            Line("    path: " + Quote(path));
            if (binding != null) { Line("    classID: " + (int)binding.classID); Line("    script: {fileID: 0}"); Line("    flags: " + binding.flags); }
        }
        void Header(string name, int count) => Line("  m_" + name + ":" + (count == 0 ? " []" : ""));
        Header("RotationCurves", rotations.Count);
        foreach (var c in rotations) Curve(c.curve, c.path);
        Header("CompressedRotationCurves", 0);
        foreach (var (name, list) in new[] { ("EulerCurves", eulers), ("PositionCurves", positions), ("ScaleCurves", scales) })
        {
            Header(name, list.Count);
            foreach (var c in list) Curve(c.curve, c.path);
        }
        Header("FloatCurves", floats.Count);
        foreach (var c in floats) Curve(c.curve, c.path, c);
        Header("PPtrCurves", 0); Line("  m_SampleRate: " + Number(clip.m_SampleRate)); Line("  m_WrapMode: " + clip.m_WrapMode);
        Line("  m_AnimationClipSettings:"); Line("    serializedVersion: 2");
        Line("    m_StartTime: " + Number(clip.m_MuscleClip?.m_StartTime ?? 0)); Line("    m_StopTime: " + Number(stop));
        Header("EditorCurves", 0); Header("EulerEditorCurves", 0); Header("Events", clip.m_Events?.Count ?? 0);
        foreach (var ev in clip.m_Events ?? [])
        {
            Line("  - time: " + Number(ev.time)); Line("    functionName: " + Quote(ev.functionName)); Line("    data: " + Quote(ev.data));
            Line("    objectReferenceParameter: {fileID: 0}"); Line("    floatParameter: " + Number(ev.floatParameter));
            Line("    intParameter: " + ev.intParameter); Line("    messageOptions: " + ev.messageOptions);
        }
        return output.ToString();
    }

    private static bool ReadBindings(AnimationClip source, Clip clip, List<Vector3Curve> positions,
        List<QuaternionCurve> rotations, List<Vector3Curve> scales, List<Vector3Curve> eulers, List<FloatCurve> floats)
    {
        if (clip.m_ACLClip != null || clip.m_StreamedClip == null || clip.m_DenseClip == null) return false;
        if (clip.m_StreamedClip.curveCount == 0 && clip.m_DenseClip.m_CurveCount == 0 && !(clip.m_ConstantClip?.data?.Length > 0)) return true;
        if (source.m_ClipBindingConstant == null && clip.m_Binding?.m_ValueArray == null) return false;
        var bindings = source.m_ClipBindingConstant ?? clip.ConvertValueArrayToGenericBinding();
        if (bindings?.genericBindings == null) return false;
        var names = new Dictionary<uint,string> { [0] = "" };
        var wanted = bindings.genericBindings.Select(b => b.path).Where(x => x != 0).ToHashSet();
        if (wanted.Count != 0 && source.assetsFile != null)
        {
            foreach (var obj in source.assetsFile.assetsManager.AssetsFileList.SelectMany(f => f.Objects).OfType<GameObject>())
            {
                var node = obj;
                string name = node.m_Name;
                for (int depth = 0; depth < 256; depth++)
                {
                    var bytes = Encoding.UTF8.GetBytes(name);
                    uint hash = SevenZip.CRC.CalculateDigest(bytes, 0, (uint)bytes.Length);
                    if (wanted.Remove(hash)) names.Add(hash, name);
                    if (wanted.Count == 0 || node.m_Transform?.m_Father?.TryGet(out var parent) != true || !parent.m_GameObject.TryGet(out node)) break;
                    name = node.m_Name + "/" + name;
                }
                if (wanted.Count == 0) break;
            }
        }
        var stream = clip.m_StreamedClip;
        var dense = clip.m_DenseClip;
        var constant = clip.m_ConstantClip?.data ?? [];
        if (dense.m_FrameCount < 0 || (dense.m_CurveCount != 0 && !(dense.m_SampleRate > 0)) ||
            (long)dense.m_FrameCount * dense.m_CurveCount != (dense.m_SampleArray?.Length ?? 0)) return false;
        var frames = stream.curveCount == 0 ? [] : stream.ReadData();
        var keys = frames.Skip(1).Take(Math.Max(0, frames.Count - 2)).SelectMany(frame => frame.keyList.Select(k => (frame.time, key:k))).ToLookup(x => x.key.index);
        int offset = 0;
        foreach (var binding in bindings.genericBindings)
        {
            var path = names.GetValueOrDefault(binding.path, "path_" + binding.path);
            string attribute = null;
            if (binding.typeID == ClassIDType.Animator && binding.customType == 8 && binding.attribute < (uint)HumanoidMuscleType.Last)
            {
                var muscle = ((HumanoidMuscleType)binding.attribute).Update(source.version);
                if (muscle >= HumanoidMuscleType.Last) return false;
                attribute = muscle.ToAttributeString();
            }
            else if (binding.typeID == ClassIDType.SkinnedMeshRenderer && source.assetsFile != null)
            {
                foreach (var mesh in source.assetsFile.assetsManager.AssetsFileList.SelectMany(file => file.Objects).OfType<Mesh>())
                {
                    var channel = mesh.m_Shapes?.channels?.FirstOrDefault(ch =>
                    {
                        var bytes = Encoding.UTF8.GetBytes("blendShape." + ch.name);
                        return ch.nameHash == binding.attribute || SevenZip.CRC.CalculateDigest(bytes, 0, (uint)bytes.Length) == binding.attribute;
                    });
                    if (channel != null) { attribute = "blendShape." + channel.name; break; }
                }
                if (attribute == null)
                {
                    try { attribute = CustomCurveResolver.ToAttributeName(binding.customType, binding.attribute); }
                    catch (ArgumentException) { return false; }
                }
            }
            else if (binding.customType != 0)
            {
                try { attribute = CustomCurveResolver.ToAttributeName(binding.customType, binding.attribute); }
                catch (ArgumentException) { return false; }
            }
            else if (binding.typeID == ClassIDType.GameObject)
            {
                var bytes = Encoding.UTF8.GetBytes("m_IsActive");
                attribute = SevenZip.CRC.CalculateDigest(bytes, 0, (uint)bytes.Length) == binding.attribute
                    ? "m_IsActive" : "missed_" + binding.attribute;
            }
            else if (binding.typeID == ClassIDType.MonoBehaviour) attribute = "script_" + binding.attribute;
            else if (binding.typeID != ClassIDType.Transform) attribute = "typetree_" + binding.attribute;
            int width = attribute != null || binding.customType != 0 || binding.typeID == ClassIDType.GameObject ||
                        binding.typeID == ClassIDType.MonoBehaviour ? 1 : binding.attribute == 2 ? 4 : 3;
            if (width == 3 && binding.attribute is < 1 or > 4) return false;
            var scalar = new AnimationCurve<float> { m_Curve = [], m_PreInfinity = 2, m_PostInfinity = 2, m_RotationOrder = 4 };
            var vectors = new AnimationCurve<Vector3> { m_Curve = [], m_PreInfinity = 2, m_PostInfinity = 2, m_RotationOrder = 4 };
            var quats = new AnimationCurve<Quaternion> { m_Curve = [], m_PreInfinity = 2, m_PostInfinity = 2, m_RotationOrder = 4 };
            void Add(float time, ReadOnlySpan<float> values, ReadOnlySpan<float> ins, ReadOnlySpan<float> outs)
            {
                static Vector3 V(ReadOnlySpan<float> a) => a.IsEmpty ? default : new(a[0], a[1], a[2]);
                static Quaternion Q(ReadOnlySpan<float> a) => a.IsEmpty ? default : new(a[0], a[1], a[2], a[3]);
                if (width == 1) scalar.m_Curve.Add(new() { time = time, value = values[0], inSlope = ins.IsEmpty ? 0 : ins[0], outSlope = outs.IsEmpty ? 0 : outs[0] });
                else if (width == 4) quats.m_Curve.Add(new() { time = time, value = Q(values), inSlope = Q(ins), outSlope = Q(outs) });
                else vectors.m_Curve.Add(new() { time = time, value = V(values), inSlope = V(ins), outSlope = V(outs) });
            }
            if (offset < stream.curveCount)
            {
                if (offset + width > stream.curveCount) return false;
                var tracks = Enumerable.Range(offset, width).Select(i => keys[i].ToArray()).ToArray();
                if (tracks[0].Length == 0 || tracks.Any(t => t.Length != tracks[0].Length)) return false;
                var values = new float[width]; var ins = new float[width]; var outs = new float[width];
                for (int i = 0; i < tracks[0].Length; i++)
                {
                    float time = tracks[0][i].time;
                    for (int j = 0; j < width; j++)
                    {
                        if (tracks[j][i].time != time) return false;
                        var key = tracks[j][i].key;
                        values[j] = key.value; ins[j] = key.inSlope; outs[j] = key.outSlope;
                    }
                    Add(time, values, ins, outs);
                }
            }
            else if (offset - stream.curveCount < dense.m_CurveCount)
            {
                int start = offset - (int)stream.curveCount;
                if (start + width > dense.m_CurveCount || dense.m_FrameCount == 0) return false;
                for (int i = 0; i < dense.m_FrameCount; i++)
                    Add(dense.m_BeginTime + i / dense.m_SampleRate, dense.m_SampleArray.AsSpan(start + i * (int)dense.m_CurveCount, width), default, default);
            }
            else
            {
                int start = offset - (int)stream.curveCount - (int)dense.m_CurveCount;
                if (start + width > constant.Length) return false;
                Add(0, constant.AsSpan(start, width), default, default);
                if (source.m_MuscleClip.m_StopTime > 0) Add(source.m_MuscleClip.m_StopTime, constant.AsSpan(start, width), default, default);
            }
            if (width == 1) floats.Add(new() { path = path, curve = scalar, classID = binding.typeID, attribute = attribute });
            else if (width == 4) rotations.Add(new() { path = path, curve = quats });
            else (binding.attribute == 1 ? positions : binding.attribute == 3 ? scales : eulers).Add(new() { path = path, curve = vectors });
            offset += width;
        }
        return offset == (long)stream.curveCount + dense.m_CurveCount + constant.Length;
    }
}
#endif
