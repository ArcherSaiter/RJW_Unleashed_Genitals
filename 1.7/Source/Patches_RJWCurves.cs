using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HyperGenitals
{
    /// <summary>
    /// RJW builds the length/girth/cup curves by zipping a part's stages against its
    /// size profile's list; when the list is shorter than the stage list the zip
    /// truncates and the curve clamps at the old top value, so hyper severities report
    /// the base max length/girth (and the same truncation affects the breast cup sizes
    /// other mods append stages to). This patches the three curve builders so the list
    /// is extended in place to match the stage count before the zip: genital profiles
    /// at the base six entries get this mod's hyper table, anything else gets a
    /// continuation of its last delta. Self-healing at curve time, so it works no
    /// matter whether a def-level extension ran, ran twice, or was overwritten.
    /// </summary>
    public static class Patches_RJWCurves
    {
        private static Type curvesType;
        private static MethodInfo getSizeConfig;

        public static void Patch(Harmony harmony)
        {
            Type calculator = AccessTools.TypeByName("rjw.PartSizeCalculator");
            if (calculator == null)
                return; // RJW not loaded
            curvesType = null;
            foreach (Type nested in calculator.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (nested.Name == "Curves")
                {
                    curvesType = nested;
                    break;
                }
            }
            if (curvesType == null)
                return;
            getSizeConfig = AccessTools.Method(curvesType, "GetSizeConfig", new[] { typeof(HediffDef) });

            PatchCurve(harmony, "LengthCurve", "lengths");
            PatchCurve(harmony, "GirthCurve", "girths");
            PatchCurve(harmony, "CupSizeCurve", "cupSizes");
        }

        private static void PatchCurve(Harmony harmony, string methodName, string listField)
        {
            MethodInfo target = AccessTools.Method(curvesType, methodName, new[] { typeof(HediffDef) });
            if (target == null)
                throw new MissingMethodException(curvesType.FullName + "." + methodName);
            string prefixName = methodName == "LengthCurve" ? nameof(EnsureLengths)
                : methodName == "GirthCurve" ? nameof(EnsureGirths)
                : nameof(EnsureCups);
            harmony.Patch(target, new HarmonyMethod(typeof(Patches_RJWCurves), prefixName), null, null, null);
        }

        private static bool EnsureLengths(HediffDef def) => Ensure(def, "lengths", true);
        private static bool EnsureGirths(HediffDef def) => Ensure(def, "girths", true);
        private static bool EnsureCups(HediffDef def) => Ensure(def, "cupSizes", false);

        private static bool Ensure(HediffDef def, string listField, bool hyperTable)
        {
            try
            {
                if (def?.stages == null || def.stages.Count == 0 || getSizeConfig == null)
                    return true;
                object profile = getSizeConfig.Invoke(null, new object[] { def });
                if (profile == null)
                    return true;
                FieldInfo field = AccessTools.Field(profile.GetType(), listField);
                if (field?.GetValue(profile) is not List<float> list)
                    return true;
                int missing = def.stages.Count - list.Count;
                if (missing <= 0)
                    return true;

                // Genital profiles still at Sized Apparel's base six get the hyper
                // table; everything else (breast cups included) continues the last
                // delta so the curve keeps growing past the old top.
                if (hyperTable && list.Count == Patches_RJW.BaseListCount)
                {
                    list.AddRange(listField == "lengths" ? Patches_RJW.HyperLengths : Patches_RJW.HyperGirths);
                    return true;
                }
                float delta = list.Count > 1 ? list[list.Count - 1] - list[list.Count - 2] : 1f;
                for (int i = 1; i <= missing; i++)
                    list.Add(list[list.Count - 1] + delta * i);
                return true;
            }
            catch
            {
                return true; // never break the curve build
            }
        }
    }
}