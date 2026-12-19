# Smart Liquid Cooler（智能液冷机）

![Cover](preview.png)

- **Steam 创意工坊**：https://steamcommunity.com/sharedfiles/filedetails/?id=3858594381
- **GitHub 源码仓库**：https://github.com/zheng-fc/ONI-SmartLiquidCooler

> **Powered by AI / AI 开发制作声明**：本 Mod 的代码实现、功能说明及封面图片均由 AI（人工智能）辅助设计并生成，经由人类作者审核、编译与游戏内验证。如遇任何问题或有改进建议，欢迎留言反馈。

为《缺氧》（Oxygen Not Included）优化原版**液冷机（Liquid Aquatuner）**的温控逻辑，无需额外部署液体管道温度传感器、自动化线与旁路管道桥，一台液冷机即可内置智能旁通与精准恒温控制。

> 灵感参考 Steam 创意工坊 [Smart Coolers](https://steamcommunity.com/sharedfiles/filedetails/?id=2990501709)。

## 核心功能

### 1. 双温控模式自由切换（游戏内单台独立配置）
选中液冷机后，右侧面板直接提供**工作模式切换**与**温度阈值/目标温度**设定（完整支持 °C / °F / K，支持**复制设置**与存档持久化）：

| 工作模式 | 触发条件 | 制冷与耗电行为 | 适用场景 |
| :--- | :--- | :--- | :--- |
| **输入监测模式**（最接近原版游戏的模式） | 输入温度 `> 设定温度` | 启动制冷，固定降温 `14 °C` | 传统温控冷却回路，避免液体过冷冻管 |
| | 输入温度 `≤ 设定温度` | **0 W 耗电、不产热**，像普通水管直接原温通过 | |
| **输出监测模式**（默认） | 输入温度 `≤ 目标温度` | **0 W 耗电、不产热**，直接原温通过 | 基地恒温空调、精准控温农场/工业冷却 |
| | 温差 `≥ 14 °C` | 受单台制冷上限约束，按原版满额降温 `14 °C` | |
| | 温差 `< 14 °C` | 自动收窄降温幅度，将输出液体**精准稳定在目标温度**（自身排热量同步按实际温差守恒计算） | |

### 2. 单台制冷上限保持原版平衡
- 最大单次降温幅度严格保持原版 **`14 °C`**、最大流量 **`10 kg/s`** 不变。
- 热量守恒：实际转移至液冷机自身的热量严格等于液体实际降去的温差对应热量，不会凭空吞热或额外产热。

### 3. 游戏外模组配置菜单自定义耗电与默认值
进入主界面 **「模组」→ 本 Mod 右侧「选项」**，可自由调整：
- **液冷机耗电量 (W)**：`0 ~ 5000 W`（默认保持原版 `1200 W`；智能直通待机时始终 `0 W`）。
- **新建液冷机默认模式**：输入监测模式 / 输出监测模式（默认：输出监测模式）。
- **新建液冷机默认目标温度 (°C)**：`-270 ~ 500 °C`（默认：`20 °C`）。

## 兼容性说明
- 支持本体与所有 DLC（`supportedContent: ALL`），适配 `U60` 及更高版本。
- 直接增强原版液冷机，无新增建筑，可随时安全加入或移出现有存档。
- 已使用 `ILRepack` 静态打包 `PLib`，无需订阅任何前置依赖 Mod。

## 安装与编译
- **玩家安装**：将发行包解压至 `%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\local\SmartLiquidCooler\`，重启游戏并在模组列表中启用即可。
- **开发者编译**：
  ```powershell
  dotnet build SmartLiquidCooler.csproj -c Release
  ```

---

## English Summary

> **Powered by AI / Code by AI**: This mod's code, documentation, and cover artwork were developed and generated with AI assistance, and reviewed/verified by the author. Feedback and bug reports are always welcome.

**Smart Liquid Cooler** upgrades the vanilla Liquid Aquatuner with built-in smart bypass and precision temperature control — no extra liquid pipe thermo sensor, automation wire, or bypass bridge needed.

- **Two Selectable Modes (per building, Copy Settings supported)**:
  - **Input Monitor Mode (closest to vanilla gameplay)**: Cools by `14 °C` when input exceeds threshold; otherwise passes liquid through at **0 W** power and zero heat.
  - **Output Monitor Mode (Default)**: Automatically throttles cooling when `ΔT < 14 °C` to hold output at the exact target temperature (capped at vanilla `14 °C` max cooling when `ΔT ≥ 14 °C`, heat transfer remains strictly conserved).
- **Configurable Power**: Customize active wattage (`0–5000 W`, default `1200 W`) and defaults in the in-game Mod Options menu.
- **Safe & Standalone**: Modifies vanilla Aquatuner behavior only; zero external mod dependencies.
