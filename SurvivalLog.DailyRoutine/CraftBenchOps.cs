using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;

namespace SurvivalLog.DailyRoutine;

internal static class CraftBenchOps
{
    internal const int CraftFuncId = 37;

    internal static void ResolveOpenAction(ConfigManager cm, SmartRecommendManager srm, Furniture benchFurn, out int funcId, out Il2CppSystem.Collections.Generic.List<int> actionIds)
    {
        funcId = CraftFuncId;
        actionIds = null;
        try
        {
            Config_FurnitureFunc ff = null;
            cm._Config_FurnitureFunc_Dict?.TryGetValue(CraftFuncId, out ff);
            if (ff?.ActionIds != null && ff.ActionIds.Count > 0) actionIds = ff.ActionIds;
        }
        catch { }
        if (actionIds != null || srm == null || benchFurn == null) return;
        try
        {
            var btns = srm.GetScanAvailableFuncs(benchFurn);
            if (btns == null) return;
            for (int i = 0; i < btns.Count; i++)
            {
                var b = btns[i];
                if (b == null || b.IsLocked) continue;
                bool match = b.FurnitureFuncId == CraftFuncId || (!string.IsNullOrEmpty(b.BtnName) && b.BtnName.Contains("制作", StringComparison.Ordinal));
                if (!match) continue;
                Config_FurnitureFunc ff = null;
                cm._Config_FurnitureFunc_Dict?.TryGetValue(b.FurnitureFuncId, out ff);
                if (ff?.ActionIds != null && ff.ActionIds.Count > 0) { funcId = b.FurnitureFuncId; actionIds = ff.ActionIds; return; }
            }
        }
        catch { }
    }

    internal static void MoveStackedProductToBag(ItemManager im, long furnId, long leadId, int configId, int remain)
    {
        var list = im.GetItemDataList(furnId);
        if (list == null) return;
        var snap = new List<(long Id, int Cnt)>();
        for (int i = 0; i < list.Count; i++)
        {
            var it = list[i];
            if (it != null && it.InstanceId != 0 && it.ItemConfigId == configId && !it.Locked)
                snap.Add((it.InstanceId, Math.Max(1, it.ItemCount)));
        }
        for (int i = 0; i < snap.Count && remain > 0; i++)
        {
            var (id, cnt) = snap[i];
            if (cnt <= remain)
                try { if (im.TryQuickMoveItem(id, furnId, leadId, true, false)) remain -= cnt; } catch { }
            else
                try
                {
                    ItemData placed = null;
                    im.TrySplitStackTo(id, furnId, leadId, remain, new Il2CppSystem.Nullable<Vector2Int>(), true, out placed);
                    if (placed != null && placed.InstanceId != 0) remain = 0;
                }
                catch { }
        }
    }

    internal static List<long> CollectNewProductIds(ItemManager im, long ownerId, int configId, HashSet<long> preProductIds)
    {
        var ids = new List<long>();
        var list = im.GetItemDataList(ownerId);
        if (list == null) return ids;
        for (int i = 0; i < list.Count; i++)
        {
            var it = list[i];
            if (it != null && it.InstanceId != 0 && it.ItemConfigId == configId && !preProductIds.Contains(it.InstanceId))
                ids.Add(it.InstanceId);
        }
        return ids;
    }

