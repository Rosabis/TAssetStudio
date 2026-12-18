using AssetStudio.CustomOptions;
using AssetStudio.CustomOptions.Asmo;
using System;

namespace AssetStudio
{
    public enum GameProfile
    {
        Normal, CODM, DBLegends, ExAstris, ShiningNikki, ArknightsEndfield, LoveAndDeepspace,
        // Game families with additional object layouts. These only select serialization layouts;
        // they do not decrypt or load proprietary archives.
        GenshinImpact, HonkaiImpact3, ZenlessZoneZero, HonkaiStarRail, HonorOfKings
    }

    public static class GameProfileExtensions
    {
        public static GameType ToGameType(this GameProfile profile) => profile switch
        {
            GameProfile.GenshinImpact => GameType.GI,
            GameProfile.HonkaiImpact3 => GameType.BH3,
            GameProfile.ZenlessZoneZero => GameType.ZZZ,
            GameProfile.HonkaiStarRail => GameType.SR,
            GameProfile.HonorOfKings => GameType.Normal,
            GameProfile.LoveAndDeepspace => GameType.LoveAndDeepspace,
            GameProfile.ExAstris => GameType.ExAstris,
            GameProfile.ShiningNikki => GameType.ShiningNikki,
            GameProfile.ArknightsEndfield => GameType.ArknightsEndfield,
            GameProfile.CODM => GameType.CODM,
            GameProfile.DBLegends => GameType.DBLegends,
            _ => GameType.Normal
        };
    }

    public class AssetsManagerOptions
    {
        public GameProfile Profile { get; set; }
        // Selected decryptor game (full tStudio game list). Defaults to the profile mapping.
        public Game Game { get; set; }
        public Game GetGame() => Game ?? GameManager.GetGame(Profile.ToGameType());
#if NET10_0_OR_GREATER
        public ResourceIndex ResourceIndex { get; set; }
        public string ResolveContainer(SerializedFile file, string container) =>
            ResourceIndex?.Resolve(file.originalPath ?? file.fullName, container) ?? container;
#endif
        public readonly GameSpecificOptions GameSpecific = new GameSpecificOptions();

        public bool ParseByTypeTree { get; set; } = true;
        public bool MeshPreProcessing { get; set; }
        public bool DecompressToDisk { get; set; }
        public string CustomCachePath { get; set; }

        internal void LoadGameSpecificOptionsFromFile(OptionsFile optionsFile)
        {
            try
            {
                if (!GameSpecific.FromFile(optionsFile))
                    return;

                Logger.Info("Game-specific options successfully loaded.");
            }
            catch (Exception e)
            {
                Logger.Warning($"Error while reading the game-specific options\n{e}");
            }
        }
    }
}
