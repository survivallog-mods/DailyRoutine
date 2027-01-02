using System;
using System.Collections.Generic;
using System.Linq;

namespace SurvivalLog.DailyRoutine;

public enum TaskKind
{
    FurnitureFunc,
    PlayPaperPlane,
    PetInteract,
    CraftPaperPlane
}

public sealed class TaskDef
{
    public string Id { get; init; }
    public string Name { get; init; }
    public TaskKind Kind { get; init; }
    public string Tag { get; init; }
    public string TagClass { get; init; }
    public int[] FuncIds { get; init; } = Array.Empty<int>();
    public int[] PriorityFuncIds { get; init; } = Array.Empty<int>();
    public int[] ExcludeFuncIds { get; init; } = Array.Empty<int>();
    public string[] NameKeywords { get; init; } = Array.Empty<string>();
    public bool NeedPower { get; init; }
    public int PetKind { get; init; }
    public int RequiredItemConfigId { get; init; }
    public int RequiredItemCount { get; init; }
    public string RequiredItemName { get; init; }
    public bool GrantsMoraleBuff { get; init; }
    public bool BenefitsFromMoraleBuff { get; init; }
    public int DefaultDurationSec { get; init; } = 1800;
    public int StaminaCost { get; init; }
}

public static partial class RoutineCatalog
{
    public const int MoraleBuffDurationSec = 10800;
    public const string ManualDisabledInitSentinel = "__INIT__";

