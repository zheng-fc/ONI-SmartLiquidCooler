using System.Collections.Generic;
using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace SmartLiquidCooler
{
    public enum CoolerMonitorMode
    {
        [Option("输入监测模式（最接近原版）", "最接近原版游戏的模式：当输入温度高于设定值时固定满额降温 14°C，否则无耗电直接通过。")]
        InputMonitor = 0,

        [Option("输出监测模式", "当输入温度高于目标温度时自动将输出温度精准降至目标温度（单次最大降温不超过 14°C），否则无耗电直接通过。")]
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
            "液冷机耗电量 (W)",
            "自定义液冷机在启动制冷时的耗电量（原版默认 1200 W，设为 0 则不耗电）。\n当输入液体未超过设定温度进入智能直通状态时，耗电始终为 0 W。",
            "电力设置",
            Format = "F0")]
        [Limit(0, 5000)]
        [JsonProperty]
        public float PowerConsumptionWatts { get; set; } = 1200f;

        [Option(
            "新建液冷机默认模式",
            "新建造的液冷机默认使用的温控监测模式（建造后仍可在游戏内单台独立切换）。",
            "温控设置")]
        [JsonProperty]
        public CoolerMonitorMode DefaultMonitorMode { get; set; } = CoolerMonitorMode.OutputMonitor;

        [Option(
            "新建液冷机默认目标温度 (°C)",
            "新建造的液冷机默认使用的温度阈值 / 目标输出温度（°C）。\n（建造后仍可在游戏内单台独立调整）",
            "温控设置",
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
