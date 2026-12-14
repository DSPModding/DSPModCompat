using System.Collections.Generic;

namespace DSPModCompat.DspCoreBridge;

public sealed class Module : ICompatModule
{
    public IEnumerable<CompatPatchDescriptor> Rules => new[]
    {
        new CompatPatchDescriptor("DSPCore.Diagnostics", CompatDomain.DspCoreBridge,
            "Include rule results and exceptions in DSPCore diagnostics.", context =>
            {
                CoreDiagnostics.EnsureAvailable();
                context.AddReporter(CoreDiagnostics.Report);
                return "Connected DSPCore Diagnostics and Errors";
            }) { RequiredPluginGuids = new[] { PluginIds.Core } },
        LdbToolDiagnostics.Rule
    };
}
