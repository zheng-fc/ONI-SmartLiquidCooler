using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace SmartLiquidCooler
{
    public static class STRINGS
    {
        private static bool keysRegistered;

        public static class UI
        {
            public static class UISIDESCREENS
            {
                public static class SMART_LIQUID_COOLER
                {
                    public static LocString INPUT_MODE_TITLE = "Input Monitor Control";
                    public static LocString INPUT_MODE_VALUE_NAME = "Input Liquid Temperature";
                    public static LocString INPUT_MODE_ABOVE_TOOLTIP =
                        "[Input Monitor Mode] Cools liquid by a fixed 14°C whenever input liquid temperature is above <b>{0}</b>; bypasses with 0 W power when at or below this temperature.";

                    public static LocString OUTPUT_MODE_TITLE = "Output Monitor Control (14°C Max)";
                    public static LocString OUTPUT_MODE_VALUE_NAME = "Output Liquid Temperature";
                    public static LocString OUTPUT_MODE_ABOVE_TOOLTIP =
                        "[Output Monitor Mode] Cools liquid whenever input temperature is above <b>{0}</b>:\n• ΔT ≤ 14°C: Precisely cools output liquid to target temperature <b>{0}</b>;\n• ΔT > 14°C: Cools by the full 14°C Thermo Aquatuner limit;\n• Input ≤ <b>{0}</b>: Bypasses like a normal pipe with 0 W power.";

                    public static LocString BELOW_TOOLTIP =
                        "The Thermo Aquatuner only activates cooling when liquid is above the target temperature.";

                    public static LocString OPTION_INPUT_LABEL = "Input Monitor Mode (Closest to vanilla)";
                    public static LocString OPTION_INPUT_TOOLTIP =
                        "Monitors <b>input</b> liquid temperature (closest to vanilla behavior):\n• Above threshold: Activates cooling for a fixed 14°C drop;\n• At or below threshold: Bypasses directly at 0 W power.";

                    public static LocString OPTION_OUTPUT_LABEL = "Output Monitor Mode (Precision Output)";
                    public static LocString OPTION_OUTPUT_TOOLTIP =
                        "Regulates <b>output</b> liquid to reach the target temperature:\n• ΔT < 14°C: Automatically throttles cooling to hold output at the exact target temperature (heat transferred matches actual cooling);\n• ΔT ≥ 14°C: Cools by the maximum 14°C single-pass limit;\n• Input ≤ target: Bypasses directly at 0 W power.";
                }
            }

            public static class USERMENUACTIONS
            {
                public static class SMART_LIQUID_COOLER
                {
                    public static LocString ENABLE_NAME = "Enable Smart Cooling";
                    public static LocString ENABLE_TOOLTIP =
                        "Enables smart temperature control and zero-power bypass using the selected monitor mode (Input Monitor / Output Monitor).";
                    public static LocString DISABLE_NAME = "Disable Smart Cooling";
                    public static LocString DISABLE_TOOLTIP =
                        "Disables smart control and restores vanilla behavior, always cooling all incoming liquid by 14°C.";
                }
            }
        }

        public static class BUILDING
        {
            public static class STATUSITEMS
            {
                public static class SMART_LIQUID_COOLER_BYPASSING
                {
                    public static LocString NAME = "Smart Bypassing (≤ {0})";
                    public static LocString TOOLTIP =
                        "Input liquid temperature is not above <b>{0}</b>; liquid is bypassing like a regular pipe with 0 W power.";
                }

                public static class SMART_LIQUID_COOLER_PRECISION
                {
                    public static LocString NAME = "Precision Output (→ {0})";
                    public static LocString TOOLTIP =
                        "[Output Monitor Mode] Temperature difference is under 14°C; cooling is throttled to output liquid at precisely <b>{0}</b> (cooled by {1}).";
                }
            }
        }

        public static class SMARTLIQUIDCOOLER
        {
            public static class OPTIONS
            {
                public static LocString CATEGORY_POWER = "Power Settings";
                public static LocString CATEGORY_TEMPERATURE = "Temperature Control Settings";

                public static class POWER
                {
                    public static LocString NAME = "Aquatuner Power Consumption (W)";
                    public static LocString TOOLTIP =
                        "Customizes power consumption while actively cooling (vanilla default: 1200 W; set to 0 for no power usage).\nPower consumption is always 0 W during Smart Bypass.";
                }

                public static class DEFAULT_MODE
                {
                    public static LocString NAME = "Default Mode for New Aquatuners";
                    public static LocString TOOLTIP =
                        "Default monitor mode assigned to newly built Thermo Aquatuners (can still be changed per building in-game).";
                }

                public static class DEFAULT_THRESHOLD
                {
                    public static LocString NAME = "Default Target Temperature (°C)";
                    public static LocString TOOLTIP =
                        "Default temperature threshold / target output temperature (°C) for newly built Thermo Aquatuners.\n(Can still be adjusted per building in-game)";
                }

                public static class MONITOR_MODE
                {
                    public static class INPUT
                    {
                        public static LocString NAME = "Input Monitor Mode (Closest to vanilla)";
                        public static LocString TOOLTIP =
                            "Closest to vanilla gameplay: cools by a fixed 14°C when input temperature exceeds the threshold, otherwise bypasses with 0 W power.";
                    }

                    public static class OUTPUT
                    {
                        public static LocString NAME = "Output Monitor Mode";
                        public static LocString TOOLTIP =
                            "Precisely cools output liquid to the target temperature when input exceeds it (up to 14°C max drop per pass), otherwise bypasses with 0 W power.";
                    }
                }
            }
        }

        public static void RegisterAndLoadTranslations(string modDir)
        {
            if (!keysRegistered)
            {
                LocString.CreateLocStringKeys(typeof(STRINGS), "");
                keysRegistered = true;
            }

            if (string.IsNullOrEmpty(modDir))
            {
                return;
            }

            Localization.Locale locale = Localization.GetLocale();
            if (locale == null)
            {
                return;
            }

            string translationsDir = Path.Combine(modDir, "translations");
            string poPath = null;

            if (!string.IsNullOrEmpty(locale.Code))
            {
                string exactPath = Path.Combine(translationsDir, locale.Code + ".po");
                if (File.Exists(exactPath))
                {
                    poPath = exactPath;
                }
            }

            if (poPath == null &&
                (locale.Lang == Localization.Language.Chinese ||
                 (!string.IsNullOrEmpty(locale.Code) &&
                  locale.Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase))))
            {
                string zhPath = Path.Combine(translationsDir, "zh.po");
                if (File.Exists(zhPath))
                {
                    poPath = zhPath;
                }
            }

            if (poPath != null)
            {
                Dictionary<string, string> loadedStrings = Localization.LoadStringsFile(poPath, false);
                if (loadedStrings != null && loadedStrings.Count > 0)
                {
                    Localization.OverloadStrings(loadedStrings);
                    foreach (KeyValuePair<string, string> pair in loadedStrings)
                    {
                        if (!string.IsNullOrEmpty(pair.Key) && pair.Value != null)
                        {
                            Strings.Add(pair.Key, pair.Value);
                        }
                    }

                    ApplyTranslationsToLocStringFields(typeof(STRINGS), loadedStrings);
                    Debug.Log($"[SmartLiquidCooler] Loaded {loadedStrings.Count} translations from {poPath}");
                }
            }
        }

        private static void ApplyTranslationsToLocStringFields(Type type, Dictionary<string, string> loadedStrings)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (field.FieldType != typeof(LocString))
                {
                    continue;
                }

                if (field.GetValue(null) is LocString loc &&
                    !string.IsNullOrEmpty(loc.key.String) &&
                    loadedStrings.TryGetValue(loc.key.String, out string translated))
                {
                    field.SetValue(null, new LocString(translated, loc.key.String));
                }
            }

            Type[] nestedTypes = type.GetNestedTypes(BindingFlags.Public);
            for (int i = 0; i < nestedTypes.Length; i++)
            {
                ApplyTranslationsToLocStringFields(nestedTypes[i], loadedStrings);
            }
        }
    }
}
