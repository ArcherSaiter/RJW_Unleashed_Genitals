using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace HyperGenitals
{
    [StaticConstructorOnStartup]
    public static class HyperGenitalsInit
    {
        static HyperGenitalsInit()
        {
            try
            {
                Harmony harmony = new Harmony("hyper.genitals.sizedapparel");
                Patches_SA.Patch(harmony);
                Patches_AnimalAddon.Patch(harmony);
                Patches_CharacterEditor.Patch(harmony);
                Patches_RJWSpawn.Patch(harmony);
                Patches_RJWCurves.Patch(harmony);
                Patches_Breast.Patch(harmony);
            }
            catch (Exception ex)
            {
                Log.Error($"[Hyper Genitals] Patching failed; hyper sizes stay off: {ex}");
            }
        }
    }

    public class HyperGenitalsSettings : ModSettings
    {
        public int maxHyperSize = GenitalSizes.HyperMaxIndex;
        public bool animalHyper = true;
        public float hyperSpawnChance = 0f;
        public bool hyperSpawnGaussian = false;
        public float hyperSpawnMinSize = 0.001f;
        public float hyperSpawnMinProb = 0.001f;

        public void DoWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);
            listing.CheckboxLabeled("HG_animalHyper_label".Translate(), ref animalHyper,
                "HG_animalHyper_tooltip".Translate());
            listing.Label("HG_maxSize_label".Translate() + ": " + Math.Max(GenitalSizes.BaseMaxIndex, Math.Min(GenitalSizes.HyperMaxIndex, maxHyperSize)));
            int picked = Mathf.RoundToInt(listing.Slider(maxHyperSize, GenitalSizes.BaseMaxIndex, GenitalSizes.HyperMaxIndex));
            maxHyperSize = Mathf.Clamp(picked, GenitalSizes.BaseMaxIndex, GenitalSizes.HyperMaxIndex);
            listing.Label("HG_maxSize_tooltip".Translate(), -1f);
            listing.Gap(8f);
            listing.CheckboxLabeled("HG_spawnGaussian_label".Translate(), ref hyperSpawnGaussian,
                "HG_spawnGaussian_tooltip".Translate());
            if (hyperSpawnGaussian)
            {
                listing.Label("HG_spawnMinSize_label".Translate() + ": " + hyperSpawnMinSize.ToString("F3"));
                hyperSpawnMinSize = Mathf.Clamp(listing.Slider(hyperSpawnMinSize, 0.001f, 0.5f), 0.001f, 0.5f);
                listing.Label("HG_spawnMinSize_tooltip".Translate(), -1f);
                listing.Label("HG_spawnMinProb_label".Translate() + ": " + (hyperSpawnMinProb * 100f).ToString("F1") + "%");
                hyperSpawnMinProb = Mathf.Clamp(listing.Slider(hyperSpawnMinProb, 0f, 0.01f), 0f, 0.01f);
                listing.Label("HG_spawnMinProb_tooltip".Translate(), -1f);
            }
            listing.Label("HG_spawnChance_label".Translate() + ": " + Mathf.RoundToInt(hyperSpawnChance * 100f) + "%");
            hyperSpawnChance = Mathf.Clamp01(listing.Slider(hyperSpawnChance, 0f, 1f));
            listing.Label("HG_spawnChance_tooltip".Translate(), -1f);
            listing.End();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref maxHyperSize, "maxHyperSize", GenitalSizes.HyperMaxIndex);
            Scribe_Values.Look(ref animalHyper, "animalHyper", true);
            Scribe_Values.Look(ref hyperSpawnChance, "hyperSpawnChance", 0f);
            Scribe_Values.Look(ref hyperSpawnGaussian, "hyperSpawnGaussian", false);
            Scribe_Values.Look(ref hyperSpawnMinSize, "hyperSpawnMinSize", 0.001f);
            Scribe_Values.Look(ref hyperSpawnMinProb, "hyperSpawnMinProb", 0.001f);
        }
    }

    public class HyperGenitalsMod : Mod
    {
        public static HyperGenitalsSettings Settings;

        public HyperGenitalsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<HyperGenitalsSettings>();
        }

        public override string SettingsCategory() => "Hyper Genitals";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Settings.DoWindowContents(inRect);
        }
    }
}