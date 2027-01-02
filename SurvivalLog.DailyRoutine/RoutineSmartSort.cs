using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;

namespace SurvivalLog.DailyRoutine;

internal static class RoutineSmartSort
{
    internal static Dictionary<string, RoutineCatalog.TaskPoint> ScanHomeLocations(
        BattleLogicWorld world, LeadingRole role,
        out int heroFloor, out Vector3 heroPos, out int locatedCount, out HashSet<string> missingIds)
    {
        heroFloor = 0;
        heroPos = Vector3.zero;
        locatedCount = 0;
        missingIds = new HashSet<string>(StringComparer.Ordinal);
        var locs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal);
        if (world == null || role == null) return locs;

        var am = world._AgentManager;
        var cm = BaseSingleton<ConfigManager>.IsInstanceCreated ? BaseSingleton<ConfigManager>.Instance : null;
        try { heroFloor = am != null ? am.GetAgentFloor(role.InstanceId) : 0; } catch { }
        heroPos = ResolveAgentWorldPos(role);
        var allFurns = am?.GetAllFurnitures();

        for (int i = 0; i < RoutineCatalog.All.Count; i++)
        {
            var def = RoutineCatalog.All[i];
            bool found = false;
            int floor = heroFloor;
            int durSec = def.DefaultDurationSec;
            Vector3 pos = Vector3.zero;

            switch (def.Kind)
            {
                case TaskKind.FurnitureFunc:
                case TaskKind.PlayPaperPlane:
                    found = TryFindNearestFurniturePoint(world, am, cm, allFurns, def, heroFloor, heroPos, out floor, out pos, out int matchedFunc);
                    if (found) durSec = ResolveActionDurationSec(cm, matchedFunc, def.DefaultDurationSec);
                    break;
                case TaskKind.CraftPaperPlane:
                    found = TryFindWorkbenchPoint(world, am, cm, role, out floor, out pos);
                    if (found) durSec = ResolveActionDurationSec(cm, CraftBenchOps.CraftFuncId, def.DefaultDurationSec);
                    break;
                case TaskKind.PetInteract:
                    found = TryFindPetPoint(world, am, heroFloor, heroPos, out floor, out pos);
                    break;
            }

            if (found) locatedCount++;
            else missingIds.Add(def.Id);
            locs[def.Id] = new RoutineCatalog.TaskPoint(def.Id, found, floor, pos.x, pos.z, durSec);
        }

