# 一键日常 DailyRoutine — 设计文档

> 版本：2026-12-20 v1（初稿）
> 取证基线：
> - 代码与枚举：`gamekb/2026-12-19_27500070`（`dump.cs` / `stringliteral.json` / `webui/UI/CoreUI1/CoreUI1.html` / `SelectMenu.html`）
> - 表快照参考：`gamekb/2026-12-05_27111138/tables`（注：12-19 快照尚未重采 tables，抽纸/上厕所/大纸飞机/玩纸飞机/引体向上/云梯的最新版表 ID 以开工前实机探针为准，见 §8）
> 状态：方案 A 已由作者确认（2026-12-20）；下一步进入 `writing-plans`。
> 关联决策：
> - [ADR-0001](../../adr/0001-hud-panel-and-button-instead-of-modcenter.md)：局内新增 HUD 入口按钮与独立配置面板，而非塞进 ModCenter
> - [ADR-0002](../../adr/0002-serial-state-machine-via-vanilla-dispatch.md)：采用单步串行状态机并复用官方执行链
> - [ADR-0003](../../adr/0003-on-demand-item-sourcing-from-bag-and-cabinets.md)：需要物品的日常动作按需从背包与未上锁家用柜子取料
> 关联原型：`design-proto/daily-routine-panel.html`（零依赖单文件，双击即开；内置 6 个场景与按钮方案 A/B 实时切换对比）

---

## 1. 意图（为什么做）

每天在家里过日常时，玩家需要把引体向上、云梯、瑜伽、俯卧撑、玩游戏、听音乐、洗手、浇花、按摩、吹风、上厕所、抽纸、无人机升空、宠物抚摸/扔球、折纸飞机、玩纸飞机这一整套「每日各做一次」的琐碎操作逐个点击一遍，还要顺手去柜子找纸片、等上一步做完再点下一个，既重复又容易漏项。

本 mod 提供一个**局内「一键日常」按钮与可拖拽配置面板**：玩家勾选自己想跑的项目、排好执行顺序、设好精力保护下限和纸飞机偏好，点一下按钮，角色就会按顺序自动挨个完成；缺条件自动跳过，精力不够或玩家手动操作立刻停下。

---

## 2. 目标 / 非目标 / 反目标

**目标**

- 固定覆盖用户确认的 **17 项日常任务**，每项每日/每轮只执行 1 次。
- 局内提供独立入口按钮和可拖拽配置面板，支持逐项勾选开关、拖拽调整顺序（配 `↑`/`↓` 单点微调）、设置精力停止阈值、切换默认制作大/小纸飞机。
- 配置持久化到 BepInEx cfg，重开游戏与换档保留偏好。
- 默认顺序将 `抽纸 → 制作纸飞机 → 玩纸飞机` 连续排布，刚装好即可自然跑通「抽 2 纸 → 折大纸飞机 → 窗外扔纸飞机」链路。
- 制作纸飞机与玩纸飞机所需物品按需从**背包 → 未上锁家用柜子**查找，缺少或背包放不下自动跳过。
- 缺家具、未通电、缺物品、没养宠物、宠物外出/忙碌、冷却中、已达当日次数上限，均自动跳过并写明原因。
- 精力低于面板设定阈值，或收到原版精力不足提示时，自动停止整轮。
- 中途有任何手动操作（点地移动、点家具、取消当前动作、点击停止钮），立刻停止整轮，需再次点击「一键执行」触发。
- 再次点击「一键执行」默认按当前勾选从头扫描执行（不记“今天做过哪些”，有次数限制/冷却的动作无法再次执行时直接跳过）。

**非目标**

- 不扩展 17 项以外的动作（不包含吃饭、睡觉、洗澡、看书、烹饪、种植浇水、外出探索、无人机货运等）。
- 不自动购买缺失家具，不自动开/关电源或加燃料。
- 不支持「同一项一轮重复做多次」。
- 不改造 `ModCenter` 源码与协议（ADR-0001）。
- 不记录跨读档/跨点击的「今日已完成清单」。

**反目标**

