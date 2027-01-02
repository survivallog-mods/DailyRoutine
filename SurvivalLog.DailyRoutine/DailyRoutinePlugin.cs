using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.DailyRoutine;

[BepInPlugin(Guid, Name, Version)]
public sealed class DailyRoutinePlugin : BasePlugin
{
    public const string Guid = "com.local.survivallog.dailyroutine";
    public const string Name = "DailyRoutine";
    public const string Version = "1.1.0";

    internal static new ManualLogSource Log;
    internal static ConfigEntry<bool> CfgEnabled;
    internal static ConfigEntry<string> CfgOrderCsv;
    internal static ConfigEntry<string> CfgEnabledIdsCsv;
    internal static ConfigEntry<int> CfgMinStamina;
    internal static ConfigEntry<string> CfgPaperPlaneMode;
    internal static ConfigEntry<bool> CfgAutoSmartSort;
    internal static ConfigEntry<string> CfgManualDisabledIdsCsv;
    internal static ConfigFile CfgFile;

    public override void Load()
    {
        Log = base.Log;
        CfgFile = Config;

        CfgEnabled = Config.Bind("General", "Enabled", true,
            "总开关（ModCenter 启停直写）：false = 不注册帧循环且零行为，等效卸载");
        CfgOrderCsv = Config.Bind("Routine", "OrderCsv", RoutineCatalog.DefaultOrderCsv,
            "日常任务执行顺序（逗号分隔内部 ID）");
        CfgEnabledIdsCsv = Config.Bind("Routine", "EnabledIdsCsv", RoutineCatalog.DefaultEnabledCsv,
            "已勾选启用的日常任务（逗号分隔内部 ID）");
        if (RoutineCatalog.MigrateNewTasks(CfgOrderCsv.Value, CfgEnabledIdsCsv.Value, out var migratedOrder, out var migratedEnabled))
        {
            CfgOrderCsv.Value = migratedOrder;
            CfgEnabledIdsCsv.Value = migratedEnabled;
            SaveConfig();
            Log.LogInfo("[DailyRoutine] 检测到新增日常项，已自动追加并启用");
        }
        CfgMinStamina = Config.Bind("Routine", "MinStamina", 20,
            new ConfigDescription("精力低于此阈值时自动停止整轮", new AcceptableValueRange<int>(0, 100)));
        CfgPaperPlaneMode = Config.Bind("Routine", "PaperPlaneMode", "large",
            "默认制作纸飞机型号：large（大纸飞机，2纸）或 small（小纸飞机，1纸）");
        CfgAutoSmartSort = Config.Bind("Routine", "AutoSmartSort", false,
            "开启后每次执行前自动重新扫描家具与站位、按 Buff 吃满与就近路线重排，并自动取消缺家具项");
        CfgManualDisabledIdsCsv = Config.Bind("Routine", "ManualDisabledIdsCsv", RoutineCatalog.ManualDisabledInitSentinel,
            "玩家手动禁用的任务 ID（逗号分隔）：自动智能排序不会重新勾选这些项");
        if (RoutineCatalog.InitManualDisabledIfNeeded(CfgManualDisabledIdsCsv.Value, CfgEnabledIdsCsv.Value, out var initManual))
        {
            CfgManualDisabledIdsCsv.Value = initManual;
            SaveConfig();
        }

        if (!CfgEnabled.Value)
        {
            Log.LogInfo("[DailyRoutine] Enabled=false，本会话不加载");
            return;
        }

        if (!ClassInjector.IsTypeRegisteredInIl2Cpp<RoutineTicker>())
            ClassInjector.RegisterTypeInIl2Cpp<RoutineTicker>();
        var go = new GameObject("DailyRoutine.Ticker");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<RoutineTicker>();

        RoutineRunner.SubscribeInterruptEvents();
        RoutineUi.Install();
        Log.LogInfo("[DailyRoutine] ticker ready (v" + Version + ")");
    }

    internal static void SaveConfig()
    {
        try { CfgFile?.Save(); } catch { }
    }
}

internal sealed class RoutineTicker : MonoBehaviour
{
    public RoutineTicker(IntPtr ptr) : base(ptr) { }
    public RoutineTicker() { }

    public void Update()
    {
        RoutineRunner.FastPoll();
        RoutineUi.FastPoll();
    }
}
