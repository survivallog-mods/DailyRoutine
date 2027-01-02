# 一键日常 DailyRoutine — 设计文档

> 权威设计与取证见 `../docs/superpowers/specs/2026-12-20-daily-routine-design.md`、`../docs/superpowers/specs/2027-01-01-expand-daily-tasks-design.md`、ADR-0001~0003。
> 实施计划：`../docs/superpowers/plans/2026-12-20-daily-routine.md`。

## 1. 功能定位

局内「一键日常」mod：仅在灾后家内左侧工具列顶部挂载方案 A 双联胶囊按钮（`▶ 日常 | ⚙`）与可拖拽配置面板，按自定义顺序串行派发固定 33 项日常任务。制作/玩纸飞机与懒人沙发放松按需从背包或未上锁家用柜子取料，智能排序按「神清气爽」Buff 先发续杯、心态项吃满、零心态后置与就近原则优化路线，缺条件自动跳过，精力低于阈值或玩家中途手动操作立刻停机，再次点击从头扫描执行。

红线：不改存档、不改游戏文件、不改 `ModCenter`、**严禁修改官方左下 `.action-panel`（事件执行栏）DOM/样式/文案**（只向官方派发事件）。

## 2. 模块清单

| 文件 | 职责 |
|---|---|
| `DailyRoutinePlugin.cs` | 入口、5 个 cfg 项绑定、Il2Cpp Ticker 注册 |
| `RoutineCatalog.cs` | 固定 33 项元数据、默认顺序、老配置升级迁移、多目标优先级、Buff 接力智能排序与配置归一 |
| `RoutineState.cs` | 纯托管状态机模型、`BeginRun` 重置、`SnapshotJson` 手写 JSON 序列化 |
| `HomeContext.cs` | 灾后家内门禁、精力读取、停电检测、世界指针检测 |
| `ItemSourcer.cs` | 背包优先 → 未上锁家用柜子精准按需取料（不丢地） |
| `ActionDispatch.cs` | 实证 ID 固化 + 家具/玩纸飞机/宠物官方派发链 |
| `CraftStepOps.cs` | 工作台制作纸飞机、进度查询、精准收尾、取消回滚与弹窗复位 |
| `RoutineRunner.cs` | 单步串行状态机、0.3s 结算缓冲、精力阈值保护与手动中断熔断 |
| `RoutineUi.cs` | `CoreUI1` WebView 事件驱动注入、消息桥与 cfg 写回 |
| `routineui.page.js` | 方案 A 双联胶囊按钮 + 364px 配置面板（DnD + `↑`/`↓`）+ Toast（零触碰 `.action-panel`） |
| `modcenter.json` | `mcSpec 3` 清单，仅挂 `General:Enabled` 与使用说明 |

## 3. 2026-12-20 实机探针实证 ID（已固化并移除 `TableProbe.cs`）

- 引体向上：`FuncId=80069`（`DailyMax=1`, `Acts=[9406]`）
- 云梯：`FuncId=80070`（`爬云梯`, `DailyMax=1`, `Acts=[9407]`）
- 玩纸飞机：`20222` 大纸飞机 → `FuncId=7241`（`Acts=[7188]`）；`20220` 纸飞机 → `FuncId=226`（`Acts=[126]`）；`20223` 超大纸飞机 → `FuncId=7242`（`Acts=[7189]`）
- 制作纸飞机：`25`（纸飞机 1纸→`20220`）、`27`（大纸飞机 2纸→`20222`）、`28`（超大纸飞机 4纸→`20223`）

## 4. 迭代维护清单

- 实机核验修复后的按钮外观与点击响应、抽纸→折大纸飞机→玩纸飞机衔接、手动中断不误断新动作、上锁柜隔离与背包满跳过。
- 实机确认 `.action-panel` 零篡改与 ModCenter `mcSpec 3` 命中无告警。
- 收尾同步登记 `suite/tools/gamekb/moddeps.json`。