- 不修改游戏存档结构、不修改游戏本体文件。
- 不强取已上锁容器中的物品，也不在背包满时把从柜子取出的物品丢在地面（ADR-0003）。
- 不跟玩家抢角色控制权——一旦检测到手动干预，立刻停机归零（ADR-0002）。
- 不在灾前序章或外出探索地图中显示按钮或运行状态机。
- 不以模拟点击 WebUI 菜单的方式触发动作（不弹无关窗口、不冻结世界）。

---

## 3. 固定 17 项日常清单与游戏机制取证

### 3.1 固定 17 项清单映射表（含推荐默认顺序）

> 默认顺序把 `抽纸 → 制作纸飞机 → 玩纸飞机` 连续放在第 1~3 位，确保新装玩家哪怕背包无纸也能直接跑通折纸与扔纸飞机链路。其余按室内分区与体力消耗平滑排列。

| 默认序 | 内部 ID | 显示名 | 类别 | 官方映射 / 目标入口 | 消耗与前置 | 12-19 实证状态 |
|---:|---|---|---|---|---|---|
| 1 | `draw_tissue` | 抽纸 | 家具功能 | 纸巾/纸巾盒 `FuncId=204`（`抽1张纸`） | 需家具；**当前版本产出 2 个纸片**（用户确认，12-05 表仍记旧文案） | 需核对产出 |
| 2 | `craft_paper_plane` | 制作纸飞机 | 手工制作 | **默认大纸飞机（耗 2 纸片）**，可切小纸飞机（耗 1 纸片，`Config_ProductionList=25`，产 `20220`） | 按需从背包/未锁柜子找纸片（`20001`）；缺纸或背包满跳过 | 大纸飞机 ID 待核 |
| 3 | `play_paper_plane` | 玩纸飞机 | 家具功能 | 窗户 `FuncId=226`（`玩纸飞机`） | 需窗户 + 1 个纸飞机（按需找背包/未锁柜子）；**当前版本每日 1 次上限**（用户确认） | 需核对上限与条件 |
| 4 | `use_toilet` | 上厕所 | 家具功能 | 马桶 `FuncId=212`（`上厕所`） | 需马桶；**当前版本不消耗纸片**（用户确认，12-05 表旧 `Cond=2018`/`Reward=9003`） | 需核对新条件 |
| 5 | `wash_hands` | 洗手 | 家具功能 | 水斗/洗手台/洗手池 `FuncId=203`（`洗手`） | 需家具；原版 `DailyMax=1`，`Cond=2012`（精力 ≥ 20） | 已对齐 |
| 6 | `water_plant` | 浇花 | 家具功能 | 观赏绿植/盆栽 `FuncId=202`（`浇水`，加心态；**明确排除种植作物 `FuncId=1615`**） | 需观赏植物；原版 `DailyMax=1`，`Cond=2012` | 已对齐 |
| 7 | `listen_music` | 听音乐 | 家具功能 | 收音机 `FuncId=205`（`听听音乐`） | 需收音机；原版 `DailyMax=1`，`Cond=2011` | 已对齐 |
| 8 | `play_game` | 玩游戏 | 家具功能 | 电脑/游戏机 `FuncId=211`（`玩一会游戏`，排除电视挂机型 `219`） | 需通电 + 家具；原版 `DailyMax=1`，`Cond=2017` | 已对齐 |
| 9 | `massage` | 按摩 | 家具功能 | 按摩椅 `FuncId=1718`（`按摩`） | 需通电 + 家具；原版 `DailyMax=1`，`Cond=2036` | 已对齐 |
| 10 | `air_blow` | 吹风 | 家具功能 | 空调 `FuncId=1720`（`吹风`） | 需通电 + 家具；原版 `DailyMax=1`，`Cond=2036` | 已对齐 |
| 11 | `drone_patrol` | 无人机升空 | 家具功能 | 无人机 `FuncId=241`（`升空巡视`） | 需通电 + 家具；原版 `DailyMax=1`，`Cond=2037` | 已对齐 |
| 12 | `pet_pet` | 宠物抚摸 | 宠物互动 | `PetInteractKind.Pet = 1`（`PetManager`） | 需已养宠物、在家、非忙碌、未达当日收益上限 | 枚举已实证 |
| 13 | `pet_play` | 宠物扔球 | 宠物互动 | `PetInteractKind.Play = 2`（`PetManager`） | 需已养宠物、在家、非忙碌、未达当日收益上限 | 枚举已实证 |
| 14 | `yoga` | 瑜伽 | 家具功能 | 瑜伽垫 / 床 `FuncId=35`（`瑜伽`） | 需家具；原版 `DailyMax=1` | 已对齐 |
| 15 | `push_up` | 俯卧撑 | 家具功能 | 桌子/茶几 `FuncId=1719`（`做俯卧撑`，**家具动作，不走 `selfaction_pushup`**） | 需家具；每轮执行 1 次 | 已对齐 |
| 16 | `pull_up` | 引体向上 | 家具功能 | 12-19 新增 `BarHangPhase.Pullup` / `Armature_BarPullup` | 需对应单杠家具；每日 1 次 | **FuncId 待核** |
| 17 | `monkey_bar` | 云梯 | 家具功能 | 12-19 新增 `Armature_BarTraverse` | 需对应云梯/横杠家具；每日 1 次 | **FuncId 待核** |

