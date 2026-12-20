using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.ReduxUI;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace SurvivalLog.DailyRoutine;

internal enum CraftTickStatus
{
    Pending,
    Done,
    Skipped,
    ManualAborted
}

internal static class CraftStepOps
{
    private enum CraftUiStage
    {
        None,
        WalkingToOpen,
        WaitBeforeRecipeClick,
        WaitBeforeCraftClick,
        WaitCrafting,
        WaitBeforeConfirm,
        WaitBeforeClose,
        WaitClosed
    }

    private const int PaperItemConfigId = 20001;
    private const int SmallPlaneItemConfigId = 20220;
    private const int LargePlaneItemConfigId = 20222;
    private const int SmallPlaneRecipeId = 25;
    private const int LargePlaneRecipeId = 27;

    private static CraftUiStage _stage = CraftUiStage.None;
    private static float _stageAt;
    private static float _walkEndedAt;
    private static long _benchFurnId;
    private static long _walkListId;
    private static int _expectedProductId;
    private static int _needPaper;
    private static int _preTableUnits;
    private static int _preBagUnits;
    private static string _recipeKey;
    private static string _recipeName;
    private static bool _sawMaking;
    private static readonly HashSet<long> PreProductIds = new();

    internal static bool IsActive => _stage != CraftUiStage.None;
    internal static bool IsDrivingUi => _stage is not (CraftUiStage.None or CraftUiStage.WalkingToOpen);

    internal static void ClearContext()
    {
        _stage = CraftUiStage.None;
        _stageAt = 0f;
        _walkEndedAt = 0f;
        _benchFurnId = 0;
        _walkListId = 0;
        _expectedProductId = 0;
        _needPaper = 0;
        _preTableUnits = 0;
        _preBagUnits = 0;
        _recipeKey = null;
        _recipeName = null;
        _sawMaking = false;
        PreProductIds.Clear();
    }

