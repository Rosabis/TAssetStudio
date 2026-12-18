#if NET10_0_OR_GREATER
using System.Configuration;
namespace AssetStudioGUI.Properties;
internal sealed partial class Settings
{
    [UserScopedSetting, DefaultSettingValue("")]
    public string WorkspaceOptions
    {
        get => (string)this[nameof(WorkspaceOptions)];
        set => this[nameof(WorkspaceOptions)] = value;
    }

    [UserScopedSetting, DefaultSettingValue("False")]
    public bool ChineseUI
    {
        get => (bool)this[nameof(ChineseUI)];
        set => this[nameof(ChineseUI)] = value;
    }

    [UserScopedSetting, DefaultSettingValue("False")]
    public bool CheckForUpdates
    {
        get => (bool)this[nameof(CheckForUpdates)];
        set => this[nameof(CheckForUpdates)] = value;
    }
}
#endif
