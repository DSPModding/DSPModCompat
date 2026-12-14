using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Mono.Cecil;

namespace DSPModCompat.Preloader;

public static class Preloader
{
    public static IEnumerable<string> TargetDLLs { get; } = new[] { "Assembly-CSharp.dll" };

    public static void Patch(AssemblyDefinition assembly)
    {
        var log = Logger.CreateLogSource("DSPModCompat.Preloader");
        try
        {
            var config = new ConfigFile(Path.Combine(Paths.ConfigPath, "DSPModCompat.Preloader.cfg"), false);
            if (!config.Bind("Compatibility", "Enabled", true, "Restore missing game methods before loading.").Value)
                return;

            var force = config.Bind("Compatibility", "ForceTakeover", false,
                "Run even with ModFixerOnePreloader.dll. Another patcher may inject duplicates.").Value;
            bool installed = DetectModFixerOne(Paths.PatcherPluginPath);
            if (installed && force)
                log.LogWarning("ForceTakeover enabled alongside ModFixerOnePreloader.dll. Check for duplicate methods.");
            PreloaderPipeline.Apply(assembly, installed, force, log.LogInfo, log.LogError);
        }
        catch (Exception ex)
        {
            // 检测失败时保留原程序集，避免和其他预加载器重复注入。
            log.LogError($"Preloader skipped. Check the patchers directory and configuration. {ex}");
        }
    }

    internal static bool DetectModFixerOne(string directory) => Directory.Exists(directory) &&
        Directory.EnumerateFiles(directory, "*.dll", SearchOption.AllDirectories).Any(path =>
            string.Equals(Path.GetFileName(path), "ModFixerOnePreloader.dll", StringComparison.OrdinalIgnoreCase));
}
