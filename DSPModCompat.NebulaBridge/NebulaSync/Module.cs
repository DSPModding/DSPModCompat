using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPModCompat.NebulaBridge;

public sealed class Module : ICompatModule
{
    public IEnumerable<CompatPatchDescriptor> Rules => new[]
    {
        new CompatPatchDescriptor("Nebula.SessionGuard", CompatDomain.NebulaSync,
            "Check the Nebula runtime and session API before enabling synchronization.", InspectSession)
        {
            YieldToPluginGuids = new[] { PluginIds.NebulaAssist }
        }
    };

    private static string InspectSession(CompatPatchContext context)
    {
        var plugins = context.Plugins;
        if (!plugins.TryGetValue(PluginIds.Nebula, out var runtime)) return "API only. No multiplayer runtime, sync inactive.";
        if (!plugins.TryGetValue(PluginIds.NebulaApi, out var api)) return $"Nebula {runtime} without API. Sync inactive.";
        var assembly = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "NebulaAPI");
        var type = assembly.GetType("NebulaAPI.NebulaModAPI", throwOnError: true);
        bool Flag(string name) => type.GetProperty(name)?.GetValue(null) is bool value
            ? value : throw new MissingMemberException(type.FullName, name);
        if (!Flag("NebulaIsInstalled")) return "Nebula API did not detect the runtime. Sync inactive.";
        return $"Nebula {runtime}, API {api}, multiplayer active = {Flag("IsMultiplayerActive")}";
    }
}
