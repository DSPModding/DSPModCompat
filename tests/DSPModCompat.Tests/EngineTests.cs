using System;
using System.Collections.Generic;
using System.Linq;
using V = System.Version;

namespace DSPModCompat.Tests;

internal static class EngineTests
{
    internal static CompatPatchEngine Engine(CompatPatchContext context, params string[] flips) =>
        new(context, (section, key, fallback, _) => flips.Contains(section + "/" + key) ? !fallback : fallback);

    internal static void Run()
    {
        var plugins = new Dictionary<string, V>();
        using var context = new CompatPatchContext(plugins, _ => { });
        int applied = 0;
        var rule = new CompatPatchDescriptor("Example", CompatDomain.GameVersionFix, "sample", _ => (++applied).ToString())
        {
            TargetPluginGuid = "target", MinTargetVersion = new V(1, 2), MaxTargetVersionExclusive = new V(2, 0),
            RequiredPluginGuids = new[] { "a", "b" }, YieldToPluginGuids = new[] { "x", "y" }
        };
        PatchStatus Status(params string[] flips) => Engine(context, flips).Run(new[] { rule }).Single().Status;
        Check.Test("Missing target", () => Check.Equal(PatchStatus.MissingTarget, Status()));
        plugins["target"] = new V(1, 1, 99);
        Check.Test("Below minimum", () => Check.Equal(PatchStatus.TargetTooOld, Status()));
        plugins["target"] = new V(1, 2);
        plugins["a"] = new V();
        Check.Test("Every required plugin must exist", () => Check.Equal(PatchStatus.MissingDependency, Status()));
        plugins["b"] = new V();
        Check.Test("Inclusive minimum", () => Check.Equal(PatchStatus.Applied, Status()));
        plugins["target"] = new V(1, 99);
        Check.Test("Inside version range", () => Check.Equal(PatchStatus.Applied, Status()));
        plugins["y"] = new V();
        Check.Test("Any competing owner causes yield", () => Check.Equal(PatchStatus.YieldedToExistingMod, Status()));
        Check.Test("Force overrides coexistence", () => Check.Equal(PatchStatus.Applied, Status("ForceTakeover/Example")));
        plugins["target"] = new V(2, 0);
        Check.Test("Exclusive maximum wins over force", () => Check.Equal(PatchStatus.RetiredTargetUpgraded, Status("ForceTakeover/Example")));
        plugins["target"] = new V(2, 0, 1);
        Check.Test("Retired after upgrade", () => Check.Equal(PatchStatus.RetiredTargetUpgraded, Status()));
        Check.Test("Rule switch", () => Check.Equal(PatchStatus.DisabledRule, Status("GameVersionFix/Example")));
        Check.Test("Skipped rules never invoke Apply", () => Check.Equal(3, applied));
        foreach (var entry in new[] { (CompatDomain.GameVersionFix, "EnableGameVersionFixes"),
                     (CompatDomain.DspCoreBridge, "EnableDspCoreBridges"), (CompatDomain.NebulaSync, "EnableNebulaSyncPatches") })
        {
            Check.Test(entry.Item2, () =>
            {
                var general = new CompatPatchDescriptor("general", entry.Item1, "general", _ => "ok");
                Check.Equal(PatchStatus.DisabledDomain, Engine(context, "Domains/" + entry.Item2).Run(new[] { general }).Single().Status);
            });
        }
        var good = new CompatPatchDescriptor("good", CompatDomain.GameVersionFix, "general", _ => "ok");
        Check.Test("Default disabled and opt-in", () =>
        {
            var optIn = new CompatPatchDescriptor("opt", CompatDomain.NebulaSync, "opt in", _ => "ok") { DefaultEnabled = false };
            Check.Equal(PatchStatus.DisabledRule, Engine(context).Run(new[] { optIn }).Single().Status);
            Check.Equal(PatchStatus.Applied, Engine(context, "NebulaSync/opt").Run(new[] { optIn }).Single().Status);
        });
        Check.Test("Exception and duplicate ID isolated, general rule remains active", () =>
        {
            var error = new InvalidOperationException("broken");
            var broken = new CompatPatchDescriptor("bad", CompatDomain.GameVersionFix, "broken", _ => throw error);
            var results = Engine(context).Run(new[] { broken, broken, good }).ToArray();
            Check.Equal(PatchStatus.Failed, results[0].Status);
            Check.Equal(error, results[0].Exception);
            Check.Equal(PatchStatus.Failed, results[1].Status);
            Check.Equal(PatchStatus.Applied, results[2].Status);
        });
        Check.Test("Diagnostic exceptions are isolated and cleanup runs once", () =>
        {
            var messages = new List<string>();
            var scope = new CompatPatchContext(plugins, messages.Add);
            int calls = 0;
            scope.AddReporter(_ => throw new Exception("report"));
            scope.AddReporter(_ => calls++);
            scope.OnDispose(() => calls++);
            scope.Report(new PatchResult("sample", PatchStatus.Failed, "error", new Exception("apply")));
            scope.Dispose();
            scope.Dispose();
            Check.Equal(2, calls);
            Check.Equal(2, messages.Count);
        });
        Check.Test("Recipe rebuild only for missing entries", () =>
        {
            int calls = 0;
            void Run(Func<int, bool> cached) => RecipeCacheFix.Repair(new[] { 1, 2 }, cached, () => calls++, () => throw new Exception());
            Run(_ => true);
            Check.Equal(0, calls);
            Run(id => id == 1);
            Check.Equal(1, calls);
        });
        Check.Test("Duplicate recipe IDs preserve cache", () =>
        {
            try { RecipeCacheFix.Repair(new[] { 2, 2 }, _ => false, () => throw new Exception(), () => throw new Exception()); }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Duplicate")) { return; }
            throw new Exception("Duplicate not detected");
        });
        Check.Test("Rebuild exception restores original cache", () =>
        {
            bool restored = false;
            try { RecipeCacheFix.Repair(new[] { 1 }, _ => false, () => throw new FormatException(), () => restored = true); }
            catch (FormatException) { Check.True(restored); return; }
            throw new Exception("Rebuild failed silently");
        });
    }
}
