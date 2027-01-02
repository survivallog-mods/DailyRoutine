using System;
using System.Collections.Generic;
using System.Text;

namespace SurvivalLog.DailyRoutine;

public enum RoutinePhase
{
    Idle,
    Preparing,
    RunningStep,
    FinishingStep,
    Completed,
    Stopped
}

public enum StepStatus
{
    Pending,
    Running,
    Done,
    Skipped,
    Aborted
}

public sealed class StepRecord
{
    public StepStatus Status { get; set; }
    public string Reason { get; set; } = "";
}

public sealed class RoutineRunState
{
    public RoutinePhase Phase { get; set; } = RoutinePhase.Idle;
    public List<string> PlanIds { get; } = new();
    public int Cursor { get; set; } = -1;
    public long ActiveParentListId { get; set; }
    public long ActiveToolTableFurnId { get; set; }
    public float StepStartedAt { get; set; }
    public float FinishWaitUntil { get; set; }
    public string StopReason { get; set; } = "";
    public Dictionary<string, StepRecord> Results { get; } = new(StringComparer.Ordinal);

    public void Reset()
    {
        Phase = RoutinePhase.Idle;
        PlanIds.Clear();
        Cursor = -1;
        ActiveParentListId = 0;
        ActiveToolTableFurnId = 0;
        StepStartedAt = 0f;
        FinishWaitUntil = 0f;
        StopReason = "";
        Results.Clear();
    }

    public void BeginRun(IEnumerable<string> orderedIds, ISet<string> enabledIds)
    {
        Reset();
        if (orderedIds != null && enabledIds != null)
        {
            foreach (var id in orderedIds)
            {
                if (enabledIds.Contains(id) && RoutineCatalog.Find(id) != null)
                {
                    PlanIds.Add(id);
                    Results[id] = new StepRecord { Status = StepStatus.Pending, Reason = "" };
                }
            }
        }
        Phase = PlanIds.Count > 0 ? RoutinePhase.Preparing : RoutinePhase.Idle;
    }

    public void MarkStep(string id, StepStatus status, string reason = "")
    {
        if (string.IsNullOrEmpty(id)) return;
        Results[id] = new StepRecord { Status = status, Reason = reason ?? "" };
    }

    public void CountSummary(out int done, out int skipped, out int aborted)
    {
        done = 0;
        skipped = 0;
        aborted = 0;
        foreach (var kv in Results)
        {
            switch (kv.Value.Status)
            {
                case StepStatus.Done: done++; break;
                case StepStatus.Skipped: skipped++; break;
                case StepStatus.Aborted: aborted++; break;
            }
        }
    }

    public string SnapshotJson(
        string orderCsv, string enabledCsv, int minStamina, string planeMode, int stamina, bool visible,
        bool autoSmartSort = false, ISet<string> missingIds = null, ISet<string> manualDisabledIds = null)
    {
        var order = RoutineCatalog.NormalizeOrder(orderCsv);
        var enabled = RoutineCatalog.NormalizeEnabled(enabledCsv);
        var mode = RoutineCatalog.NormalizePlaneMode(planeMode);
        CountSummary(out int done, out int skipped, out int aborted);

        var sb = new StringBuilder(2560);
        sb.Append('{');
        sb.Append("\"visible\":").Append(visible ? "true" : "false");
        sb.Append(",\"autoSmartSort\":").Append(autoSmartSort ? "true" : "false");
        sb.Append(",\"phase\":\"").Append(PhaseToken(Phase)).Append('"');
        sb.Append(",\"stopReason\":\"").Append(EscapeJson(StopReason)).Append('"');
        sb.Append(",\"minStamina\":").Append(RoutineCatalog.ClampMinStamina(minStamina));
        sb.Append(",\"stamina\":").Append(stamina);
        sb.Append(",\"planeMode\":\"").Append(mode).Append('"');
        sb.Append(",\"cursor\":").Append(Cursor);
        sb.Append(",\"total\":").Append(PlanIds.Count);
        sb.Append(",\"done\":").Append(done);
        sb.Append(",\"skipped\":").Append(skipped);
        sb.Append(",\"aborted\":").Append(aborted);
        sb.Append(",\"tasks\":[");

        for (int i = 0; i < order.Count; i++)
        {
            var id = order[i];
            var def = RoutineCatalog.Find(id);
            if (def == null) continue;
            if (i > 0) sb.Append(',');
            var hasRes = Results.TryGetValue(id, out var rec);
            var status = hasRes ? StatusToken(rec.Status) : "pending";
            var reason = hasRes ? rec.Reason : "";
            var tag = id == "craft_paper_plane" ? (mode == "small" ? "耗1纸" : "耗2纸") : def.Tag;

            sb.Append('{');
            sb.Append("\"id\":\"").Append(EscapeJson(def.Id)).Append('"');
            sb.Append(",\"name\":\"").Append(EscapeJson(def.Name)).Append('"');
            sb.Append(",\"tag\":\"").Append(EscapeJson(tag)).Append('"');
            sb.Append(",\"tagCls\":\"").Append(EscapeJson(def.TagClass)).Append('"');
            sb.Append(",\"enabled\":").Append(enabled.Contains(id) ? "true" : "false");
            sb.Append(",\"missing\":").Append(missingIds != null && missingIds.Contains(id) ? "true" : "false");
            sb.Append(",\"manualOff\":").Append(manualDisabledIds != null && manualDisabledIds.Contains(id) ? "true" : "false");
            sb.Append(",\"status\":\"").Append(status).Append('"');
            sb.Append(",\"reason\":\"").Append(EscapeJson(reason)).Append('"');
            sb.Append('}');
        }

        sb.Append("]}");
        return sb.ToString();
    }

    private static string PhaseToken(RoutinePhase phase) => phase switch
    {
        RoutinePhase.Preparing => "running",
        RoutinePhase.RunningStep => "running",
        RoutinePhase.FinishingStep => "running",
        RoutinePhase.Completed => "completed",
        RoutinePhase.Stopped => "stopped",
        _ => "idle"
    };

    private static string StatusToken(StepStatus status) => status switch
    {
        StepStatus.Running => "running",
        StepStatus.Done => "done",
        StepStatus.Skipped => "skipped",
        StepStatus.Aborted => "aborted",
        _ => "pending"
    };

    public static string EscapeJson(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length + 8);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }
}
