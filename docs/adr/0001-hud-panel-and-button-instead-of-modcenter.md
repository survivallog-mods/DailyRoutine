# ADR-0001：局内新增 HUD 入口按钮与独立配置面板，而非塞进 ModCenter

- 状态：已确认（2026-12-20，作者选定方案 A 双联胶囊）
- 日期：2026-12-20
- 关联设计：`docs/superpowers/specs/2026-12-20-daily-routine-design.md`（§4、§6）
- 相关决策：ADR-0002（单步串行状态机与官方执行链）、ADR-0003（按需从背包与未锁柜子取料）

## 背景

「一键日常」需要玩家完成两件事：

1. **配置**：对固定 17 项日常任务单独勾选开关、**拖拽调整执行顺序**、设定精力停止阈值与纸飞机偏好（大纸飞机 / 小纸飞机）。
2. **触发与打断**：在局内随时一键触发执行，运行中能看到当前进度/跳过原因，也能随时手动点击停止。

作者明确要求：先核查现有 `ModCenter` 是否支持拖拽调整执行顺序，不支持则新增 mod 面板与入口按钮。

## 事实（源码实证）

- **`ModCenter` 的拖拽排序仅服务于 mod 列表自身。** `ModCenter/SurvivalLog.ModCenter/panel.js`（L24、L889、L938、L1017–L1019、L3306–L3318）的 HTML5 DnD 只绑定在 `.__mc-ord-row` 节点上，通讯消息固定为 `MC_ORDER_DATA` / `MC_ORDER_OK` / `MC_ORDER_FAIL`，没有对外暴露可复用的自定义清单排序控件。
- **`mcSpec 3` 清单没有排序列表控件类型。** `survivallog-manifest` 规范中，清单 `type` 仅支持常规开关/滑条/下拉以及 `ucb`（柜子下拉）、`actionOverride`、`bagOverride` 三种专用控件，且硬规则约定新增 mod 配置不应改造 `ModCenter`、不连带发版 `ModCenter`。
- **`ModCenter` 只在主菜单与 ESC 暂停菜单可见。** `ModCenter/SurvivalLog.ModCenter/MenuEntryInjector.cs`（L1–L30）仅将入口挂载到 `MainUI`（主菜单）与 `OutSetting`（ESC 暂停菜单），无法在正常局内 HUD 直接提供「一键执行 / 停止 / 实时进度」交互。
- **局内 `CoreUI1` 有成熟的 mod 按钮与浮层挂载点。** `gamekb/2026-12-19_27500070/webui/UI/CoreUI1/CoreUI1.html` 中：
  - `.vertical-tools` 位于 `left: 14px; bottom: 90px; z-index: 101;`（纵向工具列，位于左下角 `.action-panel` 正上方）；
  - 所有注入的 `<button>` / 面板容器携带 `data-interactive` 属性，经 `webui-core.js` 协议 9 同步命中矩形给 Unity，实机鼠标点击可直接落入 WebView，不穿模到场景地面（与 `CabinetEverywhere` / `PreDisasterLoot` / `CookQueue` 同款机制）。

## 决策

1. **在局内 `CoreUI1` 新增 HUD 入口按钮与独立配置面板。**
   - 入口按钮挂在 `.vertical-tools` 列首（位于规划/手机/背包按钮上方，仅灾后家内显示），固定采用**方案 A 双联胶囊（`▶ 日常 | ⚙`）**：左半直接一键执行/停止，右半开关配置面板。
   - 配置面板从左侧 `left: 76px; bottom: 90px` 展开，宽度 `364px`，视觉风格与 `CoreUI1` 原生暗色磨砂玻璃 + `#FFD54F` 琥珀强调保持一致。
2. **面板内提供完整的勾选、拖拽排序与键盘/单点微调。**
   - 列表项使用 HTML5 Drag & Drop 拖拽重排（上下半区显示 2px 琥珀插入线）。
   - 同时保留 `↑` / `↓` 单点微调按钮（满足 WCAG 2.2 AA 对拖拽操作提供单点替代的要求，也方便手柄/触控板与键盘 `Tab` / `Enter` / `Space` 精准操作）。
   - 配置项（勾选掩码、顺序列表、精力下限、纸飞机型号偏好）实时持久化到 BepInEx `ConfigEntry`（cfg 文件），重开游戏保留。
3. **`ModCenter` 侧保持最小接入。**
   - 仅提供符合 `mcSpec 3` 的 `modcenter.json`：包含 `General:Enabled` 总开关、功能简介与使用说明（引导玩家到局内左侧 HUD 按钮打开配置面板），不往 `ModCenter` 加任何新控件代码。

## 理由

- **不改 `ModCenter` 就能独立演进与发版。** 「一键日常」的配置、触发、进度展示强耦合在同一局内闭环里；改动 `ModCenter` 反而会引入跨仓协议变更和连带发版成本，且仍然解决不了「局内一键触发」问题。
- **拖拽 + `↑`/`↓` 双保险。** 游戏内 WebView（Vuplex）在特定分辨率/缩放下拖拽手感可能受帧率影响，辅以 `↑`/`↓` 按钮既符合无障碍标准，也确保 17 项长列表在任意情况下都稳妥可排。
- **cfg 持久化满足「零存档入侵」。** 勾选和顺序属于玩家偏好，存 BepInEx cfg 不碰游戏存档结构，卸载 dll 零残留。

## 后果

**正面**

- 玩家不用退到 ESC 菜单，随时在局内调整顺序、调阈值、一键开跑或紧急停下。
- 运行中面板可实时显示当前项、进度、跳过原因与完成统计，反馈闭环完整。
- 无需改动 `ModCenter` 源码与协议，零跨仓发版负担。

**负面**

- mod 自身需要维护一套轻量的注入脚本（HTML/CSS/JS）与 WebView 通信桥，开发量比纯 cfg 方案略高。
- 需要严格做好 `data-interactive` 同步与灾前/读档/切换界面的显隐清理，避免遮挡或误拦截点击。

**中性**

- `ModCenter` 里仍能看到该 mod 的启停开关与使用说明，与套件其余 HUD 类 mod 体验一致。

## 被否决的备选

| 备选 | 否决原因 |
|---|---|
| 改造 `ModCenter` 新增通用拖拽排序控件 | 需跨仓修改并连带发版 `ModCenter`；且 `ModCenter` 仅主菜单/ESC 可见，依然无法在局内一键触发和看实时进度 |
| 纯 BepInEx cfg 手写序号字符串（无局内面板） | 直接违背用户「拖拽调整执行顺序」的核心需求，且局内不可直观操作与排错 |
| 在 `SmartRecommend`（智能推荐）里塞入日常按钮 | 官方推荐条会随状态动态重排和消失，位置不稳定，且无法容纳 17 项配置面板 |
| 方案 B 单一方钮 | 每次触发需先展开面板，日常高频使用多一步点击 |