### 3.2 底层 API 取证（gamekb `2026-12-19_27500070`）

| 机制点 | 类 / 方法 / 枚举 | RVA / 位置 | 用途 |
|---|---|---|---|
| 动作入队与来源 | `ActionManager.AddParentList` / `AddAgentAction` / `ActionSourceType.AIDriven=1` / `ManualCreate=2` | `0x302E7F0` / `0x302DAF0` | 派发日常动作并区分人工与自动来源 |
| 手动打断检测 | `ActionManager.HasManualActionInQueue` / `GetCurrentParentListIdForGm` / `GetCurrentActionIdForGm` | `0x30343B0` / `0x3033280` / `0x3033160` | 帧级识别玩家是否插队或替换动作 |
| 停止当前动作 | `ActionManager.BreakCurrentParent` / `ClearAgentAction` | `0x302EDB0` / `0x302FF60` | 点击停止按钮时打断 mod 发起的当前动作 |
| 全局动作通知 | `EnumNotify_Action.InputPosition=6014` / `BreakCurAction=6002` / `ClearActionList=6005` | `dump.cs` | 监听玩家点地/取消操作 |
| 家具可用性扫描 | `SmartRecommendManager.GetScanAvailableFuncs(Furniture)` | `0x2C4E160` | 复用原版条件/冷却/每日上限过滤 |
| 家具站位解析 | `SmartRecommendManager.ResolveFurnitureActionPos` | `0x2C52430` | 自动解析交互点与朝向 |
| 宠物状态与互动 | `PetManager.HasPet` / `IsPetBusyForApproach` / `IsOwnerMoraleDailyCapped` / `SmartRecommendManager.TryExecutePetInteractChip` | `0x34FCF60` / `0x34FF370` / `0x34FF210` / `0x2C53AD0` | 宠物抚摸与扔球前置判定与执行 |
| 角色精力属性 | `AttrName.Stamina = 3` | `dump.cs` TypeDefIndex 587 | 阈值保护对比值 |
| 家庭可用物品池 | `ItemManager.GetAllAvailableItems` / `IsExcludedFromCostPool` / `TryQuickMoveItem` | `0x27A2700` / `0x27A86A0` | 背包 + 未上锁家用柜子按需查找与精准搬运 |
| 制作与纸飞机 | `EnumNotify_HandMade.HandMade_StartMake=24005` / `ToolTableManager` / `Ac_HandMade_Make` | `dump.cs` | 制作大/小纸飞机（一次 1 个） |
| ModCenter 能力 | `ModCenter/SurvivalLog.ModCenter/panel.js` & `MenuEntryInjector.cs` | 仓库实证 | 确认无通用排序控件且仅主菜单/ESC 可见 |
| 局内 HUD 锚点 | `CoreUI1.html` `.vertical-tools`（`left:14px; bottom:90px; z-index:101`）+ `data-interactive` 协议 9 | `webui/UI/CoreUI1/CoreUI1.html` | 按钮与左侧浮层面板挂载点 |

