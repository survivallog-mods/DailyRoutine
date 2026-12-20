# DailyRoutine 一键日常 实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在局内 HUD 左侧新增方案 A 双联胶囊按钮（`▶ 日常 | ⚙`）与 17 项可拖拽配置面板，点击一键后按序串行派发固定 17 项日常任务，支持按需从背包与未上锁家用柜子取料、缺条件跳过、精力保护与手动操作即时熔断。

**Architecture:** 五层单职责设计，全部运行态仅存会话内存。`RoutineCatalog` + `RoutineState` 为零游戏对象依赖的纯托管目录与状态模型（配独立托管单元测试）；`HomeContext` + `ItemSourcer` 负责灾后家内门禁、属性读取与按需取料；`ActionDispatch` 封装 4 类官方动作执行链；`RoutineRunner` 为帧级单步串行状态机与手动/精力熔断引擎；`RoutineUi` + `routineui.page.js` 复用 `CoreUI1` WebView 通道，仅挂载方案 A 双联胶囊、配置面板与轻提示 Toast，**零触碰官方左下 `.action-panel`（事件执行栏）**。

**Tech Stack:** BepInEx IL2CPP（`net6.0`）+ Il2CppInterop + HotUpdate interop + Vuplex.WebView（`CoreUI1` 协议 9 `data-interactive` + `3\x1ECoreUI1\x1E` 回传通道）+ 独立托管单元测试项目（`tests/RoutineStateTests`）。

**Spec:** `docs/superpowers/specs/2026-12-20-daily-routine-design.md`（方案 A 已确认，2026-12-20）。决策依据：`docs/adr/0001-hud-panel-and-button-instead-of-modcenter.md`、`docs/adr/0002-serial-state-machine-via-vanilla-dispatch.md`、`docs/adr/0003-on-demand-item-sourcing-from-bag-and-cabinets.md`。按钮与面板视觉参照原型 `design-proto/daily-routine-panel.html`（原型左栏模拟器不进游戏）。

## Global Constraints

- 引用路径：`E:\SteamLibrary\steamapps\common\Survival Log\BepInEx\{core,interop}\`（csproj HintPath 参照 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/SurvivalLog.PreDisasterLoot.csproj`）。默认不引用 `0Harmony`（仅在 Task 1 探针证实原版「精力不足」提示无法通过既有事件/状态捕获时再引入）。
- csproj：`net6.0`、`AssemblyName` 与 `RootNamespace` 均为 `SurvivalLog.DailyRoutine`、`Nullable=disable`、`DebugType=embedded`、`AppendTargetFrameworkToOutputPath=false`；引入 `../ModShared/WelcomeTip.cs`（按套件共享机制）并内嵌 `modcenter.json` 与 `routineui.page.js`；`<Version>` 由作者定义，开发期占位 `0.1.0`。
- 插件标识：`Guid = "com.local.survivallog.dailyroutine"`、`Name = "DailyRoutine"`、ModCenter 显示名「一键日常」；清单用 `mcSpec 3`（UTF-8 无 BOM，不写 `id` / `en` / `suite`）。
- 5 个正式 BepInEx cfg 键：`General:Enabled`（`bool`，默认 `true`）、`Routine:OrderCsv`（`string`，默认 17 项顺序）、`Routine:EnabledIdsCsv`（`string`，默认全 17 项）、`Routine:MinStamina`（`int`，默认 `20`，范围 `0~100`，步进 `5`）、`Routine:PaperPlaneMode`（`string`，默认 `"large"`，可选 `"large"` / `"small"`）。
- 红线：不改存档、不改游戏本体文件、不改 `ModCenter`；**严禁改造官方左下 `.action-panel`（事件执行栏）的 DOM、样式或文案**（只向官方派发事件/动作）；不强取上锁容器物品；背包满取料不往地面丢物品；检测到玩家手动操作立刻熔断停机且不抢控制权；仅灾后家内显示与运行，灾前序章与外出地图静默。
- 行数上限：每个业务 C# 模块 ≤500 行，工具模块 ≤300 行；单文件单职责。
- 构建与验证命令（禁止用管道吞退出码）：
  `"E:/Game/Mod/survivallog-mods/sdk/dotnet/dotnet.exe" build "E:/Game/Mod/survivallog-mods/DailyRoutine/SurvivalLog.DailyRoutine" -c Release > build.log 2>&1; echo $LASTEXITCODE`
