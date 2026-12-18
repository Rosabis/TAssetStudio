using System.Collections.Generic;
using System.Linq;

namespace AssetStudio
{
    public class SerializedType
    {
        public int classID;
        public bool m_IsStrippedType;
        public short m_ScriptTypeIndex = -1;
        public TypeTree m_Type;
        public byte[] m_ScriptID; //Hash128
        public byte[] m_OldTypeHash; //Hash128
        public int[] m_TypeDependencies;
        public string m_KlassName;
        public string m_NameSpace;
        public string m_AsmName;
        public List<string> subTreeHashList;

        public bool Match(params ulong[] hashes)
        {
            var typeHash = System.IO.Hashing.XxHash3.HashToUInt64(m_OldTypeHash);
            return hashes.Any(x => x == typeHash);
        }

        // Legacy game layouts identify serialized types by the raw 16-byte hash.
        public bool MatchHex(params string[] hashes)
        {
            if (m_OldTypeHash == null) return false;
            var hex = System.Convert.ToHexString(m_OldTypeHash);
            return hashes.Any(x => x == hex);
        }
    }

    public static class GameLayout
    {
        public static bool IsGIGroup(this GameProfile p) => p == GameProfile.GenshinImpact;
        public static bool IsBH3(this GameProfile p) => p == GameProfile.HonkaiImpact3;
        public static bool IsZZZ(this GameProfile p) => p == GameProfile.ZenlessZoneZero;
        public static bool IsSR(this GameProfile profile) => profile == GameProfile.HonkaiStarRail;
        public static bool IsTCT(this GameProfile p) => p == GameProfile.HonorOfKings;
    }
}