---

## 4. 方案取舍（Approaches 与核心决策）

| 决策维度 | 候选方案 | 最终选择 | 理由 |
|---|---|---|---|
| **配置与触发入口** | A. 改 `ModCenter` 加通用拖拽控件；B. 纯 cfg 手写序号；C. 新增局内 HUD 按钮 + 独立配置面板 | **C（ADR-0001）** | 不动 `ModCenter`、不跨仓发版；支持局内拖拽排序、随时一键触发与实时进度反馈 |
| **动作调度模型** | A. 一键把 17 项全压入 `ActionManager`；B. 模拟点击 WebUI；C. 单步串行状态机 + 官方执行链 | **C（ADR-0002）** | 精确做到逐步精力保护、「抽纸→做飞机→玩飞机」动态衔接、零残留手动熔断 |
| **物品查找策略** | A. 开始前搬空全部纸片/纸飞机到背包；B. 强制跨锁柜取物；C. 轮到该步时按需从背包与未锁柜子取刚好缺的数量 | **C（ADR-0003）** | 最小化背包扰动、尊重玩家上锁意图、缺料或背包满安全跳过不丢地 |
| **HUD 按钮形态** | A. `.vertical-tools` 列首双联胶囊（`▶ 日常 / ⚙`）；B. `.vertical-tools` 列首单一方钮（`日常`） | **A（双联胶囊，作者 2026-12-20 确认）** | A 可「点左半直接开跑/停止，点右半开关面板」，日常高频使用少点一次；B 宽度虽与原版 `.icon-sq` 齐平但每次触发需多点一步 |
| **去重口径** | A. mod 自己记录「今日已执行」；B. 不记，完全以游戏实时状态/次数上限/冷却为准 | **B（用户明确指定）** | 再次点击默认按当前勾选从头执行；有上限/冷却的动作自动跳过 |
| **纸飞机默认型号** | 小纸飞机（1 纸片） / 大纸飞机（2 纸片） | **默认大纸飞机（面板可切小纸飞机）** | 与抽纸一次给 2 个纸片天然配对 |

---

## 5. 核心设计（How）

### 5.1 配置与运行时数据模型

**持久化配置（BepInEx cfg，`SurvivalLog.DailyRoutine.cfg`）**

| 节:键 | 类型 | 默认值 | 说明 |
|---|---|---|---|
| `General:Enabled` | `bool` | `true` | ModCenter 总开关；关闭后隐藏 HUD 按钮并停用状态机 |
| `Routine:OrderCsv` | `string` | 见 §3.1 默认 17 项顺序 | 逗号分隔的内部 ID 顺序；读档时自动补齐新增缺失项、剔除未知项 |
| `Routine:EnabledIdsCsv` | `string` | 全部 17 项 ID | 当前勾选启用的项目集合 |
| `Routine:MinStamina` | `int` | `20`（范围 `0~100`，步进 `5`） | 精力停止阈值；当前精力 `< MinStamina` 时立刻停止 |
| `Routine:PaperPlaneMode` | `string` | `"large"`（可选 `"large"` / `"small"`） | 制作纸飞机偏好：`"large"` 耗 2 纸片，`"small"` 耗 1 纸片 |

**运行时内存状态（`RoutineRunState`，不进存档，读档/切场景即清）**

