using System;
using System.Linq;
using System.Reflection;

namespace DSPModCompat.DspCoreBridge;

internal static class CoreDiagnostics
{
    private static readonly Assembly Core = AppDomain.CurrentDomain.GetAssemblies()
        .Single(assembly => assembly.GetName().Name == "DSPCore");

    internal static void EnsureAvailable()
    {
        foreach (var name in new[] { "Info", "Warn", "Error" }) DiagnosticMethod(name);
        ExceptionMethod();
    }

    private static MethodInfo DiagnosticMethod(string name) =>
        Core.GetType("DSPCore.Diagnostics", true).GetMethod(name,
            new[] { typeof(string), typeof(string), typeof(string), typeof(string) })
        ?? throw new MissingMethodException("DSPCore.Diagnostics", name);

    private static MethodInfo ExceptionMethod() => Core.GetType("DSPCore.Errors", true)
        .GetMethod("ReportException", new[] { typeof(string), typeof(Exception) })
        ?? throw new MissingMethodException("DSPCore.Errors", "ReportException");

    internal static void Report(PatchResult result)
    {
        const string owner = PluginIds.Compat;
        string code = "compat." + result.Id;
        string message = $"{result.Status} - {result.Reason}";
#if LOCAL_DSPCORE
        if (result.Status == PatchStatus.Failed) DSPCore.Diagnostics.Error(owner, code, message, result.Id);
        else DSPCore.Diagnostics.Info(owner, code, message, result.Id);
        if (result.Exception != null) DSPCore.Errors.ReportException(owner, result.Exception);
#else
        DiagnosticMethod(result.Status == PatchStatus.Failed ? "Error" : "Info")
            .Invoke(null, new object[] { owner, code, message, result.Id });
        if (result.Exception != null) ExceptionMethod().Invoke(null, new object[] { owner, result.Exception });
#endif
    }

    internal static void ReportLdbIssue(bool error, string message)
    {
        const string code = "compat.ldbtool.proto";
#if LOCAL_DSPCORE
        if (error) DSPCore.Diagnostics.Error(PluginIds.LdbTool, code, message);
        else DSPCore.Diagnostics.Warn(PluginIds.LdbTool, code, message);
#else
        DiagnosticMethod(error ? "Error" : "Warn").Invoke(null, new object?[] { PluginIds.LdbTool, code, message, null });
#endif
    }
}
