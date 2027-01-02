using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SurvivalLog.DailyRoutine;

int pass = 0;

void Check(bool cond, string name)
{
    if (!cond) throw new Exception("FAIL: " + name);
    pass++;
    Console.WriteLine("PASS: " + name);
}

const int ExpectedCount = 33;

Check(RoutineCatalog.All.Count == ExpectedCount, "catalog count is 33");
var ids = new HashSet<string>(StringComparer.Ordinal);
foreach (var t in RoutineCatalog.All)
    Check(ids.Add(t.Id), "unique id " + t.Id);

Check(RoutineCatalog.All[0].Id == "draw_tissue", "default #1 draw_tissue");
Check(RoutineCatalog.All[1].Id == "craft_paper_plane", "default #2 craft_paper_plane");
Check(RoutineCatalog.All[2].Id == "play_paper_plane", "default #3 play_paper_plane");
Check(RoutineCatalog.Find("play_tv_game") == null, "tv minigame excluded");

var buffTriggerIds = RoutineCatalog.All.Where(t => t.GrantsMoraleBuff).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
Check(buffTriggerIds.SetEquals(new[] { "yoga", "pull_up", "monkey_bar" }), "only yoga/pull_up/monkey_bar grant morale buff");
Check(!RoutineCatalog.Find("play_game").GrantsMoraleBuff && RoutineCatalog.Find("play_game").BenefitsFromMoraleBuff, "play_game benefits from buff");
Check(!RoutineCatalog.Find("push_up").GrantsMoraleBuff && RoutineCatalog.Find("push_up").BenefitsFromMoraleBuff, "push_up benefits from buff");

var bath = RoutineCatalog.Find("take_bath");
Check(bath != null && bath.FuncIds.SequenceEqual(new[] { 207 }) && bath.ExcludeFuncIds.Contains(208), "take_bath maps 207 and excludes ice bath 208");
Check(RoutineCatalog.Find("clean_bath").FuncIds.SequenceEqual(new[] { 320 }), "clean_bath maps 320");
Check(RoutineCatalog.Find("clean_toilet").FuncIds.SequenceEqual(new[] { 323 }), "clean_toilet maps 323");
var tv = RoutineCatalog.Find("watch_tv");
Check(tv != null && tv.FuncIds.SequenceEqual(new[] { 80011 }) && tv.NeedPower, "watch_tv maps 80011 with power");
var sofa = RoutineCatalog.Find("relax_sofa");
Check(sofa != null && sofa.RequiredItemConfigId == 20001 && sofa.RequiredItemCount == 1, "relax_sofa sources 1 paper");
var decor = RoutineCatalog.Find("admire_decor");
Check(RoutineCatalog.GetFuncPriorityTier(decor, 1780) == 0 && RoutineCatalog.GetFuncPriorityTier(decor, 1782) == 0, "admire_decor prioritizes MaxMorale funcs 1780/1782");
Check(RoutineCatalog.GetFuncPriorityTier(decor, 1780) < RoutineCatalog.GetFuncPriorityTier(decor, 1781), "admire_decor 1780 outranks 1781");
Check(RoutineCatalog.GetFuncPriorityTier(decor, 1781) < RoutineCatalog.GetFuncPriorityTier(decor, 243), "admire_decor 1781 outranks 243");

var ord = RoutineCatalog.NormalizeOrder("yoga,bad,yoga,draw_tissue");
Check(ord.Count == ExpectedCount, "normalize order keeps 33");
Check(ord[0] == "yoga" && ord[1] == "draw_tissue", "normalize order preserves priority");
Check(!ord.Contains("bad"), "normalize order drops unknown");
Check(new HashSet<string>(ord).Count == ExpectedCount, "normalize order deduplicates");

var enEmpty = RoutineCatalog.NormalizeEnabled("");
Check(enEmpty.Count == 0, "empty enabled csv means none");
var enNull = RoutineCatalog.NormalizeEnabled(null);
Check(enNull.Count == ExpectedCount, "null enabled csv means all");
var enSome = RoutineCatalog.NormalizeEnabled("draw_tissue,bad");
Check(enSome.Count == 1 && enSome.Contains("draw_tissue"), "enabled csv filters unknown");

