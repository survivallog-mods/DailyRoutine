using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace SurvivalLog.DailyRoutine;

internal enum DispatchOutcome
{
    Dispatched,
    Skipped,
    LowStamina
}

internal struct DispatchResult
{
    public DispatchOutcome Outcome;
    public long ParentListId;
    public long ToolTableFurnId;
    public string SkipReason;

    public static DispatchResult OkAction(long parentListId) =>
        new() { Outcome = DispatchOutcome.Dispatched, ParentListId = parentListId };

    public static DispatchResult OkToolTable(long furnId) =>
        new() { Outcome = DispatchOutcome.Dispatched, ToolTableFurnId = furnId };

    public static DispatchResult Skip(string reason) =>
        new() { Outcome = DispatchOutcome.Skipped, SkipReason = reason ?? "条件不满足" };

    public static DispatchResult LowStam(string reason = null) =>
        new() { Outcome = DispatchOutcome.LowStamina, SkipReason = string.IsNullOrEmpty(reason) ? "原版提示精力不足" : reason };
}

internal static class ActionDispatch
{
    private const int SmallPlaneItemConfigId = 20220;
    private const int LargePlaneItemConfigId = 20222;
    private const int HugePlaneItemConfigId = 20223;

    private static IntPtr _cachedWorldPtr;
    private static readonly Dictionary<string, int[]> DynamicFuncIds = new(StringComparer.Ordinal);

    private struct StepVerifyCtx
    {
        public long TargetFurnId;
        public int TargetFuncId;
        public int DailyMax;
        public int PreGlobalUsage;
        public int PreFurnUsage;
        public float PreStamina;
        public bool IsPet;
    }

    private static StepVerifyCtx _verifyCtx;

    internal static void ResetCache()
    {
        _cachedWorldPtr = IntPtr.Zero;
        DynamicFuncIds.Clear();
        _verifyCtx = default;
        CraftStepOps.ClearContext();
    }

    private static void EnsureDynamicIds(BattleLogicWorld world)
    {
        var wptr = world != null ? world.Pointer : IntPtr.Zero;
        if (wptr != IntPtr.Zero && wptr == _cachedWorldPtr) return;
        _cachedWorldPtr = wptr;
        DynamicFuncIds.Clear();

        try
        {
            if (!BaseSingleton<ConfigManager>.IsInstanceCreated) return;
            var cm = BaseSingleton<ConfigManager>.Instance;
            if (cm == null) return;

            var ffDict = cm._Config_FurnitureFunc_Dict;
            if (ffDict != null)
            {
                foreach (var def in RoutineCatalog.All)
                {
                    if (def.NameKeywords == null || def.NameKeywords.Length == 0) continue;
                    var hits = new List<int>(def.FuncIds);
                    foreach (var kv in ffDict)
                    {
                        var row = kv.Value;
                        if (row == null) continue;
                        var nm = row.BtnName_Local ?? row.BtnName ?? "";
                        bool match = false;
                        for (int k = 0; k < def.NameKeywords.Length; k++)
                        {
                            if (nm.Contains(def.NameKeywords[k], StringComparison.Ordinal)) { match = true; break; }
                        }
                        if (match && !hits.Contains(row.ID)) hits.Add(row.ID);
                    }
                    if (hits.Count > 0) DynamicFuncIds[def.Id] = hits.ToArray();
                }
            }
        }
        catch { }
    }

    internal static DispatchResult TryDispatch(TaskDef def, string planeMode, BattleLogicWorld world, LeadingRole role)
    {
        _verifyCtx = default;
        if (def == null || world == null || role == null) return DispatchResult.Skip("状态异常");
        EnsureDynamicIds(world);

        return def.Kind switch
        {
            TaskKind.FurnitureFunc => DispatchFurniture(def, world, role),
            TaskKind.PlayPaperPlane => DispatchPlayPaperPlane(def, planeMode, world, role),
            TaskKind.PetInteract => DispatchPet(def, world),
            TaskKind.CraftPaperPlane => DispatchCraftPaperPlane(planeMode, world, role),
            _ => DispatchResult.Skip("未知任务类型")
        };
    }

    internal static int[] GetCandidateFuncIdsForSort(TaskDef def) => GetCandidateFuncIds(def);

    private static int[] GetCandidateFuncIds(TaskDef def)
    {
        if (DynamicFuncIds.TryGetValue(def.Id, out var dyn) && dyn.Length > 0) return dyn;
        return def.FuncIds;
    }

