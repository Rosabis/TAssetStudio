using System.Collections.Generic;

namespace AssetStudio
{
    public class Index
    {
        public PPtr<Object> Object;
        public ulong Size;

        public Index(ObjectReader reader)
        {
            Object = new PPtr<Object>(reader);
            Size = reader.ReadUInt64();
        }
    }

    public sealed class IndexObject : NamedObject
    {
        public int Count;
        public List<KeyValuePair<string, Index>> AssetMap;

        public IndexObject(ObjectReader reader) : base(reader)
        {
            Name = "IndexObject";
            Count = reader.ReadInt32();
            if (Count < 0 || Count > reader.Remaining / 16) throw new System.IO.InvalidDataException("Invalid IndexObject count.");
            AssetMap = new List<KeyValuePair<string, Index>>(Count);
            for (int i = 0; i < Count; i++)
                AssetMap.Add(new KeyValuePair<string, Index>(reader.ReadAlignedString(), new Index(reader)));
        }
    }
}