// Migration from legacy 17-item cfg
var legacy17 = string.Join(",", RoutineCatalog.All.Take(17).Select(t => t.Id));
var legacyEnabled = string.Join(",", RoutineCatalog.All.Take(17).Where(t => t.Id != "use_toilet" && t.Id != "water_plant").Select(t => t.Id));
bool migrated = RoutineCatalog.MigrateNewTasks(legacy17, legacyEnabled, out var migOrd, out var migEn);
Check(migrated, "migrate detects 16 new tasks from legacy 17 order");
var migOrdList = RoutineCatalog.NormalizeOrder(migOrd);
var migEnSet = RoutineCatalog.NormalizeEnabled(migEn);
Check(migOrdList.Count == ExpectedCount, "migrated order has 33");
Check(!migEnSet.Contains("use_toilet") && !migEnSet.Contains("water_plant"), "migration preserves old disabled flags");
Check(migEnSet.Contains("take_bath") && migEnSet.Contains("clean_bath") && migEnSet.Contains("clean_toilet") && migEnSet.Contains("search_door"), "migration auto-enables new tasks");
Check(migEnSet.Count == ExpectedCount - 2, "migrated enabled count matches 15 old + 16 new");

// First-time InitManualDisabledIfNeeded preserves legacy unchecked items
bool didInitManual = RoutineCatalog.InitManualDisabledIfNeeded(RoutineCatalog.ManualDisabledInitSentinel, migEn, out var initManualCsv);
var initManualSet = RoutineCatalog.NormalizeIdSet(initManualCsv);
Check(didInitManual && initManualSet.SetEquals(new[] { "use_toilet", "water_plant" }), "manual disabled sentinel initializes from unchecked items");
Check(!RoutineCatalog.InitManualDisabledIfNeeded(initManualCsv, migEn, out _), "manual disabled init runs only once");

// After user unchecks take_bath, second launch must NOT re-enable it
var userUncheckedEn = string.Join(",", migEnSet.Where(id => id != "take_bath"));
bool migratedAgain = RoutineCatalog.MigrateNewTasks(migOrd, userUncheckedEn, out var migOrd2, out var migEn2);
Check(!migratedAgain && !RoutineCatalog.NormalizeEnabled(migEn2).Contains("take_bath"), "subsequent launch respects user unchecking new task");
Check(!RoutineCatalog.MigrateNewTasks("", "", out _, out _), "empty order does not force-migrate");

// UpdateManualDisabled & ResolveSmartEnabled (missing auto-uncheck, new furniture auto-restore, manual disable sticky)
var homeLocs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["yoga"] = new("yoga", true, 1, 0f, 0f),
    ["clean_bath"] = new("clean_bath", true, 1, 1f, 0f),
    ["play_darts"] = new("play_darts", true, 1, 2f, 0f),
};
var manualOff = new HashSet<string>(StringComparer.Ordinal) { "play_darts" };
var prevEn = new HashSet<string>(StringComparer.Ordinal) { "yoga", "clean_bath", "play_darts", "watch_tv" };
var resolvedEn = RoutineCatalog.ResolveSmartEnabled(homeLocs, manualOff, prevEn, out int autoOffMissing, out int autoRestored);
Check(resolvedEn.SetEquals(new[] { "yoga", "clean_bath" }), "resolve smart enabled excludes missing watch_tv and manual-off play_darts");
Check(autoOffMissing == 1 && autoRestored == 0, "resolve smart enabled counts 1 missing auto-disabled");

// Player installs watch_tv later -> auto-restored, while manual-off play_darts stays disabled!
homeLocs["watch_tv"] = new("watch_tv", true, 1, 3f, 0f);
var resolvedEn2 = RoutineCatalog.ResolveSmartEnabled(homeLocs, manualOff, resolvedEn, out int autoOff2, out int autoRestored2);
Check(resolvedEn2.SetEquals(new[] { "yoga", "clean_bath", "watch_tv" }), "newly installed furniture auto-restores while manual-off stays disabled");
Check(autoOff2 == 0 && autoRestored2 == 1, "counts 1 auto-restored");

