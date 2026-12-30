# 技术说明（v1.8.0-turbo）

补丁是单个程序集 `LiliyaFastLoad.dll`（命名空间 `LiliyaFastLoad`），由 Unity 的
`RuntimeInitializeOnLoads.json` 在 `BeforeSceneLoad` 阶段调用 `FastLoad.Init()` 启动，
再用游戏自带的 `Managed\0Harmony.dll`（2.4.2.0）挂钩。不需要 BepInEx。

## 启动 / 安装
- `ScriptingAssemblies.json` 的 `names` 末尾追加 `LiliyaFastLoad.dll`
- `RuntimeInitializeOnLoads.json` 的 `root` 末尾追加
  `{assemblyName:"LiliyaFastLoad", nameSpace:"LiliyaFastLoad", className:"FastLoad", methodName:"Init", loadTypes:1, isUnityClass:false}`
- `FastLoad.Init()` 创建 `DontDestroyOnLoad` 的 `Watchdog` 对象，依次 `InstallPatches()`、
  `GamepadTuning.Install()`、`PromptTranslator.Install()`、`GalleryUnlocker.Install()`
- 若 `<游戏目录>\Optimization\disable.txt` 存在 → 直接 return，什么都不装

## FastLoad.cs — 过场加速
| 钩子 | 行为 |
|---|---|
| `LevelManager.TryGotoLevelCore` prefix | `Active=true`（记录开始时间、计数清零）；postfix 返回 false 时**只记日志不取消**（同扇门可能触发两次） |
| `MMSceneLoadingManager.LoadScene(string)` / `(string,string)` prefix → `MaybeDirectLoad` | 仍走原版守卫 `DemoRelease.AllowsScene(scene)` 与 `AutoSceneFader.HasPendingAsyncSceneLoad`；通过后 `Activate` 并启动 `DirectLoadRoutine`，返回 false 跳过原方法（原方法会加载 LoadingScreen 场景） |
| `DirectLoadRoutine` | `Resources.UnloadUnusedAssets()` → `SceneManager.LoadSceneAsync(scene, Single)` → `allowSceneActivation=false` → `PlayerL2DResidencyHost.Ensure()?.BeginPrewarmForNextGameplayScene(scene)` → `AutoSceneFader.WatchSceneLoad(op, 90f)` → 等 `op.progress >= 0.9` → `allowSceneActivation=true` → `yield return op` |
| `WaitForSecondsRealtime(float time)` 构造函数 prefix | `Active` 且 `time >= 0.25` 时把 `time` 改为 **0.01**（ref 参数改写） |
| `AutoSceneFader.SafeFadeCanvasGroup` prefix | `Active` 且 `duration > 0.06` 时改为 **0.06** |
| `LevelManager.Start` postfix | 场景为 `StartMenu` 且 `HasCompletedInitialLoad==false` → 通过反射把 `<HasCompletedInitialLoad>k__BackingField` 置 true（修 8 秒 soft-timeout） |
| `AutoSceneFader.OnSceneLoaded` / `ScenePresentationReadiness.Begin/Revealed/Poll` | 仅日志 |
| `AutoSceneFader.TryLoadSceneWithFade` prefix | `Activate`（读档路径） |

`Active` 的结束：`Watchdog.Update()` 每帧看 `AutoSceneFader.IsFading || Opacity>0.01 || HasPendingAsyncSceneLoad`；
一旦 `SawBusy` 过且现在空闲、当前场景不是 `LoadingScreen*` → `Active=false`、写 `done #N ... after X.XXs`、
调用 `CraftPrewarmer.OnTransitionDone(scene)`。另有 **25 秒超时**自动停用。

实测（8 次自动过门，4 个场景 × 2 轮）：
- 原版：4.55～4.77 s，平均 **4.63 s**
- v1.8（= v1.2 参数）：**0.62～1.24 s，平均 0.81 s**
- v1.1（0.02/0.10，仍走 LoadingScreen）：平均 1.41 s
- v1.3/v1.7（0.08/0.22，仍走 LoadingScreen）：约 2.1 s

## GamepadTuning.cs — 摇杆走 / 跑
- `ACT2DInputSystemManager.Initialization` postfix：对 `InputActions.Player.Run` 的 bindings 从后往前，
  把 `path` 含 `leftStick` 的（`<Gamepad>/leftStick/left|right`，原继承 action 级 `MultiTapThenHold`）用
  `InputActionSetupExtensions.ChangeBinding(i).Erase()` 删掉（4→2，仅剩键盘双击方向键）。
- `CharacterRun.HandleInput` postfix：仅 `Character.CharacterTypes.Player`。
  `ACT2DKeybindRuntime.ActiveDevice == Gamepad` 时取 `|PrimaryMovement.x|`（已含 InputSystem 死区）：
  - 未处于跑：`>= 0.65` → 把 `RunButton.State` 设 ButtonPressed（下一帧原版 HandleInput 调 RunStart）
  - 已处于跑：`<= 0.35` → `RunStop()` 并把 RunButton 设 ButtonUp
  - 中间保持（滞回）；设备切回键盘时清状态
