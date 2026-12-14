using System;
using System.Collections.Generic;
using Mono.Cecil;

namespace DSPModCompat.Preloader;

internal static class PreloaderPipeline
{
    private static readonly IPreloaderFix[] Fixes = { new RefreshTrafficFix(), new StringTranslateFix() };

    internal static void Apply(AssemblyDefinition assembly, bool modFixerInstalled, bool force,
        Action<string> info, Action<string> error, IEnumerable<IPreloaderFix>? fixes = null)
    {
        if (assembly.Name.Name != "Assembly-CSharp") return;
        foreach (var fix in fixes ?? Fixes)
        {
            try
            {
                if (modFixerInstalled && !force && fix.OverlapsModFixerOne)
                {
                    info($"{fix.Name} yielded to ModFixerOnePreloader.dll");
                    continue;
                }
                info(fix.Apply(assembly.MainModule) ? $"Restored {fix.Name}" : $"Skipped {fix.Name} (present or incompatible signature)");
            }
            catch (Exception ex)
            {
                error($"{fix.Name} failed. {ex}");
            }
        }
    }
}
