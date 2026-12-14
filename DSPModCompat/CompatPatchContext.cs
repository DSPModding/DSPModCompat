using System;
using System.Collections.Generic;
using PluginVersion = System.Version;

namespace DSPModCompat;

public sealed class CompatPatchContext : IDisposable
{
    private readonly Action<string> error;
    private readonly Stack<Action> cleanup = new();
    private readonly List<Action<PatchResult>> reporters = new();

    public CompatPatchContext(IReadOnlyDictionary<string, PluginVersion> plugins, Action<string> error)
    {
        Plugins = plugins;
        this.error = error;
    }

    public IReadOnlyDictionary<string, PluginVersion> Plugins { get; }
    public void AddReporter(Action<PatchResult> report) => reporters.Add(report);
    public void OnDispose(Action release) => cleanup.Push(release);

    public void Report(PatchResult result)
    {
        if (result.Exception != null) error($"{result}\n{result.Exception}");
        foreach (var report in reporters)
        {
            try { report(result); }
            catch (Exception ex) { error($"Cannot forward {result.Id} to diagnostic sink. {ex}"); }
        }
    }

    public void Dispose()
    {
        while (cleanup.Count > 0)
        {
            try { cleanup.Pop()(); }
            catch (Exception ex) { error($"Patch cleanup failed. {ex}"); }
        }
        reporters.Clear();
    }
}
