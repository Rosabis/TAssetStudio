using System;
using System.IO;
using static AssetStudio.ImportHelper;

namespace AssetStudio
{
    public class FileReader : EndianBinaryReader
    {
#if NET10_0_OR_GREATER
        internal Plugin.IFileLoader BundleLoader;
        internal Stream PluginSource;

        protected override void Dispose(bool disposing)
        {
            try { base.Dispose(disposing); }
            finally { if (disposing) PluginSource?.Dispose(); }
        }
#endif
        public string FullPath;
        public string FileName;
        public FileType FileType;
        public Game Game { get; set; }

        private static readonly byte[] gzipMagic = { 0x1f, 0x8b };
        private static readonly byte[] brotliMagic = { 0x62, 0x72, 0x6F, 0x74, 0x6C, 0x69 };
        private static readonly byte[] zipMagic = { 0x50, 0x4B, 0x03, 0x04 };
        private static readonly byte[] zipSpannedMagic = { 0x50, 0x4B, 0x07, 0x08 };
        private static readonly byte[] unityFsMagic = { 0x55, 0x6E, 0x69, 0x74, 0x79, 0x46, 0x53, 0x00 };
        private static readonly byte[] mhy0Magic = { 0x6D, 0x68, 0x79, 0x30 };
        private static readonly byte[] mhy1Magic = { 0x6D, 0x68, 0x79, 0x31 };
        private static readonly byte[] blbMagic = { 0x42, 0x6C, 0x62, 0x02 };
        private static readonly byte[] narakaMagic = { 0x15, 0x1E, 0x1C, 0x0D, 0x0D, 0x23, 0x21 };
        private static readonly byte[] gunfireMagic = { 0x7C, 0x6D, 0x79, 0x72, 0x27, 0x7A, 0x73, 0x78, 0x3F };
        private static readonly int headerBuffLen = 1152;
        private static byte[] headerBuff = new byte[headerBuffLen];

        public FileReader(string path) : this(path, File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { }

        public FileReader(string path, Stream stream) : base(stream, EndianType.BigEndian)
        {
            FullPath = Path.GetFullPath(path);
            FileName = Path.GetFileName(path);
            FileType = CheckFileType();
        }

        public FileReader(string path, Stream stream, Game game, bool leaveOpen = false)
            : base(leaveOpen ? new NonDisposingStream(stream) : stream, EndianType.BigEndian)
        {
            FullPath = Path.GetFullPath(path);
            FileName = Path.GetFileName(path);
            Game = game;
            FileType = CheckFileType();
        }

        private FileType CheckFileType()
        {
            var buff = headerBuff.AsSpan();
            buff.Clear();
            var dataLen = Read(headerBuff, 0, headerBuffLen);
            Position = 0;

            var signature = buff.ReadStringToNull(maxLength: 20);
            switch (signature)
            {
                case "UnityWeb":
                case "UnityRaw":
                case "UnityArchive":
                case "UnityFS":
                    CheckBundleDataOffset(buff);
                    return FileType.BundleFile;
                case "UnityKHNFS":
                    return FileType.BundleFile;
                case "UnityWebData1.0":
                case "TuanjieWebData1.0":
                    return FileType.WebFile;
                case "blk":
                    return FileType.BlkFile;
                case "ENCR":
                    return FileType.ENCRFile;
                case "FBAU":
                    return FileType.FBAUFile;
                default:
                {
                    var magic = Span<byte>.Empty;

                    magic = dataLen > 2 ? buff.Slice(0, 2) : magic;
                    if (magic.SequenceEqual(gzipMagic))
                    {
                        return FileType.GZipFile;
                    }

                    magic = dataLen > 38 ? buff.Slice(32, 6) : magic;
                    if (magic.SequenceEqual(brotliMagic))
                    {
                        return FileType.BrotliFile;
                    }

                    if (IsSerializedFile(buff))
                    {
                        return FileType.AssetsFile;
                    }

                    magic = dataLen >= 4 ? buff.Slice(0, 4) : magic;
                    if (magic.SequenceEqual(zipMagic) || magic.SequenceEqual(zipSpannedMagic))
                    {
                        return FileType.ZipFile;
                    }

                    magic = dataLen >= 4 ? buff.Slice(0, 4) : magic;
                    if (magic.SequenceEqual(mhy0Magic) || magic.SequenceEqual(mhy1Magic))
                    {
                        return FileType.MhyFile;
                    }

                    if (magic.SequenceEqual(blbMagic))
                    {
                        return FileType.BlbFile;
                    }

                    magic = dataLen >= 7 ? buff.Slice(0, 7) : magic;
                    if (magic.SequenceEqual(narakaMagic))
                    {
                        return FileType.BundleFile;
                    }

                    magic = dataLen >= 9 ? buff.Slice(0, 9) : magic;
                    if (magic.SequenceEqual(gunfireMagic))
                    {
                        Position = 0x32;
                        return FileType.BundleFile;
                    }

                    if (CheckBundleDataOffset(buff))
                    {
                        return FileType.BundleFile;
                    }

                    return FileType.ResourceFile;
                }
            }
        }

        private bool IsSerializedFile(ReadOnlySpan<byte> buff)
        {
            var fileSize = BaseStream.Length;
            if (fileSize < 20)
            {
                return false;
            }
            var isBigEndian = Endian == EndianType.BigEndian;

            //var m_MetadataSize = buff.ReadUInt32(0, isBigEndian);
            long m_FileSize = buff.ReadUInt32(4, isBigEndian);
            var m_Version = buff.ReadUInt32(8, isBigEndian);
            long m_DataOffset = buff.ReadUInt32(12, isBigEndian);
            //var m_Endianess = buff[16];
            //var m_Reserved = buff.Slice(17, 3);
            if (m_Version >= 22)
            {
                if (fileSize < 48)
                {
                    return false;
                }
                //m_MetadataSize = buff.ReadUInt32(20, isBigEndian);
                m_FileSize = buff.ReadInt64(24, isBigEndian);
                m_DataOffset = buff.ReadInt64(32, isBigEndian);
            }
            if (m_FileSize != fileSize || m_DataOffset > fileSize)
            {
                return false;
            }
           
            return true;
        }

        private bool CheckBundleDataOffset(ReadOnlySpan<byte> buff)
        {
            var lastOffset = buff.LastIndexOf(unityFsMagic);
            if (lastOffset <= 0)
                return false;

            var firstOffset = buff.IndexOf(unityFsMagic);
            if (firstOffset == lastOffset || lastOffset - firstOffset < 200)
            {
                Position = lastOffset;
                return true;
            }

            var pos = firstOffset + 12;
            pos += buff.Slice(pos).ReadStringToNull().Length + 1;
            pos += buff.Slice(pos).ReadStringToNull().Length + 1;
            var bundleSize = buff.ReadInt64(pos, Endian == EndianType.BigEndian);
            if (bundleSize > 200 && firstOffset + bundleSize < lastOffset)
            {
                Position = firstOffset;
                return true;
            }

            Position = lastOffset;
            return true;
        }
    }

