using System;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace SurvivalLog.DailyRoutine;

internal static class RoutineRunner
{
    private const long EventEntityId = -0x44524F55L;
    private const float FinishBufferSec = 0.3f;
    private const float StepTimeoutSec = 60f;

    internal static readonly RoutineRunState State = new();
    internal static int Version { get; private set; } = 1;

    private static IntPtr _worldPtr;
    private static IntPtr _dispatcherPtr;
    private static bool _manualEventHit;
    private static Il2CppSystem.Action _breakHandler;
    private static Il2CppSystem.Action _clearHandler;
    private static Il2CppSystem.Action<Vector3> _inputPosHandler;

    internal static void SubscribeInterruptEvents()
    {
        try
        {
            if (!BaseSingleton<EventDispatcher>.IsInstanceCreated) return;
            var ed = BaseSingleton<EventDispatcher>.Instance;
            if (ed == null || ed.Pointer == _dispatcherPtr) return;

            _breakHandler ??= DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(new Action(OnManualInterruptSignal));
            _clearHandler ??= DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(new Action(OnManualInterruptSignal));
            _inputPosHandler ??= DelegateSupport.ConvertDelegate<Il2CppSystem.Action<Vector3>>(new Action<Vector3>(_ => OnManualInterruptSignal()));

            ed.RegisterNotify_Global(EventEntityId, EnumNotify_Action.BreakCurAction, _breakHandler);
            ed.RegisterNotify_Global(EventEntityId, EnumNotify_Action.ClearActionList, _clearHandler);
            ed.RegisterNotify_Global<Vector3>(EventEntityId, EnumNotify_Action.InputPosition, _inputPosHandler);
            _dispatcherPtr = ed.Pointer;
        }
        catch { }
    }

    private static void OnManualInterruptSignal()
    {
        if (IsRunning() && !ActionDispatch.IsCraftDrivingUi) _manualEventHit = true;
    }

    internal static bool IsRunning()
    {
        return State.Phase is RoutinePhase.Preparing or RoutinePhase.RunningStep or RoutinePhase.FinishingStep;
    }

    internal static void Bump() => Version++;

