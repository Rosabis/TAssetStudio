using AssetStudio;
using AssetStudioCLI.Options;
using System;
using System.Linq;

namespace AssetStudioCLI
{
    class Program
    {
        public static void Main(string[] args)
        {
#if NET10_0_OR_GREATER
            try
            {
                if (args.Length > 1 && !args[0].StartsWith('-')) args = LegacyOptions.Normalize(args);
                if (LegacyOptions.Silent) Console.SetOut(System.IO.TextWriter.Null);
            }
            catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); Environment.ExitCode = 2; return; }
#endif
            CLIOptions.ParseArgs(args);
            if (CLIOptions.isParsed)
            {
                CLIRun();
            }
            else if (CLIOptions.f_displayHelp.Value)
            {
                CLIOptions.ShowHelp();
            }
            else
            {
                Console.WriteLine();
                Environment.ExitCode = 2;
                CLIOptions.ShowHelp(showUsageOnly: true);
            }
        }

        private static void CLIRun()
        {
            var cliLogger = new CLILogger();
            Logger.Default = cliLogger;
            CLIOptions.ShowCurrentOptions();

            try
            {
#if NET10_0_OR_GREATER
                var gameArg = CLIOptions.o_game.Value;
                Game selectedGame;
                if (Enum.TryParse<GameProfile>(gameArg, true, out var profile) && Enum.IsDefined(profile))
                {
                    Studio.assetsManager.Options.Profile = profile;
                    selectedGame = Studio.assetsManager.Options.GetGame();
                }
                else if (Enum.TryParse<GameType>(gameArg, true, out var gameType) && Enum.IsDefined(gameType))
                {
                    selectedGame = GameManager.GetGame(gameType);
                    Studio.assetsManager.Options.Game = selectedGame;
                }
                else
                {
                    Console.Error.WriteLine("Unknown game: " + gameArg);
                    Environment.ExitCode = 2;
                    return;
                }
                if (selectedGame.Type.IsUnityCN())
                    UnityCNManager.SetKey(CLIOptions.o_keyIndex.Value);
                var sourceRoot = LegacyOptions.SourceRoot;
                var cabPath = LegacyOptions.LoadCab ? LegacyOptions.MapPath("bin") : CLIOptions.o_dependencyMap.Value;
                if (cabPath != null)
                {
                    Studio.assetsManager.Dependencies = DependencyMap.Load(cabPath, sourceRoot);
                    if (cabPath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                        Studio.assetsManager.CabOffsets = CabMap.FromDependencyMap(cabPath, sourceRoot);
                }
                var indexPath = LegacyOptions.LoadAssets ? LegacyOptions.MapPath(LegacyOptions.MapFormat) : CLIOptions.o_assetMap.Value;
                var index = indexPath == null ? null : AssetMap.Load(indexPath);
                if (index != null && CLIOptions.inputPathList.Count == 1 && System.IO.Directory.Exists(CLIOptions.inputPathList[0]))
                {
                    var paths = index.Select(row => DependencyMap.LocalSource(sourceRoot, row.Source)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    if (paths.Any(path => !System.IO.File.Exists(path))) throw new System.IO.IOException("Missing mapped source.");
                    CLIOptions.inputPathList = paths;
                }
                if (CLIOptions.o_resourceIndex.Value != null) Studio.assetsManager.Options.ResourceIndex = ResourceIndex.Load(CLIOptions.o_resourceIndex.Value);
                if (CLIOptions.o_typeTrees.Value != null) TypeTreeCatalog.Load(CLIOptions.o_typeTrees.Value);
#endif
                if (CLIOptions.o_workMode.Value == WorkMode.Extract)
                {
                    Studio.ExtractBundles();
                }
                else if (Studio.LoadAssets())
                {
#if NET10_0_OR_GREATER
                    var saveCab = LegacyOptions.SaveCab ? LegacyOptions.MapPath("bin") : CLIOptions.o_saveDependencyMap.Value;
                    if (saveCab != null && !(LegacyOptions.SaveCab && LegacyOptions.SaveAssets)) DependencyMap.Save(saveCab, Studio.assetsManager.AssetsFileList, sourceRoot);
#endif
                    Studio.ParseAssets();
                    if (CLIOptions.filterBy != FilterBy.None)
                    {
                        Studio.Filter();
                    }
#if NET10_0_OR_GREATER
                    if (index != null)
                    {
                        Studio.parsedAssetsList = AssetMap.SelectEntries(index, sourceRoot, Studio.parsedAssetsList, x => x.Asset, false);
                    }
                    if (CLIOptions.o_query.Value is string query)
                    {
                        if (!System.Text.RegularExpressions.Regex.IsMatch(query, @"^(query:|-?(text|regex):)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                            query = "query:" + query;
                        Studio.parsedAssetsList = Studio.parsedAssetsList.FindAll(AssetSearch.Compile(query));
                    }
                    var map = LegacyOptions.SaveAssets ? LegacyOptions.MapPath(LegacyOptions.MapFormat) : CLIOptions.o_saveAssetMap.Value;
                    if (map != null)
                    {
                        var rows = Studio.parsedAssetsList.Select(x => AssetEntry.From(x.Asset, x.Text, x.Container));
                        if (LegacyOptions.SaveCab && LegacyOptions.SaveAssets) AssetMap.SaveBoth(map, Studio.assetsManager.Options.Profile, rows, Studio.assetsManager.AssetsFileList, sourceRoot);
                        else AssetMap.Save(map, Studio.assetsManager.Options.Profile, rows);
                    }
                    if (LegacyOptions.MapOnly) return;
#endif
                    if (CLIOptions.o_exportAssetList.Value != ExportListType.None)
                    {
                        Studio.ExportAssetList();
                    }
                    switch (CLIOptions.o_workMode.Value)
                    {
                        case WorkMode.Info:
                            Studio.ShowExportableAssetsInfo();
                            break;
                        case WorkMode.Live2D:
                            Studio.ExportLive2D();
                            break;
                        case WorkMode.SplitObjects:
                            Studio.ExportSplitObjects();
                            break;
                        case WorkMode.Animator:
                            Studio.ExportAnimator();
                            break;
                        default:
#if NET10_0_OR_GREATER
                            if (CLIOptions.o_structured.Value != null)
                            {
                                var folder = StructuredExport.Write(CLIOptions.o_outputFolder.Value, Studio.parsedAssetsList,
                                    Enum.Parse<ManifestFormat>(CLIOptions.o_structured.Value));
                                Logger.Info(folder);
                                break;
                            }
#endif
                            Studio.ExportAssets();
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Environment.ExitCode = 1;
                Logger.Error(ex.ToString());
            }
            finally
            {
                Studio.Clear();
                cliLogger.LogToFile(LoggerEvent.Verbose, "---Program ended---");
            }
        }       
    }
}