// Manual checkbox toggling updates manualDisabled properly
var afterUncheckBath = RoutineCatalog.UpdateManualDisabled(resolvedEn2, new HashSet<string> { "yoga", "watch_tv" }, manualOff);
Check(afterUncheckBath.Contains("clean_bath") && afterUncheckBath.Contains("play_darts"), "manual uncheck adds to manualDisabled");
var afterRecheckDarts = RoutineCatalog.UpdateManualDisabled(new HashSet<string> { "yoga", "watch_tv" }, new HashSet<string> { "yoga", "watch_tv", "play_darts" }, afterUncheckBath);
Check(!afterRecheckDarts.Contains("play_darts") && afterRecheckDarts.Contains("clean_bath"), "manual recheck removes from manualDisabled");
var afterAllOn = RoutineCatalog.UpdateManualDisabled(resolvedEn2, RoutineCatalog.NormalizeEnabled(null), afterUncheckBath);
Check(afterAllOn.Count == 0, "select all clears manualDisabled");
var missingSet = new HashSet<string>(StringComparer.Ordinal) { "run_treadmill" };
var afterAllOff = RoutineCatalog.UpdateManualDisabled(resolvedEn2, new HashSet<string>(), new HashSet<string>(), missingSet);
Check(afterAllOff.Contains("yoga") && !afterAllOff.Contains("run_treadmill"), "select none marks present items manual-off without polluting missing items");

Check(RoutineCatalog.NormalizePlaneMode("small") == "small", "plane mode small");
Check(RoutineCatalog.NormalizePlaneMode("invalid") == "large", "plane mode fallback large");
Check(RoutineCatalog.ClampMinStamina(-5) == 0, "min stamina clamp low");
Check(RoutineCatalog.ClampMinStamina(120) == 100, "min stamina clamp high");
Check(RoutineCatalog.ClampMinStamina(25) == 25, "min stamina keeps valid");

var st = new RoutineRunState();
st.BeginRun(ord, new HashSet<string> { "draw_tissue", "use_toilet" });
st.MarkStep("draw_tissue", StepStatus.Done, "已完成");
st.MarkStep("use_toilet", StepStatus.Skipped, "冷却中");
st.StopReason = "包含\"引号\"\\反斜杠\n换行";
st.Phase = RoutinePhase.Stopped;

var json = st.SnapshotJson(
    string.Join(",", ord), "draw_tissue,use_toilet", 20, "large", 65, true,
    autoSmartSort: true,
    missingIds: new HashSet<string> { "watch_tv" },
    manualDisabledIds: new HashSet<string> { "play_darts" });
using (var doc = JsonDocument.Parse(json))
{
    var root = doc.RootElement;
    Check(root.GetProperty("visible").GetBoolean(), "json visible true");
    Check(root.GetProperty("autoSmartSort").GetBoolean(), "json autoSmartSort true");
    Check(root.GetProperty("phase").GetString() == "stopped", "json phase stopped");
    Check(root.GetProperty("stopReason").GetString() == "包含\"引号\"\\反斜杠\n换行", "json escaped stopReason roundtrip");
    Check(root.GetProperty("done").GetInt32() == 1, "json done count");
    Check(root.GetProperty("skipped").GetInt32() == 1, "json skipped count");
    var tasksEl = root.GetProperty("tasks");
    Check(tasksEl.GetArrayLength() == ExpectedCount, "json tasks len 33");
    bool sawMissingTv = false, sawManualDarts = false;
    foreach (var t in tasksEl.EnumerateArray())
    {
        if (t.GetProperty("id").GetString() == "watch_tv" && t.GetProperty("missing").GetBoolean()) sawMissingTv = true;
        if (t.GetProperty("id").GetString() == "play_darts" && t.GetProperty("manualOff").GetBoolean()) sawManualDarts = true;
    }
    Check(sawMissingTv && sawManualDarts, "json emits missing and manualOff flags per task");
}

st.BeginRun(RoutineCatalog.NormalizeOrder(null), RoutineCatalog.NormalizeEnabled(null));
st.CountSummary(out int d2, out int s2, out int a2);
Check(st.Cursor == -1 && st.StopReason == "" && d2 == 0 && s2 == 0 && a2 == 0, "rerun resets previous state");

