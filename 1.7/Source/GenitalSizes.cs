using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HyperGenitals
{
    /// <summary>
    /// The extended size table for Sized Apparel's private parts.
    ///
    /// Sized Apparel maps a part hediff's severity onto a texture size index with a
    /// six-entry table (0.01 / 0.2 / 0.4 / 0.6 / 0.8 / 1.01), i.e. sizes 0-5. This mod
    /// extends that table with six hyper sizes (6-11, severity 1.2-2.2) whose art ships
    /// with this mod, and redirects the two call sites that feed the penis/vagina/ball
    /// texture lookup through it. Belly and anus keep Sized Apparel's own table, so the
    /// extension stays surgical and stays compatible with belly-extending mods.
    /// </summary>
    public static class GenitalSizes
    {
        /// <summary>Sized Apparel's own table, kept here as the base shape.</summary>
        public static readonly float[] BaseIntervals =
        {
            0.01f, 0.2f, 0.4f, 0.6f, 0.8f, 1.01f,
        };

        /// <summary>Base table plus the six hyper sizes. Index 0-5 is Sized Apparel's own.</summary>
        public static readonly float[] CommonIntervals =
        {
            0.01f, 0.2f, 0.4f, 0.6f, 0.8f, 1.01f,
            1.2f, 1.4f, 1.6f, 1.8f, 2.0f, 2.2f,
        };

        public const int BaseMaxIndex = 5;
        public const int HyperMaxIndex = 11;

        public static int MaxIndex =>
            Math.Min(HyperMaxIndex, Math.Max(BaseMaxIndex, HyperGenitalsMod.Settings?.maxHyperSize ?? HyperMaxIndex));

        /// <summary>Same mapping Sized Apparel uses (first interval the severity falls below), clamped to the mod setting.</summary>
        public static int SeverityToInt(float severity)
        {
            if (severity < 0f)
                return -1;
            int result = CommonIntervals.Length - 1;
            for (int i = 0; i < CommonIntervals.Length; i++)
            {
                if (severity < CommonIntervals[i])
                {
                    result = Math.Max(i - 1, 0);
                    break;
                }
            }
            return Math.Min(result, MaxIndex);
        }

        /// <summary>
        /// Size index of the pawn's biggest penis-like part, using the same def-name
        /// heuristic Sized Apparel uses for animals (penis / tentacle / ovipositor).
        /// Returns -1 when the pawn has none.
        /// </summary>
        public static int AnimalSeverityIndex(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null)
                return -1;
            float best = -1f;
            foreach (var h in hediffs)
            {
                if (h?.def == null)
                    continue;
                string lower = h.def.defName.ToLowerInvariant();
                if (!(lower.Contains("penis") || lower.Contains("tentacle") || lower.Contains("ovipositorm")))
                    continue;
                if (h.Severity > best)
                    best = h.Severity;
            }
            if (best < 0f)
                return -1;
            return SeverityToInt(best);
        }
    }
}