- 游戏单实例红线：作者正在玩时不启动、不杀进程；验证日志/自证文件统一前缀 `[DailyRoutine.<模块>]`（强杀进程场景用自证文件 `BepInEx/DailyRoutine_Probe.txt`，不单靠 `LogOutput.log`）。
- 维护规范：每完成一个任务同步更新 `SurvivalLog.DailyRoutine/DESIGN.md`；收尾登记 `suite/tools/gamekb/moddeps.json`；仅在作者明确要求时按 `<type>：<描述>` 格式提交（显式 `git add <明确文件清单>`，禁止 `git add -A`）。

## Review Focus

Spec 隐含、但最容易在实机踩坑的 5 类问题，已各自绑定到对应任务的验证步骤：

1. **官方左下 `.action-panel`（事件执行栏）零入侵** → Task 6 Step 4 断言 `routineui.page.js` 不含 `.action-panel` 任何查询或改写，动作执行栏完全由官方事件驱动。
2. **12-19 实机表 ID 偏差（引体向上 / 云梯 / 大纸飞机 / 抽纸 / 上厕所 / 玩纸飞机）** → Task 1 Step 4 表探针生成 `DailyRoutine_Probe.txt` 实证核对 + Task 4 运行期按核定 ID 动态查找。
3. **「抽纸 → 制作大纸飞机 → 玩纸飞机」同轮结算时序竞态** → Task 5 Step 3 加入 `0.3s` 结算缓冲等待物品落包 + Task 7 Step 3 端到端实机验证。
4. **手动操作熔断时绝不误断玩家新发起的动作** → Task 5 Step 2 规定 `StopManual()` 仅当 `GetCurrentParentListIdForGm(leadId) == ActiveParentListId` 时才调 `BreakCurrentParent`；玩家新点动作直接放手置 `Stopped`。
5. **背包满取料不丢地 & 上锁容器绝对隔离** → Task 3 Step 3 `ItemSourcer` 严格复用 `IsExcludedFromCostPool` 排除上锁/功能容器，且 `TryQuickMoveItem` 返回 `false` 时返回 `SourceFail.BagFull` 安全跳过。

---

### Task 1: 项目骨架与 12-19 实机表探针

**Files:**
- Create: `SurvivalLog.DailyRoutine/SurvivalLog.DailyRoutine.csproj`
- Create: `SurvivalLog.DailyRoutine/DailyRoutinePlugin.cs`
- Create: `SurvivalLog.DailyRoutine/modcenter.json`
- Create: `SurvivalLog.DailyRoutine/TableProbe.cs`（开发期一次性探针，Task 7 删除）
- Create: `SurvivalLog.DailyRoutine/DESIGN.md`
- Create: `SurvivalLog.DailyRoutine/CHANGELOG.md`

**Interfaces:**
- Produces:
  - `public sealed class DailyRoutinePlugin : BasePlugin`：常量 `Guid = "com.local.survivallog.dailyroutine"`、`Name = "DailyRoutine"`、`Version = "0.1.0"`；`internal static ManualLogSource Log`；`internal static ConfigEntry<bool> CfgEnabled`、`CfgOrderCsv`、`CfgEnabledIdsCsv`、`CfgMinStamina`、`CfgPaperPlaneMode`
  - `internal sealed class RoutineTicker : MonoBehaviour`：`public void Update()`（本任务先挂 `TableProbe.Tick()`；Task 5、Task 6 分别接入 `RoutineRunner.FastPoll()`、`RoutineUi.FastPoll()`）
  - `internal static class TableProbe`：`void Tick()`（首次进入 `BattleLogicWorld` 且 `ConfigManager` 就绪后，一次性扫描并写盘 `BepInEx/DailyRoutine_Probe.txt`）

