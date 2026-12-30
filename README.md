# LiliyaFastLoad

**非官方**《リンネのリビア》性能 / 手柄 / 画廊补丁。不用安装 BepInEx：直接利用游戏自带的 `0Harmony.dll`，
通过 Unity 的 `RuntimeInitializeOnLoads.json` 注册一个启动入口，运行时用 Harmony 挂钩。

> Unofficial fan-made patch for **リンネのリビア** (TailSoft). Not affiliated with the developer.
> This repository contains **no game files** — only the patch source, installer scripts and the compiled DLL.

## 功能

| 功能 | 说明 |
|---|---|
| ⚡ **切场景极速** | 跳过中转的 LoadingScreen 场景、直接 `LoadSceneAsync`；过场固定等待 1s/0.5s → **0.01s**，淡入淡出 1s/0.5s → **0.06s**。实测「按下过门 → 画面完全显示」原版 8 次平均 **4.63s** → **0.81s**（0.62～1.24s），约 **5.7×** |
| 🎮 **手柄摇杆走/跑** | 轻推左摇杆 = 步行，重推 = 跑步（推量 ≥0.65 起跑，≤0.35 退回走，中间滞回）。原「左右摇杆双击再按住 = 跑」的手柄数字绑定被移除；**键盘不变**（方向键走、双击方向键按住跑） |
| 💬 **手柄按键提示** | 用着手柄时，界面上 `[Z] [Esc] [Space] [C] [Shift] [S] [F] [Tab] [M]` 这类键盘提示会自动换成手柄键：`[B] [Start] [A] [LB] [RB] [RT] [R3] [LT] [Select]`，连 `[长按 Z]` `[↓+S]` `[Z/Esc]` 也认；切回键盘自动还原 |
| 🍳 **炼金 / 做饭界面预热** | 每局第一次进入可玩场景后，把两个界面隐身（alpha=0）打开一次再关掉 → 真正第一次打开 0.9s / 0.45s 的掉帧变成 ~8ms、无卡顿 |
| 🖼 **解锁全 CG** | `GalleryUnlockManager.IsUnlocked()` 对当前版本允许的怪物恒为 true；标题的 Gallery 按钮可点；Gallery 图标显示为已解锁 |
| 🖥 **标题画面 8 秒白等修复** | `StartMenu` 的 `HasCompletedInitialLoad` 永远 false 导致的 8 秒 soft-timeout |
| 🛟 **安全兜底** | 25 秒过场看门狗；`Optimization\disable.txt` 一键停用；备份原始 JSON 的卸载脚本 |

## 安装

### 方式 A：Release 压缩包（推荐）
1. 到 [Releases](../../releases) 下载 `liliya-fastload-v1.8.0.zip`，解压到任意位置
2. 关闭游戏
3. 双击 **`Install.cmd`**（找不到游戏目录时用命令行指定：）
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1 -GameDir "D:\RE liliya"
   ```
4. 启动游戏。日志见 `<游戏目录>\Optimization\fastload.log`

### 方式 B：手动安装
1. 把 `dist\LiliyaFastLoad.dll` 复制到 `<游戏目录>\リンネのリビア_Data\Managed\`
2. 编辑 `<游戏目录>\リンネのリビア_Data\ScriptingAssemblies.json`：在 `names` 数组末尾加 `"LiliyaFastLoad.dll"`
3. 编辑 `<游戏目录>\リンネのリビア_Data\RuntimeInitializeOnLoads.json`：在 `root` 数组末尾加
   ```json
   {"assemblyName":"LiliyaFastLoad","nameSpace":"LiliyaFastLoad","className":"FastLoad","methodName":"Init","loadTypes":1,"isUnityClass":false}
   ```
（安装脚本做的就是这三步，并把两个原版 JSON 备份到 `Optimization\backup\`。）

### 卸载 / 临时开关
| 操作 | 方法 |
|---|---|
| 完全卸载（恢复原版） | 双击 `Uninstall.cmd` — 拷回备份的两个 JSON，删掉 `Managed\LiliyaFastLoad.dll` |
| 临时禁用 | 双击 `Disable.cmd`（生成 `Optimization\disable.txt`，下次启动不加载补丁） |
| 恢复启用 | 双击 `Enable.cmd`（删掉 disable.txt） |
| 游戏更新后重装 | 重新运行 `Install.cmd` / `scripts\install.ps1` |

## 兼容性 / 前置
- 游戏：**リンネのリビア**（TailSoft），Unity **6000.4.3f1**，Mono（`UnityPlayer.dll` + `Managed\0Harmony.dll`）
- Windows 10/11 x64；PowerShell 5.1+（安装脚本）
- 不依赖 BepInEx / MelonLoader / 任何外部框架
- 只支持默认的数据目录名 `リンネのリビア_Data`

## 已知问题 / 注意
- **游戏自身 bug**：在「CraftMenu 做完饭 → 回 `Atelier_Kitchen`」时有概率原生闪退
  （`UnityPlayer.dll` `0xc0000005`，偏移 `0x1088597`）。**原版也会复现**（回退全部加速后仍然崩），与本补丁无关。
  存档不会丢（崩前自动存档）。
- 手柄按键提示翻译对 `[Z]` / `[X]` 的「战斗 or 确认/取消」二义性用上下文关键词判断，个别句子可能不准，欢迎 issue 指正。
- 解锁全 CG 只针对 ExtendedDemo 的 `DemoContentPolicy` 允许的怪物（Wolf、CatGirl、Goblin*、Slime*、Zombie*、Warn、
  Manipulator、Cultist、Bunny、Alraune、Vine、Seed、Alraune_Nina …）。名单外（如 SuccubusMale）不会被解锁。
- 预热代价：**每局一次**，第一次进入可玩场景后约 0.6 秒开始有一段 ~2 秒的预热（约 1.3 秒掉帧）。之后开界面就是秒开。
- 游戏更新后若 `Managed\0Harmony.dll` 不在 `ScriptingAssemblies.json` 里，本补丁需要重新适配。
- 解锁内容可能影响成就/收集体验，请自行取舍（可用 `disable.txt` 关掉全部功能或者手动卸载）。

## 仓库结构

```
src/            补丁源码（C#，Harmony 钩子）
  FastLoad.cs           过场加速 / 看门狗 / Watchdog
  GamepadTuning.cs      手柄摇杆走跑
  PromptTranslator.cs   手柄按键提示翻译
  CraftPrewarmer.cs     炼金/做饭界面隐身预热
  GalleryUnlocker.cs    画廊解锁
scripts/        安装 / 卸载 / 禁用 / 启用 / 构建 脚本（PowerShell）
dist/           编译好的 LiliyaFastLoad.dll（v1.8.0-turbo）
docs/           技术说明
* .cmd          双击入口（Install / Uninstall / Disable / Enable）
```

## 构建
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1 -GameDir "D:\RE liliya"
```
需要 Roslyn 的 `csc.exe`（Visual Studio Build Tools：`MSBuild\Current\Bin\Roslyn\csc.exe`，或设 `LILIYA_CSC` 指向它），
并引用游戏自己的 `Managed\*.dll`（`-nostdlib+`）。游戏文件不随仓库分发。

## 许可
补丁源码：MIT（见 `LICENSE`）。《リンネのリビア》及其全部资源版权归原作者所有，本仓库不包含也不分发任何游戏文件。
