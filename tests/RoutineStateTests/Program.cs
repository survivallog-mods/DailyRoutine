using System;
using System.Collections.Generic;
using System.Text.Json;
using SurvivalLog.DailyRoutine;

int pass = 0;

void Check(bool cond, string name)
{
    if (!cond) throw new Exception("FAIL: " + name);
    pass++;
    Console.WriteLine("PASS: " + name);
}

Check(RoutineCatalog.All.Count == 17, "catalog count is 17");
var ids = new HashSet<string>();
foreach (var t in RoutineCatalog.All)
{
    Check(ids.Add(t.Id), "unique id " + t.Id);
}
Check(RoutineCatalog.All[0].Id == "draw_tissue", "default #1 draw_tissue");
Check(RoutineCatalog.All[1].Id == "craft_paper_plane", "default #2 craft_paper_plane");
Check(RoutineCatalog.All[2].Id == "play_paper_plane", "default #3 play_paper_plane");

var ord = RoutineCatalog.NormalizeOrder("yoga,bad,yoga,draw_tissue");
Check(ord.Count == 17, "normalize order keeps 17");
Check(ord[0] == "yoga" && ord[1] == "draw_tissue", "normalize order preserves priority");
Check(!ord.Contains("bad"), "normalize order drops unknown");
Check(new HashSet<string>(ord).Count == 17, "normalize order deduplicates");

var enEmpty = RoutineCatalog.NormalizeEnabled("");
Check(enEmpty.Count == 0, "empty enabled csv means none");
var enNull = RoutineCatalog.NormalizeEnabled(null);
Check(enNull.Count == 17, "null enabled csv means all");
var enSome = RoutineCatalog.NormalizeEnabled("draw_tissue,bad");
Check(enSome.Count == 1 && enSome.Contains("draw_tissue"), "enabled csv filters unknown");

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
    string.Join(",", ord),
    "draw_tissue,use_toilet",
    20,
    "large",
    65,
    true);

using (var doc = JsonDocument.Parse(json))
{
    var root = doc.RootElement;
    Check(root.GetProperty("visible").GetBoolean(), "json visible true");
    Check(root.GetProperty("phase").GetString() == "stopped", "json phase stopped");
    Check(root.GetProperty("stopReason").GetString() == "包含\"引号\"\\反斜杠\n换行", "json escaped stopReason roundtrip");
    Check(root.GetProperty("done").GetInt32() == 1, "json done count");
    Check(root.GetProperty("skipped").GetInt32() == 1, "json skipped count");
    Check(root.GetProperty("tasks").GetArrayLength() == 17, "json tasks len 17");
}

st.BeginRun(RoutineCatalog.NormalizeOrder(null), RoutineCatalog.NormalizeEnabled(null));
st.CountSummary(out int d2, out int s2, out int a2);
Check(st.Cursor == -1 && st.StopReason == "" && d2 == 0 && s2 == 0 && a2 == 0, "rerun resets previous state");

Console.WriteLine($"ALL {pass} TESTS PASSED");
