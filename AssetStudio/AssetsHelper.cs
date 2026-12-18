using System.Collections.Generic;

namespace AssetStudio
{
    internal static class AssetsHelper
    {
        public static BundleFile.TmskHeader TmskHeader { get; set; }

        // No CAB offset map exists in this build; block files scan sequentially instead.
        public static bool TryGet(string path, out IEnumerable<long> offsets)
        {
            offsets = null;
            return false;
        }
    }
}
