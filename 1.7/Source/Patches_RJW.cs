using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HyperGenitals
{
    /// <summary>
    /// Extends RJW's genital part defs so hyper sizes are reachable everywhere the part
    /// is described: RJW's parts slider (its range is the stage list), the health/sex
    /// card readouts and the length/girth/depth curves (built by zipping stages against
    /// the size profile's lists). Fluid output already scales with severity in
    /// HediffDef_SexPart.GetFluidMultiplier (uncapped above average), so it follows too.
    ///
    /// Done by reflection on rjw.HediffDef_SexPart / rjw.PartSizeConfigDef so the mod
    /// degrades gracefully when RJW is missing or renames things.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class Patches_RJW
    {
        private const float BaseTopSeverity = 1.01f;
        private static readonly float[] HyperSeverities = { 1.2f, 1.4f, 1.6f, 1.8f, 2.0f, 2.2f };

        // Continued growth past Sized Apparel's "Towering" / "Abyssal" (cm).
        internal const int BaseListCount = 6;
        internal static readonly float[] HyperLengths = { 48f, 62f, 78f, 95f, 113f, 132f };
        internal static readonly float[] HyperGirths = { 26f, 31f, 37f, 43f, 50f, 57f };

        private static readonly string[] PenisLabels = { "Monstrous", "Gigantic", "Colossal", "Titanic", "Monumental", "Mythic" };
        // Orifices (vagina and anus) share their hyper labels.
        private static readonly string[] VaginaLabels = { "Fathomless", "Bottomless", "Endless", "Vast", "Immense", "Unfathomable" };

        static Patches_RJW()
        {
            try
            {
                Extend();
            }
            catch (Exception ex)
            {
                Log.Warning($"[Hyper Genitals] Couldn't extend RJW part sizes past 1.01; the parts slider stops there: {ex.Message}");
            }
        }

        private static void Extend()
        {
            Type sexPartType = AccessTools.TypeByName("rjw.HediffDef_SexPart");
            Type profileType = AccessTools.TypeByName("rjw.PartSizeConfigDef");
            if (sexPartType == null || profileType == null)
                return;

            FieldInfo familyField = AccessTools.Field(sexPartType, "genitalFamily");
            FieldInfo profileField = AccessTools.Field(sexPartType, "sizeProfile");
            FieldInfo lengthsField = AccessTools.Field(profileType, "lengths");
            FieldInfo girthsField = AccessTools.Field(profileType, "girths");
            MethodInfo memberwiseClone = AccessTools.Method(typeof(object), "MemberwiseClone");
            if (familyField == null || profileField == null || lengthsField == null || girthsField == null || memberwiseClone == null)
                return;

            HashSet<object> extendedProfiles = new HashSet<object>();
            List<string> extended = new List<string>();

            foreach (HediffDef def in DefDatabase<HediffDef>.AllDefs)
            {
                if (!sexPartType.IsInstanceOfType(def))
                    continue;
                string family = familyField.GetValue(def)?.ToString();
                if (family != "Penis" && family != "Vagina" && family != "Anus")
                    continue;

                List<HediffStage> stages = def.stages;
                if (stages == null || stages.Count == 0)
                    continue;
                HediffStage last = stages[stages.Count - 1];
                if (Math.Abs(last.minSeverity - BaseTopSeverity) > 0.001f)
                    continue; // only defs still at Sized Apparel's own top

                string[] labels = family == "Penis" ? PenisLabels : VaginaLabels;
                for (int i = 0; i < HyperSeverities.Length; i++)
                {
                    HediffStage stage = (HediffStage)memberwiseClone.Invoke(last, null);
                    stage.minSeverity = HyperSeverities[i];
                    stage.label = labels[i];
                    stage.untranslatedLabel = labels[i];
                    stage.overrideLabel = null;
                    stages.Add(stage);
                }

                object profile = profileField.GetValue(def);
                if (profile != null && extendedProfiles.Add(profile))
                {
                    if (lengthsField.GetValue(profile) is List<float> lengths && lengths.Count == 6)
                        lengths.AddRange(HyperLengths);
                    if (girthsField.GetValue(profile) is List<float> girths && girths.Count == 6)
                        girths.AddRange(HyperGirths);
                }

                float top = HyperSeverities[HyperSeverities.Length - 1];
                if (def.maxSeverity < top)
                    def.maxSeverity = top;

                extended.Add(def.defName);
            }

            if (extended.Count > 0)
                Log.Message($"[Hyper Genitals] Hyper sizes added to {extended.Count} RJW parts: {string.Join(", ", extended)}.");
        }
    }
}