    public static readonly IReadOnlyList<TaskDef> All = new List<TaskDef>
    {
        new() { Id = "draw_tissue",       Name = "抽纸",         Kind = TaskKind.FurnitureFunc,   Tag = "产2纸",  TagClass = "item",  FuncIds = new[] { 204 }, DefaultDurationSec = 900, StaminaCost = 5 },
        new() { Id = "craft_paper_plane", Name = "制作纸飞机",   Kind = TaskKind.CraftPaperPlane, Tag = "耗纸",   TagClass = "item",  DefaultDurationSec = 600, StaminaCost = 5 },
        new() { Id = "play_paper_plane",  Name = "玩纸飞机",     Kind = TaskKind.PlayPaperPlane,  Tag = "限1次",  TagClass = "item",  FuncIds = new[] { 7241, 226, 7242 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 600, StaminaCost = 5 },
        new() { Id = "use_toilet",        Name = "上厕所",       Kind = TaskKind.FurnitureFunc,   Tag = "不耗纸", TagClass = "",      FuncIds = new[] { 212 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600 },
        new() { Id = "wash_hands",        Name = "洗手",         Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 203 }, DefaultDurationSec = 1800, StaminaCost = 5 },
        new() { Id = "water_plant",       Name = "浇花",         Kind = TaskKind.FurnitureFunc,   Tag = "观赏",   TagClass = "",      FuncIds = new[] { 202 }, ExcludeFuncIds = new[] { 1615 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800, StaminaCost = 5 },
        new() { Id = "listen_music",      Name = "听音乐",       Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 205 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800, StaminaCost = 10 },
        new() { Id = "play_game",         Name = "玩游戏",       Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 211 }, ExcludeFuncIds = new[] { 219 }, NeedPower = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 7200, StaminaCost = 12 },
        new() { Id = "massage",           Name = "按摩",         Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 1718 }, NeedPower = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800 },
        new() { Id = "air_blow",          Name = "吹风",         Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 1720 }, NeedPower = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1200 },
        new() { Id = "drone_patrol",      Name = "无人机升空",   Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 241 }, NeedPower = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 7200, StaminaCost = 10 },
        new() { Id = "pet_pet",           Name = "宠物抚摸",     Kind = TaskKind.PetInteract,     Tag = "宠物",   TagClass = "pet",   PetKind = 1, BenefitsFromMoraleBuff = true, DefaultDurationSec = 600 },
        new() { Id = "pet_play",          Name = "宠物扔球",     Kind = TaskKind.PetInteract,     Tag = "宠物",   TagClass = "pet",   PetKind = 2, BenefitsFromMoraleBuff = true, DefaultDurationSec = 600 },
        new() { Id = "yoga",              Name = "瑜伽",         Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 35 }, GrantsMoraleBuff = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600, StaminaCost = 10 },
        new() { Id = "push_up",           Name = "俯卧撑",       Kind = TaskKind.FurnitureFunc,   Tag = "家具",   TagClass = "",      FuncIds = new[] { 1719 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600, StaminaCost = 12 },
        new() { Id = "pull_up",           Name = "引体向上",     Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 80069 }, GrantsMoraleBuff = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600, StaminaCost = 10 },
        new() { Id = "monkey_bar",        Name = "云梯",         Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 80070 }, GrantsMoraleBuff = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600, StaminaCost = 10 },
        new() { Id = "take_bath",         Name = "洗澡",         Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 207 }, ExcludeFuncIds = new[] { 208 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600, StaminaCost = 10 },
        new() { Id = "clean_bath",        Name = "清洁浴缸/淋浴", Kind = TaskKind.FurnitureFunc,  Tag = "限1次",  TagClass = "",      FuncIds = new[] { 320 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800, StaminaCost = 5 },
        new() { Id = "clean_toilet",      Name = "清洁马桶",     Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 323 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800, StaminaCost = 5 },
        new() { Id = "watch_tv",          Name = "看电视",       Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 80011 }, NeedPower = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800, StaminaCost = 5 },
        new() { Id = "search_books",      Name = "翻书堆",       Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 216 }, DefaultDurationSec = 3600, StaminaCost = 20 },
        new() { Id = "rummage_wardrobe",  Name = "翻箱倒柜",     Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 210 }, DefaultDurationSec = 3600, StaminaCost = 20 },
        new() { Id = "run_treadmill",     Name = "跑步",         Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 200 }, NeedPower = true, BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600, StaminaCost = 20 },
        new() { Id = "relax_sofa",        Name = "懒人沙发放松", Kind = TaskKind.FurnitureFunc,   Tag = "耗1纸",  TagClass = "item",  FuncIds = new[] { 206 }, RequiredItemConfigId = 20001, RequiredItemCount = 1, RequiredItemName = "纸片", BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600 },
        new() { Id = "read_bookshelf",    Name = "书架看书",     Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 328 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 3600, StaminaCost = 10 },
        new() { Id = "admire_decor",      Name = "摆件鉴赏",     Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 1780, 1782, 1781, 243 }, PriorityFuncIds = new[] { 1780, 1782 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 900, StaminaCost = 5 },
        new() { Id = "play_darts",        Name = "飞镖来一局",   Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 201 }, ExcludeFuncIds = new[] { 80062 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800, StaminaCost = 10 },
        new() { Id = "play_foosball",     Name = "桌上足球",     Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 7234 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800, StaminaCost = 10 },
        new() { Id = "play_billiards",    Name = "台球来一局",   Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 80063 }, ExcludeFuncIds = new[] { 80064 }, BenefitsFromMoraleBuff = true, DefaultDurationSec = 1800, StaminaCost = 10 },
        new() { Id = "make_ice",          Name = "做冰块",       Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 213 }, NeedPower = true, DefaultDurationSec = 1200, StaminaCost = 5 },
        new() { Id = "boil_water",        Name = "烧水",         Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 1707 }, NeedPower = true, DefaultDurationSec = 1800 },
        new() { Id = "search_door",       Name = "门外搜寻",     Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 251 }, DefaultDurationSec = 1800 }
    };

    private static readonly Dictionary<string, TaskDef> ById = All.ToDictionary(t => t.Id, StringComparer.Ordinal);

    public static readonly string DefaultOrderCsv = string.Join(",", All.Select(t => t.Id));
    public static readonly string DefaultEnabledCsv = DefaultOrderCsv;

    public static TaskDef Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return ById.TryGetValue(id, out var def) ? def : null;
    }

    public static int GetFuncPriorityTier(TaskDef def, int funcId)
    {
        if (def == null || def.PriorityFuncIds == null || def.PriorityFuncIds.Length == 0) return 0;
        if (Array.IndexOf(def.PriorityFuncIds, funcId) >= 0) return 0;
        int idx = Array.IndexOf(def.FuncIds, funcId);
        return idx >= 0 ? idx + 1 : int.MaxValue;
    }

    public static List<string> NormalizeOrder(string csv)
    {
        var result = new List<string>(All.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(csv))
        {
            var parts = csv.Split(',', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                var id = parts[i].Trim();
                if (ById.ContainsKey(id) && seen.Add(id))
                    result.Add(id);
            }
        }
        for (int i = 0; i < All.Count; i++)
        {
            var id = All[i].Id;
            if (seen.Add(id)) result.Add(id);
        }
        return result;
    }

    public static HashSet<string> NormalizeIdSet(string csv)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(csv)) return set;
        foreach (var raw in csv.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var id = raw.Trim();
            if (ById.ContainsKey(id)) set.Add(id);
        }
        return set;
    }

    public static HashSet<string> NormalizeEnabled(string csv)
    {
        if (csv == null) return new HashSet<string>(All.Select(t => t.Id), StringComparer.Ordinal);
        return NormalizeIdSet(csv);
    }

    public static bool InitManualDisabledIfNeeded(string rawManualCsv, string currentEnabledCsv, out string resolvedManualCsv)
    {
        if (!string.Equals(rawManualCsv, ManualDisabledInitSentinel, StringComparison.Ordinal))
        {
            resolvedManualCsv = rawManualCsv ?? "";
            return false;
        }
        var enabled = NormalizeEnabled(currentEnabledCsv);
        var disabled = All.Select(t => t.Id).Where(id => !enabled.Contains(id));
        resolvedManualCsv = string.Join(",", disabled);
        return true;
    }

    public static HashSet<string> UpdateManualDisabled(
        ISet<string> prevEnabled, ISet<string> nextEnabled, ISet<string> prevManualDisabled, ISet<string> missingIds = null)
    {
        var manual = prevManualDisabled != null
            ? new HashSet<string>(prevManualDisabled, StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        if (nextEnabled == null) return manual;

        if (nextEnabled.Count >= All.Count)
        {
            manual.Clear();
            return manual;
        }

        if (nextEnabled.Count == 0)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var id = All[i].Id;
                if (missingIds == null || !missingIds.Contains(id)) manual.Add(id);
            }
            return manual;
        }

        for (int i = 0; i < All.Count; i++)
        {
            var id = All[i].Id;
            bool wasOn = prevEnabled != null && prevEnabled.Contains(id);
            bool nowOn = nextEnabled.Contains(id);
            if (nowOn) manual.Remove(id);
            else if (wasOn) manual.Add(id);
        }
        return manual;
    }

    public static HashSet<string> ResolveSmartEnabled(
        IReadOnlyDictionary<string, TaskPoint> locations, ISet<string> manualDisabledIds,
        ISet<string> prevEnabled, out int autoDisabledMissing, out int autoRestored)
    {
        var next = new HashSet<string>(StringComparer.Ordinal);
        autoDisabledMissing = 0;
        autoRestored = 0;

        for (int i = 0; i < All.Count; i++)
        {
            var id = All[i].Id;
            bool found = locations != null && locations.TryGetValue(id, out var pt) && pt.Found;
            bool wasOn = prevEnabled != null && prevEnabled.Contains(id);
            if (!found)
            {
                if (wasOn) autoDisabledMissing++;
                continue;
            }
            if (manualDisabledIds != null && manualDisabledIds.Contains(id))
                continue;

            next.Add(id);
            if (!wasOn) autoRestored++;
        }
        return next;
    }

    public static bool MigrateNewTasks(string rawOrderCsv, string rawEnabledCsv, out string newOrderCsv, out string newEnabledCsv)
    {
        newOrderCsv = rawOrderCsv;
        newEnabledCsv = rawEnabledCsv;
        if (string.IsNullOrWhiteSpace(rawOrderCsv)) return false;

        var known = NormalizeIdSet(rawOrderCsv);
        var added = All.Select(t => t.Id).Where(id => !known.Contains(id)).ToList();
        if (added.Count == 0) return false;

        var order = NormalizeOrder(rawOrderCsv);
        var enabled = NormalizeEnabled(rawEnabledCsv);
        for (int i = 0; i < added.Count; i++) enabled.Add(added[i]);

        newOrderCsv = string.Join(",", order);
        newEnabledCsv = string.Join(",", order.Where(enabled.Contains));
        return true;
    }

    public static string NormalizePlaneMode(string mode) =>
        string.Equals(mode, "small", StringComparison.OrdinalIgnoreCase) ? "small" : "large";

    public static int ClampMinStamina(int value) => value < 0 ? 0 : (value > 100 ? 100 : value);
}
