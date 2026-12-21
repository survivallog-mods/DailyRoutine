using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;

namespace SurvivalLog.DailyRoutine;

internal static class RoutineSmartSort
{
    internal static List<string> ComputeOrder(BattleLogicWorld world, LeadingRole role, out int locatedCount)
    {
        locatedCount = 0;
        var locs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal);
        if (world == null || role == null) return RoutineCatalog.NormalizeOrder(null);

        var am = world._AgentManager;
        var cm = BaseSingleton<ConfigManager>.IsInstanceCreated ? BaseSingleton<ConfigManager>.Instance : null;
        int heroFloor = 0;
        try { heroFloor = am != null ? am.GetAgentFloor(role.InstanceId) : 0; } catch { }
        var heroTc = AgentTools.GetAgentComponent<TransformComponent>(role);
        Vector3 heroPos = heroTc?.transform != null ? heroTc.transform.position : Vector3.zero;
        var allFurns = am?.GetAllFurnitures();

        for (int i = 0; i < RoutineCatalog.All.Count; i++)
        {
            var def = RoutineCatalog.All[i];
            bool found = false;
            int floor = heroFloor;
            Vector3 pos = Vector3.zero;

            switch (def.Kind)
            {
                case TaskKind.FurnitureFunc:
                case TaskKind.PlayPaperPlane:
                    found = TryFindNearestFurniturePoint(world, am, cm, allFurns, def, heroFloor, heroPos, out floor, out pos);
                    break;
                case TaskKind.CraftPaperPlane:
                    found = TryFindWorkbenchPoint(world, am, cm, role, out floor, out pos);
                    break;
                case TaskKind.PetInteract:
                    found = TryFindPetPoint(world, am, out floor, out pos);
                    break;
            }

            if (found) locatedCount++;
            locs[def.Id] = new RoutineCatalog.TaskPoint(def.Id, found, floor, pos.x, pos.z);
        }

