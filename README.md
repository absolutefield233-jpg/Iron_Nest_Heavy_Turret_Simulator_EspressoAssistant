# Espresso Assistant V1.2.0 · 咖啡机助手

[下载 DLL](https://github.com/absolutefield233-jpg/Iron_Nest_Heavy_Turret_Simulator_EspressoAssistant/releases/download/V1.2.0/EspressoAssistant.dll) · [下载完整包](https://github.com/absolutefield233-jpg/Iron_Nest_Heavy_Turret_Simulator_EspressoAssistant/releases/download/V1.2.0/EspressoAssistant-V1.2.0.zip) · [English](#english)

《铁巢重炮》非官方 MelonLoader 模组，由 **4Dfish** 开发，采用 MIT 许可。

放好空杯和咖啡粉罐，等咖啡机就绪，按一次 **F10**。助手自动调节两个旋钮，温压稳定后按下把手，冲好一杯就停。右上角面板显示咖啡粉名称和分数上限，出杯后保留成绩 6 秒。

## 安装与更新

适用于 Windows x64 的 IL2CPP 版。V1.2.0 在 Steam Build 27455958、MelonLoader 0.7.3 和 .NET 6 环境下测试。

1. 首次使用请先安装 [MelonLoader](https://github.com/LavaGang/MelonLoader/releases)，启动一次游戏，等加载器生成所需文件后退出。已装好加载器的玩家直接进入下一步。
2. 退出游戏，将 `EspressoAssistant.dll` 放进游戏根目录下的 `Mods` 文件夹。升级时覆盖同名文件。完整包里只需解压 `Mods` 文件夹。
3. 启动游戏，放好咖啡粉罐和空杯，按 **F10**。每次只冲一杯。加载成功后，`MelonLoader/Latest.log` 中会出现 `Espresso Assistant v1.2.0 loaded`。

退出游戏后，移走 `Mods/EspressoAssistant.dll` 即可卸载。需要回退时，用[上一版](https://github.com/absolutefield233-jpg/Iron_Nest_Heavy_Turret_Simulator_EspressoAssistant/releases/tag/V1.1.1)的 DLL 覆盖即可。

## 游戏实测

用 Coffee Noté 连续冲了四杯，游戏给出的总分在 **99.95 到 100.00** 之间，平均 **99.97**。四杯的温度分和压力分都显示为 100.00。卡顿会影响停冲时机，实际成绩以游戏结算为准。

助手只操作旋钮和把手，成绩直接读取自游戏里的杯子。当前目标是 93 °C、9 bar、12.5 秒。温度和压力各占 37.5%，时机占 25%。游戏把加权成绩乘以咖啡粉品质系数，再保留两位小数。

实测场景中的两罐咖啡粉都是 Coffee Noté。下表列出游戏资源中四种粉的配置上限，另外三种的获取方式尚待确认。

| 咖啡粉 | 品质上限 |
| --- | ---: |
| Coffee Noté | 100 |
| Cafe Royale | 100 |
| Cusco Coffee | 95 |
| Daily Grind | 90 |

## 控制原理

- 每次按 F10 时搜索一次咖啡机。预热或冲煮期间重复按键不会重置进度。
- 从游戏读取加热、泄压和两个旋钮互相影响的系数。每帧用实际温压变化估算额外的热量和压力，再用 PID 修正。旋钮到头时限制积分累积。
- 温压误差分别控制在 0.06 °C、0.009 bar 以内，连续稳定至少 0.25 秒后开冲。开冲时保留预热阶段学到的修正量。
- 按帧间隔自动调整增益。两个控制器都先算目标变化率，再换算成旋钮位置。比例增益取 `min(45, 0.88 / 帧间隔)`，积分增益为比例增益平方的 0.32 倍，微分增益为 0.045。这里用平滑后的帧间隔，单位为秒。遇到慢帧立即降低增益，帧率恢复后逐步回升。
- 在机器更新前拿到这一帧的时长时，选择最接近目标的停冲时刻。其余情况用近期帧长估计。遇到卡顿，时机分仍会受到帧边界影响。
- 游戏暂停时冻结控制。切到后台后，如果游戏时间还在走，助手继续稳住温压并按时结束已经开始的冲煮，等切回游戏才会开始新的一杯。
- 预热 25 秒仍达不到目标时放弃本杯。操作失败时看右上角提示。若把手没有响应且机器仍在冲煮，请手动抬起把手。

每杯的温压平均绝对误差、峰值、用时、咖啡粉和分项成绩写入 `MelonLoader/Latest.log`，搜索 `[ESPRESSO] Cup read` 即可定位。

## 离线对比

测试按此版本的温压公式、计分规则和满品质咖啡粉运行，用三组正弦波近似游戏内的低频随机扰动。两版使用相同初始条件、随机种子和帧间隔序列。游戏内实际成绩以杯子结算为准。

960 组测试覆盖 15、20、30、37、45、60、90、144 FPS，分别测试冷机、热机和固定帧率、帧率波动、间歇卡顿。1.1.1 完成 917 组，1.2.0 完成 960 组。下表只比较两版都完成的 917 组。

| 指标 | 1.1.1 | 1.2.0 |
| --- | ---: | ---: |
| 平均总分 | 99.72 | 99.95 |
| 15 FPS 平均总分 | 99.02 | 99.86 |
| 30 FPS 平均总分 | 99.73 | 99.96 |
| 60 FPS 平均总分 | 99.94 | 99.98 |
| 平均预热时间 | 7.81 秒 | 5.65 秒 |
| 平均温度绝对误差 | 0.1565 °C | 0.0006 °C |
| 平均压力绝对误差 | 0.03918 bar | 0.00007 bar |

在模拟器里改成咖啡机先更新、模组后更新时，1.2.0 也完成了 960 组，均分 99.94。另有 31 项操作和异常测试通过，覆盖暂停、切后台、连续按键、取杯、把手故障、低帧率及不同咖啡粉等情况。

## English

[Download DLL](https://github.com/absolutefield233-jpg/Iron_Nest_Heavy_Turret_Simulator_EspressoAssistant/releases/download/V1.2.0/EspressoAssistant.dll) · [Full package](https://github.com/absolutefield233-jpg/Iron_Nest_Heavy_Turret_Simulator_EspressoAssistant/releases/download/V1.2.0/EspressoAssistant-V1.2.0.zip)

Espresso Assistant is an unofficial MelonLoader mod for **IRON NEST: Heavy Turret Simulator** by **4Dfish**, released under the MIT license. Tested on Windows x64, Steam build 27455958, IL2CPP, MelonLoader 0.7.3 and .NET 6.

### Install and brew

1. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) if needed. Launch the game once to let it generate the required files, then close it.
2. Place `EspressoAssistant.dll` in the game's `Mods` folder. Replace the existing DLL when upgrading. If you downloaded the ZIP, extract just its `Mods` folder into the game directory.
3. Load an empty cup and a can of grounds. When the machine is ready, press **F10** once. The assistant operates the dials and handle, stops after one shot and shows the scores for six seconds. Pick up the cup whenever you like.

To uninstall, close the game and remove `Mods/EspressoAssistant.dll`. To roll back, replace it with the DLL from [V1.1.1](https://github.com/absolutefield233-jpg/Iron_Nest_Heavy_Turret_Simulator_EspressoAssistant/releases/tag/V1.1.1).

### What changed

The controller compensates for how the two dials affect each other, estimates disturbances from gauge readings and adjusts PID gains to frame time. It carries the correction learned during warm-up into brewing. Repeated presses of F10 leave the current shot in progress. The game scene is searched only when starting a run.

Pausing freezes control. If the simulation continues in the background, the assistant finishes an active shot and waits for focus before starting a new one. If the handle stops responding during a shot, lift it manually. Search `MelonLoader/Latest.log` for `[ESPRESSO] Cup read` to check results.

### Results and limits

Four consecutive in-game shots with Coffee Noté scored **99.95–100.00**, averaging **99.97**. Temperature and pressure each displayed 100.00 on all four shots. The game calculates the scores. Timing depends on frame boundaries and the final score also depends on the grounds. The panel shows the current can's score ceiling.

In an offline simulation with frame rates from 15 to 144 FPS, cold and warm starts, jitter and occasional stalls, V1.2.0 completed 960 of 960 runs. Across the 917 runs both versions completed, mean quality rose from 99.72 to 99.95 and mean warm-up time fell from 7.81 s to 5.65 s. The simulator approximates the game's low-frequency noise with three sine waves.

## 编译与复测 · Build and test

`src` 是模组源码，`tests` 是独立的离线模拟器。使用支持 .NET 6 的 SDK，在仓库根目录运行下列命令。将 `GameDir` 改为游戏安装目录。

Use an SDK that targets .NET 6. Run these commands from the repository root, replacing `GameDir` with your game directory. The offline tests compile the same controller against a simulated machine.

```powershell
dotnet build ./src/EspressoAssistant.csproj -c Release '-p:GameDir=X:\Steam\steamapps\common\Iron Nest Heavy Turret Simulator'
dotnet run --project ./tests -c Release -- edge
dotnet run --project ./tests -c Release -- scores.csv 20 1
dotnet run --project ./tests -c Release -- reverse.csv 20 1 machine-first
```

编译产物 · Build output `src/bin/Release/EspressoAssistant.dll`
