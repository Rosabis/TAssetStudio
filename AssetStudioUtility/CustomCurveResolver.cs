#if NET10_0_OR_GREATER
using System;
using System.Text;

namespace AssetStudio;

// Translates serialized animation binding attributes into Unity YAML property names.
// Only attribute values are required; path-dependent object lookups are intentionally
// omitted so conversion remains deterministic without a loaded scene.
public static class CustomCurveResolver
{
    private static uint Ascii(string text)
    {
        var bytes = Encoding.ASCII.GetBytes(text);
        return SevenZip.CRC.CalculateDigest(bytes, 0, (uint)bytes.Length);
    }

    public static string ToAttributeName(byte customType, uint attribute)
    {
        switch (customType)
        {
            case 20: return "blendShape." + attribute; // BlendShape, path lookup unavailable
            case 21: return $"m_Materials.{CommonString.StringBuffer[49]}.{CommonString.StringBuffer[106]}[{attribute}]"; // Renderer
            case 22: return "material." + attribute; // RendererMaterial, path lookup unavailable
            case 23: return attribute == 0 ? "m_Sprite" : throw new ArgumentException("SpriteRenderer " + attribute);
            case 24: return attribute == Ascii("m_Enabled") ? "m_Enabled" : throw new ArgumentException("MonoBehaviour " + attribute);
            case 25: return Light(attribute);
            case 26: return attribute == Ascii("m_ReceiveShadows") ? "m_ReceiveShadows" :
                    attribute == Ascii("m_SortingOrder") ? "m_SortingOrder" : throw new ArgumentException("RendererShadows " + attribute);
            case 27: return "ParticleSystem_" + attribute;
            case 28: return RectTransform(attribute);
            case 29: return attribute == Ascii("m_Parameters.widthMultiplier") ? "m_Parameters.widthMultiplier" : "LineRenderer_" + attribute;
            case 30: return attribute == Ascii("m_Parameters.widthMultiplier") ? "m_Parameters.widthMultiplier" : "TrailRenderer_" + attribute;
            case 31: return Constraint(attribute, "Translation", "m_RestTranslation", "m_TranslationOffset", "m_AffectTranslation", "m_Sources", "sourceTransform");
            case 32: return Constraint(attribute, "Rotation", "m_RestRotation", "m_RotationOffset", "m_AffectRotation", "m_Sources", "sourceTransform");
            case 33: return Constraint(attribute, "Scaling", "m_ScaleAtRest", "m_ScalingOffset", "m_AffectScaling", "m_Sources", "sourceTransform");
            case 34: return AimConstraint(attribute);
            case 35: return ParentConstraint(attribute);
            case 36: return LookAtConstraint(attribute);
            case 37:
                if (attribute == Ascii("field of view")) return "field of view";
                if (attribute == Ascii("m_FocalLength")) return "m_FocalLength";
                throw new ArgumentException("Camera " + attribute);
            default: throw new ArgumentException("customType " + customType);
        }
    }

    private static string Light(uint a)
    {
        if (a == Ascii("m_Color.r")) return "m_Color.r";
        if (a == Ascii("m_Color.g")) return "m_Color.g";
        if (a == Ascii("m_Color.b")) return "m_Color.b";
        if (a == Ascii("m_Color.a")) return "m_Color.a";
        string[] names = { "m_CookieSize", "m_DrawHalo", "m_Intensity", "m_Range",
            "m_Shadows.m_Strength", "m_Shadows.m_Bias", "m_Shadows.m_NormalBias",
            "m_Shadows.m_NearPlane", "m_SpotAngle", "m_ColorTemperature" };
        foreach (var name in names) if (a == Ascii(name)) return name;
        throw new ArgumentException("Light " + a);
    }

    private static string RectTransform(uint a)
    {
        string[] names = { "m_LocalPosition.z", "m_AnchoredPosition.x", "m_AnchoredPosition.y",
            "m_AnchorMin.x", "m_AnchorMin.y", "m_AnchorMax.x", "m_AnchorMax.y",
            "m_SizeDelta.x", "m_SizeDelta.y", "m_Pivot.x", "m_Pivot.y" };
        // Unity hashes some RectTransform attributes as CRC32 of the name.
        foreach (var name in names) if (a == Ascii(name)) return name;
        // Known index form used by older clips: m_AnchoredPosition.x = 1534161116u, etc.
        return "path_" + a;
    }

    private static string Indexed(uint index, string name, string field)
    {
        int i = (int)(index >> 8);
        return $"{name}.Array.data[{i}].{field}";
    }

    private static string Constraint(uint a, string kind, string rest, string offset, string affect, string sources, string sourceName)
    {
        uint i = a & 0xF;
        if (i < 3) return rest + ".xyz"[(int)i];
        if (i == 3) return "m_Weight";
        if (i < 7) return offset + ".xyz"[(int)(i - 4)];
        if (i < 10) return affect + "XYZ"[(int)(i - 7)];
        if (i == 10) return "m_Active";
        if (i == 11 || i == 12) return Indexed(a, sources, i == 11 ? "sourceTransform" : "weight");
        throw new ArgumentException(kind + " constraint " + a);
    }

    private static string AimConstraint(uint a) => (a & 0xF) switch
    {
        0 => "m_Weight",
        1 => "m_AffectRotationX",
        2 => "m_AffectRotationY",
        3 => "m_AffectRotationZ",
        4 => "m_Active",
        5 => "m_WorldUpObject",
        6 or 7 => Indexed(a, "m_Sources", (a & 0xF) == 6 ? "sourceTransform" : "weight"),
        _ => throw new ArgumentException("AimConstraint " + a)
    };

    private static string ParentConstraint(uint a) => (a & 0xF) switch
    {
        0 => "m_Weight",
        1 => "m_AffectTranslationX",
        2 => "m_AffectTranslationY",
        3 => "m_AffectTranslationZ",
        4 => "m_AffectRotationX",
        5 => "m_AffectRotationY",
        6 => "m_AffectRotationZ",
        7 => "m_Active",
        8 or 9 or 10 => $"m_TranslationOffsets.Array.data[{(a >> 8)}].{"xyz"[(int)(a & 0xF) - 8]}",
        11 or 12 or 13 => $"m_RotationOffsets.Array.data[{(a >> 8)}].{"xyz"[(int)(a & 0xF) - 11]}",
        14 or 15 => Indexed(a, "m_Sources", (a & 0xF) == 14 ? "sourceTransform" : "weight"),
        _ => throw new ArgumentException("ParentConstraint " + a)
    };

    private static string LookAtConstraint(uint a) => (a & 0xF) switch
    {
        0 => "m_Weight",
        1 => "m_Active",
        2 => "m_WorldUpObject",
        3 or 4 => Indexed(a, "m_Sources", (a & 0xF) == 3 ? "sourceTransform" : "weight"),
        5 => "m_Roll",
        _ => throw new ArgumentException("LookAtConstraint " + a)
    };
}
#endif
