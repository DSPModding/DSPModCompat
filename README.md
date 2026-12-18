# DSPModCompat

[English](README-EN.md)

<!-- thunderstore:start -->

> **暂停维护**
>
> DSPModCompat 暂停维护，暂不跟进游戏或其他模组的版本更新。下文保留现有版本的功能和使用说明，供参考。

DSPModCompat 给《戴森球计划》的旧模组补回两个游戏接口，并按已安装的模组启用配方修复、DSPCore 诊断和 Nebula 联机检查。只需安装 `DSPModding-DSPModCompat` 和 `xiaoye97-BepInEx-5.4.17`。已有 ModFixerOne 或 NebulaCompatibilityAssist 的玩家可以保留原来的安装。

[模块导航](#模块导航) · [配置与共存](#配置与共存) · [模组作者指南](#模组作者)

## 安装与排查

用模组管理器安装后重启游戏。手动安装时，把压缩包里的 `patchers` 和 `plugins` 合并到当前配置的 `BepInEx` 目录，保留 `plugins/DSPModCompat/` 下三个 DLL 的相对位置。

在 `BepInEx/LogOutput.log` 里搜索 `DSPModCompat`。预加载器会单独记录每个旧接口的处理结果。主插件的 `Compatibility report` 列出已发现的规则和原因。看到 `Failed` 时，请保留对应的异常和模组版本。安装 DSPCore 后，还可以从其错误窗口复制诊断信息。

**联机检查包括什么？** DSPModCompat 会检查 Nebula、API 和启动时的会话状态。当前版本只报告检查结果，不同步模组数据。

<!-- thunderstore:end -->

## 模块导航

| 功能 | 生效条件和处理方式 |
| --- | --- |
| [旧接口](DSPModCompat.Preloader/LegacyMethods.cs) | 在内存中把 `PlanetTransport.RefreshTraffic(int)` 转发到 `RefreshStationTraffic(int)`，把 `StringTranslate.Translate(string)` 转发到 `Localization.Translate(string)`。已有旧成员或新签名不匹配时跳过。 |
| [配方缓存](DSPModCompat/GameVersionFixes/RecipeCacheFix.cs) | LDBTool 3.0.0 至 3.0.2 加载结束后，如果缓存缺少配方才调用游戏的 `RecipeProto.InitRecipeItems()`。遇到重复 ID 会保留原表并报错。3.0.3 起由 LDBTool 自行初始化。 |
| [DSPCore 诊断](DSPModCompat.DspCoreBridge/Module.cs) | 汇入运行时补丁状态和异常。使用 LDBTool 3.0.3 时，也会收录重复配方、自定义 ID 冲突、原型编辑和初始化错误。 |
| [Nebula 联机检查](DSPModCompat.NebulaBridge/NebulaSync/Module.cs) | 安装 Nebula 或 Nebula API 后加载。单独安装 API 时保持离线。 |

## 配置与共存

首次启动后在 `BepInEx/config/` 编辑配置，改完重启。主插件的 `org.dspmodding.dspmodcompat.cfg` 在 `[Domains]` 下提供 `EnableGameVersionFixes`、`EnableDspCoreBridges` 和 `EnableNebulaSyncPatches`。各域的配置节按规则 ID 单独开关。可选桥接只在检测到对应插件后生成规则配置。

- `YieldedToExistingMod` 表示已由其他模组负责。配方修复默认让位给 `starfi5h.plugin.ModFixerOne`，联机检查让位给 `NebulaCompatibilityAssist`。如需同时运行，可将 `[ForceTakeover]` 下对应规则设为 `true`。
- `RetiredTargetUpgraded` 表示目标版本已达到这条规则的上限。强制接管也会遵守版本范围。LDBTool 日志转发只核对过 3.0.3，因此从 3.0.4 起暂停转发，等待重新核对格式。
- 预加载器单独读取 `DSPModCompat.Preloader.cfg` 的 `[Compatibility]`。`Enabled` 控制旧接口修复。检测到 `patchers` 下的 `ModFixerOnePreloader.dll` 就会让位。请保留 `ForceTakeover = false`，除非已确认另一方不会再次注入同名成员。

## 模组作者

主插件 GUID 为 `org.dspmodding.dspmodcompat`。在对应模块的 `ICompatModule.Rules` 注册 `CompatPatchDescriptor`。`MinTargetVersion` 包含下界，`MaxTargetVersionExclusive` 填第一个应停用规则的版本。如果上游合并了兼容改动，请按实际发布版本更新上限。[LDBTool 诊断模块](DSPModCompat.DspCoreBridge/LDBTool/LdbToolDiagnostics.cs)展示了怎样在不引用第三方 DLL 的情况下接入诊断。

## 构建与打包

打包程序从中英文 README 各提取一段正文，合并为商店的双语 `README.md`。每份文档中的 `<!-- thunderstore:start -->` 和 `<!-- thunderstore:end -->` 各占一行。段内的章节链接和相对文档链接会自动指向 GitHub。

在 Windows 上使用 .NET SDK 和 .NET Framework 4.7.2 或更高版本。运行 `dotnet build DSPModCompat.sln`，首次构建需要从 NuGet 和 BepInEx 源还原引用。若要使用本机程序集，将 `DefaultPath.props.example` 复制为 `DefaultPath.props`，填写模组配置、游戏和源码根目录。测试和打包命令见仓库的 [AGENTS.md](AGENTS.md)。