// Smart Sort Test 1: Short duration morale tasks pack buff FIRST before medium (1h) and long (2h) tasks!
var durationTierLocs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["yoga"] = new("yoga", true, 1, 0f, 0f),                      // buff trigger 1h -> 3h buff
    ["play_game"] = new("play_game", true, 1, 0.2f, 0f),          // 2h (long!) - closest, MUST NOT eat buff first
    ["drone_patrol"] = new("drone_patrol", true, 1, 0.3f, 0f),    // 2h (long!)
    ["take_bath"] = new("take_bath", true, 1, 0.5f, 0f),          // 1h (medium)
    ["admire_decor"] = new("admire_decor", true, 1, 2.0f, 0f),    // 15m (short)
    ["clean_bath"] = new("clean_bath", true, 1, 2.2f, 0f),        // 30m (short)
    ["clean_toilet"] = new("clean_toilet", true, 1, 2.5f, 0f),    // 30m (short)
    ["massage"] = new("massage", true, 1, 3.0f, 0f),              // 30m (short)
    ["listen_music"] = new("listen_music", true, 1, 3.2f, 0f),    // 30m (short)
    ["watch_tv"] = new("watch_tv", true, 1, 3.5f, 0f),            // 30m (short)
};
var smartTiers = RoutineCatalog.PlanSmartOrder(durationTierLocs, 1, 0f, 0f);
Check(smartTiers[0] == "yoga", "tiers: yoga opens #1");
Check(smartTiers[1] == "admire_decor" && smartTiers[2] == "clean_bath" && smartTiers[3] == "clean_toilet"
    && smartTiers[4] == "massage" && smartTiers[5] == "listen_music" && smartTiers[6] == "watch_tv",
    "tiers: all 6 short morale tasks pack into 3h buff by nearest route before 1h/2h tasks");
Check(smartTiers[7] == "take_bath", "tiers: medium 1h take_bath follows short tasks");
Check(smartTiers.IndexOf("play_game") > smartTiers.IndexOf("take_bath")
    && smartTiers.IndexOf("drone_patrol") > smartTiers.IndexOf("take_bath"),
    "tiers: 2h play_game/drone_patrol run after short & medium tasks");

// Smart Sort Test 2: Buff Relay + Zero-Morale Low-Stamina BEFORE High-Stamina
var relayLocs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["yoga"] = new("yoga", true, 1, 1f, 0f),
    ["pull_up"] = new("pull_up", true, 1, 2f, 0f),
    ["monkey_bar"] = new("monkey_bar", true, 1, 3f, 0f),
    ["search_books"] = new("search_books", true, 1, 0.1f, 0f),         // 0 morale, 20 stam (high)
    ["rummage_wardrobe"] = new("rummage_wardrobe", true, 1, 0.2f, 0f), // 0 morale, 20 stam (high)
    ["wash_hands"] = new("wash_hands", true, 1, 5.0f, 0f),             // 0 morale, 5 stam (low)
    ["boil_water"] = new("boil_water", true, 1, 4.5f, 0f),             // 0 morale, 0 stam (low)
    ["clean_bath"] = new("clean_bath", true, 1, 1.1f, 0f),             // 1800s (short)
    ["clean_toilet"] = new("clean_toilet", true, 1, 1.2f, 0f),         // 1800s (short)
    ["listen_music"] = new("listen_music", true, 1, 1.3f, 0f),         // 1800s (short)
    ["watch_tv"] = new("watch_tv", true, 1, 1.4f, 0f),                 // 1800s (short) -> 4*1800=7200s=2h -> triggers pull_up!
    ["play_game"] = new("play_game", true, 1, 2.1f, 0f),               // 7200s (long) -> runs inside pull_up buff -> triggers monkey_bar!
    ["drone_patrol"] = new("drone_patrol", true, 1, 3.1f, 0f),         // 7200s (long) -> runs inside monkey_bar buff!
};
var smartRelay = RoutineCatalog.PlanSmartOrder(relayLocs, 1, 0f, 0f);
Check(smartRelay.Count == ExpectedCount && new HashSet<string>(smartRelay).Count == ExpectedCount, "smart sort keeps all 33 unique");
Check(smartRelay[0] == "yoga", "relay: nearest buff trigger opens #1");
Check(smartRelay.IndexOf("pull_up") == 5, "relay: pull_up relays after 4 short morale tasks (2h)");
Check(smartRelay.IndexOf("play_game") == 6, "relay: play_game runs inside refreshed pull_up buff");
Check(smartRelay.IndexOf("monkey_bar") == 7, "relay: monkey_bar relays right after play_game");
Check(smartRelay.IndexOf("drone_patrol") == 8, "relay: drone_patrol runs inside refreshed monkey_bar buff");
int idxDrone = smartRelay.IndexOf("drone_patrol");
int idxBoil = smartRelay.IndexOf("boil_water");
int idxWash = smartRelay.IndexOf("wash_hands");
int idxBooks = smartRelay.IndexOf("search_books");
int idxRummage = smartRelay.IndexOf("rummage_wardrobe");
Check(idxBoil > idxDrone && idxWash > idxDrone, "zero-morale low-stamina runs after morale tasks");
Check(idxBoil < idxBooks && idxWash < idxBooks && idxBoil < idxRummage && idxWash < idxRummage,
    "zero-morale low/free tasks run before high-stamina search_books/rummage_wardrobe");

