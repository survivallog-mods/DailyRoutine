using System;
using System.Collections.Generic;
using System.Linq;

namespace SurvivalLog.DailyRoutine;

public static partial class RoutineCatalog
{
    public static int FloorDistance(int floorA, int floorB)
    {
        if (floorA == floorB) return 0;
        return Math.Max(1, Math.Abs(FloorRank(floorA) - FloorRank(floorB)));
    }

    private static int FloorRank(int floor) => floor == 101 ? -1 : (floor == 1 ? 0 : (floor == 102 ? 1 : floor));

    public readonly struct TaskPoint
    {
        public readonly string Id;
        public readonly bool Found;
        public readonly int Floor, DurationSec;
        public readonly float X, Z;

        public TaskPoint(string id, bool found, int floor, float x, float z, int durationSec = 0)
        {
            Id = id; Found = found; Floor = floor; X = x; Z = z; DurationSec = durationSec;
        }
    }

    public static List<string> PlanSmartOrder(
        IReadOnlyDictionary<string, TaskPoint> locations, int startFloor, float startX, float startZ,
        ISet<string> enabledIds = null)
    {
        var result = new List<string>(All.Count);
        var emitted = new HashSet<string>(StringComparer.Ordinal);
        int curFloor = startFloor;
        float curX = startX, curZ = startZ;

        var buffPool = new List<TaskPoint>();
        var moralePool = new List<TaskPoint>();
        var zeroPool = new List<TaskPoint>();
        var disabledFound = new List<TaskPoint>();
        var missingBuff = new List<string>();
        var missingOther = new List<string>();

        for (int i = 0; i < All.Count; i++)
        {
            var def = All[i];
            TaskPoint pt = default;
            bool found = locations != null && locations.TryGetValue(def.Id, out pt) && pt.Found;
            if (!found)
            {
                if (def.GrantsMoraleBuff) missingBuff.Add(def.Id);
                else missingOther.Add(def.Id);
                continue;
            }
            if (enabledIds != null && !enabledIds.Contains(def.Id)) { disabledFound.Add(pt); continue; }
            if (def.GrantsMoraleBuff) buffPool.Add(pt);
            else if (def.BenefitsFromMoraleBuff) moralePool.Add(pt);
            else zeroPool.Add(pt);
        }

        bool needPlanePrereq = moralePool.Any(p => p.Id == "play_paper_plane")
                            && zeroPool.Any(p => p.Id == "craft_paper_plane");
        bool needSofaPrereq = moralePool.Any(p => p.Id == "relax_sofa");
        string promoteMode = needPlanePrereq ? "plane" : (needSofaPrereq ? "sofa" : "");
        if (needPlanePrereq || needSofaPrereq) PromoteTask(zeroPool, moralePool, "draw_tissue");
        if (needPlanePrereq) PromoteTask(zeroPool, moralePool, "craft_paper_plane");

        var zeroLow = new List<TaskPoint>();
        var zeroHigh = new List<TaskPoint>();
        for (int i = 0; i < zeroPool.Count; i++)
        {
            if ((Find(zeroPool[i].Id)?.StaminaCost ?? 0) > 5) zeroHigh.Add(zeroPool[i]);
            else zeroLow.Add(zeroPool[i]);
        }

        var moraleSet = new HashSet<string>(moralePool.Select(p => p.Id), StringComparer.Ordinal);
        var zeroLowSet = new HashSet<string>(zeroLow.Select(p => p.Id), StringComparer.Ordinal);
        int buffRemain = 0;

        if (buffPool.Count > 0)
        {
            Emit(TakeNearest(buffPool, curFloor, curX, curZ, null));
            buffRemain = MoraleBuffDurationSec;
        }

        while (moralePool.Count > 0)
        {
            int remMoraleDur = SumDurations(moralePool);
            bool hasSameFloorMorale = moralePool.Any(p => p.Floor == curFloor && CanRunInPool(p.Id, moraleSet, emitted));

            if (!hasSameFloorMorale)
            {
                if (remMoraleDur <= MoraleBuffDurationSec)
                {
                    int localBuffIdx = PickNearestIndex(buffPool, curFloor, curX, curZ, b => b.Floor == curFloor);
                    if (localBuffIdx >= 0)
                    {
                        var b = buffPool[localBuffIdx];
                        buffPool.RemoveAt(localBuffIdx);
                        Emit(b);
                        buffRemain = MoraleBuffDurationSec;
                        continue;
                    }
                }
                int localZeroDur = SumDurations(zeroLow, curFloor);
                if (localZeroDur > 0 && (buffRemain <= 0 || remMoraleDur + localZeroDur <= buffRemain))
                {
                    int localZeroIdx = PickNearestIndex(zeroLow, curFloor, curX, curZ,
                        z => z.Floor == curFloor && CanRunInPool(z.Id, zeroLowSet, emitted));
                    if (localZeroIdx >= 0)
                    {
                        var z = zeroLow[localZeroIdx];
                        zeroLow.RemoveAt(localZeroIdx);
                        Emit(z);
                        if (buffRemain > 0) buffRemain = Math.Max(0, buffRemain - ResolveDuration(z));
                        continue;
                    }
                }
            }

            int nextIdx = -1;
            if (buffRemain > 0 || buffPool.Count > 0)
            {
                int totalBuffCap = buffRemain + SumRelayCapacity(buffPool);
                bool stayOnFloor = hasSameFloorMorale && remMoraleDur <= totalBuffCap;
                int minTier = FindMinEligibleTier(moralePool, moraleSet, emitted, promoteMode, stayOnFloor ? curFloor : (int?)null);
                Func<TaskPoint, bool> matchTier = pt =>
                    CanRunInPool(pt.Id, moraleSet, emitted)
                    && (!stayOnFloor || pt.Floor == curFloor)
                    && DurationTier(pt, promoteMode) == minTier;

                if (buffPool.Count > 0)
                {
                    int relayIdx = PickNearestIndex(buffPool, curFloor, curX, curZ, null);
                    var relayPt = buffPool[relayIdx];
                    int budget = buffRemain - ResolveDuration(relayPt);
                    nextIdx = PickNearestIndex(moralePool, curFloor, curX, curZ, pt => matchTier(pt) && ResolveDuration(pt) <= budget);
                    if (nextIdx < 0 && stayOnFloor && relayPt.Floor != curFloor)
                        nextIdx = PickNearestIndex(moralePool, curFloor, curX, curZ, pt => matchTier(pt) && ResolveDuration(pt) <= buffRemain);
                    if (nextIdx < 0 && buffRemain < MoraleBuffDurationSec)
                    {
                        buffPool.RemoveAt(relayIdx);
                        Emit(relayPt);
                        buffRemain = MoraleBuffDurationSec;
                        continue;
                    }
                    if (nextIdx < 0) nextIdx = PickNearestIndex(moralePool, curFloor, curX, curZ, matchTier);
                }
                else
                {
                    nextIdx = PickNearestIndex(moralePool, curFloor, curX, curZ, pt => matchTier(pt) && ResolveDuration(pt) <= buffRemain);
                    if (nextIdx < 0) nextIdx = PickNearestIndex(moralePool, curFloor, curX, curZ, matchTier);
                }
            }

            if (nextIdx < 0)
                nextIdx = PickNearestIndex(moralePool, curFloor, curX, curZ, pt => CanRunInPool(pt.Id, moraleSet, emitted));
            if (nextIdx < 0) nextIdx = 0;

            var chosen = moralePool[nextIdx];
            moralePool.RemoveAt(nextIdx);
            Emit(chosen);
            if (buffRemain > 0) buffRemain = Math.Max(0, buffRemain - ResolveDuration(chosen));
        }

        while (buffPool.Count > 0) Emit(TakeNearest(buffPool, curFloor, curX, curZ, null));
        while (zeroLow.Count > 0) Emit(TakeNearest(zeroLow, curFloor, curX, curZ, pt => CanRunInPool(pt.Id, zeroLowSet, emitted)));
        while (zeroHigh.Count > 0) Emit(TakeNearest(zeroHigh, curFloor, curX, curZ, null));

        var disabledSet = new HashSet<string>(disabledFound.Select(p => p.Id), StringComparer.Ordinal);
        while (disabledFound.Count > 0) Emit(TakeNearest(disabledFound, curFloor, curX, curZ, pt => CanRunInPool(pt.Id, disabledSet, emitted)));

        result.AddRange(missingBuff);
        result.AddRange(missingOther);
        return result;

        void Emit(TaskPoint pt)
        {
            result.Add(pt.Id);
            emitted.Add(pt.Id);
            curFloor = pt.Floor;
            curX = pt.X;
            curZ = pt.Z;
        }
    }

