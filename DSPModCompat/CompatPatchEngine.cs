using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace DSPModCompat;

internal sealed class CompatPatchEngine
{
    private readonly CompatPatchContext context;
    private readonly Func<string, string, bool, string, bool> bind;
    private readonly Dictionary<CompatDomain, bool> enabled;

    internal CompatPatchEngine(CompatPatchContext context, ConfigFile config)
        : this(context, (section, key, value, description) => config.Bind(section, key, value, description).Value) { }

    internal CompatPatchEngine(CompatPatchContext context, Func<string, string, bool, string, bool> bind)
    {
        this.context = context;
        this.bind = bind;
        enabled = new Dictionary<CompatDomain, bool>
        {
            [CompatDomain.GameVersionFix] = bind("Domains", "EnableGameVersionFixes", true, "Enable runtime game fixes."),
            [CompatDomain.DspCoreBridge] = bind("Domains", "EnableDspCoreBridges", true, "Enable DSPCore integration."),
            [CompatDomain.NebulaSync] = bind("Domains", "EnableNebulaSyncPatches", true, "Enable multiplayer compatibility rules.")
        };
    }

    internal IEnumerable<PatchResult> Run(IEnumerable<CompatPatchDescriptor> rules)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in rules)
        {
            PatchResult result;
            try
            {
                if (!seen.Add(rule.Id)) throw new InvalidOperationException("Duplicate rule ID");
                result = Evaluate(rule);
            }
            catch (Exception ex)
            {
                result = new PatchResult(rule.Id, PatchStatus.Failed, ex.Message, ex);
            }
            yield return result;
        }
    }

    private PatchResult Evaluate(CompatPatchDescriptor rule)
    {
        PatchResult Result(PatchStatus status, string reason) => new(rule.Id, status, reason);
        var section = rule.Domain.ToString();
        bool active = bind(section, rule.Id, rule.DefaultEnabled, rule.Description);
        bool force = rule.YieldToPluginGuids.Length > 0 && bind("ForceTakeover", rule.Id, false,
            "Ignore coexistence with " + string.Join(", ", rule.YieldToPluginGuids) + ". Version limits still apply.");
        if (!enabled[rule.Domain]) return Result(PatchStatus.DisabledDomain, section);
        if (!active) return Result(PatchStatus.DisabledRule, "Disabled in configuration");

        var plugins = context.Plugins;
        if (rule.TargetPluginGuid is string target)
        {
            if (!plugins.TryGetValue(target, out var version)) return Result(PatchStatus.MissingTarget, target);
            if (rule.MaxTargetVersionExclusive != null && version >= rule.MaxTargetVersionExclusive)
                return Result(PatchStatus.RetiredTargetUpgraded, $"{target} {version} >= {rule.MaxTargetVersionExclusive}");
            if (rule.MinTargetVersion != null && version < rule.MinTargetVersion)
                return Result(PatchStatus.TargetTooOld, $"{target} {version} < {rule.MinTargetVersion}");
        }
        var missing = rule.RequiredPluginGuids.FirstOrDefault(id => !plugins.ContainsKey(id));
        if (missing != null) return Result(PatchStatus.MissingDependency, missing);
        var owner = rule.YieldToPluginGuids.FirstOrDefault(plugins.ContainsKey);
        if (owner != null && !force) return Result(PatchStatus.YieldedToExistingMod, owner);
        var reason = rule.Apply(context);
        return Result(PatchStatus.Applied, owner == null ? reason : $"Forced alongside {owner}. {reason}");
    }
}
