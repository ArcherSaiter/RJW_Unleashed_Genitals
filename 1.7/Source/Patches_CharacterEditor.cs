using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HyperGenitals
{
    /// <summary>
    /// Character Editor caps its part-size slider at whatever HealthTool.GetMaxSeverity
    /// returns (the def's maxSeverity / lethalSeverity), so hyper sizes would be
    /// unreachable there. Raises the cap to the part's top stage for sex parts, and
    /// refreshes Sized Apparel's preview when a size is edited, both by reflection so a
    /// missing Character Editor or Sized Apparel just skips the piece.
    /// </summary>
    public static class Patches_CharacterEditor
    {
        private static Type sexPartType;
        private static Type compType;
        private static MethodInfo getCompMethod;
        private static MethodInfo setDirtyMethod;
        private static MethodInfo updateMethod;

        public static void Patch(Harmony harmony)
        {
            Type healthTool = AccessTools.TypeByName("CharacterEditor.HealthTool");
            if (healthTool == null)
                return; // Character Editor not loaded

            try
            {
                sexPartType = AccessTools.TypeByName("rjw.HediffDef_SexPart");
                MethodInfo getMaxSeverity = AccessTools.Method(healthTool, "GetMaxSeverity");
                if (getMaxSeverity == null)
                    throw new MissingMethodException("CharacterEditor.HealthTool.GetMaxSeverity");
                harmony.Patch(getMaxSeverity, null, new HarmonyMethod(typeof(Patches_CharacterEditor), nameof(MaxSeverityPostfix)), null);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Hyper Genitals] Character Editor size cap not raised; editing parts there may stop at 1.0: {ex.Message}");
            }

            try
            {
                compType = AccessTools.TypeByName("SizedApparel.ApparelRecorderComp");
                Type capturer = AccessTools.TypeByName("CharacterEditor.Capturer");
                MethodInfo prepare = capturer == null ? null : AccessTools.Method(capturer, "PrepareForRender");
                if (compType == null || prepare == null)
                    return;
                getCompMethod = typeof(Pawn).GetMethod("GetComp")?.MakeGenericMethod(compType);
                setDirtyMethod = AccessTools.Method(compType, "SetDirty", new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool) });
                updateMethod = AccessTools.Method(compType, "Update", new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool) });
                if (getCompMethod == null || setDirtyMethod == null || updateMethod == null)
                    return;
                harmony.Patch(prepare, new HarmonyMethod(typeof(Patches_CharacterEditor), nameof(PreviewPrefix)), null, null, null);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Hyper Genitals] Character Editor preview refresh not patched: {ex.Message}");
            }
        }

        private static void MaxSeverityPostfix(HediffDef def, ref float __result)
        {
            if (def == null || sexPartType == null || !sexPartType.IsInstanceOfType(def))
                return;
            System.Collections.Generic.IList<HediffStage> stages = def.stages;
            if (stages == null || stages.Count == 0)
                return;
            __result = Math.Max(__result, stages[stages.Count - 1].minSeverity);
        }

        private static void PreviewPrefix(Pawn pawn)
        {
            if (pawn == null)
                return;
            try
            {
                object comp = getCompMethod.Invoke(pawn, null);
                if (comp == null)
                    return;
                // SetDirty(clearPawnGraphicSet, dirtyHediff, dirtyApparel, dirtySkeleton, dirtyBodyAddons, setAllPartHediffsDirty, dirtyGene)
                setDirtyMethod.Invoke(comp, new object[] { false, true, true, false, false, true, false });
                // Update(cache, fromGraphicRecord, updateGraphics, CheckApparel)
                updateMethod.Invoke(comp, new object[] { true, false, true, true });
                setDirtyMethod.Invoke(comp, new object[] { false, true, true, false, false, false, false });
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[Hyper Genitals] Character Editor: couldn't refresh the preview: {ex.InnerException?.Message ?? ex.Message}", 944826);
            }
        }
    }
}