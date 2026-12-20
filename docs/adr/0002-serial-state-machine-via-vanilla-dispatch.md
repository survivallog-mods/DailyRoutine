# ADR-0002：采用单步串行状态机并复用官方执行链

- 状态：已确认（2026-12-20）
- 日期：2026-12-20
- 关联设计：`docs/superpowers/specs/2026-12-20-daily-routine-design.md`（§3、§5.2、§5.5）
- 相关决策：ADR-0001（局内 HUD 按钮与配置面板）、ADR-0003（按需从背包与未锁柜子取料）

## 背景

「一键日常」要按玩家设定的顺序串行跑完最多 17 项日常动作，且有三条强约束：

1. 每项执行前要重新检查前置条件（家具/通电/物品/宠物/冷却/每日上限）与**精力阈值**，不满足就跳过或停机。
2. 动作之间存在实时依赖：例如先「抽纸」获得 2 个纸片，紧接着「制作大纸飞机」消耗这 2 个纸片，再接着「玩纸飞机」消耗刚折好的纸飞机。
3. 玩家中途有任何**手动操作**（点地移动、点家具、取消当前动作、点面板停止钮）或收到原版**精力不足提示**时，必须**立刻停止整轮**，不能继续派发下一项。

## 事实（反汇编与 dump.cs 实证，gamekb `2026-12-19_27500070`）

- **官方动作队列支持按源区分人工与自动。** `ActionManager` 暴露：
  - `AddParentList(long actionListId, long agentId, int actionId, ActionSourceType sourceType)`（RVA `0x302E7F0`）
  - `AddAgentAction(...)`（RVA `0x302DAF0`）
  - `ActionSourceType.AIDriven = 1` / `ActionSourceType.ManualCreate = 2`
  - `HasManualActionInQueue(long agentId)`（RVA `0x30343B0`）
  - `BreakCurrentParent(long agentId, bool forceBreak = true)`（RVA `0x302EDB0`）
  - `GetCurrentParentListIdForGm(long agentId)`（RVA `0x3033280`）
  - `GetCurrentActionIdForGm(long agentId)`（RVA `0x3033160`）
  - `GetQueueLengthForGm(long agentId)`（RVA `0x30336B0`）
- **官方智能推荐已验证了家具与宠物互动的可用性扫描和执行路径。** `SmartRecommendManager` 包含：
  - `GetScanAvailableFuncs(Furniture furniture)`（RVA `0x2C4E160`）：扫描当前家具满足条件、不在冷却、未达每日上限的功能按钮列表。
  - `ResolveFurnitureActionPos(...)`（RVA `0x2C52430`）：解析家具交互站位与朝向。
  - `TryExecutePetInteractChip(...)`（RVA `0x2C53AD0`）：宠物互动执行入口。
- **宠物状态与每日上限有官方查询入口。** `PetManager` 暴露 `HasPet()`（`0x34FCF60`）、`IsPetBusyForApproach(PetComponent)`（`0x34FF370`）、`IsOwnerMoraleDailyCapped()`（`0x34FF210`），互动枚举 `PetInteractKind.Pet = 1`、`PetInteractKind.Play = 2`。
- **角色精力属性枚举确定。** `AttrName.Stamina = 3`。
- **手工制作走官方通知/工具台链路。** `EnumNotify_HandMade`（`HandMade_StartMake = 24005` 等）与 `ToolTableManager` / `Ac_HandMade_Make`；`Config_ProductionList` ID `25` 为小纸飞机（耗 `20001` 纸片 ×1，产出 `20220` 纸飞机 ×1）；大纸飞机待 12-19 实机表确认 RecipeId。

## 决策

1. **采用纯内存「单步串行状态机」（`RoutineRunner`），每次只派发 1 项。**
   - 仅在上一项确认结束（或判定跳过）后，才推进游标到下一勾选项目，重新评估实时精力、家具、通电、物品、宠物、冷却与每日上限。
   - 派发时记录本次生成的 `activeParentListId` 与起始时间戳，状态流转：`Idle → Preparing → RunningStep → FinishingStep → (Next Step / Completed / Stopped)`。