    private static DispatchResult DispatchPlayPaperPlane(TaskDef def, string planeMode, BattleLogicWorld world, LeadingRole role)
    {
        var mode = RoutineCatalog.NormalizePlaneMode(planeMode);
        var prefs = mode == "large"
            ? new[] { LargePlaneItemConfigId, SmallPlaneItemConfigId, HugePlaneItemConfigId }
            : new[] { SmallPlaneItemConfigId, LargePlaneItemConfigId, HugePlaneItemConfigId };

        if (!ItemSourcer.EnsureItemsInBag(world, role.InstanceId, prefs, 1, out int matchedItemId, out _, out var fail))
        {
            return DispatchResult.Skip(fail == SourceFail.BagFull ? "背包已满" : "缺纸飞机");
        }

        int funcId = matchedItemId switch
        {
            LargePlaneItemConfigId => 7241,
            HugePlaneItemConfigId => 7242,
            _ => 226
        };
        return DispatchFurnitureByFuncIds(def, new[] { funcId }, world, role);
    }

    private static DispatchResult DispatchFurniture(TaskDef def, BattleLogicWorld world, LeadingRole role)
    {
        return DispatchFurnitureByFuncIds(def, GetCandidateFuncIds(def), world, role);
    }

    private static DispatchResult DispatchFurnitureByFuncIds(TaskDef def, int[] funcIds, BattleLogicWorld world, LeadingRole role)
    {
        var am = world._AgentManager;
        var srm = world._SmartRecommendManager;
        var cm = BaseSingleton<ConfigManager>.IsInstanceCreated ? BaseSingleton<ConfigManager>.Instance : null;
        if (am == null || srm == null || cm == null) return DispatchResult.Skip("系统未就绪");

        if (funcIds == null || funcIds.Length == 0) return DispatchResult.Skip("缺家具");

        if (def.NeedPower && HomeContext.IsPowerOff(world))
            return DispatchResult.Skip("未通电");

        int heroFloor = 0;
        try { heroFloor = am.GetAgentFloor(role.InstanceId); } catch { }
        Vector3 heroPos = RoutineSmartSort.ResolveAgentWorldPos(role);
        bool hasHeroPos = heroPos.sqrMagnitude > 0.001f;

        var allFurns = am.GetAllFurnitures();
        if (allFurns == null || allFurns.Count == 0) return DispatchResult.Skip("缺家具");

        Furniture bestFurn = null;
        Config_FurnitureFunc bestFfCfg = null;
        int bestFuncId = 0, bestFloor = 0, bestTier = int.MaxValue, bestFloorCost = int.MaxValue;
        float bestDistSq = float.MaxValue;
        Vector3 bestPos = Vector3.zero;
        Quaternion bestRot = Quaternion.identity;
        bool foundAnyFurniture = false, sawLocked = false, reachedDailyMax = false, sawUnreachable = false, itemEnsured = false;
        string lastLockTip = null;

        for (int i = 0; i < allFurns.Count; i++)
        {
            var f = allFurns[i];
            if (f == null || f.IsDead || (f.MapConfigId > 0 && !am.IsHomeMap(f.MapConfigId))) continue;
            Config_Furniture fCfg = null;
            try { cm._Config_Furniture_Dict?.TryGetValue(f.AgentConfigId, out fCfg); } catch { }
            if (fCfg?.FurnitureFunc == null || fCfg.FurnitureFunc.Count == 0) continue;

            int matchedFunc = MatchFuncId(fCfg.FurnitureFunc, funcIds, def.ExcludeFuncIds);
            if (matchedFunc == 0) continue;
            foundAnyFurniture = true;

            Config_FurnitureFunc ffCfg = null;
            try { cm._Config_FurnitureFunc_Dict?.TryGetValue(matchedFunc, out ffCfg); } catch { }
            if (ffCfg != null && ffCfg.DailyMax > 0
                && (GetGlobalDailyUsage(matchedFunc) >= ffCfg.DailyMax || GetFurnDailyUsage(f, matchedFunc) >= ffCfg.DailyMax))
            {
                reachedDailyMax = true;
                continue;
            }

            if (def.RequiredItemConfigId > 0 && def.RequiredItemCount > 0 && !itemEnsured)
            {
                itemEnsured = true;
                if (!ItemSourcer.EnsureItemsInBag(world, role.InstanceId, new[] { def.RequiredItemConfigId }, def.RequiredItemCount, out _, out int have, out var fail))
                {
                    var itemName = string.IsNullOrEmpty(def.RequiredItemName) ? "物品" : def.RequiredItemName;
                    return DispatchResult.Skip(fail == SourceFail.BagFull ? "背包已满" : $"缺{itemName}({have}/{def.RequiredItemCount})");
                }
            }

            var targetBtn = FindFuncButton(srm, f, matchedFunc);
            if (targetBtn == null) continue;
            if (targetBtn.IsLocked) { sawLocked = true; lastLockTip = targetBtn.LockTipText; continue; }

            try { if (!HomeScopeHelper.IsReachableContainer(f)) { sawUnreachable = true; continue; } } catch { }

            int floor = 0;
            try { floor = am.GetAgentFloor(f.InstanceId); } catch { }
            Vector3 pos = Vector3.zero;
            Quaternion rot = Quaternion.identity;
            try { SmartRecommendManager.ResolveFurnitureActionPos(world, f.InstanceId, fCfg, out pos, out rot); }
            catch (Exception e)
            {
                DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Dispatch] ResolvePos 失败 furn=0x{f.InstanceId:X}: {e.Message}");
                var ftc = AgentTools.GetAgentComponent<TransformComponent>(f);
                if (ftc?.transform != null) { pos = ftc.transform.position; rot = ftc.transform.rotation; }
            }

            Vector3 worldPos = pos.sqrMagnitude > 0.001f ? pos : RoutineSmartSort.ResolveAgentWorldPos(f);
            int tier = RoutineCatalog.GetFuncPriorityTier(def, matchedFunc);
            int floorCost = RoutineCatalog.FloorDistance(floor, heroFloor);
            float distSq = hasHeroPos ? (worldPos - heroPos).sqrMagnitude : 0f;
            bool better = tier < bestTier
                || (tier == bestTier && (floorCost < bestFloorCost || (floorCost == bestFloorCost && distSq < bestDistSq)));
            if (better)
            {
                bestTier = tier; bestFloorCost = floorCost; bestDistSq = distSq;
                bestFurn = f; bestFfCfg = ffCfg; bestFuncId = matchedFunc;
                bestFloor = floor; bestPos = pos; bestRot = rot;
            }
        }

