using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace DSPModCompat.Preloader;

internal sealed class RefreshTrafficFix : IPreloaderFix
{
    public string Name => "PlanetTransport.RefreshTraffic(int)";
    public bool OverlapsModFixerOne => true;

    public bool Apply(ModuleDefinition module)
    {
        var type = module.GetType("PlanetTransport");
        if (type == null || type.IsValueType || type.Methods.Any(m => m.Name == "RefreshTraffic")) return false;
        var target = type.Methods.SingleOrDefault(m => m.Name == "RefreshStationTraffic" && m.IsPublic &&
            !m.IsStatic && !m.HasGenericParameters && m.ReturnType.MetadataType == MetadataType.Void &&
            m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.Int32);
        if (target == null) return false;

        var method = new MethodDefinition("RefreshTraffic", MethodAttributes.Public, module.TypeSystem.Void);
        method.Parameters.Add(new ParameterDefinition(module.TypeSystem.Int32));
        var il = method.Body.GetILProcessor();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, target);
        il.Emit(OpCodes.Ret);
        type.Methods.Add(method);
        return true;
    }
}

internal sealed class StringTranslateFix : IPreloaderFix
{
    public string Name => "StringTranslate.Translate(string)";
    public bool OverlapsModFixerOne => true;

    public bool Apply(ModuleDefinition module)
    {
        if (module.GetType("StringTranslate") != null) return false;
        var target = module.GetType("Localization")?.Methods.SingleOrDefault(m => m.Name == "Translate" &&
            m.IsPublic && m.IsStatic && !m.HasGenericParameters && m.ReturnType.MetadataType == MetadataType.String &&
            m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.String);
        if (target == null) return false;

        var type = new TypeDefinition("", "StringTranslate", TypeAttributes.Public | TypeAttributes.Abstract |
            TypeAttributes.Sealed, module.TypeSystem.Object);
        var method = new MethodDefinition("Translate", MethodAttributes.Public | MethodAttributes.Static, module.TypeSystem.String);
        method.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
        var il = method.Body.GetILProcessor();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, target);
        il.Emit(OpCodes.Ret);
        type.Methods.Add(method);
        module.Types.Add(type);
        return true;
    }
}
