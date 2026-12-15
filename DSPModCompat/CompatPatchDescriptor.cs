using System;
using System.Collections.Generic;
using PluginVersion = System.Version;

namespace DSPModCompat;

public enum CompatDomain { GameVersionFix, DspCoreBridge, NebulaSync }

public enum PatchStatus
{
    Applied, DisabledDomain, DisabledRule, MissingTarget, TargetTooOld, RetiredTargetUpgraded,
    MissingDependency, YieldedToExistingMod, Failed
}

public sealed class CompatPatchDescriptor
{
    public CompatPatchDescriptor(string id, CompatDomain domain, string description, Func<CompatPatchContext, string> apply)
    {
        Id = id;
        Domain = domain;
        Description = description;
        Apply = apply;
    }

    public string Id { get; }
    public CompatDomain Domain { get; }
    public string Description { get; }
    public string? TargetPluginGuid { get; set; }
    public PluginVersion? MinTargetVersion { get; set; }
    public PluginVersion? MaxTargetVersionExclusive { get; set; }
    public string[] RequiredPluginGuids { get; set; } = Array.Empty<string>();
    public string[] YieldToPluginGuids { get; set; } = Array.Empty<string>();
    public bool DefaultEnabled { get; set; } = true;
    public Func<CompatPatchContext, string> Apply { get; }
}

public sealed class PatchResult
{
    public PatchResult(string id, PatchStatus status, string reason, Exception? exception = null)
    {
        Id = id;
        Status = status;
        Reason = reason;
        Exception = exception;
    }

    public string Id { get; }
    public PatchStatus Status { get; }
    public string Reason { get; }
    public Exception? Exception { get; }
    public override string ToString() => $"[{Status}] {Id} - {Reason}";
}

public interface ICompatModule
{
    IEnumerable<CompatPatchDescriptor> Rules { get; }
}

public static class PluginIds
{
    public const string Compat = "org.dspmodding.dspmodcompat";
    public const string Core = "org.dspmodding.dspcore";
    public const string Nebula = "dsp.nebula-multiplayer";
    public const string NebulaApi = "dsp.nebula-multiplayer-api";
    public const string NebulaAssist = "NebulaCompatibilityAssist";
    public const string ModFixer = "starfi5h.plugin.ModFixerOne";
    public const string LdbTool = "me.xiaoye97.plugin.Dyson.LDBTool";
}
