using System.Text;

namespace AssetStudio
{
    // Compatibility helpers for the game-specific decryptors ported from tStudio.
    internal static class CRC
    {
        public static uint CalculateDigest(byte[] data, uint offset, uint size) =>
            SevenZip.CRC.CalculateDigest(data, offset, size);

        public static uint CalculateDigestUTF8(string data)
        {
            var bytes = Encoding.UTF8.GetBytes(data);
            return SevenZip.CRC.CalculateDigest(bytes, 0, (uint)bytes.Length);
        }
    }
}