        if (!foundAnyFurniture) return DispatchResult.Skip("缺家具");
        if (bestFurn == null)
        {
            if (sawUnreachable) return DispatchResult.Skip("无法到达");
            if (sawLocked) return MapLockTip(lastLockTip);
            if (reachedDailyMax) return DispatchResult.Skip("今日已达上限");
            return MapHiddenReason(cm, funcIds[0]);
        }

        var actionIds = bestFfCfg?.ActionIds;
        if (actionIds == null || actionIds.Count == 0 || actionIds[0] <= 0) return DispatchResult.Skip("条件不满足");

        int preGlobal = GetGlobalDailyUsage(bestFuncId);
        int preFurn = GetFurnDailyUsage(bestFurn, bestFuncId);
        try
        {
            long listId = DispatchOfficialFurnitureEvent(world, role, bestFloor, bestFuncId, actionIds, bestFurn.InstanceId, bestPos, bestRot);
            if (listId == 0) return DispatchResult.Skip("条件不满足");

            _verifyCtx = new StepVerifyCtx
            {
                TargetFurnId = bestFurn.InstanceId,
                TargetFuncId = bestFuncId,
                DailyMax = bestFfCfg?.DailyMax ?? 0,
                PreGlobalUsage = preGlobal,
                PreFurnUsage = preFurn,
                PreStamina = HomeContext.GetStamina(role)
            };
            DailyRoutinePlugin.Log?.LogInfo(
                $"[DailyRoutine.Dispatch] {def.Id} furn=0x{bestFurn.InstanceId:X} cfg={bestFurn.AgentConfigId} map={bestFurn.MapConfigId} floor={bestFloor} heroFloor={heroFloor} func={bestFuncId} act={actionIds[0]} pos=({bestPos.x:F1},{bestPos.y:F1},{bestPos.z:F1}) list={listId}");
            return DispatchResult.OkAction(listId);
        }
        catch (Exception e)
        {
            DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Dispatch] {def.Id} 官方事件派发异常: {e.Message}");
            return DispatchResult.Skip("派发失败");
        }
    }

    internal static long DispatchOfficialFurnitureEvent(
        BattleLogicWorld world, LeadingRole role, int targetFloor, int funcId,
        Il2CppSystem.Collections.Generic.List<int> actionIdList, long furnId, Vector3 pos, Quaternion rot)
    {
        if (world == null || role == null || actionIdList == null || actionIdList.Count == 0) return 0;
        var cache = AgentTools.GetAgentComponent<ActionCacheComponent>(role);
        if (cache != null) cache.PendingClickedFuncId = funcId;
        var arr = new Il2CppStructArray<int>(actionIdList.Count);
        for (int i = 0; i < actionIdList.Count; i++) arr[i] = actionIdList[i];
        EventDispatcherTools.NotifyGlobal(EnumNotify_MapJump.CrossFloorMainActionsRequest, targetFloor, arr, furnId, pos, rot);
        return world._ActionManager?.GetCurrentParentListIdForGm(role.InstanceId) ?? 0;
    }

    private static DispatchResult DispatchPet(TaskDef def, BattleLogicWorld world)
    {
        var pm = world._PetManager;
        if (pm == null || !PetManager.HasPet()) return DispatchResult.Skip("没养宠物");

        var petComp = pm.GetPetComponent();
        if (petComp == null || pm.IsPetBusyForApproach(petComp)) return DispatchResult.Skip("宠物忙碌");
        if (pm.IsOwnerMoraleDailyCapped()) return DispatchResult.Skip("今日已达上限");

        var petAgent = pm.GetPetAgent();
        var lead = world._AgentManager?.GetLeadingRole();
        if (petAgent == null || lead == null) return DispatchResult.Skip("宠物忙碌");

        var chip = new SmartRecommendItemData
        {
            RecommendType = SmartRecommendType.PetInteract,
            FurnitureLogicId = petAgent.InstanceId,
            FurnitureFuncId = def.PetKind,
            ActionName = def.Name
        };

        try
        {
            bool ok = SmartRecommendManager.TryExecutePetInteractChip(chip, world);
            if (!ok) return DispatchResult.Skip("今日已达上限");
            long listId = world._ActionManager?.GetCurrentParentListIdForGm(lead.InstanceId) ?? 0;
            _verifyCtx = new StepVerifyCtx { IsPet = true, PreStamina = HomeContext.GetStamina(lead) };
            return DispatchResult.OkAction(listId);
        }
        catch
        {
            return DispatchResult.Skip("宠物互动失败");
        }
    }

    private static DispatchResult DispatchCraftPaperPlane(string planeMode, BattleLogicWorld world, LeadingRole role)
        => CraftStepOps.DispatchCraftPaperPlane(planeMode, world, role);

    internal static bool IsStepCompleted(BattleLogicWorld world, long leadId, long parentListId, long toolTableFurnId)
    {
        if (toolTableFurnId != 0)
        {
            var ttm = world?._ToolTableManager;
            return ttm == null || ttm.GetToolTableState(toolTableFurnId) != HandMadeState.Making;
        }
        if (parentListId == 0) return true;
        var am = world?._ActionManager;
        return am == null || am.GetCurrentParentListIdForGm(leadId) != parentListId;
    }

    internal static bool IsCraftFlowActive => CraftStepOps.IsActive;
    internal static bool IsCraftDrivingUi => CraftStepOps.IsDrivingUi;

    internal static CraftTickStatus TickCraftFlow(BattleLogicWorld world, LeadingRole role, out string statusText, out string detail)
        => CraftStepOps.TickUiFlow(world, role, out statusText, out detail);

    internal static void CancelCraftFlow(BattleLogicWorld world) => CraftStepOps.CancelUiFlow(world);

    internal static bool VerifyStepCompleted(BattleLogicWorld world, LeadingRole role, float elapsedSec, out string doneDetail, out string failReason)
    {
        doneDetail = "已完成";
        failReason = null;
        var ctx = _verifyCtx;
        _verifyCtx = default;

        float postStam = HomeContext.GetStamina(role);
        if (ctx.TargetFurnId != 0 && ctx.TargetFuncId != 0)
        {
            if (ctx.DailyMax > 0)
            {
                int postGlobal = GetGlobalDailyUsage(ctx.TargetFuncId);
                var furn = world?._AgentManager?.GetAgent(ctx.TargetFurnId)?.TryCast<Furniture>();
                int postFurn = furn != null ? GetFurnDailyUsage(furn, ctx.TargetFuncId) : ctx.PreFurnUsage;
                var btn = furn != null ? FindFuncButton(world?._SmartRecommendManager, furn, ctx.TargetFuncId) : null;
                bool stillAvail = btn != null && !btn.IsLocked;
                if (postGlobal <= ctx.PreGlobalUsage && postFurn <= ctx.PreFurnUsage && stillAvail)
                {
                    DailyRoutinePlugin.Log?.LogWarning(
                        $"[DailyRoutine.Verify] 未结算 furn=0x{ctx.TargetFurnId:X} func={ctx.TargetFuncId} global={ctx.PreGlobalUsage}->{postGlobal} furn={ctx.PreFurnUsage}->{postFurn} stillAvail={stillAvail} elapsed={elapsedSec:F2}s");
                    failReason = "无法到达";
                    return false;
                }
            }
            else if (elapsedSec < 0.35f && Math.Abs(postStam - ctx.PreStamina) < 0.01f)
            {
                failReason = "无法到达";
                return false;
            }
        }
        else if (ctx.IsPet && elapsedSec < 0.35f && Math.Abs(postStam - ctx.PreStamina) < 0.01f)
        {
            failReason = "无法到达";
            return false;
        }
        return true;
    }

    private static BattleSelectBtnData FindFuncButton(SmartRecommendManager srm, Furniture f, int funcId)
    {
        if (srm == null || f == null) return null;
        try
        {
            var btns = srm.GetScanAvailableFuncs(f);
            if (btns == null) return null;
            for (int b = 0; b < btns.Count; b++)
            {
                var btn = btns[b];
                if (btn != null && btn.FurnitureFuncId == funcId) return btn;
            }
        }
        catch { }
        return null;
    }

    private static int GetGlobalDailyUsage(int funcId)
    {
        try
        {
            if (!FurnitureFuncGlobalUsage.IsReady) return 0;
            return FurnitureFuncGlobalUsage.GetDailyUsage(FurnitureFuncDailyShare.LedgerFuncId(funcId));
        }
        catch { return 0; }
    }

    private static int GetFurnDailyUsage(Furniture f, int funcId)
    {
        try
        {
            var dict = AgentTools.GetAgentComponent<FurnitureFuncCDComponent>(f)?.GetDailyUsageDict();
            return dict != null && dict.TryGetValue(funcId, out int cnt) ? cnt : 0;
        }
        catch { return 0; }
    }

    private static int MatchFuncId(Il2CppSystem.Collections.Generic.List<int> furnFuncs, int[] want, int[] exclude)
    {
        for (int i = 0; i < furnFuncs.Count; i++)
        {
            int fid = furnFuncs[i];
            if (exclude != null && Array.IndexOf(exclude, fid) >= 0) continue;
            if (Array.IndexOf(want, fid) >= 0) return fid;
        }
        return 0;
    }

    private static DispatchResult MapLockTip(string tip)
    {
        if (string.IsNullOrEmpty(tip)) return DispatchResult.Skip("条件不满足");
        if (tip.Contains("精力", StringComparison.Ordinal))
            return DispatchResult.LowStam(tip.Length <= 10 ? tip : "精力未达门槛");
        if (tip.Contains("饱腹", StringComparison.Ordinal)) return DispatchResult.Skip("饱腹不足");
        if (tip.Contains("电", StringComparison.Ordinal)) return DispatchResult.Skip("未通电");
        if (tip.Contains("纸", StringComparison.Ordinal)) return DispatchResult.Skip("缺纸片");
        if (tip.Contains("冷", StringComparison.Ordinal)) return DispatchResult.Skip("冷却中");
        if (tip.Contains("上限", StringComparison.Ordinal) || tip.Contains("明日", StringComparison.Ordinal) || tip.Contains("今天", StringComparison.Ordinal))
            return DispatchResult.Skip("今日已达上限");
        return DispatchResult.Skip("条件不满足");
    }

    private static DispatchResult MapHiddenReason(ConfigManager cm, int funcId)
    {
        try
        {
            Config_FurnitureFunc row = null;
            cm._Config_FurnitureFunc_Dict?.TryGetValue(funcId, out row);
            if (row != null)
            {
                if (row.DailyMax > 0) return DispatchResult.Skip("今日已达上限");
                if (row.FunCD > 0) return DispatchResult.Skip("冷却中");
            }
        }
        catch { }
        return DispatchResult.Skip("今日已达上限");
    }
}
