using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using static BepInEx.BepInDependency.DependencyFlags;

namespace DSPModCompat;

[BepInPlugin(PluginIds.Compat, "DSPModCompat", "0.1.0")]
[BepInDependency(PluginIds.Core, SoftDependency)]
[BepInDependency(PluginIds.Nebula, SoftDependency)]
[BepInDependency(PluginIds.NebulaApi, SoftDependency)]
[BepInDependency(PluginIds.NebulaAssist, SoftDependency)]
[BepInDependency(PluginIds.ModFixer, SoftDependency)]
[BepInDependency(PluginIds.LdbTool, SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private CompatPatchContext? context;

    // Start 时 Chainloader 已完成所有插件的 Awake，避免误判后加载的插件。
    private void Start()
    {
        try
        {
            var plugins = Chainloader.PluginInfos.ToDictionary(p => p.Key, p => p.Value.Metadata.Version);
            context = new CompatPatchContext(plugins, Logger.LogError);
            var results = new List<PatchResult>();
            var rules = CompatModuleLoader.Discover(context, Path.GetDirectoryName(Info.Location), results.Add);
            var engine = new CompatPatchEngine(context, Config);
            results.AddRange(engine.Run(rules));
            Logger.LogInfo($"Compatibility report ({results.Count})\n" + string.Join("\n", results));
            // 先完成全部注册，让诊断桥也能收到先执行的规则和加载异常。
            foreach (var result in results) context.Report(result);
        }
        catch (Exception ex)
        {
            Logger.LogError($"DSPModCompat startup failed. {ex}");
        }
    }

    private void OnDestroy() => context?.Dispose();
}
