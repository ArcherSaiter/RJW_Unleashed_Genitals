using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace HyperGenitals
{
    /// <summary>
    /// Optional spawn-time hyper sizes. RJW rolls part size at creation through
    /// HediffComp_SexPart.CalculateSize as a gaussian(0.5, 0.125) clamped to 0.01-1, so
    /// hyper sizes would only ever come from the slider, Character Editor or genes.
    ///
    /// Two shapes, chosen by the "extended gaussian tail" setting:
    ///  * uniform (off): the configured chance re-rolls the size flat across 1.2-2.2;
    ///  * unified extended gaussian (on): one gaussian spanning the whole 0-2.2 range
    ///    instead of a 0-1 base plus a separate tail. Its spread is solved from the
    ///    chance so the bell's tail above 1.2 lands at exactly that probability; at a
    ///    low chance (1-5%) the shape is small low, medium high, large low, hyper very
    ///    low. The sample is clamped at the configurable minimum part size (0.001 by
    ///    default) and capped at the biggest drawn hyper size.
    ///
    /// Either way this only touches creatures that validly spawn parts, and only the
    /// Penis / Vagina / Anus families - breasts belong to the breast-extending mods.
    /// </summary>
    public static class Patches_RJWSpawn
    {
        private static FieldInfo genitalFamilyField;
        private static readonly HashSet<string> hyperFamilies = new HashSet<string> { "Penis", "Vagina", "Anus" };

        private const float Mean = 0.5f;
        private const float HyperThreshold = 1.2f;

        public static void Patch(Harmony harmony)
        {
            Type compType = AccessTools.TypeByName("rjw.HediffComp_SexPart");
            if (compType == null)
                return; // RJW not loaded
            MethodInfo calculateSize = AccessTools.Method(compType, "CalculateSize", new[] { typeof(Pawn), typeof(float) });
            if (calculateSize == null)
                throw new MissingMethodException("rjw.HediffComp_SexPart.CalculateSize");
            genitalFamilyField = AccessTools.Field(AccessTools.TypeByName("rjw.HediffDef_SexPart"), "genitalFamily");
            harmony.Patch(calculateSize, null, new HarmonyMethod(typeof(Patches_RJWSpawn), nameof(Postfix)), null);
        }

        private static void Postfix(object __instance, Pawn pawn, float bodySize, ref float __result)
        {
            var settings = HyperGenitalsMod.Settings;
            if (settings == null || pawn == null || bodySize <= 0f)
                return;
            if (!IsHyperFamily(__instance))
                return;

            float max = GenitalSizes.CommonIntervals[Math.Min(GenitalSizes.MaxIndex, GenitalSizes.CommonIntervals.Length - 1)];

            if (settings.hyperSpawnGaussian)
            {
                // one unified gaussian over the whole range: solve its spread from the
                // chance so P(size >= 1.2) equals the chance, then clamp into [min, max]
                float minSize = settings.hyperSpawnMinSize;
                int buckets = Math.Max(1, GenitalSizes.MaxIndex + 1);
                float minProb = settings.hyperSpawnMinProb;
                if (minProb > 0f && Rand.Chance(minProb * buckets))
                {
                    // probability floor: with this weight, every equal-width slice of
                    // the range gets at least minProb of spawning, so no size is ever
                    // impossible even when the gaussian starves it
                    float width = (max - minSize) / buckets;
                    int slice = Rand.Range(0, buckets - 1);
                    float lo = minSize + slice * width;
                    __result = Rand.Range(lo, lo + width) * bodySize;
                    return;
                }
                float sigma = SolveSigma(settings.hyperSpawnChance);
                float size = Mathf.Clamp(Rand.Gaussian(Mean, sigma), minSize, max);
                __result = size * bodySize;
                return;
            }

            float chance = settings.hyperSpawnChance;
            if (chance <= 0f || !Rand.Chance(chance))
                return;
            float min = GenitalSizes.CommonIntervals[GenitalSizes.BaseMaxIndex + 1];
            __result = Rand.Range(min, max) * bodySize;
        }

        /// <summary>
        /// Spread whose upper tail at HyperThreshold equals the requested chance.
        /// Returns the vanilla spread when the chance is negligible.
        /// </summary>
        private static float SolveSigma(float chance)
        {
            if (chance <= 0.001f)
                return 0.125f;
            if (chance >= 0.999f)
                return 2f;
            double z = InverseNormalCdf(1.0 - chance);
            if (z <= 1e-6)
                return 2f;
            return Mathf.Clamp((float)((HyperThreshold - Mean) / z), 0.125f, 2f);
        }

        /// <summary>Acklam's inverse normal CDF approximation; accurate to ~1e-9.</summary>
        private static double InverseNormalCdf(double p)
        {
            const double a1 = -3.969683028665376e+01;
            const double a2 = 2.209460984245205e+02;
            const double a3 = -2.759285104469687e+02;
            const double a4 = 1.383577518672690e+02;
            const double a5 = -3.066479806614716e+01;
            const double a6 = 2.506628277459239e+00;
            const double b1 = -5.447609879822406e+01;
            const double b2 = 1.615858368580409e+02;
            const double b3 = -1.556989798598866e+02;
            const double b4 = 6.680131188771972e+01;
            const double b5 = -1.328068155288572e+01;
            const double c1 = -7.784894002430293e-03;
            const double c2 = -3.223964580411365e-01;
            const double c3 = -2.400758252416915e-00;
            const double c4 = -2.549732539343734e+00;
            const double c5 = 4.374664141464968e+00;
            const double c6 = 2.938163982698783e+00;
            const double d1 = 7.784695709041462e-03;
            const double d2 = 3.224671290700398e-01;
            const double d3 = 2.445134137142996e+00;
            const double d4 = 3.754408661907416e+00;
            const double pLow = 0.02425;
            const double pHigh = 1 - pLow;

            if (p < pLow)
            {
                double q = Math.Sqrt(-2 * Math.Log(p));
                return (((((c1 * q + c2) * q + c3) * q + c4) * q + c5) * q + c6) /
                       ((((d1 * q + d2) * q + d3) * q + d4) * q + 1);
            }
            if (p <= pHigh)
            {
                double q = p - 0.5;
                double r = q * q;
                return (((((a1 * r + a2) * r + a3) * r + a4) * r + a5) * r + a6) * q /
                       (((((b1 * r + b2) * r + b3) * r + b4) * r + b5) * r + 1);
            }
            double q2 = Math.Sqrt(-2 * Math.Log(1 - p));
            return -(((((c1 * q2 + c2) * q2 + c3) * q2 + c4) * q2 + c5) * q2 + c6) /
                    ((((d1 * q2 + d2) * q2 + d3) * q2 + d4) * q2 + 1);
        }

        private static bool IsHyperFamily(object comp)
        {
            try
            {
                if (genitalFamilyField == null || comp == null)
                    return false;
                object parent = AccessTools.Field(comp.GetType(), "parent")?.GetValue(comp);
                object def = parent == null ? null : AccessTools.Field(parent.GetType(), "def")?.GetValue(parent);
                return def != null && hyperFamilies.Contains(genitalFamilyField.GetValue(def)?.ToString());
            }
            catch
            {
                return false;
            }
        }
    }
}