- [ ] **Step 1: 创建 `SurvivalLog.DailyRoutine.csproj`** — 参照 `PreDisasterLoot` 的 HintPath 与构建属性，移除无关资源，先只内嵌 `modcenter.json`（Task 6 再加 `routineui.page.js`），`<Version>` 占位 `0.1.0`。
- [ ] **Step 2: 创建 `modcenter.json`** — `mcSpec: 3`，UTF-8 无 BOM，不写 `id` / `en` / `suite`；`display` 写 `"一键日常"`，`summary` 一句话概述固定 17 项日常自动化与精力/手动保护，`usage` 引导到局内左侧双联胶囊按钮（`▶ 日常 | ⚙`），`groups: []`（总开关由 ModCenter 自动从 `General:Enabled` 读取）。
- [ ] **Step 3: 创建 `DailyRoutinePlugin.cs`、`TableProbe.cs`、`DESIGN.md`、`CHANGELOG.md`** — `Load()` 绑定 5 个正式 cfg 键；`CfgEnabled == false` 时打一行日志直接返回；为 `true` 时注册 `RoutineTicker`。`TableProbe` 一次性导出以下 5 项到 `BepInEx/DailyRoutine_Probe.txt`：
  1. 含 `引体` / `云梯` / `单杠` / `横杠` / `BarPullup` / `BarTraverse` 的 `Config_FurnitureFunc` 与 `Config_Furniture` 行；
  2. 含 `纸飞机` 的 `Config_ProductionList` 与 `Config_Item` 行（核实大纸飞机 ID、消耗纸片数、制作台/直折入口）；
  3. `Config_FurnitureFunc` 中 `204`（抽纸）、`212`（上厕所）、`226`（玩纸飞机）当前完整字段（产出、是否耗纸、`DailyMax`、`ConditionSetId`）；
  4. 猫与狗在 `PetManager` 上 `PetInteractKind.Pet=1` / `Play=2` 是否共用上限判断方法；
  5. 低精力拒绝触发的提示/通知线索（检查 `ActionManager.IsActionExecutable` 返回文本与相关枚举）。
- [ ] **Step 4: 构建并实机采集探针** — 执行 Global Constraints 构建命令（Expected: `$LASTEXITCODE == 0`）；征得作者同意且游戏未运行时部署 dll 并启动一次，确认生成 `BepInEx/DailyRoutine_Probe.txt`。把核实的精确 ID 补回 `docs/superpowers/specs/2026-12-20-daily-routine-design.md` §3.1/§8 与 `DESIGN.md`。

---

### Task 2: 固定 17 项目录与纯托管状态机数据层（TDD）

**Files:**
- Create: `SurvivalLog.DailyRoutine/RoutineCatalog.cs`
- Create: `SurvivalLog.DailyRoutine/RoutineState.cs`
- Create: `tests/RoutineStateTests/RoutineStateTests.csproj`
- Create: `tests/RoutineStateTests/Program.cs`
- Modify: `SurvivalLog.DailyRoutine/DESIGN.md`

