# DSPModCompat 开发指南 / Development guide

`DSPModding-DSPModCompat` · `net472` · `DSPModCompat`

## 模块边界 / Module boundaries

- 主插件是唯一的 BepInEx 插件。仅声明 `SoftDependency`，通过 `Chainloader.PluginInfos` 按 GUID 探测。主 DLL 禁止直接引用可选生态程序集和两个桥接 DLL。
  The main DLL is the sole BepInEx plugin. Declare only `SoftDependency` and probe GUIDs via `Chainloader.PluginInfos`. Keep optional assemblies and both bridges out of main DLL references.
- `GameVersionFix` 的运行时规则放在 `DSPModCompat/GameVersionFixes/`。加载前的成员修复放在 `DSPModCompat.Preloader/`，先检查目标和转发签名，只修改内存程序集。
  Put runtime game fixes in `DSPModCompat/GameVersionFixes/`. Use `DSPModCompat.Preloader/` for in-memory member restoration. Verify old and replacement signatures before injection.
- `DspCoreBridge` 仅在 `org.dspmodding.dspcore` 存在时加载。在 `DSPModCompat.DspCoreBridge/` 按目标模组建目录。保持本地 DLL 和缺少本地构建时的反射路径行为一致。
  Load `DspCoreBridge` only for `org.dspmodding.dspcore`. Group adapters by target under `DSPModCompat.DspCoreBridge/`. Keep the local reference and reflection fallback equivalent.
- `NebulaSync` 规则放在 `DSPModCompat.NebulaBridge/NebulaSync/`。`dsp.nebula-multiplayer` 或 `dsp.nebula-multiplayer-api` 任一存在即可加载。只装 API 时保留离线行为。
  Load `NebulaSync` for either Nebula GUID. Keep API-only installations offline. Add rules under `DSPModCompat.NebulaBridge/NebulaSync/`.
- 两个桥接都以 `<程序集名>.Module` 实现 `ICompatModule`。由 `CompatModuleLoader` 从插件同目录加载，禁止声明 `[BepInPlugin]`。
  Both bridges expose `<assembly name>.Module` implementing `ICompatModule`. Load them from the plugin directory through `CompatModuleLoader`. Neither bridge declares `[BepInPlugin]`.

## 版本与共存 / Versions and coexistence

- 规则 ID 同时用于配置和诊断，必须唯一。过渡规则明确目标 GUID 和版本区间 `[MinTargetVersion, MaxTargetVersionExclusive)`。以首个含上游修复的发布版为上限。尚无发布依据时，标明已核验范围并采用保守上限。
  Rule IDs are unique configuration and diagnostic keys. Declare a target GUID and a half-open version range for transitional rules. Retire at the first release containing the upstream fix. If unknown, document the verified range and cap it conservatively.
- 上限命中时返回 `RetiredTargetUpgraded`。`ForceTakeover` 只覆盖 `YieldToPluginGuids`，不改变版本、依赖或开关判断。
  Return `RetiredTargetUpgraded` at the upper bound. `ForceTakeover` overrides only the coexistence check.
- 预加载器递归检测 `ModFixerOnePreloader.dll`，重叠项默认让位。运行时重叠项使用 `starfi5h.plugin.ModFixerOne` 或 `NebulaCompatibilityAssist`，后二者是插件 GUID。
  Recursively detect `ModFixerOnePreloader.dll` and defer overlapping fixes by default. Use the runtime GUIDs `starfi5h.plugin.ModFixerOne` and `NebulaCompatibilityAssist` for overlapping rules.
- 每条规则独立处理失败。延迟回调自行捕获并上报异常，用 `OnDispose` 释放补丁或监听器。修改规则时同步边界测试与两份 README。
  Isolate each failure. Catch and report deferred callback errors and use `OnDispose` to release patches or listeners. Update boundary tests and both READMEs with rule changes.

## 验证 / Verification

在仓库根目录的 Windows PowerShell 中依次执行。任一步失败时先解决该错误。
Run these commands in Windows PowerShell from the repository root. Stop on the first failure.

```powershell
dotnet build DSPModCompat.sln
.\tests\DSPModCompat.Tests\bin\Debug\DSPModCompat.Tests.exe
.\DSPModCompat.Packaging\bin\Debug\DSPModCompat.Packaging.exe Debug
powershell -NoProfile -ExecutionPolicy Bypass -File tests\verify-package-and-boundaries.ps1 -Configuration Debug
```

构建要求零警告零错误。发布包只依赖 `xiaoye97-BepInEx-5.4.17`。Release 验证用 `-c Release` 构建并将后续 `Debug` 换为 `Release`。
Require a clean build and a BepInEx-only manifest. For Release, build with `-c Release` and replace `Debug` with `Release` in subsequent commands.

本机额外验证使用原版游戏、配置目录里的 BepInEx 和 NebulaAPI，以及本地 DSPCore 构建。在独立进程中执行，不启动游戏。
The optional local check uses the stock game, profile BepInEx and NebulaAPI, and a local DSPCore build. Run it in a separate process with no game launch.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\verify-local-apis.ps1
```

## 发布与雷霆商店授权 / Release and Thunderstore policy

- `DSPModding-DSPModCompat` 每次更新雷霆商店均会触发平台审批，因此商店发版必须谨慎，仅在充分验证的稳定节点合并发布；GitHub（获批 push 后）与群文件/测试包可按需高频更新。
  Every Thunderstore update for `DSPModding-DSPModCompat` requires platform review, so keep store releases conservative and batched at verified milestones; GitHub (when push is approved) and group/test ZIPs may be updated frequently.
- **严格的雷霆商店授权边界：** 未经用户针对具体包名与版本号的亲自明确批准，严禁上传或发布到雷霆商店。代码修改、构建、运行 `DSPModCompat.Packaging` 打包、Git 提交/推送或群文件分发均不构成商店发布授权；不得擅自升版或对失败上传盲目重传。鉴权仅使用本机环境变量 `THUNDERSTORE_TOKEN_DSPModding`，不得输出、落盘或提交。
  **Strict Thunderstore authorization boundary:** never upload or publish to Thunderstore without explicit user approval for the specific package and version. Code edits, builds, packaging via `DSPModCompat.Packaging`, Git commits/pushes, or group/test ZIP distribution never imply store publish permission; do not auto-bump versions or blindly retry failed uploads. Keep credentials strictly in `THUNDERSTORE_TOKEN_DSPModding` and never log, persist, or commit tokens.
- 未经用户明确批准，不要执行 `git push`。
  Do not run `git push` unless the user explicitly approves it.