// Smart Sort Test 3: QuickAction shortened durations dynamically promote sped-up actions into short tier!
var quickLocs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["yoga"] = new("yoga", true, 1, 0f, 0f, 3600),
    ["play_game"] = new("play_game", true, 1, 0.5f, 0f, 7200), // not sped up by QuickAction
    ["take_bath"] = new("take_bath", true, 1, 2f, 0f, 60),     // sped up -> short tier!
    ["run_treadmill"] = new("run_treadmill", true, 1, 3f, 0f, 60), // sped up -> short tier!
};
var smartQuick = RoutineCatalog.PlanSmartOrder(quickLocs, 1, 0f, 0f);
Check(smartQuick[0] == "yoga" && smartQuick[1] == "take_bath" && smartQuick[2] == "run_treadmill" && smartQuick[3] == "play_game",
    "quick: sped-up actions pack into buff before 2h play_game");

// Smart Sort Test 4: Paper prerequisites + sofa-only does NOT waste short buff tier
var sofaOnlyLocs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["yoga"] = new("yoga", true, 1, 0f, 0f),
    ["draw_tissue"] = new("draw_tissue", true, 1, 0.2f, 0f),
    ["clean_bath"] = new("clean_bath", true, 1, 5f, 0f),   // short tier 0
    ["relax_sofa"] = new("relax_sofa", true, 1, 0.5f, 0f), // medium tier 1
    ["craft_paper_plane"] = new("craft_paper_plane", true, 1, 0.3f, 0f),
};
var smartSofa = RoutineCatalog.PlanSmartOrder(sofaOnlyLocs, 1, 0f, 0f);
Check(smartSofa[0] == "yoga" && smartSofa[1] == "clean_bath", "sofaOnly: short morale task clean_bath runs before sofa's draw_tissue");
Check(smartSofa.IndexOf("draw_tissue") < smartSofa.IndexOf("relax_sofa"), "sofaOnly: draw_tissue still runs before relax_sofa");
Check(smartSofa.IndexOf("relax_sofa") < smartSofa.IndexOf("craft_paper_plane"), "sofaOnly: unused craft_paper_plane stays in zero-morale tier");

// Smart Sort Test 5: Manual-disabled found task stays out of active plan and ahead of missing tasks
var disabledLocs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["yoga"] = new("yoga", true, 1, 0.1f, 0f),
    ["pull_up"] = new("pull_up", true, 1, 10f, 0f),
    ["clean_bath"] = new("clean_bath", true, 1, 1f, 0f),
};
var enabledNoYoga = new HashSet<string>(StringComparer.Ordinal) { "pull_up", "clean_bath" };
var smartManualOff = RoutineCatalog.PlanSmartOrder(disabledLocs, 1, 0f, 0f, enabledNoYoga);
Check(smartManualOff[0] == "pull_up" && smartManualOff[1] == "clean_bath" && smartManualOff[2] == "yoga",
    "manual-disabled yoga does not steal #1 slot and precedes missing tasks");
Check(smartManualOff.IndexOf("yoga") < smartManualOff.IndexOf("watch_tv"), "missing watch_tv sits at bottom after manual-disabled found tasks");