    public static class FileReaderExtensions
    {
        private static bool IsUnityFsAt(FileReader reader, long offset)
        {
            reader.Position = offset;
            return reader.ReadBytes(8).AsSpan().SequenceEqual("UnityFS\0"u8);
        }

        public static FileReader PreProcessing(this FileReader reader, Game game)
        {

            Logger.Verbose($"Applying preprocessing to file {reader.FileName}");
            if (reader.FileType == FileType.ResourceFile || !game.Type.IsNormal())
            {

                Logger.Verbose("File is encrypted !!");
                switch (game.Type)
                {
                    case GameType.GI_Pack:
                        reader = DecryptPack(reader, game);
                        break;
                    case GameType.GI_CB1:
                        reader = DecryptMark(reader);
                        break;
                    case GameType.EnsembleStars:
                        reader = DecryptEnsembleStar(reader);
                        break;
                    case GameType.OPFP:
                    case GameType.FakeHeader:
                    case GameType.UnityCNWithFakeHeader:
                    case GameType.ShiningNikki:
                        reader = ParseFakeHeader(reader);
                        break;
                    case GameType.OPBR:
                        reader = DecryptOnePieceBountyRush(reader, game);
                        break;
                    case GameType.FantasyOfWind:
                        reader = DecryptFantasyOfWind(reader);
                        break;
                    case GameType.HelixWaltz2:
                        reader = ParseHelixWaltz2(reader);
                        break;
                    case GameType.AnchorPanic:
                        reader = DecryptAnchorPanic(reader);
                        break;
                    case GameType.DreamscapeAlbireo:
                        reader = DecryptDreamscapeAlbireo(reader);
                        break;
                    case GameType.ImaginaryFest:
                        reader = DecryptImaginaryFest(reader);
                        break;
                    case GameType.AliceGearAegis:
                        reader = DecryptAliceGearAegis(reader);
                        break;
                    case GameType.ProjectSekai:
                        reader = DecryptProjectSekai(reader);
                        break;
                    case GameType.CodenameJump:
                        reader = DecryptCodenameJump(reader);
                        break;
                    case GameType.GirlsFrontline:
                        reader = DecryptGirlsFrontline(reader);
                        break;
                    case GameType.Reverse1999:
                        reader = DecryptReverse1999(reader);
                        break;
                    case GameType.JJKPhantomParade:
                        reader = DecryptJJKPhantomParade(reader);
                        break;
                    case GameType.MuvLuvDimensions:
                        reader = DecryptMuvLuvDimensions(reader);
                        break;
                    case GameType.PartyAnimals:
                        reader = DecryptPartyAnimals(reader);
                        break;
                    case GameType.LoveAndDeepspace:
                        reader = DecryptLoveAndDeepspace(reader,game);
                        break;
                    case GameType.LoveAndDeepspaceTest:
                        reader = DecryptLoveAndDeepspace(reader,game);
                        break;
                    case GameType.SchoolGirlStrikers:
                        reader = DecryptSchoolGirlStrikers(reader);
                        break;
                    case GameType.NarutoMobile:
                        reader = DecryptNarutoMobile(reader);
                        break;
                    case GameType.CardCaptorSakura:
                        reader = DecryptCardCaptorSakura(reader);
                        break;
                    case GameType.CardCaptorSakuraTEST:
                        reader = DecryptCardCaptorSakuraTEST(reader);
                        break;
                    case GameType.ProjectNet:
                        reader = DecryptProjectNet(reader);
                        break;
                    case GameType.ThreeKingdoms:
                        reader = DecryptThreeKingdoms(reader);
                        break;
                    case GameType.Metallopus:
                        reader = DecryptMetallopus(reader);
                        break;
                    case GameType.EOS:
                        reader = DecryptEOS(reader);
                        break;
                    case GameType.InfinityKingdom:
                        reader = DecryptInfinityKingdom(reader);
                        break;
                    case GameType.SSTX:
                        reader = DecryptSSTX(reader);
                        break;
                    case GameType.LATALE:
                        reader = DecryptLATALE(reader);
                        break;
                    case GameType.SRU:
                        reader = DecryptSRU(reader);
                        break;
                    case GameType.DawnOfKingdom:
                        reader = DecryptDawnOfKingdom(reader);
                        break;
                    case GameType.GOZ:
                        reader = DecryptGOZ(reader);
                        break;
                    case GameType.TMSK:
                        reader = DecryptTMSK(reader);
                        break;
                    case GameType.TsubasaACE:
                        reader = DecryptTsubasaACE(reader);
                        break;
                    case GameType.HOTD:
                        reader = DecryptInfinityKingdom(reader);
                        break;
                    case GameType.ROTWGW:
                        reader = DecryptROTWGW(reader);
                        break;
                    //ported from Studio
                    case GameType.CounterSide:
                        reader = DecryptCounterSide(reader);
                        break;
                    case GameType.XinYueTongXing:
                        reader = DecryptXinYueTongXing(reader);
                        break;
                    case GameType.MagicalNutIkuno:
                        reader = DecryptMagicalNutIkuno(reader);
                        break;

                }
            }
            bool wmv = reader.FileName.EndsWith(".wmv", StringComparison.OrdinalIgnoreCase);
            if (reader.FileType == FileType.BundleFile && (game.Type.IsBlockFile() || wmv) || reader.FileType == FileType.ENCRFile || reader.FileType == FileType.BlbFile)
            {

                Logger.Verbose("File might have multiple bundles !!");
                try
                {
                    var signature = reader.ReadStringToNull();
                    reader.ReadInt32();
                    reader.ReadStringToNull();
                    reader.ReadStringToNull();
                    var size = reader.ReadInt64();
                    if (size != reader.BaseStream.Length && (!wmv || game.Type.IsBlockFile() ||
                        (signature == "UnityFS" && size >= reader.Position + 12 && size <= reader.Length - 8 && IsUnityFsAt(reader, size))))
                    {

                        Logger.Verbose($"Found signature {signature}, expected bundle size is 0x{size:X8}, found 0x{reader.BaseStream.Length} instead !!");

                        Logger.Verbose("Loading as block file !!");
                        reader.FileType = FileType.BlockFile;
                    }
                }
                catch (Exception) { }
                reader.Position = 0;
            }

            //ported from ZZZ_Studio
            if (reader.FileType == FileType.MhyFile && (game.Type.IsZZZCB2() || game.Type.IsZZZ()))
            {
                reader.FileType = FileType.BlockFile;
            }

            //Logger.Verbose("No preprocessing is needed");
            return reader;
        }

   
    }

}
