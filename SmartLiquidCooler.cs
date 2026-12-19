using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace SmartLiquidCooler
{
    /// <summary>
    /// 液冷机智能温控组件：
    /// - 输入监测模式：输入温度 > 设定值时固定降温 14°C；≤ 设定值时 0 W 无耗电直通。
    /// - 输出监测模式：输入温度 > 目标温度时自动将输出温度调整至目标温度（受液冷机 14°C 单次最大降温上限约束：
    ///   温差 ≥ 14°C 时按原版满额降温 14°C，温差 < 14°C 时精准降温至目标温度并按实际温差守恒排热）；≤ 目标温度时 0 W 无耗电直通。
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class SmartLiquidCooler : KMonoBehaviour, IThresholdSwitch, FewOptionSideScreen.IFewOptionSideScreen
    {
        public const float MaxCoolingDeltaKelvin = 14f;

        private static readonly Tag InputModeTag = new Tag("SmartCooler_InputMonitor");
        private static readonly Tag OutputModeTag = new Tag("SmartCooler_OutputMonitor");

        private static readonly Color InputModeIconColor = new Color(0.45f, 0.80f, 1.00f, 1f);
        private static readonly Color OutputModeIconColor = new Color(0.35f, 0.95f, 0.45f, 1f);

        private static readonly HashSet<SmartLiquidCooler> ActiveInstances = new HashSet<SmartLiquidCooler>();

        private static void OnCopySettingsCallback(object target, object data)
        {
            if (target is SmartLiquidCooler cooler)
            {
                cooler.OnCopySettings(data as GameObject);
            }
        }

        private static void OnRefreshUserMenuCallback(object target, object data)
        {
            if (target is SmartLiquidCooler cooler)
            {
                cooler.OnRefreshUserMenu(data);
            }
        }

        private static readonly NonLinearSlider.Range[] TemperatureSliderRanges =
        {
            new NonLinearSlider.Range(25f, 253.15f),   // -273.15°C ~ -20°C
            new NonLinearSlider.Range(50f, 373.15f),   // -20°C ~ 100°C（常用区间占 50% 滑块宽度）
            new NonLinearSlider.Range(25f, 1273.15f)   // 100°C ~ 1000°C
        };

        private static StatusItem bypassStatusItem;
        private static StatusItem precisionStatusItem;

        [MyCmpReq]
        private AirConditioner airConditioner = null;

        [MyCmpReq]
        private Building building = null;

        [MyCmpReq]
        private Storage storage = null;

        [MyCmpReq]
        private Operational operational = null;

        [MyCmpGet]
        private EnergyConsumer energyConsumer = null;

        [MyCmpGet]
        private KSelectable selectable = null;

        /// <summary>
        /// 设定温度 / 目标输出温度（开尔文 K）。小于 0 表示首次建造尚未初始化。
        /// </summary>
        [Serialize]
        private float thresholdTemperature = -1f;

        /// <summary>
        /// 监测模式序列化值：0 = 输入监测模式，1 = 输出监测模式，-1 = 尚未初始化。
        /// </summary>
        [Serialize]
        private int monitorModeValue = -1;

        /// <summary>
        /// 是否启用智能温控（默认开启）。关闭后退回原版始终降温 14°C 行为。
        /// </summary>
        [Serialize]
        private bool smartBypassEnabled = true;

        private int inputCell = Grid.InvalidCell;
        private int outputCell = Grid.InvalidCell;
        private float lastInputTemperature = 293.15f;
        private float lastOutputTemperature = 293.15f;
        private float lastPrecisionCoolingDrop;
        private bool hasLastInputTemp;
        private bool hasLastOutputTemp;
        private bool isBypassing;
        private bool isPrecisionCooling;
        private bool updaterRegistered;

        public CoolerMonitorMode MonitorMode
        {
            get
            {
                if (monitorModeValue < 0)
                {
                    return SmartCoolerOptions.Current != null
                        ? SmartCoolerOptions.Current.DefaultMonitorMode
                        : CoolerMonitorMode.OutputMonitor;
                }
                return monitorModeValue == (int)CoolerMonitorMode.OutputMonitor
                    ? CoolerMonitorMode.OutputMonitor
                    : CoolerMonitorMode.InputMonitor;
            }
            set
            {
                int newVal = (int)value;
                if (monitorModeValue != newVal)
                {
                    monitorModeValue = newVal;
                    if (value == CoolerMonitorMode.InputMonitor)
                    {
                        SetPrecisionStatus(false, 0f);
                    }
                    RefreshSideScreensIfSelected();
                }
            }
        }

        public bool SmartBypassEnabled
        {
            get => smartBypassEnabled;
            set
            {
                smartBypassEnabled = value;
                if (!smartBypassEnabled)
                {
                    SetBypassStatus(false);
                    SetPrecisionStatus(false, 0f);
                }
            }
        }

        // ====== FewOptionSideScreen.IFewOptionSideScreen 实现（模式二选一面板） ======

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
        {
            Sprite icon = GetModeIconSprite();

            return new[]
            {
                new FewOptionSideScreen.IFewOptionSideScreen.Option(
                    InputModeTag,
                    STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.OPTION_INPUT_LABEL,
                    new Tuple<Sprite, Color>(icon, InputModeIconColor),
                    STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.OPTION_INPUT_TOOLTIP),

                new FewOptionSideScreen.IFewOptionSideScreen.Option(
                    OutputModeTag,
                    STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.OPTION_OUTPUT_LABEL,
                    new Tuple<Sprite, Color>(icon, OutputModeIconColor),
                    STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.OPTION_OUTPUT_TOOLTIP)
            };
        }

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
        {
            MonitorMode = option.tag == OutputModeTag
                ? CoolerMonitorMode.OutputMonitor
                : CoolerMonitorMode.InputMonitor;
        }

        public Tag GetSelectedOption()
        {
            return MonitorMode == CoolerMonitorMode.OutputMonitor
                ? OutputModeTag
                : InputModeTag;
        }

        private Sprite GetModeIconSprite()
        {
            Sprite sprite = Assets.GetSprite("overlay_temperature");
            if (sprite != null)
            {
                return sprite;
            }

            Tuple<Sprite, Color> fallback = Def.GetUISprite(gameObject);
            return fallback != null ? fallback.first : null;
        }

        // ====== IThresholdSwitch 实现 ======

        public float Threshold
        {
            get => thresholdTemperature >= 0f ? thresholdTemperature : GetDefaultThresholdKelvin();
            set => thresholdTemperature = Mathf.Clamp(value, RangeMin, RangeMax);
        }

        public bool ActivateAboveThreshold
        {
            get => true;
            set { }
        }

        public float CurrentValue
        {
            get
            {
                if (MonitorMode == CoolerMonitorMode.OutputMonitor && hasLastOutputTemp)
                {
                    return lastOutputTemperature;
                }
                if (hasLastInputTemp)
                {
                    return lastInputTemperature;
                }
                if (airConditioner != null && airConditioner.lastGasTemp > 0f)
                {
                    return airConditioner.lastGasTemp;
                }
                return 293.15f;
            }
        }

        public float RangeMin => 0f;
        public float RangeMax => 1273.15f;

        public float GetRangeMinInputField() => GameUtil.GetConvertedTemperature(RangeMin, false);
        public float GetRangeMaxInputField() => GameUtil.GetConvertedTemperature(RangeMax, false);

        public LocString Title => MonitorMode == CoolerMonitorMode.OutputMonitor
            ? STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.OUTPUT_MODE_TITLE
            : STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.INPUT_MODE_TITLE;

        public LocString ThresholdValueName => MonitorMode == CoolerMonitorMode.OutputMonitor
            ? STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.OUTPUT_MODE_VALUE_NAME
            : STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.INPUT_MODE_VALUE_NAME;

        public string AboveToolTip => MonitorMode == CoolerMonitorMode.OutputMonitor
            ? STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.OUTPUT_MODE_ABOVE_TOOLTIP
            : STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.INPUT_MODE_ABOVE_TOOLTIP;

        public string BelowToolTip => STRINGS.UI.UISIDESCREENS.SMART_LIQUID_COOLER.BELOW_TOOLTIP;
        public ThresholdScreenLayoutType LayoutType => ThresholdScreenLayoutType.SliderBar;
        public int IncrementScale => 1;
        public NonLinearSlider.Range[] GetRanges => TemperatureSliderRanges;

        public LocString ThresholdValueUnits()
        {
            switch (GameUtil.temperatureUnit)
            {
                case GameUtil.TemperatureUnit.Fahrenheit:
                    return global::STRINGS.UI.UNITSUFFIXES.TEMPERATURE.FAHRENHEIT;
                case GameUtil.TemperatureUnit.Kelvin:
                    return global::STRINGS.UI.UNITSUFFIXES.TEMPERATURE.KELVIN;
                default:
                    return global::STRINGS.UI.UNITSUFFIXES.TEMPERATURE.CELSIUS;
            }
        }

        public string Format(float value, bool units)
        {
            return GameUtil.GetFormattedTemperature(
                value,
                GameUtil.TimeSlice.None,
                GameUtil.TemperatureInterpretation.Absolute,
                units,
                false);
        }

        public string FormatRelativeDelta(float deltaKelvin)
        {
            return GameUtil.GetFormattedTemperature(
                deltaKelvin,
                GameUtil.TimeSlice.None,
                GameUtil.TemperatureInterpretation.Relative,
                true,
                false);
        }

        public float ProcessedSliderValue(float input) => Mathf.Round(input);

        public float ProcessedInputValue(float input) => GameUtil.GetTemperatureConvertedToKelvin(input);

        // ====== 生命周期 ======

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsCallback, this);
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuCallback, this);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();

            bool isNewBuilding = thresholdTemperature < 0f;
            if (isNewBuilding)
            {
                thresholdTemperature = GetDefaultThresholdKelvin();
            }

            if (monitorModeValue < 0)
            {
                // 若是旧版本存档升级上来的液冷机，保持其原有的输入监测行为；新建建筑读取模组默认模式
                monitorModeValue = isNewBuilding
                    ? (int)(SmartCoolerOptions.Current != null ? SmartCoolerOptions.Current.DefaultMonitorMode : CoolerMonitorMode.OutputMonitor)
                    : (int)CoolerMonitorMode.InputMonitor;
            }

            if (building != null)
            {
                inputCell = building.GetUtilityInputCell();
                outputCell = building.GetUtilityOutputCell();
            }

            EnsureStatusItems();
            ApplyConfiguredPower();
            ActiveInstances.Add(this);

            if (Game.Instance != null && Game.Instance.liquidConduitFlow != null)
            {
                Game.Instance.liquidConduitFlow.AddConduitUpdater(OnConduitBypassUpdate, ConduitFlowPriority.First);
                updaterRegistered = true;
            }
        }

        protected override void OnCleanUp()
        {
            ActiveInstances.Remove(this);

            if (updaterRegistered && Game.Instance != null && Game.Instance.liquidConduitFlow != null)
            {
                Game.Instance.liquidConduitFlow.RemoveConduitUpdater(OnConduitBypassUpdate);
                updaterRegistered = false;
            }

            SetBypassStatus(false);
            SetPrecisionStatus(false, 0f);
            base.OnCleanUp();
        }

        // ====== 耗电量配置同步 ======

        public static float GetConfiguredPowerWatts()
        {
            float watts = SmartCoolerOptions.Current != null
                ? SmartCoolerOptions.Current.PowerConsumptionWatts
                : 1200f;
            return Mathf.Clamp(watts, 0f, 5000f);
        }

        public static void ApplyConfiguredPowerToAll()
        {
            float watts = GetConfiguredPowerWatts();

            BuildingDef def = Assets.GetBuildingDef(LiquidConditionerConfig.ID);
            if (def != null)
            {
                def.EnergyConsumptionWhenActive = watts;
            }

            foreach (SmartLiquidCooler cooler in ActiveInstances)
            {
                if (cooler != null)
                {
                    cooler.ApplyConfiguredPower(watts);
                }
            }
        }

        public void ApplyConfiguredPower()
        {
            ApplyConfiguredPower(GetConfiguredPowerWatts());
        }

        private void ApplyConfiguredPower(float watts)
        {
            if (building != null && building.Def != null)
            {
                building.Def.EnergyConsumptionWhenActive = watts;
            }

            if (energyConsumer == null)
            {
                energyConsumer = GetComponent<EnergyConsumer>();
            }

            if (energyConsumer != null)
            {
                energyConsumer.BaseWattageRating = watts;
            }
        }

        // ====== 核心温控直通与精准控温逻辑 ======

        /// <summary>
        /// 在 ConduitFlowPriority.First 阶段执行：
        /// 无论输入监测还是输出监测模式，只要输入液体温度 ≤ 设定温度/目标温度，均无需制冷，直接 0 耗电直通。
        /// </summary>
        private void OnConduitBypassUpdate(float dt)
        {
            if (Game.Instance == null || Game.Instance.liquidConduitFlow == null)
            {
                return;
            }

            if (building != null)
            {
                inputCell = building.GetUtilityInputCell();
                outputCell = building.GetUtilityOutputCell();
            }

            ConduitFlow flow = Game.Instance.liquidConduitFlow;
            if (!flow.HasConduit(inputCell))
            {
                SetBypassStatus(false);
                return;
            }

            ConduitFlow.ConduitContents contents = flow.GetContents(inputCell);
            if (contents.mass > 0f)
            {
                lastInputTemperature = contents.temperature;
                hasLastInputTemp = true;
            }

            if (!smartBypassEnabled || contents.mass <= 0f)
            {
                SetBypassStatus(false);
                return;
            }

            // 输入温度高于设定温度/目标温度：交由 ConduitConsumer 吸入缓存并由 UpdateState 按模式执行制冷
            if (contents.temperature > Threshold)
            {
                SetBypassStatus(false);
                return;
            }

            // 输入温度 ≤ 设定温度/目标温度：直接无耗电原温直通
            if (!flow.HasConduit(outputCell))
            {
                SetBypassStatus(false);
                return;
            }

            float moved = TransferPacketDirectly(flow, inputCell, outputCell, contents);
            if (moved > 0f)
            {
                lastOutputTemperature = contents.temperature;
                hasLastOutputTemp = true;
                SetPrecisionStatus(false, 0f);
                SetBypassStatus(true);
            }
            else
            {
                SetBypassStatus(false);
            }
        }

        /// <summary>
        /// 在 ConduitConsumer.Consume 前调用：防止下游拥堵时低温液体被误吸入内部缓存。
        /// </summary>
        internal bool ShouldBlockConduitConsume(ConduitFlow conduitMgr, int utilityCell)
        {
            if (!smartBypassEnabled || conduitMgr == null || !conduitMgr.HasConduit(utilityCell))
            {
                return false;
            }

            ConduitFlow.ConduitContents contents = conduitMgr.GetContents(utilityCell);
            if (contents.mass <= 0f)
            {
                return false;
            }

            lastInputTemperature = contents.temperature;
            hasLastInputTemp = true;

            return contents.temperature <= Threshold;
        }

        /// <summary>
        /// 在 AirConditioner.UpdateState 前调用：
        /// 1. 若缓存中残留不需要制冷的低温液体（≤ Threshold），原温直通输出且 0 耗电、不产热；
        /// 2. 若存在高温液体（> Threshold）：
        ///    - 输入监测模式：保持原版 -14°C 降温；
        ///    - 输出监测模式：计算温差 diff = T_in - T_target，若 diff >= 14°C 则按上限降温 -14°C（同原版），
        ///      若 diff < 14°C 则动态设 effectiveTemperatureDelta = -diff，使输出温度精准等于 T_target，且热量按实际温差守恒转移。
        /// 返回 true 表示已由直通处理完毕（跳过原版 UpdateState），返回 false 表示交由原版 UpdateState 执行制冷。
        /// </summary>
        internal bool PrepareUpdateState(float baseTemperatureDelta, out float effectiveTemperatureDelta)
        {
            float maxCooling = Mathf.Abs(baseTemperatureDelta) > 0.001f
                ? Mathf.Abs(baseTemperatureDelta)
                : MaxCoolingDeltaKelvin;

            effectiveTemperatureDelta = -maxCooling;

            if (!smartBypassEnabled)
            {
                SetBypassStatus(false);
                SetPrecisionStatus(false, 0f);
                return false;
            }

            if (storage == null || Game.Instance == null || Game.Instance.liquidConduitFlow == null)
            {
                SetPrecisionStatus(false, 0f);
                return false;
            }

            List<GameObject> items = storage.items;
            if (items == null || items.Count == 0)
            {
                if (isBypassing && operational != null)
                {
                    operational.SetActive(false);
                }
                SetPrecisionStatus(false, 0f);
                return false;
            }

            ConduitFlow flow = Game.Instance.liquidConduitFlow;
            PrimaryElement hotLiquidToCool = null;
            bool bypassedAnyStored = false;
            float targetTemp = Threshold;

            for (int i = items.Count - 1; i >= 0; i--)
            {
                GameObject item = items[i];
                if (item == null)
                {
                    continue;
                }

                PrimaryElement pe = item.GetComponent<PrimaryElement>();
                if (pe == null || pe.Mass <= 0f || !pe.Element.IsLiquid)
                {
                    continue;
                }

                if (pe.Temperature > targetTemp)
                {
                    hotLiquidToCool = pe;
                    continue;
                }

                // 残留的低温液体 -> 原温直通
                if (flow.HasConduit(outputCell))
                {
                    float desiredMass = ComputeTransferableMass(flow, outputCell, pe.ElementID, pe.Mass);
                    if (desiredMass > 0f)
                    {
                        float ratio = desiredMass / pe.Mass;
                        int movedDisease = (int)(ratio * pe.DiseaseCount);
                        float added = flow.AddElement(
                            outputCell,
                            pe.ElementID,
                            desiredMass,
                            pe.Temperature,
                            pe.DiseaseIdx,
                            movedDisease);

                        if (added > 0f)
                        {
                            float actualRatio = Mathf.Clamp01(added / pe.Mass);
                            int removeDisease = (int)(actualRatio * pe.DiseaseCount);
                            pe.KeepZeroMassObject = true;
                            pe.Mass = Mathf.Max(0f, pe.Mass - added);
                            pe.ModifyDiseaseCount(-removeDisease, "SmartLiquidCooler.Bypass");
                            lastOutputTemperature = pe.Temperature;
                            hasLastOutputTemp = true;
                            bypassedAnyStored = true;
                        }
                    }
                }
            }

            if (hotLiquidToCool != null)
            {
                SetBypassStatus(false);
                lastInputTemperature = hotLiquidToCool.Temperature;
                hasLastInputTemp = true;

                if (MonitorMode == CoolerMonitorMode.OutputMonitor)
                {
                    float neededCooling = hotLiquidToCool.Temperature - targetTemp;
                    if (neededCooling < maxCooling)
                    {
                        // 温差小于 14°C：精准降至目标温度
                        effectiveTemperatureDelta = -neededCooling;
                        lastOutputTemperature = Mathf.Max(1f, targetTemp);
                        hasLastOutputTemp = true;
                        SetPrecisionStatus(true, neededCooling);
                    }
                    else
                    {
                        // 温差 ≥ 14°C：受限于液冷机最大制冷上限，按满额 14°C 降温（与原版一致）
                        effectiveTemperatureDelta = -maxCooling;
                        lastOutputTemperature = Mathf.Max(1f, hotLiquidToCool.Temperature - maxCooling);
                        hasLastOutputTemp = true;
                        SetPrecisionStatus(false, 0f);
                    }
                }
                else
                {
                    // 输入监测模式：与现有功能完全一致，固定满额降温 14°C
                    effectiveTemperatureDelta = -maxCooling;
                    lastOutputTemperature = Mathf.Max(1f, hotLiquidToCool.Temperature - maxCooling);
                    hasLastOutputTemp = true;
                    SetPrecisionStatus(false, 0f);
                }

                return false;
            }

            // 缓存中不存在需要制冷的高温液体 -> 保持非活跃（0 耗电）
            if (operational != null)
            {
                operational.SetActive(false);
            }

            SetPrecisionStatus(false, 0f);
            if (bypassedAnyStored)
            {
                SetBypassStatus(true);
            }

            return true;
        }

        private static float TransferPacketDirectly(
            ConduitFlow flow,
            int fromCell,
            int toCell,
            ConduitFlow.ConduitContents contents)
        {
            float desiredMass = ComputeTransferableMass(flow, toCell, contents.element, contents.mass);
            if (desiredMass <= 0f)
            {
                return 0f;
            }

            float ratio = desiredMass / contents.mass;
            int movedDisease = (int)(ratio * contents.diseaseCount);

            float added = flow.AddElement(
                toCell,
                contents.element,
                desiredMass,
                contents.temperature,
                contents.diseaseIdx,
                movedDisease);

            if (added > 0f)
            {
                flow.RemoveElement(fromCell, added);
            }

            return added;
        }

        private static float ComputeTransferableMass(
            ConduitFlow flow,
            int targetCell,
            SimHashes element,
            float availableMass)
        {
            const float maxLiquidMass = ConduitFlow.MAX_LIQUID_MASS;
            ConduitFlow.ConduitContents outContents = flow.GetContents(targetCell);
            if (outContents.mass <= 0f)
            {
                return Mathf.Min(availableMass, maxLiquidMass);
            }

            if (outContents.element != element)
            {
                return 0f;
            }

            float freeSpace = Mathf.Max(0f, maxLiquidMass - outContents.mass);
            return Mathf.Min(availableMass, freeSpace);
        }

        // ====== UI / 复制设置 / 状态提示 ======

        private void OnCopySettings(GameObject sourceGo)
        {
            if (sourceGo == null)
            {
                return;
            }

            SmartLiquidCooler source = sourceGo.GetComponent<SmartLiquidCooler>();
            if (source != null)
            {
                MonitorMode = source.MonitorMode;
                Threshold = source.Threshold;
                SmartBypassEnabled = source.SmartBypassEnabled;
                RefreshSideScreensIfSelected();
            }
        }

        private void OnRefreshUserMenu(object data)
        {
            string buttonText = smartBypassEnabled
                ? STRINGS.UI.USERMENUACTIONS.SMART_LIQUID_COOLER.DISABLE_NAME
                : STRINGS.UI.USERMENUACTIONS.SMART_LIQUID_COOLER.ENABLE_NAME;

            string buttonTooltip = smartBypassEnabled
                ? STRINGS.UI.USERMENUACTIONS.SMART_LIQUID_COOLER.DISABLE_TOOLTIP
                : STRINGS.UI.USERMENUACTIONS.SMART_LIQUID_COOLER.ENABLE_TOOLTIP;

            Game.Instance.userMenu.AddButton(
                gameObject,
                new KIconButtonMenu.ButtonInfo(
                    iconName: "action_power",
                    text: buttonText,
                    on_click: OnToggleSmartBypass,
                    tooltipText: buttonTooltip));
        }

        private void OnToggleSmartBypass()
        {
            SmartBypassEnabled = !SmartBypassEnabled;
            Game.Instance.userMenu.Refresh(gameObject);
        }

        private void RefreshSideScreensIfSelected()
        {
            if (DetailsScreen.Instance == null ||
                SelectTool.Instance == null ||
                SelectTool.Instance.selected != selectable)
            {
                return;
            }

            ThresholdSwitchSideScreen[] thresholdScreens =
                DetailsScreen.Instance.GetComponentsInChildren<ThresholdSwitchSideScreen>(true);
            if (thresholdScreens != null)
            {
                for (int i = 0; i < thresholdScreens.Length; i++)
                {
                    if (thresholdScreens[i] != null && thresholdScreens[i].gameObject.activeInHierarchy)
                    {
                        thresholdScreens[i].SetTarget(gameObject);
                    }
                }
            }

            FewOptionSideScreen[] optionScreens =
                DetailsScreen.Instance.GetComponentsInChildren<FewOptionSideScreen>(true);
            if (optionScreens != null)
            {
                for (int i = 0; i < optionScreens.Length; i++)
                {
                    if (optionScreens[i] != null && optionScreens[i].gameObject.activeInHierarchy)
                    {
                        optionScreens[i].SetTarget(gameObject);
                    }
                }
            }
        }

        private void SetBypassStatus(bool active)
        {
            if (isBypassing == active)
            {
                return;
            }

            isBypassing = active;
            if (selectable != null && bypassStatusItem != null)
            {
                selectable.ToggleStatusItem(bypassStatusItem, isBypassing, this);
            }
        }

        private void SetPrecisionStatus(bool active, float coolingDropKelvin)
        {
            lastPrecisionCoolingDrop = coolingDropKelvin;
            if (isPrecisionCooling == active)
            {
                return;
            }

            isPrecisionCooling = active;
            if (selectable != null && precisionStatusItem != null)
            {
                selectable.ToggleStatusItem(precisionStatusItem, isPrecisionCooling, this);
            }
        }

        private static void EnsureStatusItems()
        {
            if (bypassStatusItem == null)
            {
                bypassStatusItem = new StatusItem(
                    id: "SMART_LIQUID_COOLER_BYPASSING",
                    name: STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_BYPASSING.NAME,
                    tooltip: STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_BYPASSING.TOOLTIP,
                    icon: string.Empty,
                    icon_type: StatusItem.IconType.Info,
                    notification_type: NotificationType.Neutral,
                    allow_multiples: false,
                    render_overlay: OverlayModes.LiquidConduits.ID,
                    showWorldIcon: false);

                bypassStatusItem.resolveStringCallback = (str, data) =>
                {
                    if (data is SmartLiquidCooler cooler)
                    {
                        return string.Format(
                            STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_BYPASSING.NAME,
                            cooler.Format(cooler.Threshold, true));
                    }
                    return STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_BYPASSING.NAME;
                };

                bypassStatusItem.resolveTooltipCallback = (str, data) =>
                {
                    if (data is SmartLiquidCooler cooler)
                    {
                        return string.Format(
                            STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_BYPASSING.TOOLTIP,
                            cooler.Format(cooler.Threshold, true));
                    }
                    return STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_BYPASSING.TOOLTIP;
                };
            }

            if (precisionStatusItem == null)
            {
                precisionStatusItem = new StatusItem(
                    id: "SMART_LIQUID_COOLER_PRECISION",
                    name: STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_PRECISION.NAME,
                    tooltip: STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_PRECISION.TOOLTIP,
                    icon: string.Empty,
                    icon_type: StatusItem.IconType.Info,
                    notification_type: NotificationType.Neutral,
                    allow_multiples: false,
                    render_overlay: OverlayModes.LiquidConduits.ID,
                    showWorldIcon: false);

                precisionStatusItem.resolveStringCallback = (str, data) =>
                {
                    if (data is SmartLiquidCooler cooler)
                    {
                        return string.Format(
                            STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_PRECISION.NAME,
                            cooler.Format(cooler.Threshold, true));
                    }
                    return STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_PRECISION.NAME;
                };

                precisionStatusItem.resolveTooltipCallback = (str, data) =>
                {
                    if (data is SmartLiquidCooler cooler)
                    {
                        return string.Format(
                            STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_PRECISION.TOOLTIP,
                            cooler.Format(cooler.Threshold, true),
                            cooler.FormatRelativeDelta(cooler.lastPrecisionCoolingDrop));
                    }
                    return STRINGS.BUILDING.STATUSITEMS.SMART_LIQUID_COOLER_PRECISION.TOOLTIP;
                };
            }
        }

        private float GetDefaultThresholdKelvin()
        {
            float celsius = SmartCoolerOptions.Current != null
                ? SmartCoolerOptions.Current.DefaultThresholdCelsius
                : 20f;
            return Mathf.Clamp(celsius + 273.15f, RangeMin, RangeMax);
        }
    }
}
