using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DSPModCompat.Preloader;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Patcher = DSPModCompat.Preloader.Preloader;

namespace DSPModCompat.Tests;

internal static class PreloaderTests
{
    public static void Run()
    {
        Check.Test("Preloader targets only the game", () =>
        {
            Check.Equal("Assembly-CSharp.dll", Patcher.TargetDLLs.Single());
            using var game = Game();
            game.Name.Name = "Other";
            Check.Equal(0, Patch(game).Count);
        });
        Check.Test("Both forwarders survive a Cecil round trip and a second pass", () =>
        {
            using var game = Game();
            Check.Equal(2, Patch(game).Count(s => s.StartsWith("Restored")));
            using var bytes = new MemoryStream();
            game.Write(bytes);
            bytes.Position = 0;
            using var copy = AssemblyDefinition.ReadAssembly(bytes);
            Check.Equal(2, Patch(copy).Count(s => s.StartsWith("Skipped")));
            var module = copy.MainModule;
            var traffic = module.GetType("PlanetTransport").Methods.Single(m => m.Name == "RefreshTraffic");
            Check.True(traffic.IsPublic && !traffic.IsStatic);
            Check.Equal("System.Int32", traffic.Parameters.Single().ParameterType.FullName);
            CheckBody(traffic, "RefreshStationTraffic", OpCodes.Ldarg_0, OpCodes.Ldarg_1, OpCodes.Call, OpCodes.Ret);
            var translate = module.Types.Single(t => t.Name == "StringTranslate").Methods.Single();
            Check.True(translate.IsPublic && translate.IsStatic);
            Check.Equal("System.String StringTranslate::Translate(System.String)", translate.FullName);
            CheckBody(translate, "Translate", OpCodes.Ldarg_0, OpCodes.Call, OpCodes.Ret);
        });
        Check.Test("Incompatible replacements leave no partial types or methods", () =>
        {
            using var game = Game();
            var module = game.MainModule;
            module.GetType("Localization").Methods.Single().IsStatic = false;
            module.GetType("PlanetTransport").Methods.Single().Parameters.Clear();
            Check.Equal(2, Patch(game).Count(s => s.StartsWith("Skipped")));
            Check.True(module.GetType("StringTranslate") == null);
            Check.Equal(1, module.GetType("PlanetTransport").Methods.Count);
        });
        Check.Test("Preexisting members stay untouched even when forced", () =>
        {
            using var game = Game();
            var module = game.MainModule;
            module.Types.Add(new TypeDefinition("", "StringTranslate", TypeAttributes.Public));
            module.GetType("PlanetTransport").Methods.Single().Name = "RefreshTraffic";
            Check.Equal(2, Patch(game, true, true).Count(s => s.StartsWith("Skipped")));
            Check.Equal(0, module.GetType("StringTranslate").Methods.Count);
        });
        Check.Test("Nested ModFixerOne detection, yielding and force override", () =>
        {
            using var game = Game();
            var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N"));
            var folder = Directory.CreateDirectory(Path.Combine(root, "starfi5h-ModFixerOne"));
            try
            {
                var file = Path.Combine(folder.FullName, "ModFixerOnePreloader.dll");
                File.WriteAllText(file + ".disabled", "");
                Check.True(!Patcher.DetectModFixerOne(root));
                File.Move(file + ".disabled", file);
                bool found = Patcher.DetectModFixerOne(root);
                Check.True(found);
                Check.Equal(2, Patch(game, found).Count(s => s.Contains("yielded")));
                Check.Equal(2, Patch(game, found, true).Count(s => s.StartsWith("Restored")));
            }
            finally { Directory.Delete(root, true); }
        });
        Check.Test("A failed preloader fix leaves later rules active", () =>
        {
            using var game = Game();
            var errors = new List<string>();
            PreloaderPipeline.Apply(game, false, false, _ => { }, errors.Add,
                new IPreloaderFix[] { new BrokenFix(), new StringTranslateFix() });
            Check.True(errors.Single().Contains("broken"));
            Check.True(game.MainModule.GetType("StringTranslate") != null);
        });
    }

    private static List<string> Patch(AssemblyDefinition game, bool installed = false, bool force = false)
    {
        var messages = new List<string>();
        PreloaderPipeline.Apply(game, installed, force, messages.Add, message => throw new Exception(message));
        return messages;
    }

    private static void CheckBody(MethodDefinition method, string target, params OpCode[] codes)
    {
        var body = method.Body.Instructions;
        Check.True(body.Select(i => i.OpCode).SequenceEqual(codes));
        var call = (MethodReference)body.Single(i => i.OpCode == OpCodes.Call).Operand;
        Check.Equal(target, call.Name);
        Check.True(call.Resolve() != method);
    }

    private static AssemblyDefinition Game()
    {
        var game = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("Assembly-CSharp", new System.Version(1, 0)),
            "Assembly-CSharp.dll", ModuleKind.Dll);
        var module = game.MainModule;
        var types = module.TypeSystem;
        var planet = new TypeDefinition("", "PlanetTransport", TypeAttributes.Public, types.Object);
        var refresh = new MethodDefinition("RefreshStationTraffic", MethodAttributes.Public, types.Void);
        refresh.Parameters.Add(new ParameterDefinition(types.Int32));
        refresh.Body.GetILProcessor().Emit(OpCodes.Ret);
        planet.Methods.Add(refresh);
        module.Types.Add(planet);
        var localization = new TypeDefinition("", "Localization", TypeAttributes.Public, types.Object);
        var translate = new MethodDefinition("Translate", MethodAttributes.Public | MethodAttributes.Static, types.String);
        translate.Parameters.Add(new ParameterDefinition(types.String));
        translate.Body.GetILProcessor().Emit(OpCodes.Ldarg_0);
        translate.Body.GetILProcessor().Emit(OpCodes.Ret);
        localization.Methods.Add(translate);
        module.Types.Add(localization);
        return game;
    }

    private sealed class BrokenFix : IPreloaderFix
    {
        public string Name => "broken";
        public bool OverlapsModFixerOne => false;
        public bool Apply(ModuleDefinition module) => throw new InvalidOperationException();
    }
}
