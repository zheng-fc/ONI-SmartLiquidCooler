using System.IO;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;
using UnityEngine;

namespace SmartLiquidCooler
{
    public sealed class Mod : UserMod2
    {
        internal static string ModDirectory { get; private set; }

        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);

            ModDirectory = this.mod?.ContentPath ?? Path.GetDirectoryName(typeof(Mod).Assembly.Location);

            PUtil.InitLibrary(false);
            STRINGS.RegisterAndLoadTranslations(ModDirectory);
            new POptions().RegisterOptions(this, typeof(SmartCoolerOptions));
        }
    }

    [HarmonyPatch(typeof(Localization), nameof(Localization.Initialize))]
    internal static class Patch_Localization_Initialize
    {
        private static void Postfix()
        {
            string modDir = Mod.ModDirectory ?? Path.GetDirectoryName(typeof(Mod).Assembly.Location);
            STRINGS.RegisterAndLoadTranslations(modDir);
        }
    }

    /// <summary>
    /// 1. 覆写液冷机 BuildingDef 的耗电量，使建造菜单、百科与新建液冷机应用模组配置中的自定义耗电量。
    /// </summary>
    [HarmonyPatch(typeof(LiquidConditionerConfig), nameof(LiquidConditionerConfig.CreateBuildingDef))]
    internal static class Patch_LiquidConditionerConfig_CreateBuildingDef
    {
        private static void Postfix(BuildingDef __result)
        {
            if (__result != null)
            {
                __result.EnergyConsumptionWhenActive = SmartLiquidCooler.GetConfiguredPowerWatts();
            }
        }
    }

    /// <summary>
    /// 2. 为液冷机挂载智能温控组件（SmartLiquidCooler）与复制设置组件（CopyBuildingSettings）。
    ///    最大制冷上限保持原版 14°C 不变。
    /// </summary>
    [HarmonyPatch(typeof(LiquidConditionerConfig), nameof(LiquidConditionerConfig.ConfigureBuildingTemplate))]
    internal static class Patch_LiquidConditionerConfig_ConfigureBuildingTemplate
    {
        private static void Postfix(GameObject go, Tag prefab_tag)
        {
            if (go == null)
            {
                return;
            }

            go.AddOrGet<CopyBuildingSettings>();
            go.AddOrGet<SmartLiquidCooler>();
        }
    }

    /// <summary>
    /// 3. 拦截 ConduitConsumer.Consume：当输入液体温度 ≤ 设定温度/目标温度时阻止液冷机抽入内部缓存，
    ///    确保即使下游管道短暂拥堵，低温液体也不会被误吸、误制冷或触发耗电。
    /// </summary>
    [HarmonyPatch(typeof(ConduitConsumer), "Consume")]
    internal static class Patch_ConduitConsumer_Consume
    {
        private static bool Prefix(ConduitConsumer __instance, ConduitFlow conduit_mgr, int ___utilityCell)
        {
            if (__instance == null)
            {
                return true;
            }

            SmartLiquidCooler cooler = __instance.GetComponent<SmartLiquidCooler>();
            if (cooler != null && cooler.ShouldBlockConduitConsume(conduit_mgr, ___utilityCell))
            {
                __instance.consumedLastTick = false;
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// 4. 拦截 AirConditioner.UpdateState：
    ///    - 低温残留液体无耗电原温直通；
    ///    - 输入监测模式：保持原版 -14°C 固定降温；
    ///    - 输出监测模式：温差 ≥ 14°C 时按上限 -14°C 降温（同原版），温差 &lt; 14°C 时临时将单次降温幅度收窄为实际温差，
    ///      将输出液体精准控温至目标温度并守恒排热，执行完毕后立即恢复原版 -14°C 属性以免影响建筑描述面板。
    /// </summary>
    [HarmonyPatch(typeof(AirConditioner), "UpdateState")]
    internal static class Patch_AirConditioner_UpdateState
    {
        private struct DeltaRestoreState
        {
            public bool OverrideApplied;
            public float OriginalDelta;
        }

        private static bool Prefix(AirConditioner __instance, out DeltaRestoreState __state)
        {
            __state = default;

            if (__instance == null || !__instance.isLiquidConditioner)
            {
                return true;
            }

            SmartLiquidCooler cooler = __instance.GetComponent<SmartLiquidCooler>();
            if (cooler == null)
            {
                return true;
            }

            float baseDelta = __instance.temperatureDelta;
            if (cooler.PrepareUpdateState(baseDelta, out float effectiveDelta))
            {
                return false;
            }

            if (!Mathf.Approximately(baseDelta, effectiveDelta))
            {
                __state.OverrideApplied = true;
                __state.OriginalDelta = baseDelta;
                __instance.temperatureDelta = effectiveDelta;
            }

            return true;
        }

        private static void Postfix(AirConditioner __instance, DeltaRestoreState __state)
        {
            if (__state.OverrideApplied && __instance != null)
            {
                __instance.temperatureDelta = __state.OriginalDelta;
            }
        }
    }

    /// <summary>
    /// 5. 优化原生温度阈值侧边栏：选中液冷机时隐藏无意义的“低于”按钮，仅保留“高于设定温度时启动制冷”。
    /// </summary>
    [HarmonyPatch(typeof(ThresholdSwitchSideScreen), nameof(ThresholdSwitchSideScreen.SetTarget))]
    internal static class Patch_ThresholdSwitchSideScreen_SetTarget
    {
        private static void Postfix(GameObject new_target, KToggle ___aboveToggle, KToggle ___belowToggle)
        {
            bool isSmartCooler = new_target != null && new_target.GetComponent<SmartLiquidCooler>() != null;

            if (___aboveToggle != null)
            {
                ___aboveToggle.gameObject.SetActive(true);
            }

            if (___belowToggle != null)
            {
                ___belowToggle.gameObject.SetActive(!isSmartCooler);
            }
        }
    }
}
