using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;

namespace SurvivalLog.DailyRoutine;

internal enum SourceFail
{
    None,
    Missing,
    BagFull
}

internal static class ItemSourcer
{
    private readonly struct FoundItem
    {
        public readonly long InstanceId;
        public readonly long OwnerId;
        public readonly int Count;

        public FoundItem(long instanceId, long ownerId, int count)
        {
            InstanceId = instanceId;
            OwnerId = ownerId;
            Count = count;
        }
    }

    internal static bool EnsureItemsInBag(
        BattleLogicWorld world,
        long leadId,
        int[] preferredConfigIds,
        int count,
        out int matchedConfigId,
        out int haveTotal,
        out SourceFail fail)
    {
        matchedConfigId = 0;
        haveTotal = 0;
        fail = SourceFail.Missing;

        if (world == null || leadId == 0 || preferredConfigIds == null || preferredConfigIds.Length == 0 || count <= 0)
            return false;

        var im = world._ItemManager;
        var am = world._AgentManager;
        if (im == null || am == null) return false;

        var cabinetOwners = CollectUnlockedCabinetOwners(am, im, leadId);

        int bestHave = 0;
        for (int p = 0; p < preferredConfigIds.Length; p++)
        {
            int cfgId = preferredConfigIds[p];
            if (cfgId <= 0) continue;

            var bagItems = CollectMatching(im, leadId, cfgId, out int bagUnits);
            var cabItems = new List<FoundItem>();
            int cabUnits = 0;
            for (int c = 0; c < cabinetOwners.Count; c++)
            {
                var owner = cabinetOwners[c];
                var found = CollectMatching(im, owner, cfgId, out int units);
                if (found.Count > 0)
                {
                    cabItems.AddRange(found);
                    cabUnits += units;
                }
            }

            int total = bagUnits + cabUnits;
            if (total > bestHave) bestHave = total;

            if (bagUnits >= count)
            {
                matchedConfigId = cfgId;
                haveTotal = total;
                fail = SourceFail.None;
                return true;
            }

            if (total < count) continue;

            matchedConfigId = cfgId;
            haveTotal = total;
            int need = count - bagUnits;
            int movedUnits = 0;
            for (int i = 0; i < cabItems.Count && movedUnits < need; i++)
            {
                var it = cabItems[i];
                bool ok = false;
                try
                {
                    ok = im.TryQuickMoveItem(it.InstanceId, it.OwnerId, leadId, true, false);
                }
                catch { ok = false; }

                if (!ok)
                {
                    fail = SourceFail.BagFull;
                    return false;
                }
                movedUnits += it.Count;
            }

            if (movedUnits >= need)
            {
                fail = SourceFail.None;
                return true;
            }

            fail = SourceFail.BagFull;
            return false;
        }

        haveTotal = bestHave;
        fail = SourceFail.Missing;
        return false;
    }

    private static List<long> CollectUnlockedCabinetOwners(AgentManager am, ItemManager im, long leadId)
    {
        var owners = new List<long>();
        var seen = new HashSet<long> { leadId };
        try
        {
            var furns = am.GetFurnituresWithBag(am.GetHomeMapId(), true, true, false);
            if (furns == null) return owners;
            for (int i = 0; i < furns.Count; i++)
            {
                var f = furns[i];
                if (f == null || f.IsDead) continue;
                long ownerId = f.InstanceId;
                if (ownerId == 0 || !seen.Add(ownerId)) continue;
                bool excluded = false;
                try { excluded = ItemManager.IsExcludedFromCostPool(ownerId); } catch { excluded = true; }
                if (excluded) continue;
                owners.Add(ownerId);
            }
        }
        catch { }
        return owners;
    }

    private static List<FoundItem> CollectMatching(ItemManager im, long ownerId, int configId, out int totalUnits)
    {
        var res = new List<FoundItem>();
        totalUnits = 0;
        try
        {
            var list = im.GetItemDataList(ownerId);
            if (list == null) return res;
            for (int i = 0; i < list.Count; i++)
            {
                var it = list[i];
                if (it == null || it.Locked || it.ItemConfigId != configId) continue;
                int cnt = Math.Max(1, it.ItemCount);
                res.Add(new FoundItem(it.InstanceId, ownerId, cnt));
                totalUnits += cnt;
            }
        }
        catch { }
        return res;
    }
}