    internal static DispatchResult DispatchCraftPaperPlane(string planeMode, BattleLogicWorld world, LeadingRole role)
    {
        var mode = RoutineCatalog.NormalizePlaneMode(planeMode);
        int needPaper = mode == "small" ? 1 : 2;
        int recipeId = mode == "small" ? SmallPlaneRecipeId : LargePlaneRecipeId;
        int prodId = mode == "small" ? SmallPlaneItemConfigId : LargePlaneItemConfigId;
        string recipeName = mode == "small" ? "纸飞机" : "大纸飞机";

        var ttm = world._ToolTableManager;
        var am = world._AgentManager;
        var im = world._ItemManager;
        var srm = world._SmartRecommendManager;
        var cm = BaseSingleton<ConfigManager>.IsInstanceCreated ? BaseSingleton<ConfigManager>.Instance : null;
        if (ttm == null || am == null || im == null || cm == null) return DispatchResult.Skip("工作台未就绪");

        var preCheck = CheckRecipeAndStamina(ttm, cm, recipeId, out var prodCfg);
        if (preCheck.HasValue) return preCheck.Value;

        if (!CraftBenchOps.FindIdleToolTable(world, ttm, am, cm, role, out bool hasAnyTable, out bool sawUnreachable,
            out var benchFurn, out int benchFloor, out var benchName, out var benchPos, out var benchRot))
        {
            if (!hasAnyTable) return DispatchResult.Skip("缺工作台");
            return DispatchResult.Skip(sawUnreachable ? "无法到达工作台" : "工作台忙碌");
        }

        if (!ItemSourcer.EnsureItemsInBag(world, role.InstanceId, new[] { PaperItemConfigId }, needPaper, out _, out int havePaper, out var srcFail))
            return DispatchResult.Skip(srcFail == SourceFail.BagFull ? "背包已满" : $"缺纸片({havePaper}/{needPaper})");

        CraftBenchOps.ResolveOpenAction(cm, srm, benchFurn, out int openFuncId, out var openActionIds);
        if (openActionIds == null || openActionIds.Count == 0 || openActionIds[0] <= 0)
            return DispatchResult.Skip("工作台无可用制作动作");

        string recipeKey = null;
        try { recipeKey = ToolTableManager.ToProductionKey(prodCfg); } catch { }

        try
        {
            ClearContext();
            _expectedProductId = prodId;
            _needPaper = needPaper;
            _preTableUnits = CraftBenchOps.CountUnits(im, benchFurn.InstanceId, prodId);
            _preBagUnits = CraftBenchOps.CountUnits(im, role.InstanceId, prodId);
            CraftBenchOps.SnapshotProductIds(im, benchFurn.InstanceId, prodId, PreProductIds);
            CraftBenchOps.SnapshotProductIds(im, role.InstanceId, prodId, PreProductIds);

            long listId = ActionDispatch.DispatchOfficialFurnitureEvent(world, role, benchFloor, openFuncId, openActionIds, benchFurn.InstanceId, benchPos, benchRot);
            if (listId == 0 && !IsToolTableUiOpen())
            {
                ClearContext();
                return DispatchResult.Skip("无法到达工作台");
            }

            _stage = CraftUiStage.WalkingToOpen;
            _stageAt = Time.unscaledTime;
            _benchFurnId = benchFurn.InstanceId;
            _walkListId = listId;
            _recipeKey = recipeKey;
            _recipeName = recipeName;
            DailyRoutinePlugin.Log?.LogInfo(
                $"[DailyRoutine.Craft] 派发打开工作台 furn=0x{benchFurn.InstanceId:X} name={benchName} cfg={benchFurn.AgentConfigId} floor={benchFloor} func={openFuncId} act={openActionIds[0]} recipe={recipeId} key={recipeKey ?? "(ui)"} list={listId}");
            return DispatchResult.OkAction(listId);
        }
        catch (Exception e)
        {
            ClearContext();
            DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.Craft] 派发打开工作台异常: " + e.Message);
            return DispatchResult.Skip("无法打开工作台");
        }
    }

    internal static CraftTickStatus TickUiFlow(BattleLogicWorld world, LeadingRole role, out string statusText, out string detailOrReason)
    {
        statusText = null;
        detailOrReason = null;
        if (_stage == CraftUiStage.None) return CraftTickStatus.Skipped;

        float now = Time.unscaledTime;
        float elapsed = now - _stageAt;
        bool uiOpen = IsToolTableUiOpen();
        var st = GetToolTableState();

        switch (_stage)
        {
            case CraftUiStage.WalkingToOpen:
                if (uiOpen && st != null)
                {
                    _stage = CraftUiStage.WaitBeforeRecipeClick;
                    _stageAt = now;
                    statusText = "选择配方";
                    return CraftTickStatus.Pending;
                }
                long curParent = _walkListId != 0 ? (world._ActionManager?.GetCurrentParentListIdForGm(role.InstanceId) ?? 0) : 0;
                if (_walkListId == 0 || curParent != _walkListId)
                {
                    if (_walkEndedAt <= 0f) _walkEndedAt = now;
                    if (now - _walkEndedAt > 0.8f)
                    {
                        DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Craft] 动作结束但工作台未打开 furn=0x{_benchFurnId:X}");
                        ClearContext();
                        detailOrReason = "无法到达工作台";
                        return CraftTickStatus.Skipped;
                    }
                }
                return CraftTickStatus.Pending;

            case CraftUiStage.WaitBeforeRecipeClick:
                if (!uiOpen) { ClearContext(); detailOrReason = "已手动关闭工作台"; return CraftTickStatus.ManualAborted; }
                if (elapsed < 0.40f) return CraftTickStatus.Pending;
                if (string.IsNullOrEmpty(_recipeKey)) _recipeKey = FindRecipeKeyInState(st, _recipeName);
                if (string.IsNullOrEmpty(_recipeKey))
                {
                    DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Craft] 工作台配方列表未找到 {_recipeName}");
                    TryCloseUi();
                    ClearContext();
                    detailOrReason = "未找到纸飞机配方";
                    return CraftTickStatus.Skipped;
                }
                try
                {
                    string json = "{\"recipeKey\":\"" + EscapeJson(_recipeKey) + "\"}";
                    Ac_ToolTable_RecipeClick.SendAction(json);
                    DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Craft] 已选择配方 name={_recipeName} key={_recipeKey}");
                }
                catch (Exception e)
                {
                    DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.Craft] 选择配方异常: " + e.Message);
                    TryCloseUi();
                    ClearContext();
                    detailOrReason = "选择配方失败";
                    return CraftTickStatus.Skipped;
                }
                _stage = CraftUiStage.WaitBeforeCraftClick;
                _stageAt = now;
                statusText = "填入材料";
                return CraftTickStatus.Pending;

            case CraftUiStage.WaitBeforeCraftClick:
                if (!uiOpen) { ClearContext(); detailOrReason = "已手动关闭工作台"; return CraftTickStatus.ManualAborted; }
                if (elapsed < 0.25f) return CraftTickStatus.Pending;
                int wbCount = st?.WorkbenchItems != null ? st.WorkbenchItems.Count : 0;
                int benchPaper = CraftBenchOps.CountUnits(world._ItemManager, _benchFurnId, PaperItemConfigId);
                bool locked = st?.CraftBtnLocked != null && st.CraftBtnLocked.Value;
                string lockTxt = st?.CraftBtnLockText?.Value;
                bool ready = (wbCount > 0 || benchPaper >= _needPaper) && !locked;
                if (!ready)
                {
                    if (elapsed < 1.20f) return CraftTickStatus.Pending;
                    DailyRoutinePlugin.Log?.LogWarning(
                        $"[DailyRoutine.Craft] 无法点击制作 key={_recipeKey} wbCount={wbCount} benchPaper={benchPaper}/{_needPaper} locked={locked} lockTxt={lockTxt}");
                    TryCloseUi();
                    ClearContext();
                    detailOrReason = !string.IsNullOrEmpty(lockTxt) ? lockTxt : "材料不足或无法制作";
                    return CraftTickStatus.Skipped;
                }
                try
                {
                    Ac_ToolTable_Make.SendAction("{\"qty\":1}");
                    DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Craft] 已点击制作 furn=0x{_benchFurnId:X} key={_recipeKey} wbCount={wbCount} benchPaper={benchPaper}");
                }
                catch (Exception e)
                {
                    DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.Craft] 点击制作异常: " + e.Message);
                    TryCloseUi();
                    ClearContext();
                    detailOrReason = "制作失败";
                    return CraftTickStatus.Skipped;
                }
                _sawMaking = false;
                _stage = CraftUiStage.WaitCrafting;
                _stageAt = now;
                statusText = "制作中";
                return CraftTickStatus.Pending;

            case CraftUiStage.WaitCrafting:
                var curState = world._ToolTableManager != null ? world._ToolTableManager.GetToolTableState(_benchFurnId) : HandMadeState.Idle;
                bool resShow = st?.ResultShow != null && st.ResultShow.Value;
                if (curState == HandMadeState.Making) _sawMaking = true;
                if (!uiOpen && !resShow && curState != HandMadeState.Making)
                {
                    if (_sawMaking) { _stage = CraftUiStage.WaitClosed; _stageAt = now; return CraftTickStatus.Pending; }
                    ClearContext();
                    detailOrReason = "已手动关闭工作台";
                    return CraftTickStatus.ManualAborted;
                }
                if (resShow || (_sawMaking && curState != HandMadeState.Making))
                {
                    _stage = CraftUiStage.WaitBeforeConfirm;
                    _stageAt = now;
                    statusText = "领取成品";
                    return CraftTickStatus.Pending;
                }
                if (!_sawMaking && elapsed > 3.5f)
                {
                    DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Craft] 制作未进入 Making state={curState}");
                    TryCloseUi();
                    ClearContext();
                    detailOrReason = "制作未能启动";
                    return CraftTickStatus.Skipped;
                }
                return CraftTickStatus.Pending;

            case CraftUiStage.WaitBeforeConfirm:
                if (!uiOpen) { _stage = CraftUiStage.WaitClosed; _stageAt = now; return CraftTickStatus.Pending; }
                if (elapsed < 0.35f) return CraftTickStatus.Pending;
                try
                {
                    Ac_ToolTable_ResultConfirm.SendAction();
                    DailyRoutinePlugin.Log?.LogInfo("[DailyRoutine.Craft] 已确认结果弹窗");
                }
                catch (Exception e) { DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.Craft] 确认结果异常: " + e.Message); }
                _stage = CraftUiStage.WaitBeforeClose;
                _stageAt = now;
                return CraftTickStatus.Pending;

            case CraftUiStage.WaitBeforeClose:
                if (elapsed < 0.25f) return CraftTickStatus.Pending;
                if (uiOpen)
                {
                    TryCloseUi();
                    DailyRoutinePlugin.Log?.LogInfo("[DailyRoutine.Craft] 已关闭工作台");
                }
                _stage = CraftUiStage.WaitClosed;
                _stageAt = now;
                return CraftTickStatus.Pending;

            case CraftUiStage.WaitClosed:
                if (uiOpen && elapsed < 1.2f) return CraftTickStatus.Pending;
                if (!uiOpen && elapsed < 0.15f) return CraftTickStatus.Pending;
                return FinalizeAndVerify(world, role.InstanceId, out detailOrReason);
        }

        ClearContext();
        return CraftTickStatus.Skipped;
    }

    internal static void CancelUiFlow(BattleLogicWorld world)
    {
        try
        {
            if (_benchFurnId != 0 && world?._ToolTableManager?.GetToolTableState(_benchFurnId) == HandMadeState.Making)
                world._ToolTableManager.ForceEndProduction(_benchFurnId);
        }
        catch { }
        TryCloseUi();
        ClearContext();
    }

    private static CraftTickStatus FinalizeAndVerify(BattleLogicWorld world, long leadId, out string detailOrReason)
    {
        long furnId = _benchFurnId;
        int prodId = _expectedProductId, preTable = _preTableUnits, preBag = _preBagUnits;
        int deltaBag = 0, deltaTable = 0;
        try
        {
            var im = world?._ItemManager;
            if (im != null && prodId > 0)
            {
                deltaBag = CraftBenchOps.CountUnits(im, leadId, prodId) - preBag;
                deltaTable = CraftBenchOps.CountUnits(im, furnId, prodId) - preTable;
                if (deltaBag <= 0 && deltaTable > 0)
                {
                    var ids = CraftBenchOps.CollectNewProductIds(im, furnId, prodId, PreProductIds);
                    for (int i = 0; i < ids.Count; i++)
                        try { im.TryQuickMoveItem(ids[i], furnId, leadId, true, false); } catch { }
                    int remain = CraftBenchOps.CountUnits(im, furnId, prodId) - preTable;
                    if (remain > 0) CraftBenchOps.MoveStackedProductToBag(im, furnId, leadId, prodId, remain);
                    deltaBag = CraftBenchOps.CountUnits(im, leadId, prodId) - preBag;
                    deltaTable = CraftBenchOps.CountUnits(im, furnId, prodId) - preTable;
                }
            }
            DailyRoutinePlugin.Log?.LogInfo(
                $"[DailyRoutine.Craft] 真实制作核验 furn=0x{furnId:X} prod={prodId} dBag={deltaBag} dTable={deltaTable}");
        }
        catch (Exception e) { DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.Craft] 核验异常: " + e.Message); }
        finally { ClearContext(); }

        if (deltaBag > 0) { detailOrReason = "已完成"; return CraftTickStatus.Done; }
        if (deltaTable > 0) { detailOrReason = "已存工作台"; return CraftTickStatus.Done; }
        detailOrReason = "制作未产出";
        return CraftTickStatus.Skipped;
    }

    private static string FindRecipeKeyInState(State_Web_ToolTable st, string name)
    {
        if (st == null || string.IsNullOrEmpty(name)) return null;
        try
        {
            if (st.RecipeStaticList != null)
            {
                for (int i = 0; i < st.RecipeStaticList.Count; i++)
                {
                    var r = st.RecipeStaticList[i];
                    if (r?.Name?.Value == name && !string.IsNullOrEmpty(r.RecipeKey?.Value)) return r.RecipeKey.Value;
                }
            }
            if (st.RecipeList != null)
            {
                for (int i = 0; i < st.RecipeList.Count; i++)
                {
                    var r = st.RecipeList[i];
                    if (r?.Name?.Value == name && !string.IsNullOrEmpty(r.RecipeKey?.Value)) return r.RecipeKey.Value;
                }
            }
        }
        catch { }
        return null;
    }

    private static bool IsToolTableUiOpen()
    {
        try
        {
            return BaseSingleton<ReduxUISystem>.IsInstanceCreated
                && BaseSingleton<ReduxUISystem>.Instance.IsUIActive(Il2CppType.From(typeof(WebUI_ToolTable)));
        }
        catch { return false; }
    }

    private static State_Web_ToolTable GetToolTableState()
    {
        try
        {
            if (!BaseSingleton<ReduxUISystem>.IsInstanceCreated) return null;
            return BaseSingleton<ReduxUISystem>.Instance?.GetStateByUI(Il2CppType.From(typeof(WebUI_ToolTable)))?.TryCast<State_Web_ToolTable>();
        }
        catch { return null; }
    }

    private static void TryCloseUi()
    {
        try { if (IsToolTableUiOpen()) Ac_ToolTable_Close.SendAction(); } catch { }
    }

    private static string EscapeJson(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private static DispatchResult? CheckRecipeAndStamina(ToolTableManager ttm, ConfigManager cm, int recipeId, out Config_ProductionList prodCfg)
    {
        prodCfg = null;
        try { cm._Config_ProductionList_Dict?.TryGetValue(recipeId, out prodCfg); } catch { }
        if (prodCfg == null) return DispatchResult.Skip("配方不存在");
        bool unlocked = false;
        try { unlocked = ttm.IsProductionCraftUnlocked(prodCfg); } catch { unlocked = false; }
        if (!unlocked) return DispatchResult.Skip("配方未解锁");
        try { if (ttm.GetCraftStamina(out float curSt, out float reqSt) && curSt < reqSt) return DispatchResult.LowStam(); } catch { }
        return null;
    }
}
