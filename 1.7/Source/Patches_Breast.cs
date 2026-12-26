using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using rjw;

namespace HyperGenitals
{
    /// <summary>
    /// Fixes for breast sizing at hyper stages (the example mod extends breast stages
    /// past RJW's Titanic):
    ///  * weight: RJW's formula is cubic in band + 2*cup, so a linear cup continuation
    ///    into the hundreds makes weight explode. Past the base top cup the weight is
    ///    evaluated on a compressed total, tuned so the hyper top weighs ~1000 kg
    ///    (WeightCompression) instead of the raw ~1500.
    ///  * bra number: the band is bandSizeBase * bodySize and never moves, so the bra
    ///    size sticks at 34 forever. Past the base top cup the band grows gently with
    ///    the cup, the way a real fitting would take up slack.
    ///  * cup letter: the label list is indexed by the cup value and only has 47
    ///    entries, so hyper cups show ??? or a clamped letter. The list is extended
    ///    with cycled, decade-prefixed labels so every cup value has a name.
    /// </summary>
    public static class Patches_Breast
    {
        private const float BaseTopCup = 61f;      // RJW's largest base cup value (Titanic)
        // Compressed-total factor past the base top cup; tuned so the hyper top
        // (cup 171, grown band) weighs ~1000 kg instead of the raw ~1500 or the
        // old tight compression's ~150.
        private const float WeightCompression = 0.78f;
        private const float BandGrowthPerCup = 0.25f;
        private const int LabelTarget = 200;

        public static void Patch(Harmony harmony)
        {
            try
            {
                Type calc = AccessTools.TypeByName("rjw.PartSizeCalculator");
                if (calc == null)
                    return; // RJW not loaded
                Type internalType = null;
                foreach (Type nested in calc.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (nested.Name == "Internal")
                    {
                        internalType = nested;
                        break;
                    }
                }
                MethodInfo tryGetBreastSize = internalType == null
                    ? null
                    : AccessTools.Method(internalType, "TryGetBreastSize");
                if (tryGetBreastSize != null)
                    harmony.Patch(tryGetBreastSize, null, new HarmonyMethod(typeof(Patches_Breast), nameof(BreastSizePostfix)), null);

                MethodInfo calcWeight = AccessTools.Method(typeof(BreastSize), "CalculateWeight",
                    new[] { typeof(float), typeof(float), typeof(float) });
                if (calcWeight != null)
                    harmony.Patch(calcWeight, null, new HarmonyMethod(typeof(Patches_Breast), nameof(WeightPostfix)), null);

                ExtendCupLabels();
            }
            catch (Exception ex)
            {
                Log.Warning($"[Hyper Genitals] Breast sizing fixes not applied: {ex.Message}");
            }
        }

        private static void ExtendCupLabels()
        {
            Type cfg = AccessTools.TypeByName("rjw.BraSizeConfigDef");
            if (cfg == null)
                return;
            object def = AccessTools.Property(cfg, "Instance")?.GetValue(null);
            if (def == null)
                return;
            if (AccessTools.Field(cfg, "cupSizeLabels")?.GetValue(def) is not List<string> labels)
                return;
            int cycle = labels.Count;
            if (cycle == 0 || labels.Count >= LabelTarget)
                return;
            List<string> baseLabels = new List<string>(labels);
            for (int i = labels.Count; i < LabelTarget; i++)
            {
                int decade = i / cycle;
                labels.Add(decade == 1 ? baseLabels[i % cycle] : $"{decade}{baseLabels[i % cycle]}");
            }
            Log.Message($"[Hyper Genitals] Cup labels extended to {labels.Count} entries.");
        }

        private static void BreastSizePostfix(HediffDef def, float severity, float bodySize, ref BreastSize __result)
        {
            if (__result.cupSize <= BaseTopCup)
                return;
            float baseBand = Mathf.Round(BraSizeConfigDef.Instance.bandSizeBase * bodySize / 2f) * 2f;
            __result.bandSize = Mathf.Round((baseBand + (__result.cupSize - BaseTopCup) * BandGrowthPerCup) / 2f) * 2f;
        }

        private static void WeightPostfix(float cupSize, float bandSize, float density, ref float __result)
        {
            float total = bandSize + cupSize * 2f;
            float baseTotal = bandSize + BaseTopCup * 2f;
            if (total <= baseTotal)
                return;
            float target = baseTotal + (total - baseTotal) * WeightCompression;
            __result = (float)(Math.Pow((target - 15.4) / 3.4, 3) / 1000.0) * density;
        }
    }
}