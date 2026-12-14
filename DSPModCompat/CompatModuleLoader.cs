using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace DSPModCompat;

internal static class CompatModuleLoader
{
    internal static List<CompatPatchDescriptor> Discover(CompatPatchContext context, string directory,
        Action<PatchResult> report, Func<string, ICompatModule>? load = null)
    {
        var rules = new List<CompatPatchDescriptor>(new GameVersionFixes().Rules);
        load ??= Load;
        var plugins = context.Plugins;
        if (plugins.ContainsKey(PluginIds.Core)) Register("DSPModCompat.DspCoreBridge", CompatDomain.DspCoreBridge);
        if (plugins.ContainsKey(PluginIds.Nebula) || plugins.ContainsKey(PluginIds.NebulaApi))
            Register("DSPModCompat.NebulaBridge", CompatDomain.NebulaSync);
        return rules;

        void Register(string name, CompatDomain domain)
        {
            try
            {
                var module = load(Path.Combine(directory, name + ".dll"));
                var entries = module.Rules.ToArray();
                if (entries.Any(rule => rule.Domain != domain)) throw new InvalidDataException($"Expected {domain} rules");
                rules.AddRange(entries);
            }
            catch (Exception ex)
            {
                report(new PatchResult(name, PatchStatus.Failed, ex.Message, ex));
            }
        }
    }

    private static ICompatModule Load(string path)
    {
        var assembly = Assembly.LoadFrom(path);
        string name = Path.GetFileNameWithoutExtension(path);
        if (assembly.GetName().Name != name) throw new InvalidDataException($"Unexpected assembly at {path}");
        var type = assembly.GetType(name + ".Module", throwOnError: true);
        return (ICompatModule)Activator.CreateInstance(type);
    }
}
