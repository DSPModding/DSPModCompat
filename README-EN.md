# DSPModCompat

[简体中文](README.md)

<!-- thunderstore:start -->

> **Maintenance paused**
>
> Maintenance of DSPModCompat is on hold, including compatibility updates for new versions of the game and other mods. The guide below describes the existing version for reference.

DSPModCompat restores two game APIs used by older Dyson Sphere Program mods. It also detects when to repair the recipe cache, forward diagnostics to DSPCore or check a Nebula installation. Install `DSPModding-DSPModCompat` with `xiaoye97-BepInEx-5.4.17`. You can keep ModFixerOne and NebulaCompatibilityAssist installed.

[Module guide](#module-guide) · [Configuration and coexistence](#configuration-and-coexistence) · [Mod authors](#mod-authors)

## Installation and troubleshooting

Restart the game after installing through your mod manager. For a manual installation, merge `patchers` and `plugins` into the active profile's `BepInEx` folder. Keep the three DLLs together under `plugins/DSPModCompat/`.

Search `BepInEx/LogOutput.log` for `DSPModCompat`. The preloader logs each legacy method separately. The main plugin lists each discovered rule and its outcome under `Compatibility report`. Include the exception and mod versions when reporting a `Failed` entry. With DSPCore installed, you can also copy diagnostics from its error window.

**What does the multiplayer check cover?** DSPModCompat checks Nebula, its API and the session state at startup. This version reports readiness without synchronizing mod data.

<!-- thunderstore:end -->

## Module guide

| Feature | Behavior |
| --- | --- |
| [Legacy methods](DSPModCompat.Preloader/LegacyMethods.cs) | Forwards `PlanetTransport.RefreshTraffic(int)` to `RefreshStationTraffic(int)` and `StringTranslate.Translate(string)` to `Localization.Translate(string)` in memory. Skips existing members and incompatible signatures. |
| [Recipe cache](DSPModCompat/GameVersionFixes/RecipeCacheFix.cs) | After LDBTool 3.0.0 through 3.0.2 finishes loading, calls `RecipeProto.InitRecipeItems()` only if recipe IDs are missing. Duplicate IDs leave the original cache intact and produce an error. LDBTool handles initialization from 3.0.3 onward. |
| [DSPCore diagnostics](DSPModCompat.DspCoreBridge/Module.cs) | Collects runtime patch outcomes and exceptions. With LDBTool 3.0.3 it also receives duplicate recipe IDs, custom ID conflicts, proto editing errors and initialization failures. |
| [Nebula checks](DSPModCompat.NebulaBridge/NebulaSync/Module.cs) | Loads when Nebula or its API is installed. API-only installations stay offline. |

## Configuration and coexistence

After the first launch, edit the files under `BepInEx/config/` and restart. In `org.dspmodding.dspmodcompat.cfg`, `[Domains]` contains `EnableGameVersionFixes`, `EnableDspCoreBridges` and `EnableNebulaSyncPatches`. Each domain has its own section with individual rule switches. Optional bridge settings appear when the corresponding plugin is detected.

- `YieldedToExistingMod` means the recipe fix deferred to `starfi5h.plugin.ModFixerOne` or the session check deferred to `NebulaCompatibilityAssist`. Set the corresponding rule under `[ForceTakeover]` to `true` to run alongside the other mod.
- `RetiredTargetUpgraded` means the target reached the exclusive upper bound. Version limits apply even when forced. LDBTool log forwarding stops at 3.0.4 because only the 3.0.3 message format has been verified.
- `DSPModCompat.Preloader.cfg` has a separate `[Compatibility]` section. `Enabled` controls the legacy methods. The preloader defers to `ModFixerOnePreloader.dll` anywhere under `patchers`. Keep `ForceTakeover = false` unless you have confirmed that the other patcher will skip duplicate members.

## Mod authors

The plugin GUID is `org.dspmodding.dspmodcompat`. Register a `CompatPatchDescriptor` in the appropriate `ICompatModule.Rules`. `MinTargetVersion` is inclusive. Set `MaxTargetVersionExclusive` to the first release that should run without the bridge. When an upstream change ships, use its published version as the cutoff. See [LDBTool diagnostics](DSPModCompat.DspCoreBridge/LDBTool/LdbToolDiagnostics.cs) for a diagnostic bridge with no LDBTool assembly reference.

## Building and packaging

The packager combines an excerpt from each root README into a bilingual `README.md` for Thunderstore. Keep `<!-- thunderstore:start -->` and `<!-- thunderstore:end -->` on separate lines around each excerpt. Section links and relative document links automatically point to GitHub.

On Windows, install a current .NET SDK and .NET Framework 4.7.2 or later. Run `dotnet build DSPModCompat.sln`. The first build restores references from NuGet and the BepInEx feed. To use local assemblies, copy `DefaultPath.props.example` to `DefaultPath.props` and set the profile, game and source directories. See [AGENTS.md](AGENTS.md) for test and packaging commands.
