using System.Collections.Generic;

namespace DSPModCompat;

internal sealed class GameVersionFixes : ICompatModule
{
    public IEnumerable<CompatPatchDescriptor> Rules => new[]
    {
        new CompatPatchDescriptor(RecipeCacheFix.Id, CompatDomain.GameVersionFix,
            "Rebuild a missing recipe cache after legacy LDBTool finishes loading.", RecipeCacheFix.Install)
        {
            TargetPluginGuid = PluginIds.LdbTool,
            MinTargetVersion = new System.Version(3, 0, 0),
            MaxTargetVersionExclusive = new System.Version(3, 0, 3),
            YieldToPluginGuids = new[] { PluginIds.ModFixer }
        }
    };
}