- `Phase`：`Idle` / `Preparing` / `RunningStep` / `FinishingStep` / `Completed` / `Stopped`
- `PlanIds`：本次点击「一键执行」时按当前勾选与顺序冻结的快照列表（运行中改配置不影响本轮，下轮生效；或 UI 上提示「停止后调整」）
- `Cursor`：当前步骤索引 `0..PlanIds.Count-1`
- `ActiveParentListId`：当前派发给 `ActionManager` 的父动作列表 ID（`0` 表示非动作或待确认）
- `StepStartedAt` / `StepTimeoutSec`：防卡死看门狗（单步超时视为异常跳过并打日志）
- `StopReason`：停止原因（空 / `"精力低于阈值（X < Y）"` / `"原版提示精力不足"` / `"已手动停止"` / `"检测到玩家手动操作"` / `"场景变化已停止"`）
- `Results`：每个 ID 的 `StepOutcome`（`Pending` / `Running` / `Done` / `Skipped` / `Aborted`）与简短中文原因 `Reason`（如 `"缺家具"`、`"未通电"`、`"今日已达上限"`、`"冷却中"`、`"缺纸片(0/2)"`、`"没养宠物"`）

### 5.2 串行状态机与单步执行流程

状态流转：

1. **点击「一键执行」**：校验处于灾后家内、非暂停/弹窗锁死、至少勾选 1 项且当前精力 ≥ `MinStamina`；否则轻提示原因，不启动。
2. **`Preparing`（每步开始前执行）**：
   - 检查精力：读取 `AttrName.Stamina`，若 `< MinStamina` 立刻转 `Stopped`。
   - 检查手动中断信号（§5.5）。
   - 按动作类型执行前置判定与资源备齐：
     - **家具功能类（14 项，含抽纸/上厕所/玩纸飞机）**：
       - 优先选择**当前楼层**且匹配 `FuncId` 的已安装家具实例；没有则查跨楼层家庭家具。
       - 排除种植作物（`water_plant` 仅认观赏盆栽 `FuncId=202`，排除 `1615`）与电视游戏（`play_game` 仅认 `211`，排除 `219`）与角色自发俯卧撑（`push_up` 仅认家具 `1719`）。
       - 调用 `GetScanAvailableFuncs`（或等价校验）判定是否通电、冷却中、已达每日上限；不满足则记 `Skipped` 并写明具体原因。
       - 玩纸飞机额外走 §5.3 物品检查（需 1 个纸飞机）。
       - 通过 `ResolveFurnitureActionPos` + `ActionManager` 派发 1 次，记录 `ActiveParentListId`，进入 `RunningStep`。
     - **宠物互动类（`pet_pet` / `pet_play`）**：
       - `PetManager.HasPet()` 为假 → 记 `Skipped("没养宠物")`。
       - 宠物外出 / 睡觉 / 忙碌（`IsPetBusyForApproach`）→ 记 `Skipped("宠物忙碌/外出")`。
       - `IsOwnerMoraleDailyCapped()` 或该互动当日已满收益 → 记 `Skipped("今日已达上限")`。
       - 通过 `TryExecutePetInteractChip` 同款逻辑派发 1 次，进入 `RunningStep`。
     - **制作纸飞机（`craft_paper_plane`）**：
       - 确定需求：`"large"` 耗 2 纸片，`"small"` 耗 1 纸片。
       - 按 §5.3 检查背包 + 未锁家用柜子是否有足够纸片；不够或背包满无法取出 → 记 `Skipped`。
       - 调用官方制作逻辑执行 1 次并等待完成（若制作台忙碌或被占用，则记 `Skipped("工作台忙碌")` 或稍等确认），进入 `RunningStep`。
3. **`RunningStep`**：
   - 每帧监控手动中断（§5.5）、精力跌破阈值、原版精力不足事件。
   - 帧级检测当前 `ActiveParentListId` 已从角色动作队列完成移除（或制作完成），转 `FinishingStep`。
4. **`FinishingStep`**：
   - 记当前项为 `Done`，递增 `Cursor`。
   - 等待约 `0.3s` 让游戏侧物品掉落/计数结算落稳（确保「抽纸」产出的 2 纸片立即可被下一步「制作纸飞机」看到）。
   - 若还有下一项回 `Preparing`；否则转 `Completed` 并弹轻提示「日常完成：执行 X 项，跳过 Y 项」。

### 5.3 物品查找与补给规则

- **仅两项涉及主动找物**：
  - `craft_paper_plane`（大纸飞机需 `20001` 纸片 ×2；小纸飞机需 ×1）
  - `play_paper_plane`（优先找面板偏好的纸飞机型号，没有则退而找另一型号，需 ×1）
