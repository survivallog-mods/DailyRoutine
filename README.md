# 一键日常 DailyRoutine（Survival Log MOD）

> 作者 Night · 抖音 166660371 · 免费分享 · 不改存档 / 不改游戏文件
> 版本以本仓 csproj 为准；适配游戏版本以仓库兼容说明为准。

## 一、这是干什么的

灾后在家每天要逐个点击家具和宠物做日常任务，顺序固定、操作繁琐。本 mod 在灾后家内 HUD 左侧工具列上方提供「一键日常」入口按钮和独立配置面板，配置好勾选开关与顺序后点一下，角色按顺序自动串行执行全部已勾选的日常任务，缺条件自动跳过、低精力或手动操作立刻停止。

## 二、功能清单

- **固定 17 项日常范围**：抽纸（产 2 纸片）、制作纸飞机（默认大纸飞机，可切小纸飞机）、玩纸飞机、上厕所（不耗纸）、洗手、浇花（观赏盆栽加心态，不含种植作物）、听音乐、玩游戏、按摩、吹风、无人机升空、宠物抚摸、宠物扔球、瑜伽、俯卧撑（家具动作）、引体向上、云梯
- **HUD 入口与独立配置面板**：左侧竖排工具列上方提供 `45×45` 一键执行/停止按钮与相邻齿轮按钮；点击齿轮展开左侧悬浮配置面板，不修改官方底部事件执行栏
- **勾选与顺序定制**：每项可单独勾选启停，支持拖拽排序和 `↑`/`↓` 按钮调整顺序，提供全选、全不选、恢复默认顺序；「制作纸飞机」行内提供下拉框切换 `大纸飞机（2纸）` / `纸飞机（1纸）`
- **按需取料与真实工作台制作**：抽纸、制作/玩纸飞机所需物品自动从主角背包或家内未锁储物柜检索并按需取入背包；制作纸飞机走真实原版流程（走向工具台 → 打开工作台界面 → 选择配方自动填料 → 点击制作 → 确认结果并关闭界面），成品进包标 `已完成`，若因满格/超重留在工作台标 `已存工作台`
- **自动派发官方事件与状态核验**：家具动作统一通过官方 `CrossFloorMainActionsRequest` 派发（支持同层/跨层），并在动作退出队列后复核结算状态，防止被取消或走不到误标 `已完成`
- **自动跳过与安全停机**：缺家具、未通电、缺物品、没养宠物、宠物忙碌、冷却中或今日已达上限时自动跳过；精力低于面板设定阈值（默认 20）或原版提示精力不足时立刻停止；执行中途玩家手动点地/切动作/关工作台会立刻停止；再次点击默认按当前勾选从头执行

## 三、安全与还原

- 不改存档 / 不改游戏文件 / 删 dll 即还原
- 工作方式：只调用游戏自身的事件派发、物品移动与工作台 Redux 接口，不修改游戏本体文件、不写自定义存档字段
- 仅在灾后家内生效，灾前或外出探索场景不执行
- 关闭总开关（`General.Enabled`）后，下次启动游戏完全还原

## 四、安装与卸载

**前置**：Steam 正版《生存日志》（AppID 4164790）+ BepInEx 6（IL2CPP）注入链（套件基座）。
- 把 `SurvivalLog.DailyRoutine.dll` 放进 `<游戏目录>\BepInEx\plugins\`，重启游戏。

**卸载** = 删掉该 dll，存档不受影响。游戏更新后失效属正常，等适配新版即可；本 mod 不改任何游戏文件。

## 五、配置说明

配置文件：`BepInEx\config\com.local.survivallog.dailyroutine.cfg`。总开关可在「MOD 管理中心」启停（下次启动生效）；其余项推荐直接在游戏内「一键日常」齿轮面板调整。

| 节.键 | 默认 | 说明（人话） |
|---|---|---|
| General.Enabled | true | 总开关（关闭=不注册帧循环不加载，等效卸载；下次启动生效）。 |
| Routine.OrderCsv | （默认顺序） | 17 项日常任务的执行顺序（逗号分隔内部 ID）。 |
| Routine.EnabledIdsCsv | （全选） | 已勾选启用的日常任务列表（逗号分隔内部 ID）。 |
| Routine.MinStamina | 20 | 精力低于此阈值（0–100）时自动停止整轮任务。 |
| Routine.PaperPlaneMode | large | 制作纸飞机型号：`large`（大纸飞机，2 纸）或 `small`（纸飞机，1 纸）。 |

## 六、English

**Daily Routine** — Adds a one-click button and configurable floating panel to the post-disaster home HUD to execute 17 daily tasks serially in custom order.

**Features**
- Covers 17 fixed daily tasks: draw tissue, craft paper plane (large or small), play paper plane, use toilet, wash hands, water ornamental plant, listen to music, play game, massage, air blow, drone patrol, pet & play with pet, yoga, furniture push-up, pull-up, and monkey bar
- Square trigger button + gear button mounted above the left vertical tool bar; floating panel supports per-task toggles, drag-and-drop or up/down reordering, stamina stop threshold, and an inline paper plane mode dropdown — without touching the official bottom-left action bar
- Sources required items on demand from the backpack or unlocked home cabinets; crafting drives the real vanilla workbench UI (walk to workbench, open UI, select recipe, craft, confirm result, close UI) and verifies output into the backpack
- Dispatches furniture tasks through official `CrossFloorMainActionsRequest` events (same-floor and cross-floor) and verifies settlement after completion to avoid false "done" statuses
- Automatically skips unavailable tasks (missing furniture, no power, missing items, no pet, busy pet, cooldown, daily limit) and immediately stops when stamina drops below the threshold or on manual player intervention

**Requirements / Install / Uninstall**
Survival Log (Steam AppID 4164790) + BepInEx 6 IL2CPP. Drop `SurvivalLog.DailyRoutine.dll` into `BepInEx\plugins\` and restart the game. Uninstall = delete the DLL; saves are not affected.

**Configuration**
Config file: `BepInEx\config\com.local.survivallog.dailyroutine.cfg`. Includes master switch (`General.Enabled`), task order (`Routine.OrderCsv`), enabled tasks (`Routine.EnabledIdsCsv`), stamina stop threshold (`Routine.MinStamina`, default 20), and paper plane size (`Routine.PaperPlaneMode`, default `large`).

**Credits**
By Night (Douyin 166660371). Free for personal use. Do NOT re-upload or redistribute anywhere without permission.
