using AssetStudio;
using AssetStudioCLI.Options;
using System;

namespace AssetStudioCLI
{
    class Program
    {
        public static void Main(string[] args)
        {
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
                Studio.assetsManager.Options.Profile = Enum.Parse<GameProfile>(CLIOptions.o_game.Value);
                if (CLIOptions.o_dependencyMap.Value != null) Studio.assetsManager.Dependencies = DependencyMap.Load(CLIOptions.o_dependencyMap.Value);
                if (CLIOptions.o_typeTrees.Value != null) TypeTreeCatalog.Load(CLIOptions.o_typeTrees.Value);
#endif
                if (CLIOptions.o_workMode.Value == WorkMode.Extract)
                {
                    Studio.ExtractBundles();
                }
                else if (Studio.LoadAssets())
                {
#if NET10_0_OR_GREATER
                    if (CLIOptions.o_saveDependencyMap.Value != null)
                        DependencyMap.Save(CLIOptions.o_saveDependencyMap.Value, Studio.assetsManager.AssetsFileList);
#endif
                    Studio.ParseAssets();
                    if (CLIOptions.filterBy != FilterBy.None)
                    {
                        Studio.Filter();
                    }
#if NET10_0_OR_GREATER
                    if (CLIOptions.o_query.Value is string query)
                    {
                        if (!System.Text.RegularExpressions.Regex.IsMatch(query, @"^(query:|-?(text|regex):)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                            query = "query:" + query;
                        Studio.parsedAssetsList = Studio.parsedAssetsList.FindAll(AssetSearch.Compile(query));
                    }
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