- **抽纸（产出 2 纸片）与上厕所（不耗纸）不需要找输入物品。**
- **查找顺序**：角色背包 → 同一家庭范围内**未上锁、已解锁区域、非功能排除**的家具柜子（`IsExcludedFromCostPool` 同口径）。
- **精准补货**：只把「背包里还差的那 1~2 件」用 `TryQuickMoveItem` 搬进背包；若实机确认官方制作/窗口入口已原生支持跨家庭容器池直接消耗，则免搬运。
- **放不下安全跳过**：背包放不下所需件数时绝不往地面丢，直接跳过该项并显示 `背包已满，无法取料`。

### 5.4 跳过判定与去重规则

统一跳过原因文案（简短清晰，可直接显示在面板胶囊与日志里）：

| 触发条件 | 胶囊文案 |
|---|---|
| 家里没安装对应家具 | `缺家具` |
| 需通电家具（游戏机/按摩椅/空调/无人机）当前无电 | `未通电` |
| 冷却时间未结束 | `冷却中` |
| 当日执行次数已满 / 宠物当日收益已满 | `今日已达上限` |
| 制作纸飞机纸片不足（含背包与未锁柜子） | `缺纸片(已有/需要)` |
| 玩纸飞机没有纸飞机（含背包与未锁柜子） | `缺纸飞机` |
| 需从柜子取料但背包放不下 | `背包已满` |
| 未领养宠物 | `没养宠物` |
| 宠物正在外出 / 睡觉 / 被其他事件占用 | `宠物忙碌` |
| 其他原版条件未满足（如某前置状态） | `条件不满足` |
| 单步执行超时未完成 | `执行超时` |

- **再次点击一键执行**：直接重置本轮 `Results`，按当前勾选与顺序从第 1 项重新扫描；刚刚做过且有上限/冷却的项会自然命中 `今日已达上限` / `冷却中` 并快速跳过。

### 5.5 停止、精力保护与手动中断检测

满足以下任一条件**立刻停止整轮**并进入 `Stopped`：

1. **精力低于阈值**：每步开始前及运行中实时读取 `AttrName.Stamina < MinStamina` → `精力低于阈值`。
2. **原版精力不足提示**：捕获原版动作启动拒绝/提示中的精力不足信号 → `原版提示精力不足`。
3. **手动点停止钮**：HUD 按钮或面板底部按钮点击「停止」 → 仅打断 `ActiveParentListId`（若角色当前已在执行玩家自己的新动作则不动它）→ `已手动停止`。
4. **中途手动操作**（任一命中立即熔断）：
   - `ActionManager.HasManualActionInQueue(leadId)` 为真；
   - `GetCurrentParentListIdForGm(leadId)` 不为 `0` 且不等于 `ActiveParentListId`（玩家直接点了地或家具顶替了当前动作）；
   - 收到 `EnumNotify_Action.InputPosition`（`6014`）/ `BreakCurAction`（`6002`）/ `ClearActionList`（`6005`）；
   - `BattleLogicWorld` 重建、读档、切出家内地图、进入灾前阶段。

### 5.6 与官方 UI 及套件 mod 兼容

- **显隐范围**：仅灾后（普通档 + 无尽档）且主角在家内场景时显示 HUD 按钮；灾前、主菜单、外出探索地图隐藏并停止。
- **Mod 兼容**：
  - `QuickAction`：动作加速对 `RoutineRunner` 无副作用，状态机以官方队列完成为准，不依赖固定毫秒计时。
  - `CabinetEverywhere`：读取家庭容器时沿用官方 `IsExcludedFromCostPool`，互不干扰。
  - `CookQueue` / `CraftQueue`：独立命名空间与状态机；若 `CraftQueue` 正在占用工作台制作纸飞机，则提示忙碌跳过或错开。
  - `ModCenter`：`modcenter.json` 用 `mcSpec 3`，仅暴露 `General:Enabled` 与使用说明，不改 `ModCenter`。

---

