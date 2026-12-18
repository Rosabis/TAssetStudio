# TAssetStudio

基于 [aelurum/AssetStudioMod](https://github.com/aelurum/AssetStudioMod) 0.20.0.0，移植 tStudio 的桌面工具。新功能面向 **Windows x64 / .NET 10**。上游的其他目标框架仍在工程里，但不包含全部新增功能。下方保留上游的功能说明和来源。

## 构建和验证

- GitHub Actions → **TAssetStudio Windows** → **Run workflow**。Windows 任务编译 FBX 和纹理解码原生库，分别发布 GUI、CLI，检查依赖后运行生成样本测试。需要 .NET 10 Desktop Runtime 运行桌面版。另一个产物是 NativeAOT 共享库和接口文件。
- 本机完整构建需要 .NET 10 SDK、Visual C++ x64 工具和 Autodesk FBX SDK 2020.2.1。上游原生项目默认 v145；Windows 工作流指定 v143。具体命令见 [build.yml](.github/workflows/build.yml)。普通 dotnet build 不能代替两个 C++ 原生库的构建。
- 仅运行生成样本检查：`dotnet run --project .github/Smoke.csproj -c Release -r win-x64`。Blender 通信模拟测试：`python .github/test_blender_bridge.py`。两者都不使用真实游戏资源。

## 桌面版

- **Options → 简体中文 / Chinese**：切换菜单、资源列表和设置窗口的主要标签。将文件、文件夹作为参数传给 TAssetStudioGUI.exe 可直接打开。**Tools → Open preview window** 单独显示当前图片、文本、字体、可转 WAV 的音频或网格。
- 资源列表选择 Include 模式后，可输入 `query:type=Texture2D;width=2048;format=ASTC;-name=icon`。字段有 name、type、source、container、format、id、width、height、minsize、maxsize。用 `text:`、`regex:` 或 `-regex:` 切换字面、正则、排除查询。没有前缀时沿用 Mod 的搜索方式。
- 加载前在 **Options → Game profile** 选对象布局。Normal 使用上游解析；CODM 补充纹理流字段和渲染器字段，DBLegends 补充 Unity 6 渲染器布局；ExAstris 补充采样器、网格及部分定长压缩动画，ShiningNikki 补充变形数据。ArknightsEndfield 补充渲染器、碰撞网格字段和部分定长动画，LoveAndDeepspace 支持紧凑变形顶点、外部 ACL 轨道容器读取及无外部压缩轨道的动画布局。GenshinImpact/HonkaiImpact3/ZenlessZoneZero/HonkaiStarRail/HonorOfKings 补充对应的 Mesh、Renderer 与 Texture2D 专用字段（按类型树哈希或配置选择）。专用压缩轨道不能解码时保留原始动画对象。原始类型树可用并启用时优先使用。
- IndexObject（ClassID 1210）会解析资源名到对象的映射，并用于恢复 Container；GUI、CLI 和索引都能导出它。
- 大型目录索引使用每个工作线程独立的解析器并行扫描，按文件顺序合并结果，避免共享缓冲区竞争；可用中止按钮终止。
- CABMap `.bin` 保存每个 CAB 在物理包中的偏移；加载时同一文件的多个 CAB 会按偏移分别读取，而不是重复读取整包。
- **Model**：勾选场景根节点后导出静态 OBJ、MTL 和纹理；需要动画仍用 FBX。**Repair skin bind poses** 默认关闭，开启后重新转换模型。模型预览用 Ctrl+S 切换材质、顶点色和素色，Ctrl+W 切换线框，Ctrl+N 切换法线。
- **Export to Blender** 需要在 Blender 5.3+ 安装随包提供的 `GUI/Resources/assetstudio_bridge.zip`，保持对象模式。该扩展含独立许可，材质匹配以 Rust 游戏为主。两端可通过 ASSETSTUDIO_BLENDER_BRIDGE 指定共享目录。
- **Export**：结构化 JSON / XML 导出会创建独立目录、对象子目录和含源路径与输出状态的清单。明日方舟 Spine、立绘与场景光照贴图依赖已加载的脚本字段、类型树和关联纹理。PrefabInstance、Tilemap、Grid、VisualEffect、VFXManager、VisualEffectAsset 优先按类型树导出，否则尝试紧凑布局；无法识别时保留原始对象。
- **Tools**：保存或加载类型树、比较序列化对象 SHA-256、保存或加载依赖索引。新 JSON 依赖索引应保存在输入文件的共同上级目录，只记录相对路径，并非旧版二进制 CAB 索引。哈希不涵盖外部流。启用外部数据后重新加载文件。更新检查读取 Actions 产物中的 build-info.json；启动检查默认关闭。
- **Export → Save serialized file as… / Replace raw object and save as…**：只写入新文件。支持序列化版本 9–22，不重建 AssetBundle、不改外部流。替换数据必须为兼容布局与字节序的完整对象。
- 插件 DLL 必须显式选择并确认，插件会在程序中执行；旧插件可能需要针对本项目重新编译。可选择安装旧版支持的 Lua 工具包，转换失败或缺少工具时保留原始字节。HPF 依赖 Windows x64 的闭源 HpfSys.dll；发布前应核对第三方二进制的分发许可。

## 资源路径恢复

**工具 → 加载资源路径索引** 选择本地文件，重新加载后生效；命令行使用 `--resource-index 文件` 或旧参数 `--ai_file 文件`。这里只补充资源的 Container，不移动文件，也不改变资源包读取方式。

- asset_index JSON：按数字资源包文件名及 Container 的 32 位路径哈希匹配 Assets、SubAssets。
- OPBR 的 ab_list.txt 或 TSV：按文件名匹配原始名称；其他 TXT 视作每行一个相对路径。仅补充空 Container，冲突时不猜测。上限 64 MiB。
- HPF 批量解压等待完成回调后再处理下一份。DLL 返回后 30 分钟未收到完成回调会提示超时；这不代表原生任务已停止。

## 索引和资源浏览器

1. 在 **工具 → 扫描文件夹并建立索引…** 选择资源目录和输出路径。按文件顺序扫描并释放资源，不替换已打开的场景。输出一份对象索引（MessagePack/LZ4 的 .map、JSON 或 XML）和同名的 CAB 文件依赖索引（.bin）。扫描期间可中止；当前文件处理完成后生效。
2. 已加载的资源也可以直接索引：**保存资源索引** 只记录当前筛选可见的实际对象；**同时保存两种索引** 还会记录所有已加载源文件的依赖。直接保存 CAB 时把索引放在源文件的共同上级目录。文件夹扫描则可另选输出目录。索引不覆盖同名文件，单文件上限 64 MiB。
3. **工具 → 加载 CAB 索引…** 时选择原始资源根目录，不自动沿用旧文件中声明的根目录。后续加载会根据序列化文件的外部引用补充依赖。保留了包偏移字段；加载时仍按完整源文件读取，不直接按偏移跳读。旧的 JSON 依赖索引入口也保留。
4. **工具 → 资源浏览器…** 打开对象索引，按名称、容器、来源、PathID、类型组合筛选，按回车生效。多选后可加载对应文件、直接导出对象或导出场景。需要确认本机资源根目录，加载会替换当前场景。索引包含原始源路径，移动资源后需重建。旧五字段索引遇到同源、同类型、同 PathID 的多个对象时拒绝猜测。

## 动画、场景和设置

- 选择 AnimationClip 可预览并直接导出 Unity YAML 格式的 .anim。支持常规曲线、可识别的变换采样、部分人形及混合形状轨道。缺少层级时可能使用 path_加哈希值作为占位名称。无法完整转换的引用曲线、离散曲线或特殊压缩轨道保留原始数据。尚未验证 Unity 编辑器回导和所有曲线插值。
- **导出 → 场景层级 JSON** 保存当前树，保留同名兄弟节点。资源列表右键可导出 GameObject 所在的根场景。**模型** 菜单按场景树的顶级节点分别导出 FBX，可附加选中动画。需要原生 FBX 库。
- **选项 → 类型解析与导出设置** 分开控制解析与导出，重新加载后生效；关闭解析时保留原始对象。禁用依赖对象可能影响关联资源预览。可单独设置模型筛选、预览、动画收集和纹理属性到 FBX 贴图用途的映射。
- **文件** 菜单可重置资源、导出已加载路径。**调试** 菜单可查看最近 250 条消息、清空消息、筛选日志事件。

## 命令行示例

```text
TAssetStudioCLI.exe input -o output -t Texture2D --structured json --query "type=Texture2D;width=2048;-name=icon"
TAssetStudioCLI.exe input -o output --game CODM --type-trees catalog.json --structured xml
TAssetStudioCLI.exe input -m info --save-dependency-map dependencies.json
TAssetStudioCLI.exe input -o output -m obj --dependency-map dependencies.json
TAssetStudioCLI.exe input -o animations -t AnimationClip
TAssetStudioCLI.exe input maps --types TextAsset Mesh --map_op Both --map_type MessagePack --map_name demo
TAssetStudioCLI.exe input -o output -t TextAsset,Mesh --asset-map maps/demo.map --dependency-map maps/demo.bin
```

查看 [命令行说明](AssetStudioCLI/ReadMe.md) 和 [原生接口](AssetStudioFFI/README.md)。

## 上游 AssetStudioMod 说明

**AssetStudioMod** - modified version of Perfare's [AssetStudio](https://github.com/Perfare/AssetStudio), mainly focused on UI optimization and some functionality enhancements.

**Neither the repository, nor the tool, nor the author of the tool, nor the author of the modification is affiliated with, sponsored, or authorized by Unity Technologies or its affiliates.**

## Game specific modifications

- [ArknightsStudio](https://github.com/aelurum/AssetStudio/tree/ArknightsStudio)

## Decryptors and proprietary loaders

- Ported from the legacy tStudio project: the full game registry (`GameManager`/`GameType`, including built-in key constants), Mhy/Blk/Mr0k/Blb/FBAU/block loaders, ImportHelper decrypt methods, and BundleFile block crypto hooks (mr0k, NetEase, FairGuard, OPFP, UnityCN).
- CLI `--game` accepts either a layout profile name (for example `GenshinImpact`) or a decryptor game name (for example `GI`, `GI_Pack`, `GI_CB2`, `BH3Pre`, `ZZZ_CB2`, `SR_CB2`, `UnityCN`). A layout profile also selects its matching decryptor; a decryptor name alone keeps the Normal layout. For UnityCN games, `--key-index` selects a key from `Keys.json`.
- Built-in keys are embedded for compatibility with the legacy project. Their distribution and use may be restricted; verify you have the right to process the files you load.
- These paths are validated only by the generated managed samples. No real game archives were available, so actual decryption of any specific game is unverified. The external ACL compressed animation tracks are read as a container but are not decoded.

## AssetStudio Features

- Support Unity version:
  - 1.2 - 7000.0
- Support Tuanjie version (partial):
  - 1.0 - 1.10
- Support asset types:
  - **Texture2D**, **Texture2DArray** : convert to png, tga, jpeg, bmp, webp
  - **Sprite** : crop Texture2D to png, tga, jpeg, bmp, webp
  - **AudioClip** : mp3, ogg, wav, m4a, fsb. Support converting FSB file to WAV(PCM)
  - **Font** : ttf, otf
  - **Mesh** : obj
  - **TextAsset**
  - **Shader** (for Unity < 2021)
  - **MovieTexture**
  - **VideoClip**
  - **MonoBehaviour** : json
  - **Animator** : export to FBX file with bound AnimationClip
 
## AssetStudioMod Features

- CLI version (for Windows, Linux, Mac)
- Support of sprites with alpha mask
- Support of image export in WebP format
- Support of Live2D Cubism model export
   - Ported from my fork of Perfare's [UnityLive2DExtractor](https://github.com/aelurum/UnityLive2DExtractor)
- Support of swizzled Switch textures
    - Ported from nesrak1's [AssetStudio fork](https://github.com/nesrak1/AssetStudio/tree/switch-tex-deswizzle)
- Detecting bundles with UnityCN encryption
   - Detection only. If you want to open them, please use Razmoth's [Studio](https://github.com/RazTools/Studio) or Escartem's [AnimeStudio](https://github.com/Escartem/AnimeStudio)
- Some UI optimizations and bug fixes (See [CHANGELOG](https://github.com/aelurum/AssetStudio/blob/AssetStudioMod/CHANGELOG.md) for details)

## Requirements

- AssetStudioMod.net472
   - GUI/CLI - [.NET Framework 4.7.2](https://dotnet.microsoft.com/download/dotnet-framework/net472)
- AssetStudioMod.net9
   - GUI/CLI (Windows) - [.NET Desktop Runtime 9.0](https://dotnet.microsoft.com/download/dotnet/9.0)
   - CLI (Linux/Mac) - [.NET Runtime 9.0](https://dotnet.microsoft.com/download/dotnet/9.0)
- AssetStudioMod.net10
   - GUI/CLI (Windows) - [.NET Desktop Runtime 10.0](https://dotnet.microsoft.com/download/dotnet/10.0)
   - CLI (Linux/Mac) - [.NET Runtime 10.0](https://dotnet.microsoft.com/download/dotnet/10.0)

## GUI Usage

### Load Assets/AssetBundles

Use **File->Load file** or **File->Load folder**.

When AssetStudio loads AssetBundles, it decompresses and reads it directly in memory, which may cause a large amount of memory to be used. You can use **File->Extract file** or **File->Extract folder** to extract AssetBundles to another folder, and then read.

### Extract/Decompress AssetBundles

Use **File->Extract file** or **File->Extract folder**.

### Export Assets, Live2D Models

Use **Export** menu.

### Export 3D Models (FBX)

Export model from "Scene Hierarchy" using the **Model** menu.

Export Animator from "Asset List" using the **Export** menu.

#### With AnimationClip

Select model from "Scene Hierarchy" then select the AnimationClip from "Asset List", using **Model->Export selected objects with AnimationClip** to export.

Export Animator will export bound AnimationClip or use **Ctrl** to select Animator and AnimationClip from "Asset List", using **Export->Export Animator with selected AnimationClip** to export.

### Export MonoBehaviour

When you select an asset of the MonoBehaviour type for the first time, AssetStudio will ask you the directory where the assembly is located, please select the directory where the assembly is located, such as the `Managed` folder.

#### For Il2Cpp

First, use [Il2CppDumper](https://github.com/Perfare/Il2CppDumper) (or [Il2CppInspectorRedux](https://github.com/LukeFZ/Il2CppInspectorRedux) / [AtiDev17/Il2CppDumper](https://github.com/AtiDev17/Il2CppDumper)) to generate dummy dll, then when using AssetStudio to select the assembly directory, select the dummy dll folder.

## CLI Usage

You can read CLI readme [here](https://github.com/aelurum/AssetStudio/blob/AssetStudioMod/AssetStudioCLI/ReadMe.md).

### Run

- Command-line: `TAssetStudioCLI <asset folder path>`
- Command-line for Portable versions (.NET 6+): `dotnet TAssetStudioCLI.dll <asset folder path>`

### Basic Samples

- Show a list with a number of assets of each type available for export
```
TAssetStudioCLI <asset folder path> -m info
```
- Export assets of all supported for export types
```
TAssetStudioCLI <asset folder path>
```
- Export assets of specific types
```
TAssetStudioCLI <asset folder path> -t tex2d
```
```
TAssetStudioCLI <asset folder path> -t tex2d,sprite,audio
```
- Export assets grouped by type
```
TAssetStudioCLI <asset folder path> -g type
```
- Export assets to a specified output folder
```
TAssetStudioCLI <asset folder path> -o <output folder path>
```
- Dump assets to a specified output folder
```
TAssetStudioCLI <asset folder path> -m dump -o <output folder path>
```
- Export Live2D Cubism models
```
TAssetStudioCLI <asset folder path> -m live2d
```
> When running in live2d mode, the only filter option supported is `--filter-by-name`.
- Export all FBX objects (similar to "Export all objects (split)" option in the GUI)
```
TAssetStudioCLI <asset folder path> -m splitObjects
```
> When running in splitObjects mode, the only filter option supported is `--filter-by-name`.
- Export Animator assets
```
TAssetStudioCLI <asset folder path> -m animator
```

### Advanced Samples
- Export image assets converted to webp format to a specified output folder
```
TAssetStudioCLI <asset folder path> -o <output folder path> -t sprite,tex2d --image-format webp
```
- Show the number of audio assets that have "voice" in their names
```
TAssetStudioCLI <asset folder path> -m info -t audio --filter-by-name voice
```
- Export audio assets that have "voice" in their names
```
TAssetStudioCLI <asset folder path> -t audio --filter-by-name voice
```
- Export audio assets that have "music" or "voice" in their names
```
TAssetStudioCLI <asset folder path> -t audio --filter-by-name music,voice
```
```
TAssetStudioCLI <asset folder path> -t audio --filter-by-name music --filter-by-name voice
```
- Export audio assets that have "char" in their names **or** containers
```
TAssetStudioCLI <asset folder path> -t audio --filter-by-text char
```
- Export audio assets that have "voice" in their names **and** "char" in their containers
```
TAssetStudioCLI <asset folder path> -t audio --filter-by-name voice --filter-by-container char
```
- Export FBX objects that have "model" or "scene" in their names and set the scale factor to 10
```
TAssetStudioCLI <asset folder path> -m splitObjects --filter-by-name model,scene --fbx-scale-factor 10
```
- Export MonoBehaviour assets that require an assembly folder to read and create a log file
```
TAssetStudioCLI <asset folder path> -t monobehaviour --assembly-folder <assembly folder path> --log-output both
```
- Export assets that require to specify a Unity version
```
TAssetStudioCLI <asset folder path> --unity-version 2022.3.2f1
```
- Load assets of all types and show them (similar to "Display all assets" option in the GUI)
```
TAssetStudioCLI <asset folder path> -m info --load-all
```
- Load assets of all types and dump Material assets
```
TAssetStudioCLI <asset folder path> -m dump -t material --load-all
```

## Build

* Visual Studio 2026 or newer
* **AssetStudioFBXNative** uses [FBX SDK 2020.2.1](https://www.autodesk.com/developer-network/platform-technologies/fbx-sdk-2020-2-1), before building, you need to install the FBX SDK and modify the project file, change include directory and library directory to point to the FBX SDK directory

## Open source libraries used

### Texture2DDecoder
* [Ishotihadus/mikunyan](https://github.com/Ishotihadus/mikunyan)
* [BinomialLLC/crunch](https://github.com/BinomialLLC/crunch)
* [Unity-Technologies/crunch](https://github.com/Unity-Technologies/crunch/tree/unity)

### LZMA compression
* [7-zip/sdk](https://www.7-zip.org/sdk.html)

### Oodle compression
* [zao/ooz](https://github.com/zao/ooz)