2. **所有动作复用官方逻辑层入口，不直接改数值或模拟点击 WebUI。**
   - 家具功能类（13 项，含玩纸飞机）：按家具 FuncId 查找可用实例，经 `GetScanAvailableFuncs` 校验可用性，再通过 `ActionManager` 派发（优先复刻 `SmartRecommendManager` 同款 `ResolveFurnitureActionPos` + `AddParentList/AddAgentAction` 路径）。
   - 宠物互动类（抚摸 / 扔球）：先用 `PetManager` 检查已养、在家、非忙碌且当日未满收益，再复用 `TryExecutePetInteractChip` 同款官方派发链。
   - 制作纸飞机：按需从背包/未锁柜子备齐纸片后（ADR-0003），调用官方制作逻辑执行 1 次并等待完成。
3. **手动打断与精力不足即时熔断。**
   - 每帧监测 4 类中断信号：① `HasManualActionInQueue(leadId)` 为真；② 当前 `GetCurrentParentListIdForGm(leadId)` 不等于 `activeParentListId`（被玩家点击/新动作顶替）；③ 收到 `EnumNotify_Action.InputPosition` / `BreakCurAction` / `ClearActionList`；④ 玩家点击面板或 HUD 按钮的「停止」。
   - 任意信号触发立刻清空待执行游标、置为 `Stopped("已手动停止")`，不自动重排。玩家点击停止钮时同时调 `BreakCurrentParent` 打断当前由 mod 发起的动作（若是玩家自己的新动作则绝不打断）。
   - 每步开始前与运行中实时读取 `AttrName.Stamina`：低于面板阈值立刻停止；同时订阅/捕获原版精力不足提示信号作为双保险。
4. **不记录「今日已完成列表」。**
   - 再次点击「一键执行」永远按当前勾选与顺序从头扫描执行；凡有每日上限或冷却的动作直接以游戏实时状态判定跳过。

## 理由

- **动态衔接天然正确。** 「抽纸 → 制作纸飞机 → 玩纸飞机」在同一轮里串行执行，下一步评估时能立刻看到上一步刚产出的 2 个纸片和刚折好的纸飞机。
- **精力保护精确到每一步边界。** 不会出现一口气把 17 项塞进队列后，中途精力见底还继续触发后续动作的情况。
- **对玩家手动操作零对抗。** 每次只占当前 1 个 `ParentListId`，玩家一旦点地移动或点家具，队列里没有任何残留待办会抢走角色控制权。
- **零存档污染。** 全部状态在会话内存，读档、切场景、退出即清。

## 后果

**正面**

- 条件变化（停电、物品变动、宠物走开、精力下降）在下一步即时生效，不会误执行。
- 手动干预响应为帧级，不会跟玩家抢角色。
- 与原版动作收益、动画、音效、成就、每日计数完全一致。

**负面**

- 相比一次性入队，步骤切换间会有 1 拍（约 0.3~0.5 秒）的节流等待与状态确认开销（可通过帧级检测当前 `ParentListId` 结束缩短等待）。
- 需针对「家具 / 宠物 / 制作 / 玩纸飞机」维护 4 类适配分支，开工前需用 12-19 实机探针逐一核对未在 12-05 表中出现的条目（引体向上、云梯、大纸飞机）。

**中性**

- 状态机只控制自身派发的 `activeParentListId`，不拦截、不修改原版动作队列语义。

## 被否决的备选

| 备选 | 否决原因 |
|---|---|
| 点击一键后把 17 项全部压入 `ActionManager` 队列 | 无法在每项前动态检查精力阈值；「抽纸→做飞机→玩飞机」无法在入队时看到后续才产出的物品；玩家中途中断还需清理一整串残余队列 |
| 模拟点击 WebUI（家具菜单 / 制作台界面） | 强依赖 DOM 结构和弹层开关，打开制作界面还会暂停游戏世界，极易卡死且体验割裂 |
| 直接调用效果节点绕过动作表现并写每日计数 | 容易漏掉官方动画、音效、耗材、成就与联动事件，且随游戏更新极易失真 |
