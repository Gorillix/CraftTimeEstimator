using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace CraftTimeEstimator
{
    // Adds a "Time to craft all" line under the recipe panel's "(Can make: N)" value for every
    // production skill (Smithing, Cooking, Crafting, Bowcrafting, Herbology, Imbuing, ...).
    //
    // Every production UI in the game shares the exact same shape: a private TMP_Text field named
    // `outputItemsText`, populated by a method `OnRecipeButtonClicked(int)`, whose text contains
    // "Base <Skill> Time: <n>s" and "(Can make: <n>)". So rather than hardcode 24 UI classes, we
    // auto-discover every type that has both members and patch its OnRecipeButtonClicked. The base
    // time and craftable count are parsed straight out of the text the game just built, so the
    // estimate always matches the numbers shown on the panel and needs no per-skill field maps.
    //
    // Speed: the real per-craft time is (baseTime / Time.timeScale) — turbo and banked 2x/3x all
    // set Time.timeScale, so reading it live makes the estimate correct at any game speed with no
    // hardcoded multiplier.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.tanner.bloobs.crafttimeestimator";
        public const string PluginName = "Craft Time Estimator";
        public const string PluginVersion = "1.2.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> ModEnabled;
        internal static ConfigEntry<bool> ShowSpeed;

        private void Awake()
        {
            Log = Logger;

            ModEnabled = Config.Bind("General", "Enabled", true,
                "Show an estimated time to craft the full 'Can make' quantity under each production recipe.");
            ShowSpeed = Config.Bind("General", "ShowSpeedMultiplier", true,
                "Append the current game speed (e.g. '(3x)') to the estimate so it's clear the time already accounts for turbo / banked speed.");

            new Harmony(PluginGuid).PatchAll(typeof(ProductionPatches));
            Log.LogInfo($"{PluginName} v{PluginVersion} loaded. Patched {ProductionPatches.PatchedCount} production UI(s).");
        }
    }

    [HarmonyPatch]
    internal static class ProductionPatches
    {
        internal static int PatchedCount;

        // Every production recipe panel exposes these two members; that pair uniquely identifies
        // the UIs we care about, so we discover them by reflection instead of a hardcoded list.
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var found = new List<MethodBase>();
            Type[] types;
            try { types = typeof(SmithingUI).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types; }

            foreach (var t in types)
            {
                if (t == null || !t.IsClass) continue;
                var field = AccessTools.Field(t, "outputItemsText");
                if (field == null || !typeof(TMP_Text).IsAssignableFrom(field.FieldType)) continue;
                var m = AccessTools.Method(t, "OnRecipeButtonClicked");
                if (m != null) found.Add(m);
            }

            PatchedCount = found.Count;
            return found;
        }

        // __instance is one of many UI types, so take it as object and reflect the field.
        private static void Postfix(object __instance)
        {
            try
            {
                if (!Plugin.ModEnabled.Value || __instance == null) return;

                var txt = GetOutputText(__instance);
                if (txt == null) return;
                string s = txt.text;
                if (string.IsNullOrEmpty(s) || s.IndexOf(Sentinel, StringComparison.Ordinal) >= 0)
                    return; // guard: never append twice

                Match cm = CanMakeRegex.Match(s);
                if (!cm.Success) return;
                if (!long.TryParse(cm.Groups[1].Value.Replace(",", ""), out long canMake)) return;

                Match bt = BaseTimeRegex.Match(s);
                if (!bt.Success) return;
                if (!float.TryParse(bt.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float baseTime))
                    return;

                // "Can make" is the total number of OUTPUT ITEMS (crafts * outputItemAmount), not the
                // number of crafts — and only crafts cost time. Divide by the per-craft output amount
                // to get the real craft count. Recipes that yield 1 item/craft have no "x N" and stay 1.
                long outputPer = 1;
                Match om = OutputAmountRegex.Match(s);
                if (om.Success && long.TryParse(om.Groups[1].Value.Replace(",", ""), out long op) && op > 0)
                    outputPer = op;

                long crafts = canMake / outputPer;

                float speed = Time.timeScale;
                if (speed <= 0.01f) speed = 1f; // paused / safety — avoid divide-by-zero

                double totalSeconds = crafts * (double)(Mathf.Max(0f, baseTime) / speed);

                string eta = FormatDuration(totalSeconds);
                string speedNote = Plugin.ShowSpeed.Value ? $" <color=#8899AA>({FormatSpeed(speed)})</color>" : "";
                txt.text = s + $"\n<color=#7FD1FF>{Sentinel}: {eta}</color>{speedNote}";
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("CraftTimeEstimator error: " + ex);
            }
        }

        private const string Sentinel = "Time to craft all";

        private static readonly Dictionary<Type, FieldInfo> FieldCache = new Dictionary<Type, FieldInfo>();

        private static TMP_Text GetOutputText(object instance)
        {
            Type t = instance.GetType();
            if (!FieldCache.TryGetValue(t, out FieldInfo fi))
            {
                fi = AccessTools.Field(t, "outputItemsText");
                FieldCache[t] = fi;
            }
            return fi?.GetValue(instance) as TMP_Text;
        }

        // "Base Smithing Time: <color=yellow>1s</color>" — the number sits just before the 's'.
        private static readonly Regex BaseTimeRegex =
            new Regex(@"Base\s+[A-Za-z]+\s+Time:\s*(?:<[^>]*>)?\s*([\d.]+)\s*s", RegexOptions.Compiled);

        // "(Can make: <color=yellow>3624</color>)"
        private static readonly Regex CanMakeRegex =
            new Regex(@"Can make:\s*(?:<[^>]*>)?\s*([\d,]+)", RegexOptions.Compiled);

        // "Output Items: <color=white>Sand</color> x<color=yellow>15</color>" — items produced per
        // craft. Greedy `.*` grabs the LAST 'x' on the line so item names containing 'x' (Flax, Wax)
        // don't steal the match. Stays on the line: the "(Can make" part is on the next line ('\n').
        private static readonly Regex OutputAmountRegex =
            new Regex(@"Output Items:.*x\s*(?:<[^>]*>)?\s*([\d,]+)", RegexOptions.Compiled);

        private static string FormatDuration(double seconds)
        {
            if (seconds < 0) seconds = 0;
            TimeSpan ts = TimeSpan.FromSeconds(Math.Round(seconds));
            if (ts.TotalSeconds < 60) return $"{ts.Seconds}s";
            if (ts.TotalMinutes < 60) return $"{ts.Minutes}m {ts.Seconds}s";
            if (ts.TotalHours < 24) return $"{(int)ts.TotalHours}h {ts.Minutes}m";
            return $"{(int)ts.TotalDays}d {ts.Hours}h";
        }

        private static string FormatSpeed(float speed)
        {
            return speed.ToString("0.##", CultureInfo.InvariantCulture) + "x";
        }
    }
}