        var ordered = RoutineCatalog.PlanSmartOrder(locs, heroFloor, heroPos.x, heroPos.z);
        DailyRoutinePlugin.Log?.LogInfo(
            $"[DailyRoutine.Sort] 智能排序完成 hero=F{heroFloor}({heroPos.x:F1},{heroPos.z:F1}) located={locatedCount}/17 order={string.Join(",", ordered)}");
        return ordered;
    }

    private static bool TryFindNearestFurniturePoint(
        BattleLogicWorld world, AgentManager am, ConfigManager cm,
        Il2CppSystem.Collections.Generic.List<Furniture> allFurns, TaskDef def,
        int heroFloor, Vector3 heroPos, out int bestFloor, out Vector3 bestPos)
    {
        bestFloor = heroFloor; bestPos = Vector3.zero;
        if (am == null || cm == null || allFurns == null || allFurns.Count == 0) return false;
        var funcIds = ActionDispatch.GetCandidateFuncIdsForSort(def);
        if (funcIds == null || funcIds.Length == 0) return false;

        bool found = false;
        int bestFloorCost = int.MaxValue;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < allFurns.Count; i++)
        {
            var f = allFurns[i];
            if (f == null || f.IsDead || (f.MapConfigId > 0 && !am.IsHomeMap(f.MapConfigId))) continue;
            Config_Furniture cfg = null;
            try { cm._Config_Furniture_Dict?.TryGetValue(f.AgentConfigId, out cfg); } catch { }
            if (cfg?.FurnitureFunc == null || cfg.FurnitureFunc.Count == 0) continue;
            if (!HasAnyMatchingFunc(cfg.FurnitureFunc, funcIds, def.ExcludeFuncIds)) continue;
            try { if (!HomeScopeHelper.IsReachableContainer(f)) continue; } catch { }

            int floor = 0;
            try { floor = am.GetAgentFloor(f.InstanceId); } catch { }
            Vector3 pos = ResolvePos(world, f, cfg);
            int floorCost = Math.Abs(floor - heroFloor);
            float distSq = (pos - heroPos).sqrMagnitude;
            if (floorCost < bestFloorCost || (floorCost == bestFloorCost && distSq < bestDistSq))
            {
                bestFloorCost = floorCost; bestDistSq = distSq;
                bestFloor = floor; bestPos = pos; found = true;
            }
        }
        return found;
    }

    private static bool TryFindWorkbenchPoint(
        BattleLogicWorld world, AgentManager am, ConfigManager cm, LeadingRole role, out int bestFloor, out Vector3 bestPos)
    {
        bestFloor = 0; bestPos = Vector3.zero;
        var ttm = world._ToolTableManager;
        var map = ttm?.ToolTableMap;
        var fd = cm?._Config_Furniture_Dict;
        if (am == null || map == null || fd == null) return false;

        int heroFloor = 0;
        try { heroFloor = am.GetAgentFloor(role.InstanceId); } catch { }
        var heroTc = AgentTools.GetAgentComponent<TransformComponent>(role);
        Vector3 heroPos = heroTc?.transform != null ? heroTc.transform.position : Vector3.zero;

        bool found = false;
        int bestScore = int.MaxValue;
        float bestDistSq = float.MaxValue;
        foreach (var kv in map)
        {
            if (kv.Value == null) continue;
            var furn = am.GetAgent(kv.Key)?.TryCast<Furniture>();
            if (furn == null || furn.IsDead || (furn.MapConfigId > 0 && !am.IsHomeMap(furn.MapConfigId))) continue;
            if (!fd.TryGetValue(furn.AgentConfigId, out var cfg) || cfg == null || cfg.BagId <= 0) continue;
            try { if (!HomeScopeHelper.IsReachableContainer(furn)) continue; } catch { }

            int floor = 0;
            try { floor = am.GetAgentFloor(kv.Key); } catch { }
            Vector3 pos = ResolvePos(world, furn, cfg);
            string nm = cfg.Name_Local ?? cfg.Name ?? "";
            bool hasCraft = cfg.FurnitureFunc != null && cfg.FurnitureFunc.Contains(CraftBenchOps.CraftFuncId);
            bool isBench = nm.Contains("工具台", StringComparison.Ordinal) || nm.Contains("工作台", StringComparison.Ordinal);
            int typeScore = hasCraft && isBench ? 0 : (hasCraft ? 20 : 40);
            int score = typeScore + Math.Abs(floor - heroFloor) * 5;
            float distSq = (pos - heroPos).sqrMagnitude;
            if (score < bestScore || (score == bestScore && distSq < bestDistSq))
            {
                bestScore = score; bestDistSq = distSq;
                bestFloor = floor; bestPos = pos; found = true;
            }
        }
        return found;
    }

    private static bool TryFindPetPoint(BattleLogicWorld world, AgentManager am, out int floor, out Vector3 pos)
    {
        floor = 0; pos = Vector3.zero;
        try
        {
            var pm = world._PetManager;
            if (pm == null || !PetManager.HasPet()) return false;
            var pet = pm.GetPetAgent();
            if (pet == null) return false;
            floor = am != null ? am.GetAgentFloor(pet.InstanceId) : 0;
            var tc = AgentTools.GetAgentComponent<TransformComponent>(pet);
            if (tc?.transform == null) return false;
            pos = tc.transform.position;
            return true;
        }
        catch { return false; }
    }

    private static bool HasAnyMatchingFunc(Il2CppSystem.Collections.Generic.List<int> furnFuncs, int[] want, int[] exclude)
    {
        for (int i = 0; i < furnFuncs.Count; i++)
        {
            int fid = furnFuncs[i];
            if (exclude != null && Array.IndexOf(exclude, fid) >= 0) continue;
            if (Array.IndexOf(want, fid) >= 0) return true;
        }
        return false;
    }

    private static Vector3 ResolvePos(BattleLogicWorld world, Furniture f, Config_Furniture cfg)
    {
        try
        {
            SmartRecommendManager.ResolveFurnitureActionPos(world, f.InstanceId, cfg, out var pos, out _);
            return pos;
        }
        catch
        {
            var ftc = AgentTools.GetAgentComponent<TransformComponent>(f);
            return ftc?.transform != null ? ftc.transform.position : Vector3.zero;
        }
    }
}
