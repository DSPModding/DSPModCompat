using System;
using BepInEx.Logging;

namespace DSPModCompat.DspCoreBridge;

internal sealed class LdbToolDiagnostics : ILogListener
{
    private const string Id = "LDBTool.ProtoDiagnostics";
    private readonly Action<bool, string> forward;
    private readonly CompatPatchContext context;

    internal LdbToolDiagnostics(CompatPatchContext context, Action<bool, string> forward)
    {
        this.context = context;
        this.forward = forward;
    }

    internal static CompatPatchDescriptor Rule => new(Id, CompatDomain.DspCoreBridge,
        "Forward LDBTool proto conflicts and load errors to DSPCore.", owner =>
        {
            CoreDiagnostics.EnsureAvailable();
            var listener = new LdbToolDiagnostics(owner, CoreDiagnostics.ReportLdbIssue);
            Logger.Listeners.Add(listener);
            owner.OnDispose(() => Logger.Listeners.Remove(listener));
            return "Listening for LDBTool proto conflicts and load errors";
        })
    {
        TargetPluginGuid = PluginIds.LdbTool,
        RequiredPluginGuids = new[] { PluginIds.Core },
        // 日志格式只核对过 3.0.3。下一补丁版需要重新核对。
        MinTargetVersion = new System.Version(3, 0, 3),
        MaxTargetVersionExclusive = new System.Version(3, 0, 4)
    };

    public void LogEvent(object sender, LogEventArgs eventArgs)
    {
        if (eventArgs.Source.SourceName != "LDBTool" || eventArgs.Data is not string text) return;
        bool Match(string prefix) => text.StartsWith(prefix, StringComparison.Ordinal);
        bool relevant = eventArgs.Level switch
        {
            LogLevel.Error => Match("[CustomID]") || Match("Error calling ItemProto init functions"),
            LogLevel.Warning => Match("Duplicate RecipeId:") || Match("Edit Error:"),
            _ => false
        };
        if (!relevant) return;
        try { forward(eventArgs.Level == LogLevel.Error, text); }
        catch (Exception ex) { context.Report(new PatchResult(Id, PatchStatus.Failed, ex.Message, ex)); }
    }

    public void Dispose() { }
}
