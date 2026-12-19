using System.Collections.Generic;
using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace SmartLiquidCooler
{
    public enum CoolerMonitorMode
    {
        [Option(
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.MONITOR_MODE.INPUT.NAME",
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.MONITOR_MODE.INPUT.TOOLTIP")]
        InputMonitor = 0,

        [Option(
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.MONITOR_MODE.OUTPUT.NAME",
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.MONITOR_MODE.OUTPUT.TOOLTIP")]
        OutputMonitor = 1
    }

    /// <summary>
    /// 游戏外模组配置菜单（通过 PLib 在「模组」列表中提供“选项”按钮）。
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    [ConfigFile(IndentOutput: true, SharedConfigLocation: true)]
    [ModInfo("https://github.com/zheng-fc/ONI-SmartLiquidCooler")]
    public sealed class SmartCoolerOptions : SingletonOptions<SmartCoolerOptions>, IOptions
    {
        private static SmartCoolerOptions current;

        /// <summary>
        /// 获取当前生效的配置（在游戏外选项菜单修改后立即更新为最新值）。
        /// </summary>
        public static SmartCoolerOptions Current => current ?? Instance;

        [Option(
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.POWER.NAME",
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.POWER.TOOLTIP",
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.CATEGORY_POWER",
            Format = "F0")]
        [Limit(0, 5000)]
        [JsonProperty]
        public float PowerConsumptionWatts { get; set; } = 1200f;

        [Option(
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.DEFAULT_MODE.NAME",
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.DEFAULT_MODE.TOOLTIP",
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.CATEGORY_TEMPERATURE")]
        [JsonProperty]
        public CoolerMonitorMode DefaultMonitorMode { get; set; } = CoolerMonitorMode.OutputMonitor;

        [Option(
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.DEFAULT_THRESHOLD.NAME",
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.DEFAULT_THRESHOLD.TOOLTIP",
            "SmartLiquidCooler.STRINGS.SMARTLIQUIDCOOLER.OPTIONS.CATEGORY_TEMPERATURE",
            Format = "F1")]
        [Limit(-270, 500)]
        [JsonProperty]
        public float DefaultThresholdCelsius { get; set; } = 20f;

        public IEnumerable<IOptionsEntry> CreateOptions()
        {
            return null;
        }

        public void OnOptionsChanged()
        {
            current = this;
            SmartLiquidCooler.ApplyConfiguredPowerToAll();
        }
    }
}