    private static int SumDurations(List<TaskPoint> pool, int? onlyFloor = null)
    {
        int sum = 0;
        for (int i = 0; i < pool.Count; i++)
            if (!onlyFloor.HasValue || pool[i].Floor == onlyFloor.Value) sum += ResolveDuration(pool[i]);
        return sum;
    }

    private static int SumRelayCapacity(List<TaskPoint> buffPool)
    {
        int sum = 0;
        for (int i = 0; i < buffPool.Count; i++)
            sum += Math.Max(0, MoraleBuffDurationSec - ResolveDuration(buffPool[i]));
        return sum;
    }

    private static int FindMinEligibleTier(List<TaskPoint> pool, HashSet<string> poolSet, HashSet<string> emitted, string promoteMode, int? onlyFloor)
    {
        int best = int.MaxValue;
        for (int i = 0; i < pool.Count; i++)
        {
            var pt = pool[i];
            if (onlyFloor.HasValue && pt.Floor != onlyFloor.Value) continue;
            if (!CanRunInPool(pt.Id, poolSet, emitted)) continue;
            int t = DurationTier(pt, promoteMode);
            if (t < best) best = t;
        }
        return best == int.MaxValue ? 0 : best;
    }

    private static int DurationTier(TaskPoint pt, string promoteMode)
    {
        if (pt.Id == "draw_tissue" && promoteMode == "sofa") return 1;
        if (pt.Id == "draw_tissue" || pt.Id == "craft_paper_plane") return 0;
        int dur = ResolveDuration(pt);
        if (dur <= 1800) return 0;
        if (dur <= 3600) return 1;
        return 2;
    }

