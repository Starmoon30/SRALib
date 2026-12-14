using HarmonyLib;
using HarmonyMod;
using RimWorld;
using System;
using System.Reflection;
using UnityEngine;
using Verse;

namespace SRA
{
    [StaticConstructorOnStartup]
    public class SRALib : Mod
    {
        public static SRALibSettings settings;

        public SRALib(ModContentPack content) : base(content)
        {
            settings = GetSettings<SRALibSettings>();

            // 初始化Harmony
            var harmony = new Harmony("DiZhuan.SRALib");
            harmony.PatchAll(Assembly.GetExecutingAssembly());

            SRALog.Debug("[SRALib] Harmony patches applied.");
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listingStandard = new Listing_Standard();
            listingStandard.Begin(inRect);

            listingStandard.CheckboxLabeled("Enable Debug Logs".Translate(), ref settings.enableDebugLogs, "Enable detailed debug logging (independent of DevMode)".Translate());

            listingStandard.GapLine();
            listingStandard.Label("SRA_Settings_BarrierVisuals".Translate());
            listingStandard.CheckboxLabeled("SRA_Settings_BarrierVisualsColonists".Translate(), ref settings.barrierVisualsColonists, "SRA_Settings_BarrierVisualsColonistsTip".Translate());
            listingStandard.CheckboxLabeled("SRA_Settings_BarrierVisualsGlobal".Translate(), ref settings.barrierVisualsGlobal, "SRA_Settings_BarrierVisualsGlobalTip".Translate());
            listingStandard.CheckboxLabeled("SRA_Settings_BarrierBreakShards".Translate(), ref settings.barrierBreakShards, "SRA_Settings_BarrierBreakShardsTip".Translate());
            listingStandard.End();
            base.DoSettingsWindowContents(inRect);
        }

        public override string SettingsCategory()
        {
            return "SRALib";
        }
    }

    public class SRALibSettings : ModSettings
    {
        public bool enableDebugLogs = false;
        public bool barrierVisualsColonists = true;
        public bool barrierVisualsGlobal = true;
        public bool barrierBreakShards = true;

        public bool AllowsBarrierVisuals(Pawn pawn) =>
            pawn.IsColonist ? barrierVisualsColonists : barrierVisualsGlobal;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enableDebugLogs, "enableDebugLogs", false);
            Scribe_Values.Look(ref barrierVisualsColonists, "barrierVisualsColonists", true);
            // Keep the stored key so renaming the checkbox preserves existing preferences.
            Scribe_Values.Look(ref barrierVisualsGlobal, "barrierVisualsAll", true);
            Scribe_Values.Look(ref barrierBreakShards, "barrierBreakShards", true);
            base.ExposeData();
        }
    }
}
