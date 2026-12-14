using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace DSPModCompat;

internal static class RecipeCacheFix
{
    internal const string Id = "LDBTool.RecipeCache";
    private static CompatPatchContext? context;

    internal static string Install(CompatPatchContext owner)
    {
        var target = AccessTools.DeclaredMethod(typeof(VFPreload), "InvokeOnLoadWorkEnded", Type.EmptyTypes)
            ?? throw new MissingMethodException("VFPreload", "InvokeOnLoadWorkEnded");
        var harmony = new Harmony(PluginIds.Compat + "." + Id);
        var postfix = new HarmonyMethod(typeof(RecipeCacheFix), nameof(AfterLoad))
        {
            after = new[] { PluginIds.LdbTool }, priority = Priority.Last
        };
        harmony.Patch(target, postfix: postfix);
        context = owner;
        owner.OnDispose(() =>
        {
            context = null;
            harmony.Unpatch(target, HarmonyPatchType.Postfix, harmony.Id);
        });
        return "Installed VFPreload.InvokeOnLoadWorkEnded postfix after LDBTool";
    }

    private static void AfterLoad()
    {
        if (context == null) return;
        try
        {
            var cache = RecipeProto.recipeExecuteData;
            Repair(LDB.recipes.dataArray.Select(recipe => recipe.ID), id => cache != null && cache.ContainsKey(id),
                RecipeProto.InitRecipeItems, () => RecipeProto.recipeExecuteData = cache);
        }
        catch (Exception ex)
        {
            context.Report(new PatchResult(Id, PatchStatus.Failed, ex.Message, ex));
        }
    }

    internal static void Repair(IEnumerable<int> recipeIds, Func<int, bool> cached, Action rebuild, Action restore)
    {
        var seen = new HashSet<int>();
        bool missing = false;
        foreach (int id in recipeIds)
        {
            // 原版会先替换整张表，再逐项 Add。重复 ID 会让它停在半成品上。
            if (!seen.Add(id)) throw new InvalidOperationException($"Duplicate recipe ID {id}. Kept the original cache.");
            if (!cached(id)) missing = true;
        }
        if (!missing) return;
        try { rebuild(); }
        catch
        {
            restore();
            throw;
        }
    }
}