## 6. UI/UX 布局与交互规范（融合 `ui-ux-pro-max` 与 `CoreUI1` 原生风格）

### 6.1 视觉 Token 与基础原则

- **风格定位**：对齐游戏原生 `CoreUI1.html` 的暗色磨砂玻璃 HUD + 高密度紧凑仪表盘（`density: 8/10`、`motion: 4/10`）。
- **核心色板**：
  - 面板背景：`rgba(28, 28, 30, 0.92)`（`backdrop-filter: blur(10px)`）+ 1px 边框 `rgba(255, 255, 255, 0.14)`
  - 行底色：`rgba(255, 255, 255, 0.04)`；悬浮：`rgba(255, 255, 255, 0.09)`；运行中：`rgba(255, 193, 7, 0.12)` + 左侧 2px `#FFD54F` 亮边
  - 主强调（Primary CTA / 选中态 / 拖拽插入线）：`#FFD54F`（深字 `#1A1A1A`，对比度 > 11:1）
  - 语义状态色：
    - 完成（Done）：`#22C55E`（浅底 `rgba(34, 197, 94, 0.14)`）
    - 跳过（Skipped）：`#94A3B8`（浅底 `rgba(148, 163, 184, 0.12)`）
    - 停止/警告（Stopped）：`#EF4444` / `#F59E0B`
- **无障碍与质感铁律**：
  - **零 emoji**：全部图标使用 16px/18px 内联单色 SVG。
  - **点击反馈**：全部按钮 `cursor: pointer`，悬停/按压 150ms 过渡，键盘焦点 `focus-visible` 保留 2px `#FFD54F` 外描边。
  - **拖拽替代**：HTML5 DnD + **每行 `↑`/`↓` 单点微调按钮**（满足 WCAG 2.2 AA 单点替代原则）。
  - **动态降级**：`@media (prefers-reduced-motion: reduce)` 关闭非必要位移与呼吸动画。
  - **点击穿透防护**：所有按钮与展开的面板根容器必须加 `data-interactive`（遵循 `webui-core.js` 协议 9）。

### 6.2 局内 HUD 入口按钮（已定稿：方案 A 双联胶囊）

挂载于 `CoreUI1.html` 的 `.vertical-tools` 列首（`left: 14px; bottom: 90px` 栈顶，不影响下方官方按钮定位）：

- **最终方案 A：双联胶囊（`width: 68px; height: 40px`）**
  - 左半：`▶` 播放图标（运行中变为 `■` 红色停止图标 + 进度环/徽章），点击直接一键执行或停止；
  - 右半：`⚙` 齿轮图标，点击展开/收起配置面板；
  - 优势：日常高频点左半「一步开跑」，不用每次先开面板。
- **已否决备选 B：单一方钮（`width: 48px; height: 48px`）**
  - 尺寸与官方 `.vertical-tools .ui-btn.icon-sq` 一致，但每次触发需先展开面板，日常高频使用多一步点击，未采用。

### 6.3 局内配置面板布局（`364px` 宽）

> **边界说明**：
> - 游戏内仅注入「方案 A 双联胶囊按钮 + 配置面板 + 轻提示 Toast」，原型左栏的「预设测试场景 / 环境与前置条件 / 执行日志」仅供浏览器测试，不进入游戏。
> - **官方事件执行栏零入侵**：游戏左下角官方 `.action-panel`（事件执行栏）不是 mod 改造区域，mod 严禁修改其 DOM、样式或文案；mod 只向官方派发事件/动作，由官方自行驱动事件执行栏显示；本 mod 进度仅展示在自身的方案 A 双联胶囊按钮与配置面板内。

定位：`left: 76px; bottom: 90px; width: 364px; max-height: 600px;`（在 1536×864 标准画布内不挡左下 `.action-panel`、不挡右下属性条、不挡屏幕中央角色）。

自上而下 4 段固定结构：

