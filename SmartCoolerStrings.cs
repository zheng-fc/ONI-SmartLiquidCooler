namespace SmartLiquidCooler
{
    public static class SmartCoolerStrings
    {
        public static class UI
        {
            public static class UISIDESCREENS
            {
                public static class SMART_LIQUID_COOLER
                {
                    public static LocString INPUT_MODE_TITLE = "输入监测温控";
                    public static LocString INPUT_MODE_VALUE_NAME = "输入液体温度";
                    public static LocString INPUT_MODE_ABOVE_TOOLTIP =
                        "【输入监测模式】当输入液体温度高于 <b>{0}</b> 时启动制冷（固定降温 14°C）；低于或等于该温度时无耗电直接通过。";

                    public static LocString OUTPUT_MODE_TITLE = "输出监测控温 (上限 14°C)";
                    public static LocString OUTPUT_MODE_VALUE_NAME = "输出液体温度";
                    public static LocString OUTPUT_MODE_ABOVE_TOOLTIP =
                        "【输出监测模式】当输入液体温度高于 <b>{0}</b> 时启动制冷：\n• 温差 ≤ 14°C：精准将输出液体降至目标温度 <b>{0}</b>；\n• 温差 > 14°C：按液冷机制冷上限满额降温 14°C；\n• 输入温度 ≤ <b>{0}</b>：像普通水管一样无耗电直接通过。";

                    public static LocString BELOW_TOOLTIP = "液冷机仅支持高于设定温度时启动制冷。";

                    public const string OPTION_INPUT_LABEL = "输入监测模式（最接近原版）";
                    public const string OPTION_INPUT_TOOLTIP =
                        "监测<b>输入口</b>液体温度（最接近原版游戏的模式）：\n• 高于设定温度：启动液冷机固定降温 14°C；\n• 低于或等于设定温度：0 W 无耗电直通。";

                    public const string OPTION_OUTPUT_LABEL = "输出监测模式（精准恒温输出）";
                    public const string OPTION_OUTPUT_TOOLTIP =
                        "控制<b>输出口</b>液体达到目标温度：\n• 温差 < 14°C：自动调节制冷量，将输出液体精准稳定在目标温度（按实际降温量排热）；\n• 温差 ≥ 14°C：受限于液冷机单次制冷上限，按最大 14°C 降温；\n• 输入温度 ≤ 目标温度：0 W 无耗电直通。";
                }
            }

            public static class USERMENUACTIONS
            {
                public static class SMART_LIQUID_COOLER
                {
                    public static LocString ENABLE_NAME = "开启智能温控";
                    public static LocString ENABLE_TOOLTIP = "开启后按所选监测模式（输入监测 / 输出监测）智能控温与无耗电直通。";
                    public static LocString DISABLE_NAME = "关闭智能温控";
                    public static LocString DISABLE_TOOLTIP = "关闭后，此液冷机将恢复原版行为，对所有输入液体强制降温 14°C。";
                }
            }
        }

        public static class BUILDING
        {
            public static class STATUSITEMS
            {
                public static class SMART_LIQUID_COOLER_BYPASSING
                {
                    public static LocString NAME = "智能直通中 (≤ {0})";
                    public static LocString TOOLTIP = "输入液体温度未高于设定温度 <b>{0}</b>，液体正像普通水管一样无耗电直接通过。";
                }

                public static class SMART_LIQUID_COOLER_PRECISION
                {
                    public static LocString NAME = "精准恒温输出 (→ {0})";
                    public static LocString TOOLTIP = "【输出监测模式】输入液体与目标温度温差小于 14°C，已自动调节制冷幅度将输出液体精准控温至 <b>{0}</b>（本次降温 {1}）。";
                }
            }
        }
    }
}
