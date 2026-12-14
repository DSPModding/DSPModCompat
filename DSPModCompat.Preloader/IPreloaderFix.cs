using Mono.Cecil;

namespace DSPModCompat.Preloader;

internal interface IPreloaderFix
{
    string Name { get; }
    bool OverlapsModFixerOne { get; }
    bool Apply(ModuleDefinition module);
}
