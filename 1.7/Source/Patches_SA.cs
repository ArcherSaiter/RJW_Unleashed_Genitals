using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace HyperGenitals
{
    /// <summary>
    /// Redirects Sized Apparel's private-part size lookups at the extended table:
    ///  * the texture search range inside CheckBodyPartGraphicExists (so hyper sizes
    ///    6-11 are actually searched for), and
    ///  * the severity-to-index conversion at the penis / vagina / ball / anus call
    ///    sites in ApparelRecorderComp (belly keeps Sized Apparel's own table).
    /// </summary>
    public static class Patches_SA
    {
        private static FieldInfo baseTableField;
        private static FieldInfo ourTableField;
        private static MethodInfo ourSeverityToInt;
        private static MethodInfo privatePartSeverityInt;
        private static Type utilType;
        private static Type compType;

        public static void Patch(Harmony harmony)
        {
            utilType = AccessTools.TypeByName("SizedApparel.SizedApparelUtility");
            compType = AccessTools.TypeByName("SizedApparel.ApparelRecorderComp");
            if (utilType == null || compType == null)
                throw new MissingMemberException("Sized Apparel utility/comp types not found");

            baseTableField = AccessTools.Field(utilType, "minCommonSizeIntervals");
            privatePartSeverityInt = AccessTools.Method(utilType, "PrivatePartSeverityInt", new[] { typeof(float) });
            if (baseTableField == null || privatePartSeverityInt == null)
                throw new MissingMemberException("Sized Apparel minCommonSizeIntervals / PrivatePartSeverityInt not found");

            ourTableField = AccessTools.Field(typeof(GenitalSizes), nameof(GenitalSizes.CommonIntervals));
            ourSeverityToInt = AccessTools.Method(typeof(GenitalSizes), nameof(GenitalSizes.SeverityToInt));

            MethodInfo search = AccessTools.Method(utilType, "CheckBodyPartGraphicExists");
            if (search == null)
                throw new MissingMethodException("SizedApparelUtility.CheckBodyPartGraphicExists");
            harmony.Patch(search, null, null, new HarmonyMethod(typeof(Patches_SA), nameof(SearchTranspiler)), null);

            int patched = 0;
            foreach (MethodInfo method in compType.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody() == null)
                    continue;
                harmony.Patch(method, null, null, new HarmonyMethod(typeof(Patches_SA), nameof(SeverityTranspiler)), null);
                patched++;
            }
            if (patched == 0)
                throw new MissingMethodException("no ApparelRecorderComp methods to patch");
            Log.Message($"[Hyper Genitals] Sized Apparel private-part sizes extended to {GenitalSizes.HyperMaxIndex} ({patched} comp methods scanned).");
        }

        public static IEnumerable<CodeInstruction> SearchTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldsfld && ((object)baseTableField) == instruction.operand)
                    instruction.operand = ourTableField;
                yield return instruction;
            }
        }

        public static IEnumerable<CodeInstruction> SeverityTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            for (int i = 2; i < code.Count; i++)
            {
                CodeInstruction call = code[i];
                if ((call.opcode != OpCodes.Call && call.opcode != OpCodes.Callvirt) || call.operand as MethodBase != privatePartSeverityInt)
                    continue;
                CodeInstruction severity = code[i - 1];
                if (severity.opcode != OpCodes.Call && severity.opcode != OpCodes.Callvirt)
                    continue;
                CodeInstruction source = code[i - 2];
                bool fromPenisLocal = source.opcode == OpCodes.Ldloc || source.opcode == OpCodes.Ldloc_S
                    || source.opcode == OpCodes.Ldloc_0 || source.opcode == OpCodes.Ldloc_1
                    || source.opcode == OpCodes.Ldloc_2 || source.opcode == OpCodes.Ldloc_3;
                bool fromField = source.opcode == OpCodes.Ldfld
                    && source.operand is FieldInfo fi
                    && (fi.Name == "vaginaHediff" || fi.Name == "anusHediff");
                if (fromPenisLocal || fromField)
                    call.operand = ourSeverityToInt;
            }
            foreach (CodeInstruction instruction in code)
                yield return instruction;
        }
    }
}