- 运行值（实测）：WalkSpeed 3.1，RunSpeed 5.8，InstantAcceleration=false，AutoRun=false，InputThreshold 0.1
- 自动测试（虚拟 Gamepad + `QueueStateEvent`）：0.30→Walking，0.90→Running，0.50 保持 Running，0.20→Idle，0→Idle

## PromptTranslator.cs — 按键提示翻译
- 钩子：`TMP_Text.text` setter、`TMP_Text.SetText(string)`、`TMP_Text.SetText(string,float×8)`、
  `UnityEngine.UI.Text.text` setter 的 prefix（`ref string` 入参）。
- 当 `ACT2DKeybindRuntime.ActiveDevice == Gamepad` 时，用正则 `\[([^\[\]\r\n]{1,28})\]` 找方括号 token 翻译；
  原串/译串存 `Dictionary<instanceID, Entry>`；`Watchdog.Update` 里 `Tick()` 检测设备切换：
  切手柄 → `FindObjectsByType<TMP_Text>` 扫全场翻译；切键盘 → 还原原文。
- 令牌：Z→B（确认/交互，±16 字内有战斗词时 → X 轻击）；X→A（取消，有战斗词 → Y 蓄力）；
  S→RT；C→LB（含「触媒/火候/炼成/炼金/配方/烹调/料理」时 → Y 合成键）；Shift→RB；Space→A；
  Esc→Start；Enter→B；Tab→LT（合成场景不改）；F→R3；V→RS →；G→RS ←；M→Select；A→B（推）；
  `A/D`→`←/→`，`W/S`→`↑/↓`；`↑/↓` 等方向原样；未知 token 整个括号不翻。
- 标签来自 `ACT2DKeybindRuntime.GetDisplayLabel / GetUiSubmitActiveLabel / GetInteractActiveLabel /
  GetSpecialSkillActiveLabel` 及 `ACT2DInputActions.UI.Cancel` 的实际绑定（跟游戏内改键走）。
- 测试：19 组样例（见 CHANGELOG/开发记录）；实时 `TMP_Text`：`[Z] 测试 [Esc]` → 手柄 `[B] 测试 [Start]` →
  键盘还原 `[Z] 测试 [Esc]` → 手柄再变回。

## CraftPrewarmer.cs — 炼金 / 做饭界面隐身预热
- 现状：`AtelierPrismCraftUI` 在 `AfterSceneLoad` 时 `EnsureInstance()`（Awake 建 UI 133ms）。
- 首次真正 `Open(station)`：调用本身 37ms（炼金）/12ms（做饭），但**之后几帧**有一次性卡顿
  0.13+0.55+0.18≈0.9s（炼金）、0.06+0.27+0.12≈0.45s（做饭）；第二次打开就是 8ms 无卡顿。
- 对策：每局第一次过场 `done` 后 0.6s（`CraftPrewarmer.OnTransitionDone`）：
  暂存并清空 `AtelierPrismCraftUI.StationOpened / StationClosed` 事件 backing field（避免剧情/音效收到假事件）→
  `Open(AlchemyPot)` 后立即 `_rootGroup.DOKill(); _rootGroup.alpha = 0`（每帧按住 0，屏幕完全不可见）→ 等 1s →
  `Close()` → `Open(KitchenStove)` 同上 → `Close()` → 还原事件。`Done=true` 只做一次。
- 实测：预热后真实打开炼金 8ms、做饭 7ms，之后无 HITCH。代价是那一次约 2 秒的隐身预热（约 1.3s 掉帧）。

## GalleryUnlocker.cs — 解锁全 CG
- `GalleryUnlockManager.IsUnlocked(string)` postfix：原结果 false 且 `DemoContentPolicy.AllowsMonster(norm)`
  且非 `IsRemovedLegacyMonster` → true。
- `GalleryUnlockManager.HasAnyUnlocked()` postfix → true（标题 Gallery 按钮可点）。
- `GalleryIconSelector.RefreshUnlock()` postfix：若该怪物被 edition 允许 → 把 `<IsUnlocked>k__BackingField`
  = true、`Selectable.interactable=true`、`Icon.color=white`。
- ExtendedDemo 允许名单：VillageMonsters (15) + TreeMonsters (4)：
  Wolf, CatGirl, GoblinWarrior, GoblinShaman, GoblinCaptain, Slime, SlimeGirl, Jellyfish, SlimeBoss,
  Zombie(man), Zombie(Female), Warn, Manipulator, Cultist, Bunny, Alraune, Vine, Seed, Alraune_Nina（+ `_HA.._HD` 变体）。
- 不改存档文件（PortablePrefs 不写）。

## 关于崩溃（游戏自身 bug）
- 2026-12-23 v1.2 与 2026-12-24 v1.6 两次闪退、以及用户回退原版后的闪退，都是同一签名：
  `UnityPlayer.dll` `0xc0000005` @ offset `0x1088597`，最后一行日志都是
  `[PlayerAutoSave] Committed scene/quest change in Atelier_Kitchen`（Cook → 回厨房）。
- 因此 v1.8 重新开启全部加速。存档在崩溃前已自动保存。
