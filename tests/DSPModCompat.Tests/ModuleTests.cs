using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using DSPModCompat.DspCoreBridge;
using V = System.Version;

namespace DSPModCompat.Tests;

internal static class ModuleTests
{
    internal static void Run()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        var plugins = new Dictionary<string, V>();
        using var context = new CompatPatchContext(plugins, message => throw new Exception(message));
        var failures = new List<PatchResult>();
        List<CompatPatchDescriptor> Discover() => CompatModuleLoader.Discover(context, directory, failures.Add);
        Check.Test("No optional plugins means no file loads", () =>
        {
            var rules = CompatModuleLoader.Discover(context, directory, failures.Add, _ => throw new Exception());
            Check.Equal(0, failures.Count);
            Check.Equal(CompatDomain.GameVersionFix, rules.Single().Domain);
        });
        Check.Test("BepInEx creates all switches and reloads player overrides", () =>
        {
            string path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".cfg");
            try
            {
                plugins[PluginIds.NebulaApi] = new V();
                plugins[PluginIds.NebulaAssist] = new V();
                var config = new ConfigFile(path, false);
                var rules = Discover();
                var initial = new CompatPatchEngine(context, config).Run(rules).ToArray();
                Check.Equal(PatchStatus.YieldedToExistingMod, initial.Last().Status);
                Check.Equal(7, config.Count);
                config["Domains", "EnableGameVersionFixes"].BoxedValue = false;
                config["ForceTakeover", "Nebula.SessionGuard"].BoxedValue = true;
                var reloaded = new CompatPatchEngine(context, new ConfigFile(path, false)).Run(rules).ToArray();
                Check.Equal(PatchStatus.DisabledDomain, reloaded.First().Status);
                Check.Equal(PatchStatus.Applied, reloaded.Last().Status);
            }
            finally
            {
                plugins.Clear();
                File.Delete(path);
            }
        });
        plugins[PluginIds.LdbTool] = new V(3, 0, 2);
        plugins[PluginIds.ModFixer] = new V();
        Check.Test("Installed ModFixerOne owns old LDBTool repair", () =>
            Check.Equal(PatchStatus.YieldedToExistingMod, EngineTests.Engine(context).Run(Discover()).Single().Status));
        plugins[PluginIds.LdbTool] = new V(3, 0, 3);
        Check.Test("LDBTool 3.0.3 retired the cache repair", () =>
            Check.Equal(PatchStatus.RetiredTargetUpgraded, EngineTests.Engine(context).Run(Discover()).Single().Status));
        foreach (string id in new[] { PluginIds.NebulaApi, PluginIds.Nebula })
        {
            plugins[id] = new V();
            Check.Test("Nebula discovery via " + id, () =>
            {
                var rule = Discover().Single(r => r.Domain == CompatDomain.NebulaSync);
                var result = EngineTests.Engine(context).Run(new[] { rule }).Single();
                Check.Equal(PatchStatus.Applied, result.Status);
                Check.True(result.Reason.Contains("inactive"));
            });
            plugins.Remove(id);
        }
        plugins[PluginIds.NebulaApi] = new V();
        plugins[PluginIds.NebulaAssist] = new V();
        Check.Test("NebulaCompatibilityAssist yields unless explicitly forced", () =>
        {
            var rules = Discover().Where(r => r.Domain == CompatDomain.NebulaSync).ToList();
            Check.Equal(PatchStatus.YieldedToExistingMod, EngineTests.Engine(context).Run(rules).Single().Status);
            Check.Equal(PatchStatus.Applied, EngineTests.Engine(context, "ForceTakeover/Nebula.SessionGuard").Run(rules).Single().Status);
        });
        plugins[PluginIds.Nebula] = new V();
        plugins[PluginIds.Core] = new V();
        Check.Test("Both Nebula GUIDs load once, DSPCore rules register without touching its API", () =>
        {
            var rules = Discover();
            Check.Equal(1, rules.Count(r => r.Domain == CompatDomain.NebulaSync));
            Check.Equal(2, rules.Count(r => r.Domain == CompatDomain.DspCoreBridge));
            Check.Equal(0, failures.Count);
        });
        Check.Test("Missing DLLs are isolated from built-in rules", () =>
        {
            var errors = new List<PatchResult>();
            var rules = CompatModuleLoader.Discover(context, Path.Combine(directory, "missing"), errors.Add);
            Check.Equal(CompatDomain.GameVersionFix, rules.Single().Domain);
            Check.Equal(2, errors.Count);
            Check.True(errors.All(r => r.Status == PatchStatus.Failed && r.Exception != null));
        });
        Check.Test("One broken bridge leaves the other discoverable by sibling path", () =>
        {
            var errors = new List<PatchResult>();
            var rules = CompatModuleLoader.Discover(context, directory, errors.Add, path =>
            {
                if (path == Path.Combine(directory, "DSPModCompat.NebulaBridge.dll")) return new NebulaBridge.Module();
                throw new BadImageFormatException(path);
            });
            Check.True(errors.Single().Exception is BadImageFormatException);
            Check.True(rules.Any(r => r.Domain == CompatDomain.NebulaSync));
        });
        Check.Test("Unverified LDBTool versions retire diagnostic forwarding", () =>
        {
            plugins[PluginIds.LdbTool] = new V(3, 0, 4);
            Check.Equal(PatchStatus.RetiredTargetUpgraded, EngineTests.Engine(context).Run(new[] { LdbToolDiagnostics.Rule }).Single().Status);
        });
        Check.Test("Only LDBTool conflict and load messages reach DSPCore", () =>
        {
            var received = new List<bool>();
            using var listener = new LdbToolDiagnostics(context, (error, _) => received.Add(error));
            using var ldb = new ManualLogSource("LDBTool");
            using var other = new ManualLogSource("Other");
            void Send(ILogSource source, LogLevel level, string text) => listener.LogEvent(source, new LogEventArgs(text, level, source));
            Send(other, LogLevel.Warning, "Duplicate RecipeId:1");
            Send(ldb, LogLevel.Info, "Duplicate RecipeId:1");
            Send(ldb, LogLevel.Warning, "Done.");
            Send(ldb, LogLevel.Warning, "Duplicate RecipeId:1 Name:test");
            Send(ldb, LogLevel.Warning, "Edit Error: ID:1 Type:ItemProto");
            Send(ldb, LogLevel.Error, "[CustomID] ID:1 Name:test");
            Send(ldb, LogLevel.Error, "Error calling ItemProto init functions");
            Check.True(received.SequenceEqual(new[] { false, false, true, true }));
        });
    }
}