    internal static bool Start()
    {
        if (!HomeContext.IsPostDisasterHome(out var world, out var role))
        {
            RoutineUi.PushToast("仅灾后家内可执行一键日常", "warn");
            return false;
        }

        if (DailyRoutinePlugin.CfgAutoSmartSort.Value)
        {
            RoutineSmartSort.ApplySmartSort(world, role, out _, out _, out _, out _, out var missingIds);
            RoutineUi.UpdateCachedMissing(missingIds);
        }

        var order = RoutineCatalog.NormalizeOrder(DailyRoutinePlugin.CfgOrderCsv.Value);
        var enabled = RoutineCatalog.NormalizeEnabled(DailyRoutinePlugin.CfgEnabledIdsCsv.Value);
        int minStam = RoutineCatalog.ClampMinStamina(DailyRoutinePlugin.CfgMinStamina.Value);
        float curStam = HomeContext.GetStamina(role);

        State.BeginRun(order, enabled);
        if (State.PlanIds.Count == 0)
        {
            RoutineUi.PushToast("请至少勾选 1 项日常任务", "warn");
            Bump();
            return false;
        }

        if (curStam >= 0f && curStam < minStam)
        {
            State.Phase = RoutinePhase.Stopped;
            State.StopReason = $"精力低于阈值（{(int)curStam} < {minStam}）";
            RoutineUi.PushToast(State.StopReason, "warn");
            Bump();
            return false;
        }

        _manualEventHit = false;
        _worldPtr = world.Pointer;
        SubscribeInterruptEvents();
        Bump();
        DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Runner] 开始执行：共 {State.PlanIds.Count} 项");
        return true;
    }

    internal static void StopManual(string reason = "已手动停止")
    {
        if (!IsRunning()) return;

        if (HomeContext.IsPostDisasterHome(out var world, out var role))
        {
            try
            {
                if (State.ActiveParentListId != 0 && world._ActionManager != null)
                {
                    long curParent = world._ActionManager.GetCurrentParentListIdForGm(role.InstanceId);
                    if (curParent == State.ActiveParentListId)
                        world._ActionManager.BreakCurrentParent(role.InstanceId, true);
                }
                if (ActionDispatch.IsCraftFlowActive)
                    ActionDispatch.CancelCraftFlow(world);
            }
            catch { }
        }

        AbortCurrent(reason);
        RoutineUi.PushToast(reason, "warn");
    }

    internal static void OnWorldReset()
    {
        if (State.Phase != RoutinePhase.Idle)
        {
            State.Reset();
            Bump();
        }
        ActionDispatch.ResetCache();
        _manualEventHit = false;
    }

    internal static void FastPoll()
    {
        var curWorld = HomeContext.CurrentWorldPointer();
        if (curWorld != _worldPtr)
        {
            _worldPtr = curWorld;
            OnWorldReset();
            SubscribeInterruptEvents();
        }

        if (!IsRunning()) return;

        if (!HomeContext.IsPostDisasterHome(out var world, out var role))
        {
            AbortCurrent("离开灾后家内，已停止");
            return;
        }

        SubscribeInterruptEvents();

        bool drivingCraftUi = State.Phase == RoutinePhase.RunningStep && ActionDispatch.IsCraftDrivingUi;
        if (drivingCraftUi)
        {
            _manualEventHit = false;
            StepWatchCraft(world, role);
            return;
        }

        if (_manualEventHit)
        {
            _manualEventHit = false;
            AbortCurrent("检测到玩家手动操作");
            RoutineUi.PushToast("检测到玩家手动操作，已停止", "warn");
            return;
        }

        var am = world._ActionManager;
        if (am != null)
        {
            try
            {
                if (State.Phase is RoutinePhase.Preparing or RoutinePhase.FinishingStep && am.HasManualActionInQueue(role.InstanceId))
                {
                    AbortCurrent("检测到玩家手动操作");
                    RoutineUi.PushToast("检测到玩家手动操作，已停止", "warn");
                    return;
                }
                if (State.Phase == RoutinePhase.RunningStep && State.ActiveParentListId != 0)
                {
                    long curParent = am.GetCurrentParentListIdForGm(role.InstanceId);
                    if (curParent != 0 && curParent != State.ActiveParentListId)
                    {
                        AbortCurrent("检测到玩家手动操作");
                        RoutineUi.PushToast("检测到玩家手动操作，已停止", "warn");
                        return;
                    }
                }
            }
            catch { }
        }

        int minStam = RoutineCatalog.ClampMinStamina(DailyRoutinePlugin.CfgMinStamina.Value);
        float stamina = HomeContext.GetStamina(role);
        if (stamina >= 0f && stamina < minStam)
        {
            var msg = $"精力低于阈值（{(int)stamina} < {minStam}）";
            AbortCurrent(msg);
            RoutineUi.PushToast("已停止：" + msg, "warn");
            return;
        }

        if (State.Phase == RoutinePhase.RunningStep && ActionDispatch.IsCraftFlowActive)
        {
            StepWatchCraft(world, role);
            return;
        }

        if (HomeContext.IsWorldPaused(world)) return;

        switch (State.Phase)
        {
            case RoutinePhase.Preparing:
                StepPrepare(world, role);
                break;
            case RoutinePhase.RunningStep:
                StepWatchRunning(world, role);
                break;
            case RoutinePhase.FinishingStep:
                if (Time.unscaledTime >= State.FinishWaitUntil)
                {
                    State.Phase = RoutinePhase.Preparing;
                    Bump();
                }
                break;
        }
    }

    private static void StepPrepare(BattleLogicWorld world, LeadingRole role)
    {
        State.Cursor++;
        if (State.Cursor >= State.PlanIds.Count)
        {
            State.Phase = RoutinePhase.Completed;
            State.ActiveParentListId = 0;
            State.ActiveToolTableFurnId = 0;
            State.CountSummary(out int done, out int skipped, out _);
            var msg = $"日常完成：执行 {done} 项，跳过 {skipped} 项";
            RoutineUi.PushToast(msg, "ok");
            DailyRoutinePlugin.Log?.LogInfo("[DailyRoutine.Runner] " + msg);
            Bump();
            return;
        }

        var id = State.PlanIds[State.Cursor];
        var def = RoutineCatalog.Find(id);
        var mode = RoutineCatalog.NormalizePlaneMode(DailyRoutinePlugin.CfgPaperPlaneMode.Value);
        var res = ActionDispatch.TryDispatch(def, mode, world, role);

        if (res.Outcome == DispatchOutcome.LowStamina)
        {
            int minStam = RoutineCatalog.ClampMinStamina(DailyRoutinePlugin.CfgMinStamina.Value);
            float curStam = HomeContext.GetStamina(role);
            if (curStam >= 0f && curStam >= minStam)
            {
                var reason = string.IsNullOrEmpty(res.SkipReason) ? "精力未达门槛" : res.SkipReason;
                DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Skipped({reason}, stam={curStam:F0}>={minStam})");
                State.MarkStep(id, StepStatus.Skipped, reason);
                State.ActiveParentListId = 0;
                State.ActiveToolTableFurnId = 0;
                State.Phase = RoutinePhase.Preparing;
                Bump();
                return;
            }
            AbortCurrent(res.SkipReason);
            RoutineUi.PushToast("已停止：" + res.SkipReason, "warn");
            return;
        }

        if (res.Outcome == DispatchOutcome.Skipped)
        {
            DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Skipped({res.SkipReason})");
            State.MarkStep(id, StepStatus.Skipped, res.SkipReason);
            State.ActiveParentListId = 0;
            State.ActiveToolTableFurnId = 0;
            State.Phase = RoutinePhase.Preparing;
            Bump();
            return;
        }

        _manualEventHit = false;
        State.ActiveParentListId = res.ParentListId;
        State.ActiveToolTableFurnId = 0;
        State.StepStartedAt = Time.unscaledTime;
        State.MarkStep(id, StepStatus.Running, ActionDispatch.IsCraftFlowActive ? "前往工作台" : "执行中");
        State.Phase = RoutinePhase.RunningStep;
        DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Dispatched(list={res.ParentListId})");
        Bump();
    }

    private static void StepWatchCraft(BattleLogicWorld world, LeadingRole role)
    {
        var id = State.PlanIds[State.Cursor];
        float elapsed = Time.unscaledTime - State.StepStartedAt;
        if (elapsed >= StepTimeoutSec)
        {
            ActionDispatch.CancelCraftFlow(world);
            DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Timeout");
            FinishStep(id, StepStatus.Skipped, "执行超时");
            return;
        }

        var tick = ActionDispatch.TickCraftFlow(world, role, out var statusText, out var detail);
        switch (tick)
        {
            case CraftTickStatus.Pending:
                if (!string.IsNullOrEmpty(statusText))
                {
                    if (!State.Results.TryGetValue(id, out var cur) || cur.Reason != statusText)
                    {
                        State.MarkStep(id, StepStatus.Running, statusText);
                        Bump();
                    }
                }
                break;
            case CraftTickStatus.Done:
                var doneMsg = detail ?? "已完成";
                DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Done({doneMsg})");
                FinishStep(id, StepStatus.Done, doneMsg);
                break;
            case CraftTickStatus.Skipped:
                var skipMsg = detail ?? "制作失败";
                int craftMinStam = RoutineCatalog.ClampMinStamina(DailyRoutinePlugin.CfgMinStamina.Value);
                float craftCurStam = HomeContext.GetStamina(role);
                if (skipMsg.Contains("精力", StringComparison.Ordinal) && craftCurStam >= 0f && craftCurStam < craftMinStam)
                {
                    AbortCurrent("原版提示精力不足");
                    RoutineUi.PushToast("已停止：原版提示精力不足", "warn");
                }
                else
                {
                    DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Skipped({skipMsg})");
                    FinishStep(id, StepStatus.Skipped, skipMsg);
                }
                break;
            case CraftTickStatus.ManualAborted:
                var abortMsg = detail ?? "检测到玩家手动操作";
                AbortCurrent(abortMsg);
                RoutineUi.PushToast(abortMsg + "，已停止", "warn");
                break;
        }
    }

    private static void StepWatchRunning(BattleLogicWorld world, LeadingRole role)
    {
        var id = State.PlanIds[State.Cursor];
        float elapsed = Time.unscaledTime - State.StepStartedAt;

        if (elapsed >= StepTimeoutSec)
        {
            DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Timeout");
            FinishStep(id, StepStatus.Skipped, "执行超时");
            return;
        }

        if (!ActionDispatch.IsStepCompleted(world, role.InstanceId, State.ActiveParentListId, State.ActiveToolTableFurnId))
            return;

        if (ActionDispatch.VerifyStepCompleted(world, role, elapsed, out var doneDetail, out var failReason))
        {
            var detail = doneDetail ?? "已完成";
            DailyRoutinePlugin.Log?.LogInfo($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Done({detail})");
            FinishStep(id, StepStatus.Done, detail);
        }
        else
        {
            var reason = failReason ?? "未能执行";
            DailyRoutinePlugin.Log?.LogWarning($"[DailyRoutine.Runner] #{State.Cursor + 1} {id} -> Skipped({reason}, elapsed={elapsed:F2}s)");
            FinishStep(id, StepStatus.Skipped, reason);
        }
    }

    private static void FinishStep(string id, StepStatus status, string detail)
    {
        State.MarkStep(id, status, detail);
        State.ActiveParentListId = 0;
        State.ActiveToolTableFurnId = 0;
        State.FinishWaitUntil = Time.unscaledTime + FinishBufferSec;
        State.Phase = RoutinePhase.FinishingStep;
        Bump();
    }

    private static void AbortCurrent(string reason)
    {
        if (ActionDispatch.IsCraftFlowActive && HomeContext.IsPostDisasterHome(out var world, out _))
            ActionDispatch.CancelCraftFlow(world);
        if (State.Cursor >= 0 && State.Cursor < State.PlanIds.Count)
        {
            var curId = State.PlanIds[State.Cursor];
            if (State.Results.TryGetValue(curId, out var rec) && rec.Status == StepStatus.Running)
                State.MarkStep(curId, StepStatus.Aborted, "已中断");
        }
        State.ActiveParentListId = 0;
        State.ActiveToolTableFurnId = 0;
        State.Phase = RoutinePhase.Stopped;
        State.StopReason = reason ?? "已停止";
        _manualEventHit = false;
        Bump();
        DailyRoutinePlugin.Log?.LogInfo("[DailyRoutine.Runner] 停止：" + State.StopReason);
    }
}
