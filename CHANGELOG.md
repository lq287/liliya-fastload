# Changelog

## v1.8.0-turbo — 2026-12-25
- **极速过场重新启用**：`DirectLoadEnabled = true`（跳过 LoadingScreen 中转场景，直接 `LoadSceneAsync`），
  `WaitForSecondsRealtime` ≥0.25s → **0.01s**，淡入淡出 → **0.06s**。
- **CraftPrewarmer 重新启用**（v1.6 加的炼金/做饭界面隐身预热）。
- **新增：解锁全 CG**（`GalleryUnlocker.cs`）：`GalleryUnlockManager.IsUnlocked` / `HasAnyUnlocked` /
  `GalleryIconSelector.RefreshUnlock` 运行时补丁，适用于 ExtendedDemo 允许的怪物。
- 背景：用户确认 **原版游戏** 也会在「做饭后回 Atelier_Kitchen」时以同一地址崩溃
  （`UnityPlayer.dll+0x1088597`, `0xc0000005`），所以闪退是游戏自身 bug，不再为它限速。

## v1.7.0-safe — 2026-12-24
- 回退到 v1.0 的保守过场参数（0.08s / 0.22s），关闭 CraftPrewarmer（当时怀疑 v1.6 崩溃与加速有关）。
- 保留手柄走跑、提示翻译。

## v1.6.0 — 2026-12-23
- 过场等待 0.02s / 淡入淡出 0.10s（实测 1.41s）。
- 新增 CraftPrewarmer：炼金 / 做饭界面第一次打开 0.9s / 0.45s 的掉帧 → 预热后 8ms。
- （24 日闪退后回退）

## v1.5.0 — 2026-12-23
- 新增 PromptTranslator：手柄激活时把 UI 文字里的键盘按键提示自动换成手柄键，切回键盘自动还原。

## v1.4.0 — 2026-12-23
- 手柄适配：轻推左摇杆步行 / 重推跑步（0.65 / 0.35 滞回），移除手柄原「双击左右摇杆跑」的数字绑定。
- 键盘不变。

## v1.3.0-safe — 2026-12-23
- v1.2 崩溃后回退：保留「压缩过场固定等待」（0.08s / 0.22s），关掉直接加载与 cancel 逻辑。
- 修：重复触发的 `TryGotoLevelCore` 返回 false 时不再取消加速。
- 修：标题画面 8 秒白等。

## v1.2.0 — 2026-12-23
- 跳过 LoadingScreen 中间场景，直接 LoadSceneAsync（实测 0.81s）。
- 等待 0.01s / 淡入淡出 0.06s。
- （首次闪退后被回退；后证实原版也会崩溃）

## v1.1.0 — 2026-12-23
- 等待 0.02s / 淡入淡出 0.10s（实测平均 1.41s）。
- 新增等待 / 淡入淡出生效计数日志。

## v1.0.0 — 2026-12-22
- 初版：只在过场期间把 `WaitForSecondsRealtime` 的 ≥0.25s 等待改成 0.08s、`SafeFadeCanvasGroup` 淡入淡出改成 0.22s，
  加 25 秒看门狗与日志。原版平均 4.63s → 约 2.1s。