        return locs;
    }

    internal static HashSet<string> ScanMissingIds(BattleLogicWorld world, LeadingRole role)
    {
        ScanHomeLocations(world, role, out _, out _, out _, out var missingIds);
        return missingIds;
    }

    internal static List<string> ApplySmartSort(
        BattleLogicWorld world, LeadingRole role,
        out int locatedCount, out int missingCount, out int autoDisabled, out int autoRestored, out HashSet<string> missingIds)
    {
        var locs = ScanHomeLocations(world, role, out int heroFloor, out var heroPos, out locatedCount, out missingIds);
        missingCount = missingIds.Count;
        var prevEnabled = RoutineCatalog.NormalizeEnabled(DailyRoutinePlugin.CfgEnabledIdsCsv.Value);
        var manualDisabled = RoutineCatalog.NormalizeIdSet(DailyRoutinePlugin.CfgManualDisabledIdsCsv.Value);
        var nextEnabled = RoutineCatalog.ResolveSmartEnabled(locs, manualDisabled, prevEnabled, out autoDisabled, out autoRestored);
        var ordered = RoutineCatalog.PlanSmartOrder(locs, heroFloor, heroPos.x, heroPos.z, nextEnabled);

        DailyRoutinePlugin.CfgOrderCsv.Value = string.Join(",", ordered);
        DailyRoutinePlugin.CfgEnabledIdsCsv.Value = string.Join(",", ordered.Where(nextEnabled.Contains));
        DailyRoutinePlugin.SaveConfig();

        DailyRoutinePlugin.Log?.LogInfo(
            $"[DailyRoutine.Sort] 智能排序完成 hero=F{heroFloor}({heroPos.x:F1},{heroPos.z:F1}) located={locatedCount}/{RoutineCatalog.All.Count} missing={missingCount} autoOff={autoDisabled} autoOn={autoRestored} manualOff={manualDisabled.Count}");
        var routeDesc = string.Join(" -> ", ordered.Where(nextEnabled.Contains).Select(id =>
            locs.TryGetValue(id, out var p) ? $"{id}(F{p.Floor},{p.X:F1},{p.Z:F1},{p.DurationSec}s)" : id));
        DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Sort] 路线({nextEnabled.Count}): {routeDesc}");
        return ordered;
    }

    private static bool TryFindNearestFurniturePoint(
        BattleLogicWorld world, AgentManager am, ConfigManager cm,
        Il2CppSystem.Collections.Generic.List<Furniture> allFurns, TaskDef def,
        int heroFloor, Vector3 heroPos, out int bestFloor, out Vector3 bestPos, out int bestFuncId)
    {
        bestFloor = heroFloor; bestPos = Vector3.zero; bestFuncId = 0;
        if (am == null || cm == null || allFurns == null || allFurns.Count == 0) return false;
        var funcIds = ActionDispatch.GetCandidateFuncIdsForSort(def);
        if (funcIds == null || funcIds.Length == 0) return false;

        bool found = false;
        int bestTier = int.MaxValue;
        int bestFloorCost = int.MaxValue;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < allFurns.Count; i++)
        {
            var f = allFurns[i];
            if (f == null || f.IsDead || (f.MapConfigId > 0 && !am.IsHomeMap(f.MapConfigId))) continue;
            Config_Furniture cfg = null;
            try { cm._Config_Furniture_Dict?.TryGetValue(f.AgentConfigId, out cfg); } catch { }
            if (cfg?.FurnitureFunc == null || cfg.FurnitureFunc.Count == 0) continue;
            int matchedFunc = FindMatchingFunc(cfg.FurnitureFunc, funcIds, def.ExcludeFuncIds);
            if (matchedFunc == 0) continue;
            try { if (!HomeScopeHelper.IsReachableContainer(f)) continue; } catch { }

            int tier = RoutineCatalog.GetFuncPriorityTier(def, matchedFunc);
            int floor = 0;
            try { floor = am.GetAgentFloor(f.InstanceId); } catch { }
            Vector3 pos = ResolveWorldPos(world, f, cfg);
            int floorCost = RoutineCatalog.FloorDistance(floor, heroFloor);
            float distSq = (pos - heroPos).sqrMagnitude;
            bool better = tier < bestTier
                || (tier == bestTier && (floorCost < bestFloorCost || (floorCost == bestFloorCost && distSq < bestDistSq)));
            if (better)
            {
                bestTier = tier; bestFloorCost = floorCost; bestDistSq = distSq;
                bestFloor = floor; bestPos = pos; bestFuncId = matchedFunc; found = true;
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
        Vector3 heroPos = ResolveAgentWorldPos(role);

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
            Vector3 pos = ResolveWorldPos(world, furn, cfg);
            string nm = cfg.Name_Local ?? cfg.Name ?? "";
            bool hasCraft = cfg.FurnitureFunc != null && cfg.FurnitureFunc.Contains(CraftBenchOps.CraftFuncId);
            bool isBench = nm.Contains("工具台", StringComparison.Ordinal) || nm.Contains("工作台", StringComparison.Ordinal);
            int typeScore = hasCraft && isBench ? 0 : (hasCraft ? 20 : 40);
            int score = typeScore + RoutineCatalog.FloorDistance(floor, heroFloor) * 5;
            float distSq = (pos - heroPos).sqrMagnitude;
            if (score < bestScore || (score == bestScore && distSq < bestDistSq))
            {
                bestScore = score; bestDistSq = distSq;
                bestFloor = floor; bestPos = pos; found = true;
            }
        }
        return found;
    }

    private static bool TryFindPetPoint(
        BattleLogicWorld world, AgentManager am, int heroFloor, Vector3 heroPos, out int floor, out Vector3 pos)
    {
        floor = heroFloor; pos = heroPos;
        try
        {
            var pm = world._PetManager;
            if (pm == null || !PetManager.HasPet()) return false;
            var pet = pm.GetPetAgent();
            if (pet == null) return true;
            floor = am != null ? am.GetAgentFloor(pet.InstanceId) : heroFloor;
            var petPos = ResolveAgentWorldPos(pet);
            if (petPos.sqrMagnitude > 0.001f) pos = petPos;
            return true;
        }
        catch { return false; }
    }

    private static int FindMatchingFunc(Il2CppSystem.Collections.Generic.List<int> furnFuncs, int[] want, int[] exclude)
    {
        for (int i = 0; i < furnFuncs.Count; i++)
        {
            int fid = furnFuncs[i];
            if (exclude != null && Array.IndexOf(exclude, fid) >= 0) continue;
            if (Array.IndexOf(want, fid) >= 0) return fid;
        }
        return 0;
    }

    private static int ResolveActionDurationSec(ConfigManager cm, int funcId, int fallbackSec)
    {
        if (cm == null || funcId <= 0) return fallbackSec;
        try
        {
            Config_FurnitureFunc ff = null;
            cm._Config_FurnitureFunc_Dict?.TryGetValue(funcId, out ff);
            if (ff?.ActionIds == null || ff.ActionIds.Count == 0) return fallbackSec;
            Config_Action act = null;
            cm._Config_Action_Dict?.TryGetValue(ff.ActionIds[0], out act);
            if (act != null && act.During > 0f) return Math.Max(1, (int)MathF.Ceiling(act.During));
        }
        catch { }
        return fallbackSec;
    }

    internal static Vector3 ResolveAgentWorldPos(BaseAgent agent)
    {
        if (agent == null) return Vector3.zero;
        try
        {
            var tc = AgentTools.GetAgentComponent<TransformComponent>(agent);
            if (tc == null) return Vector3.zero;
            var p = tc.Position;
            if (p.sqrMagnitude > 0.001f) return p;
            if (tc.transform != null && tc.transform.position.sqrMagnitude > 0.001f) return tc.transform.position;
            return tc.BirthPos;
        }
        catch { return Vector3.zero; }
    }

    internal static Vector3 ResolveWorldPos(BattleLogicWorld world, Furniture f, Config_Furniture cfg)
    {
        try
        {
            SmartRecommendManager.ResolveFurnitureActionPos(world, f.InstanceId, cfg, out var actPos, out _);
            if (actPos.sqrMagnitude > 0.001f) return actPos;
        }
        catch { }
        return ResolveAgentWorldPos(f);
    }
}