    internal static void SnapshotProductIds(ItemManager im, long ownerId, int configId, HashSet<long> target)
    {
        try
        {
            var list = im?.GetItemDataList(ownerId);
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var it = list[i];
                if (it != null && it.InstanceId != 0 && it.ItemConfigId == configId) target.Add(it.InstanceId);
            }
        }
        catch { }
    }

    internal static int CountUnits(ItemManager im, long ownerId, int configId)
    {
        int sum = 0;
        try
        {
            var list = im?.GetItemDataList(ownerId);
            if (list == null) return 0;
            for (int i = 0; i < list.Count; i++)
            {
                var it = list[i];
                if (it != null && it.InstanceId != 0 && it.ItemConfigId == configId && !it.Locked) sum += Math.Max(1, it.ItemCount);
            }
        }
        catch { }
        return sum;
    }

    internal static int CountAvailablePaper(AgentManager am, ItemManager im, long leadId, int configId)
    {
        int total = CountUnits(im, leadId, configId);
        var seen = new HashSet<long> { leadId };
        try
        {
            var furns = am.GetFurnituresWithBag(am.GetHomeMapId(), true, true, false);
            if (furns == null) return total;
            for (int i = 0; i < furns.Count; i++)
            {
                var f = furns[i];
                if (f == null || f.IsDead || f.InstanceId == 0 || !seen.Add(f.InstanceId)) continue;
                bool excluded = false;
                try { excluded = ItemManager.IsExcludedFromCostPool(f.InstanceId); } catch { excluded = true; }
                if (!excluded) total += CountUnits(im, f.InstanceId, configId);
            }
        }
        catch { }
        return total;
    }

    internal static float FlatDist(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

    internal static bool FindIdleToolTable(
        BattleLogicWorld world, ToolTableManager ttm, AgentManager am, ConfigManager cm, LeadingRole role,
        out bool hasAnyTable, out bool sawUnreachable,
        out Furniture bestFurn, out int bestFloor, out string bestName, out Vector3 bestPos, out Quaternion bestRot)
    {
        hasAnyTable = false; sawUnreachable = false; bestFurn = null; bestFloor = 0; bestName = "";
        bestPos = Vector3.zero; bestRot = Quaternion.identity;
        var map = ttm.ToolTableMap; var fd = cm._Config_Furniture_Dict;
        if (map == null || fd == null) return false;
        int heroFloor = 0;
        try { heroFloor = role != null ? am.GetAgentFloor(role.InstanceId) : 0; } catch { }
        Vector3 heroPos = RoutineSmartSort.ResolveAgentWorldPos(role);
        bool hasHeroPos = heroPos.sqrMagnitude > 0.001f;

        int bestScore = int.MaxValue; float bestDistSq = float.MaxValue;
        foreach (var kv in map)
        {
            if (kv.Value == null) continue;
            var furn = am.GetAgent(kv.Key)?.TryCast<Furniture>();
            if (furn == null || furn.IsDead || (furn.MapConfigId > 0 && !am.IsHomeMap(furn.MapConfigId))) continue;
            if (!fd.TryGetValue(furn.AgentConfigId, out var cfg) || cfg == null || cfg.BagId <= 0) continue;
            hasAnyTable = true;
            if ((int)kv.Value.State != 0) continue;
            try { if (!HomeScopeHelper.IsReachableContainer(furn)) { sawUnreachable = true; continue; } } catch { }

            int floor = 0; try { floor = am.GetAgentFloor(kv.Key); } catch { }
            Vector3 pos = Vector3.zero; Quaternion rot = Quaternion.identity;
            try { SmartRecommendManager.ResolveFurnitureActionPos(world, furn.InstanceId, cfg, out pos, out rot); }
            catch { var ftc = AgentTools.GetAgentComponent<TransformComponent>(furn); if (ftc?.transform != null) { pos = ftc.transform.position; rot = ftc.transform.rotation; } }

            Vector3 worldPos = pos.sqrMagnitude > 0.001f ? pos : RoutineSmartSort.ResolveAgentWorldPos(furn);
            string nm = cfg.Name_Local ?? cfg.Name ?? "";
            bool hasCraftFunc = cfg.FurnitureFunc != null && cfg.FurnitureFunc.Contains(CraftFuncId);
            bool isBenchName = nm.Contains("工具台", StringComparison.Ordinal) || nm.Contains("工作台", StringComparison.Ordinal);
            int typeScore = hasCraftFunc && isBenchName ? 0 : (hasCraftFunc ? 20 : 40);
            int score = typeScore + RoutineCatalog.FloorDistance(floor, heroFloor) * 5;
            float distSq = hasHeroPos ? (worldPos - heroPos).sqrMagnitude : 0f;
            if (score < bestScore || (score == bestScore && distSq < bestDistSq))
            {
                bestScore = score; bestDistSq = distSq;
                bestFurn = furn; bestFloor = floor; bestName = nm; bestPos = pos; bestRot = rot;
            }
        }
        return bestFurn != null;
    }
}