1. **顶栏（Header）**：图标 + 「一键日常」标题 + 已启用数 `17/17` + 状态徽章（空闲 / 运行中 / 已完成 / 已停止）+ 关闭按钮 `×`。
2. **控制条（Controls）**：
   - 精力下限滑条（`0~100`，步进 `5`，右侧实时数值 `20`），并同步在右下角模拟精力条上标出参考含义；
   - 纸飞机偏好分段开关：`大纸飞机 (2纸)` / `小纸飞机 (1纸)`；
   - 快捷操作：`全选` / `全不选` / `默认顺序`。
3. **17 项可滚动列表（Task List，独立 `overflow-y: auto`）**：
   - 每行 `36px` 高，包含：拖拽手柄 `⋮⋮` + 序号 `01` + 复选框 + 动作名 + 简短标签徽章（`通电` / `产2纸` / `耗纸` / `宠物` / `限1次`）+ 右侧实时状态胶囊或 `↑`/`↓` 微调按钮。
   - 拖拽经过行上半区时顶部显示 `2px solid #FFD54F` 插入线；下半区时底部显示插入线。
4. **底栏（Footer CTA）**：
   - 左侧统计摘要（如 `已完成 5 · 跳过 2` 或停止原因简述）；
   - 右侧主按钮：空闲/完成/停止态为琥珀色 `▶ 一键执行`；运行态切换为红色描边 `■ 停止执行`。

---

## 7. 计划模块划分（供后续 `writing-plans` 阶段拆解）

工程路径预计为 `E:\Game\Mod\survivallog-mods\DailyRoutine\SurvivalLog.DailyRoutine\`：

| 文件 | 职责 |
|---|---|
| `DailyRoutinePlugin.cs` | BepInEx 入口、cfg 绑定与读写、Ticker 挂载、灾后家内门禁 |
| `RoutineCatalog.cs` | 固定 17 项元数据定义、推荐默认顺序、配置校验与兼容补全 |
| `RoutineState.cs` | 纯托管运行时状态机模型、跳过原因枚举、快照 JSON 拼接（零游戏对象依赖） |
| `ItemSourcer.cs` | 背包 → 未上锁家用柜子按需查找与精准搬运（纸片 / 纸飞机） |
| `ActionDispatch.cs` | 4 类动作适配（家具功能、宠物抚摸/扔球、制作大/小纸飞机、玩纸飞机）与可用性校验 |
| `RoutineRunner.cs` | 帧循环串行状态机、精力阈值监测、原版精力不足捕获、手动中断监听与熔断 |
| `RoutineUi.cs` | 发现 `CoreUI1` WebView、注入 JS、接收前端命令、推送实时状态快照 |
| `routineui.page.js` | HUD 按钮（方案 A/B）与 17 项配置面板（HTML5 DnD + `↑`/`↓` + 滑条 + Toast） |
| `modcenter.json` | `mcSpec 3` 清单（UTF-8 无 BOM），仅保留 `General:Enabled` 与使用说明 |

---

## 8. 实机开工前必核清单（5 项）

因 `gamekb/2026-12-19_27500070` 尚未采集最新版 `tables/`，进入写代码前需先跑一次表探针或实机检查确认以下 5 个精确点：

1. **引体向上 & 云梯**：对应家具 `Config_Furniture.ID` 与 `Config_FurnitureFunc.ID`（以及每日上限字段/冷却字段）。
2. **大纸飞机**：`Config_ProductionList.ID`、产物 `Config_Item.ID`、消耗纸片数量（确认 `2`）、以及是否走手工制作台还是无工作台直折入口。
3. **抽纸 / 上厕所 / 玩纸飞机**：在最新表里核实 `FuncId=204`（产出 2 纸片）、`FuncId=212`（不再要求纸片 `Cond=2018`）、`FuncId=226`（`DailyMax=1` 及 `ItemNeed` 是否支持大纸飞机与小纸飞机两种 ID）。
4. **猫 vs 狗的扔球/抚摸**：核实 `PetInteractKind.Pet=1` 与 `Play=2` 在猫和狗身上是否共用同一调用入口与每日上限判定（特别是猫是否有独立互动上限提示）。
5. **原版「精力不足」提示信号**：确认低精力拒绝执行时触发的事件枚举或 UI 提示方法名，以便双保险精准熔断。