**Interfaces:**
- Produces（零 Il2Cpp / Unity / BepInEx 依赖，供托管单测直接编译链接）:
  - `public enum TaskKind { FurnitureFunc, PlayPaperPlane, PetInteract, CraftPaperPlane }`
  - `public sealed class TaskDef`：`string Id; string Name; TaskKind Kind; string Tag; string TagClass; int[] FuncIds; int[] ExcludeFuncIds; bool NeedPower; int PetKind;`
  - `public static class RoutineCatalog`：
    - `IReadOnlyList<TaskDef> All`（固定 17 项，默认顺序 `draw_tissue → craft_paper_plane → play_paper_plane → use_toilet → wash_hands → water_plant → listen_music → play_game → massage → air_blow → drone_patrol → pet_pet → pet_play → yoga → push_up → pull_up → monkey_bar`）
    - `string DefaultOrderCsv`、`string DefaultEnabledCsv`
    - `TaskDef Find(string id)`
    - `List<string> NormalizeOrder(string csv)`（去重、剔除未知 ID、缺失项按默认顺序补尾）
    - `HashSet<string> NormalizeEnabled(string csv)`（剔除未知 ID；若传入 `null` 退回全选，若为空串 `""` 表示全不选）
  - `public enum RoutinePhase { Idle, Preparing, RunningStep, FinishingStep, Completed, Stopped }`
  - `public enum StepStatus { Pending, Running, Done, Skipped, Aborted }`
  - `public sealed class StepRecord`：`StepStatus Status; string Reason = "";`
  - `public sealed class RoutineRunState`：
    - `RoutinePhase Phase; List<string> PlanIds; int Cursor; long ActiveParentListId; float StepStartedAt; string StopReason; Dictionary<string, StepRecord> Results;`
    - `void BeginRun(IEnumerable<string> orderedIds, ISet<string> enabledIds)`（永远清空旧 `Results` 从头开始）
    - `void MarkStep(string id, StepStatus status, string reason = "")`
    - `void CountSummary(out int done, out int skipped, out int aborted)`
    - `string SnapshotJson(string orderCsv, string enabledCsv, int minStamina, string planeMode, int stamina, bool inHome)`（手写 JSON 拼接，转义 `"`、`\` 和 `< 0x20` 控制字符）

- [ ] **Step 1: 写失败的托管单元测试** — 在 `tests/RoutineStateTests/Program.cs` 中直接断言：
  - `Assert(RoutineCatalog.All.Count == 17)` 且 ID 唯一、前 3 项为 `draw_tissue` / `craft_paper_plane` / `play_paper_plane`；
  - `NormalizeOrder("yoga,unknown,yoga,draw_tissue")` 返回 17 项、首项 `yoga`、次项 `draw_tissue`、无 `unknown`、无重复；
  - `NormalizeEnabled("")` 返回空集，`NormalizeEnabled("draw_tissue,bad")` 只剩 `draw_tissue`；
  - `BeginRun` 后再次调用 `BeginRun` 会清空上一轮 `Results` 并重置 `Cursor = -1`、`StopReason = ""`；
  - `SnapshotJson` 输出包含引号/反斜杠的 `StopReason` 时仍可被 `System.Text.Json.JsonDocument.Parse` 合法解析。
- [ ] **Step 2: 跑测确认红灯** — Run: `"E:/Game/Mod/survivallog-mods/sdk/dotnet/dotnet.exe" run --project "E:/Game/Mod/survivallog-mods/DailyRoutine/tests/RoutineStateTests"`；Expected: 编译失败（类型未定义）。
- [ ] **Step 3: 实现 `RoutineCatalog.cs` 与 `RoutineState.cs`** — 严格保持零外部依赖；`RoutineStateTests.csproj` 通过 `<Compile Include="../../SurvivalLog.DailyRoutine/RoutineCatalog.cs" />` 与 `RoutineState.cs` 直接引用源码。
- [ ] **Step 4: 跑测确认绿灯并验证插件构建** — Run: `dotnet run --project tests/RoutineStateTests`（Expected: 全部断言 PASS、exit 0）；同时构建主工程（Expected: `$LASTEXITCODE == 0`）。同步 `DESIGN.md` 数据模型节。

---

### Task 3: 灾后家内门禁与按需取料器

**Files:**
- Create: `SurvivalLog.DailyRoutine/HomeContext.cs`
- Create: `SurvivalLog.DailyRoutine/ItemSourcer.cs`
- Modify: `SurvivalLog.DailyRoutine/DESIGN.md`

**Interfaces:**
- Produces:
  - `internal static class HomeContext`：
    - `bool IsPostDisasterHome(out BattleLogicWorld world, out LeadingRole role)`（确认 `BattleLogicWorld.IsInstanceCreated`、非灾前序章、`AgentManager.IsHomeMap(currentMapId)` 为真且 `GetLeadingRole() != null`）
    - `float GetStamina(LeadingRole role)`（读取 `AttributeComponent.GetTotalValue_Float(AttrName.Stamina)`，读不到返回 `-1f`）
    - `bool IsPowerOff(BattleLogicWorld world)`（转调 `world._PowerManager?.IsPowerOff() == true`）
    - `IntPtr CurrentWorldPointer()`（供状态机检测读档/世界重建）
  - `internal enum SourceFail { None, Missing, BagFull }`
  - `internal static class ItemSourcer`：
    - `bool EnsureItemsInBag(BattleLogicWorld world, long leadId, int[] preferredConfigIds, int count, out int matchedConfigId, out int haveTotal, out SourceFail fail)`

- [ ] **Step 1: 实现 `HomeContext.cs`** — 参照 `PreDisasterLoot/LootContext.cs` 的单例空值防护，明确排除灾前序章与外出探索地图；`IsPowerOff` 与 `GetStamina` 异常兜底不抛穿帧循环。
- [ ] **Step 2: 实现 `ItemSourcer.cs`** — 按 `ADR-0003` 实现两阶段查找：
  1. 先扫 `leadId` 背包统计匹配 `preferredConfigIds`（按偏好顺序优先）的可用实例（跳过 `Locked`）；
  2. 数量已够 `count` 时直接返回 `true`（零搬运）；
  3. 不足时遍历 `AgentManager.GetFurnituresWithBag(am.GetHomeMapId(), true, true, false)`，严格排除已上锁容器与 `ItemManager.IsExcludedFromCostPool` 排除的容器，统计 `haveTotal`；
  4. `haveTotal < count` → 返回 `false`、`fail = SourceFail.Missing`；
  5. 否则仅对差额件数调用 `ItemManager.TryQuickMoveItem(itemId, fromOwnerId, leadId, true)`；任意一件搬运失败（背包满）立即停止并返回 `false`、`fail = SourceFail.BagFull`（绝不往地面丢物品）。
- [ ] **Step 3: 构建与实机点检** — 构建退出码 0；实机验证 3 种边界：背包有纸片不触发搬运、背包空而未锁柜子有 2 纸片精准取出 2 张、上锁柜子与背包满时分别返回 `Missing` / `BagFull` 且不丢地（Review Focus 5）。同步 `DESIGN.md`。

---

### Task 4: 四类日常动作适配器与官方派发封装

**Files:**
- Create: `SurvivalLog.DailyRoutine/ActionDispatch.cs`
- Modify: `SurvivalLog.DailyRoutine/DESIGN.md`

**Interfaces:**
- Consumes: `TaskDef` / `RoutineCatalog`（Task 2）、`HomeContext` / `ItemSourcer`（Task 3）、Task 1 探针核定的精确 ID
- Produces:
  - `internal enum DispatchOutcome { Dispatched, Skipped, LowStamina, Busy }`
  - `internal struct DispatchResult { public DispatchOutcome Outcome; public long ParentListId; public long ToolTableFurnId; public string SkipReason; }`
  - `internal static class ActionDispatch`：
    - `DispatchResult TryDispatch(TaskDef def, string planeMode, BattleLogicWorld world, LeadingRole role)`

- [ ] **Step 1: 实现 `FurnitureFunc` 分支（13 项）** — 用 `AgentManager.GetAllFurnitures()` 找包含目标 `FuncIds`（且排除 `ExcludeFuncIds`，如浇花排除种植 `1615`、玩游戏排除电视 `219`、俯卧撑仅认家具 `1719`）的已安装实例，同楼层优先；用 `SmartRecommendManager.GetScanAvailableFuncs(furn)` 核对可用性、冷却、每日上限与通电状态（映射到标准中文原因：`缺家具` / `未通电` / `冷却中` / `今日已达上限` / `条件不满足`）；命中后经 `ResolveFurnitureActionPos` + `ActionManager.AddParentList(..., ActionSourceType.AIDriven)` + `AddAgentAction(...)` 派发，返回 `ParentListId`。
- [ ] **Step 2: 实现 `PlayPaperPlane` 分支（1 项）** — 依据 `planeMode` 构造偏好数组（`"large"` 优先大纸飞机再小纸飞机，反之亦然），调 `ItemSourcer.EnsureItemsInBag(..., 1, ...)`；缺少返回 `Skipped("缺纸飞机")`，背包满返回 `Skipped("背包已满")`; 备齐后复用窗户 `FuncId=226` 派发。
- [ ] **Step 3: 实现 `PetInteract` 分支（2 项）** — 查 `PetManager.HasPet()`（无则返回 `Skipped("没养宠物")`）、`GetPetComponent()`、`IsPetBusyForApproach()`（忙/外出返回 `Skipped("宠物忙碌")`）、`IsOwnerMoraleDailyCapped()` 及 Task 1 核定的猫/狗单项上限（满则返回 `Skipped("今日已达上限")`）；复用 `SmartRecommendManager.TryExecutePetInteractChip` 同款官方派发逻辑并返回 `ParentListId`。
- [ ] **Step 4: 实现 `CraftPaperPlane` 分支（1 项）** — 根据 `planeMode` 确定消耗纸片数（`"large"` → `2`，`"small"` → `1`），调 `ItemSourcer.EnsureItemsInBag(world, leadId, new[]{ 20001 }, need, ...)`；缺少返回 `Skipped($"缺纸片({have}/{need})")`，背包满返回 `Skipped("背包已满")`；备齐后按 Task 1 探针核实的大/小纸飞机官方制作入口触发 1 次（工作台忙碌则返回 `Skipped("工作台忙碌")`）。
- [ ] **Step 5: 构建与逐类实机点检** — 构建退出码 0；实机每类抽测 1 项，确认派发后官方左下 `.action-panel` 自行出现原版图标与动作名称、角色正常走过去完成且计入每日次数。同步 `DESIGN.md`。

---

### Task 5: 单步串行状态机与手动/精力熔断引擎

**Files:**
- Create: `SurvivalLog.DailyRoutine/RoutineRunner.cs`
- Modify: `SurvivalLog.DailyRoutine/DailyRoutinePlugin.cs`（`RoutineTicker.Update` 接入 `RoutineRunner.FastPoll()`）
- Modify: `SurvivalLog.DailyRoutine/DESIGN.md`

**Interfaces:**
- Consumes: `RoutineCatalog`、`RoutineRunState`（Task 2）、`HomeContext`（Task 3）、`ActionDispatch`（Task 4）
- Produces:
  - `internal static class RoutineRunner`：
    - `RoutineRunState State { get; }`
    - `int Version { get; }`（每次状态变更自增，供 `RoutineUi` 按需推快照）
    - `bool Start()`（仅灾后家内、已勾选 ≥1 项、当前精力 ≥ `MinStamina` 时启动；永远按当前 cfg 从头重建 `PlanIds`）
    - `void StopManual(string reason = "已手动停止")`（仅当 `GetCurrentParentListIdForGm(leadId) == ActiveParentListId` 时才调用 `BreakCurrentParent`）
    - `void FastPoll()`（每帧执行）
    - `void OnWorldReset()`（读档/世界重建/切图即清状态并停止）
    - `void SubscribeInterruptEvents()`（订阅 `EnumNotify_Action.InputPosition=6014` / `BreakCurAction=6002` / `ClearActionList=6005` 以及 Task 1 核定的精力不足提示信号）

- [ ] **Step 1: 实现 `Start()` 与 `StopManual()`** — `Start()` 检查门禁后调 `State.BeginRun(...)`，进入 `Preparing`；`StopManual()` 严格核对 `ActiveParentListId`（Review Focus 4），绝不误断玩家自己发起的新动作。
- [ ] **Step 2: 实现帧级中断与精力保护** — 每帧检查：`CurrentWorldPointer()` 变化 / 离开灾后家内 → `OnWorldReset()`；运行中若 `HasManualActionInQueue(leadId)` 为真，或 `GetCurrentParentListIdForGm(leadId)` 不为 `0` 且不等于 `ActiveParentListId` → 立刻置 `Stopped("检测到玩家手动操作")`；实时读取 `GetStamina(role) < MinStamina` → 立刻置 `Stopped($"精力低于阈值（{(int)s} < {min}）")`；原版精力不足信号触发 → `Stopped("原版提示精力不足")`。
- [ ] **Step 3: 实现串行推进与 0.3s 结算缓冲** — `Preparing` 调 `ActionDispatch.TryDispatch`：若 `Skipped` 立即记录原因并推进下一项；若 `Dispatched` 记录 `ActiveParentListId` 与 `StepStartedAt` 进入 `RunningStep`；`RunningStep` 帧级检测任务完成（`ActiveParentListId` 从队列消失或制作台回空闲，并设超时看门狗防卡死）；完成后进入 `FinishingStep`，等待 `0.3s` 让物品掉落与计数落稳（Review Focus 3），再回 `Preparing`；全部走完置 `Completed` 并记录汇总。
- [ ] **Step 4: 构建与实机点检** — 构建退出码 0；实机验证 4 个场景：①「抽纸 → 折大纸飞机 → 玩纸飞机」无缝串联；② 精力低于阈值立刻停；③ 执行途中点地移动/点别的家具立刻停且不抢控制权；④ 再点一键从头执行，已达上限项自动跳过。同步 `DESIGN.md`。

---

### Task 6: 局内方案 A 双联胶囊按钮与可拖拽配置面板

**Files:**
- Create: `SurvivalLog.DailyRoutine/RoutineUi.cs`
- Create: `SurvivalLog.DailyRoutine/routineui.page.js`
- Modify: `SurvivalLog.DailyRoutine/SurvivalLog.DailyRoutine.csproj`（新增 `<EmbeddedResource Include="routineui.page.js" />`）
- Modify: `SurvivalLog.DailyRoutine/DailyRoutinePlugin.cs`（接入 `RoutineUi.Install()` 与 `FastPoll()`）
- Modify: `SurvivalLog.DailyRoutine/DESIGN.md`

**Interfaces:**
- Consumes: `RoutineRunner.State / Version / Start / StopManual`（Task 5）、`DailyRoutinePlugin` 5 个 cfg 键
- Produces:
  - `internal static class RoutineUi`：`void Install()`、`void FastPoll()`（监听 `CoreUI1` WebView 就绪与 `3\x1ECoreUI1\x1EDAILY_ROUTINE\x1E` 消息；处理命令：`start` / `stop` / `setOrder` / `setEnabled` / `setMinStamina` / `setPlaneMode` / `resetOrder`；仅在 `Version` 变化或灾后家内显隐变化时推送快照）

- [ ] **Step 1: 实现 `routineui.page.js`（严格遵循方案 A 与零入侵红线）** — 视觉与交互照搬 `design-proto/daily-routine-panel.html` 右侧 HUD 部分（**不含**原型左栏模拟器）：
  - 在 `.vertical-tools` 列首挂载方案 A 双联胶囊（`▶ 日常 | ⚙`，运行中左半变 `■ X/N` 红色停机钮，带 `data-interactive`）；
  - 挂载 `left: 92px; bottom: 90px; width: 364px` 暗色磨砂配置面板（带 `data-interactive`），含顶栏、精力下限滑条（`0~100` 步进 `5`）、大/小纸飞机分段开关、全选/全不选/默认顺序、17 项列表（复选框 + HTML5 DnD 上下半区琥珀插入线 + `↑`/`↓` 单点微调）、底栏 CTA；
  - 挂载顶部轻提示 Toast（完成/跳过/停止反馈）；
  - **硬禁区**：脚本内严禁出现 `.action-panel` 选择器或改写官方事件执行栏任何内容（Review Focus 1）；全内联 SVG 零 emoji；保留 `focus-visible` 与 `prefers-reduced-motion`。
- [ ] **Step 2: 实现 `RoutineUi.cs` 注入与双向消息桥** — 参照 `PreDisasterLoot/Injector.cs` 实现幂等脚本注入、消息分发与 cfg 写回持久化；离开灾后家内或 `CfgEnabled == false` 时发送隐藏信号并撤回面板。
- [ ] **Step 3: 接入 `csproj` 与 `DailyRoutinePlugin.cs`** — 内嵌 `routineui.page.js` 资源，在 `RoutineTicker.Update` 调用 `RoutineUi.FastPoll()`。
- [ ] **Step 4: 静态校验 + 构建 + 实机验证** —
  1. Run: `node --check "E:/Game/Mod/survivallog-mods/DailyRoutine/SurvivalLog.DailyRoutine/routineui.page.js"`（Expected: exit 0）；
  2. Run: 确认 `routineui.page.js` 搜索 `.action-panel` 命中数为 `0`（Expected: 0 matches，Review Focus 1）；
  3. 构建退出码 0；
  4. 实机验证：点击双联胶囊不穿模到地面；点齿轮开关面板；拖拽与 `↑`/`↓` 调整顺序、切换大/小纸飞机、改精力阈值后重开游戏 cfg 仍保留；灾前隐藏；官方左下事件执行栏样式与文案完全保持原版。同步 `DESIGN.md`。

---

### Task 7: 清理探针、全链路实机验收与元数据收口

**Files:**
- Delete: `SurvivalLog.DailyRoutine/TableProbe.cs`
- Modify: `SurvivalLog.DailyRoutine/DailyRoutinePlugin.cs`（移除 `TableProbe.Tick()` 调用）
- Modify: `SurvivalLog.DailyRoutine/DESIGN.md`（同步最终模块表与实证 ID）
- Modify: `SurvivalLog.DailyRoutine/CHANGELOG.md`
- Modify: `E:\Game\Mod\survivallog-mods\suite\tools\gamekb\moddeps.json`（登记 `DailyRoutine` 依赖的游戏类型与方法）

- [ ] **Step 1: 移除 `TableProbe.cs` 及其引用** — 确保正式产物无探针文件与多余写盘逻辑。
- [ ] **Step 2: 最终构建与单测验证** —
  - `"E:/Game/Mod/survivallog-mods/sdk/dotnet/dotnet.exe" run --project "E:/Game/Mod/survivallog-mods/DailyRoutine/tests/RoutineStateTests"`（Expected: ALL PASS, exit 0）
  - `"E:/Game/Mod/survivallog-mods/sdk/dotnet/dotnet.exe" build "E:/Game/Mod/survivallog-mods/DailyRoutine/SurvivalLog.DailyRoutine" -c Release > build.log 2>&1; echo $LASTEXITCODE`（Expected: `0`，0 error）
- [ ] **Step 3: 全链路实机验收** — 部署 Release dll 至游戏 `BepInEx/plugins/`，逐项核验：
  - `ModCenter` 日志命中 `SurvivalLog.DailyRoutine.modcenter.json` 且 `mcSpec 3` 生效无告警；
  - 方案 A 双联胶囊「抽纸 → 折大纸飞机 → 玩纸飞机」顺跑全绿；
  - 停电/缺家具/没养宠物/冷却/上限/背包满跳过准确；
  - 精力阈值停机与玩家点地瞬间停机生效；
  - 再次点击一键从头扫描并跳过已上限项；
  - 确认官方左下事件执行栏完全原版、零 mod 篡改痕迹。
- [ ] **Step 4: 登记 `moddeps.json` 并补全 `DESIGN.md` / `CHANGELOG.md`** — 仅在作者确认后执行 git 提交（格式 `feat：新增一键日常 mod（DailyRoutine）`）。