// Smart Sort Test 6: Multi-floor with plentiful Buff finishes 1F completely before climbing to 2F ONCE (no 1F->2F->1F bounce)
var twoFloorPlentiful = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["pull_up"] = new("pull_up", true, 1, -78f, 33f, 1),
    ["monkey_bar"] = new("monkey_bar", true, 1, -77f, 34f, 1),
    ["water_plant"] = new("water_plant", true, 1, -76f, 33f, 1),
    ["play_darts"] = new("play_darts", true, 1, -75f, 34f, 1),
    ["play_game"] = new("play_game", true, 1, -79f, 38f, 7200),
    ["wash_hands"] = new("wash_hands", true, 1, -80f, 37f, 1),
    ["make_ice"] = new("make_ice", true, 1, -81f, 37f, 1),
    ["play_foosball"] = new("play_foosball", true, 102, -71f, 42f, 1),
    ["play_billiards"] = new("play_billiards", true, 102, -73f, 42f, 1),
};
var smart2FPlentiful = RoutineCatalog.PlanSmartOrder(twoFloorPlentiful, 1, -79f, 33f);
var active2F = smart2FPlentiful.Take(9).ToList();
int floorChanges = 0;
for (int i = 1; i < active2F.Count; i++)
    if (twoFloorPlentiful[active2F[i]].Floor != twoFloorPlentiful[active2F[i - 1]].Floor) floorChanges++;
Check(floorChanges == 1, "multi-floor plentiful buff: only 1 stair trip (no 1F->2F->1F bounce)");
Check(active2F[7] == "play_foosball" || active2F[7] == "play_billiards", "multi-floor plentiful buff: 2F tasks grouped at the end");
Check(active2F[8] == "play_foosball" || active2F[8] == "play_billiards", "multi-floor plentiful buff: both 2F tasks stay together");

// Smart Sort Test 7: Multi-floor with TIGHT Buff still protects 2F short tasks from being starved by 1F 2h play_game
var twoFloorTight = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["pull_up"] = new("pull_up", true, 1, -78f, 33f, 3600),
    ["play_game"] = new("play_game", true, 1, -79f, 33f, 7200),
    ["play_foosball"] = new("play_foosball", true, 102, -71f, 42f, 1800),
    ["play_billiards"] = new("play_billiards", true, 102, -72f, 42f, 1800),
    ["play_darts"] = new("play_darts", true, 102, -73f, 42f, 1800),
    ["clean_bath"] = new("clean_bath", true, 102, -74f, 42f, 1800),
};
var smart2FTight = RoutineCatalog.PlanSmartOrder(twoFloorTight, 1, -79f, 33f);
Check(smart2FTight.IndexOf("play_foosball") < smart2FTight.IndexOf("play_game")
    && smart2FTight.IndexOf("clean_bath") < smart2FTight.IndexOf("play_game"),
    "multi-floor tight buff: 2F short tasks still eat 3h buff before 1F 2h play_game");

// Smart Sort Test 8: Floor topology B1 (101) -> 1F (1) -> 2F (102)
Check(RoutineCatalog.FloorDistance(101, 1) == 1 && RoutineCatalog.FloorDistance(1, 102) == 1 && RoutineCatalog.FloorDistance(101, 102) == 2,
    "floor topology: 1F sits between B1(101) and 2F(102)");
var threeFloor = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["pull_up"] = new("pull_up", true, 101, 0f, 0f, 1800),
    ["water_plant"] = new("water_plant", true, 1, 10f, 0f, 1800),
    ["play_foosball"] = new("play_foosball", true, 102, 0f, 0f, 1800),
};
var smart3F = RoutineCatalog.PlanSmartOrder(threeFloor, 101, 0f, 0f);
Check(smart3F[0] == "pull_up" && smart3F[1] == "water_plant" && smart3F[2] == "play_foosball",
    "floor topology: from B1(101) visits 1F(1) before 2F(102)");

// Smart Sort Test 9: play_paper_plane enabled WITHOUT craft_paper_plane does NOT promote draw_tissue into Buff window
var noCraftLocs = new Dictionary<string, RoutineCatalog.TaskPoint>(StringComparer.Ordinal)
{
    ["pull_up"] = new("pull_up", true, 1, 0f, 0f, 1800),
    ["draw_tissue"] = new("draw_tissue", true, 1, 0.1f, 0f, 900),
    ["play_paper_plane"] = new("play_paper_plane", true, 1, 2f, 0f, 600),
    ["play_darts"] = new("play_darts", true, 1, 3f, 0f, 1800),
};
var smartNoCraft = RoutineCatalog.PlanSmartOrder(noCraftLocs, 1, 0f, 0f);
Check(smartNoCraft.IndexOf("play_darts") < smartNoCraft.IndexOf("draw_tissue"),
    "noCraft: draw_tissue stays in zero-morale tail when craft_paper_plane is absent");

Console.WriteLine($"ALL {pass} TESTS PASSED");
