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
    public int[] ExcludeFuncIds { get; init; } = Array.Empty<int>();
    public string[] NameKeywords { get; init; } = Array.Empty<string>();
    public bool NeedPower { get; init; }
    public int PetKind { get; init; }
}

public static class RoutineCatalog
{
    public static readonly IReadOnlyList<TaskDef> All = new List<TaskDef>
    {
        new() { Id = "draw_tissue",       Name = "抽纸",       Kind = TaskKind.FurnitureFunc,   Tag = "产2纸",  TagClass = "item",  FuncIds = new[] { 204 } },
        new() { Id = "craft_paper_plane", Name = "制作纸飞机", Kind = TaskKind.CraftPaperPlane, Tag = "耗纸",   TagClass = "item" },
        new() { Id = "play_paper_plane",  Name = "玩纸飞机",   Kind = TaskKind.PlayPaperPlane,  Tag = "限1次",  TagClass = "item",  FuncIds = new[] { 7241, 226, 7242 } },
        new() { Id = "use_toilet",        Name = "上厕所",     Kind = TaskKind.FurnitureFunc,   Tag = "不耗纸", TagClass = "",      FuncIds = new[] { 212 } },
        new() { Id = "wash_hands",        Name = "洗手",       Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 203 } },
        new() { Id = "water_plant",       Name = "浇花",       Kind = TaskKind.FurnitureFunc,   Tag = "观赏",   TagClass = "",      FuncIds = new[] { 202 }, ExcludeFuncIds = new[] { 1615 } },
        new() { Id = "listen_music",      Name = "听音乐",     Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 205 } },
        new() { Id = "play_game",         Name = "玩游戏",     Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 211 }, ExcludeFuncIds = new[] { 219 }, NeedPower = true },
        new() { Id = "massage",           Name = "按摩",       Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 1718 }, NeedPower = true },
        new() { Id = "air_blow",          Name = "吹风",       Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 1720 }, NeedPower = true },
        new() { Id = "drone_patrol",      Name = "无人机升空", Kind = TaskKind.FurnitureFunc,   Tag = "通电",   TagClass = "power", FuncIds = new[] { 241 }, NeedPower = true },
        new() { Id = "pet_pet",           Name = "宠物抚摸",   Kind = TaskKind.PetInteract,     Tag = "宠物",   TagClass = "pet",   PetKind = 1 },
        new() { Id = "pet_play",          Name = "宠物扔球",   Kind = TaskKind.PetInteract,     Tag = "宠物",   TagClass = "pet",   PetKind = 2 },
        new() { Id = "yoga",              Name = "瑜伽",       Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 35 } },
        new() { Id = "push_up",           Name = "俯卧撑",     Kind = TaskKind.FurnitureFunc,   Tag = "家具",   TagClass = "",      FuncIds = new[] { 1719 } },
        new() { Id = "pull_up",           Name = "引体向上",   Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 80069 } },
        new() { Id = "monkey_bar",        Name = "云梯",       Kind = TaskKind.FurnitureFunc,   Tag = "限1次",  TagClass = "",      FuncIds = new[] { 80070 } }
    };

    private static readonly Dictionary<string, TaskDef> ById = All.ToDictionary(t => t.Id, StringComparer.Ordinal);

    public static readonly string DefaultOrderCsv = string.Join(",", All.Select(t => t.Id));
    public static readonly string DefaultEnabledCsv = DefaultOrderCsv;

    public static TaskDef Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return ById.TryGetValue(id, out var def) ? def : null;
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

    public static HashSet<string> NormalizeEnabled(string csv)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (csv == null)
        {
            for (int i = 0; i < All.Count; i++) set.Add(All[i].Id);
            return set;
        }
        if (string.IsNullOrWhiteSpace(csv)) return set;
        var parts = csv.Split(',', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            var id = parts[i].Trim();
            if (ById.ContainsKey(id)) set.Add(id);
        }
        return set;
    }

    public static string NormalizePlaneMode(string mode)
    {
        return string.Equals(mode, "small", StringComparison.OrdinalIgnoreCase) ? "small" : "large";
    }

    public static int ClampMinStamina(int value)
    {
        if (value < 0) return 0;
        if (value > 100) return 100;
        return value;
    }
}
