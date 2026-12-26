using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace HyperGenitals
{
    /// <summary>
    /// Animal genitals come from the RJW Animal Graphics Addon (RimNudeWorld_AnimalAddon),
    /// which overlays each race's `<body>_Lewd` texture on the animal while erect. This
    /// mod ships `<body>_Lewd_H6..H11` upscales of that art; the postfix below swaps the
    /// node onto the hyper texture once the animal's part severity reaches hyper sizes,
    /// and falls back to the base texture when the hyper one is missing.
    /// </summary>
    public static class Patches_AnimalAddon
    {
        private static readonly Dictionary<string, bool> cache = new Dictionary<string, bool>();

        public static void Patch(Harmony harmony)
        {
            Type nodeType = AccessTools.TypeByName("RimNudeWorld_AnimalAddon.PawnRenderNode_AnimalAddon");
            if (nodeType == null)
            {
                Log.Message("[Hyper Genitals] RJW Animal Graphics Addon not loaded; animal hyper sizes stay off.");
                return;
            }
            MethodInfo texPathFor = AccessTools.Method(nodeType, "TexPathFor", new[] { typeof(Pawn) });
            if (texPathFor == null)
                throw new MissingMethodException("PawnRenderNode_AnimalAddon.TexPathFor");
            harmony.Patch(texPathFor, null, new HarmonyMethod(typeof(Patches_AnimalAddon), nameof(Postfix)), null);
            Log.Message("[Hyper Genitals] Animal Graphics Addon hooked for hyper sizes.");
        }

        private static void Postfix(ref string __result, Pawn pawn)
        {
            if (__result.NullOrEmpty() || pawn == null)
                return;
            if (!HyperGenitalsMod.Settings.animalHyper)
                return;
            int index = GenitalSizes.AnimalSeverityIndex(pawn);
            if (index <= GenitalSizes.BaseMaxIndex)
                return;
            string hyper = __result + "_H" + index;
            string probe = hyper + "_north";
            if (!cache.TryGetValue(probe, out bool exists))
            {
                exists = ContentFinder<Texture2D>.Get(probe, false) != null;
                cache[probe] = exists;
            }
            if (exists)
                __result = hyper;
        }
    }
}