    private static void PromoteTask(List<TaskPoint> from, List<TaskPoint> to, string id)
    {
        for (int i = 0; i < from.Count; i++)
        {
            if (from[i].Id == id)
            {
                to.Add(from[i]);
                from.RemoveAt(i);
                return;
            }
        }
    }

    private static bool CanRunInPool(string id, HashSet<string> poolSet, HashSet<string> emitted)
    {
        if (id == "craft_paper_plane" && poolSet.Contains("draw_tissue") && !emitted.Contains("draw_tissue"))
            return false;
        if (id == "play_paper_plane" && poolSet.Contains("craft_paper_plane") && !emitted.Contains("craft_paper_plane"))
            return false;
        if (id == "relax_sofa")
        {
            if (poolSet.Contains("draw_tissue") && !emitted.Contains("draw_tissue")) return false;
            if (poolSet.Contains("craft_paper_plane") && !emitted.Contains("craft_paper_plane")) return false;
        }
        return true;
    }

    private static int ResolveDuration(TaskPoint pt)
    {
        if (pt.DurationSec > 0) return pt.DurationSec;
        return Find(pt.Id)?.DefaultDurationSec ?? 1800;
    }

    private static TaskPoint TakeNearest(List<TaskPoint> pool, int curFloor, float curX, float curZ, Func<TaskPoint, bool> allowed)
    {
        int idx = PickNearestIndex(pool, curFloor, curX, curZ, allowed);
        if (idx < 0) idx = 0;
        var chosen = pool[idx];
        pool.RemoveAt(idx);
        return chosen;
    }

    private static int PickNearestIndex(List<TaskPoint> pool, int curFloor, float curX, float curZ, Func<TaskPoint, bool> allowed)
    {
        int bestIdx = -1;
        float bestCost = float.MaxValue;
        for (int i = 0; i < pool.Count; i++)
        {
            var pt = pool[i];
            if (allowed != null && !allowed(pt)) continue;
            float dx = pt.X - curX, dz = pt.Z - curZ;
            float cost = FloorDistance(pt.Floor, curFloor) * 1000f + MathF.Sqrt(dx * dx + dz * dz);
            if (cost < bestCost) { bestCost = cost; bestIdx = i; }
        }
        return bestIdx;
    }
}
