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
    public const string Version = "0.1.0";

    internal static new ManualLogSource Log;
    internal static ConfigEntry<bool> CfgEnabled;
    internal static ConfigEntry<string> CfgOrderCsv;
    internal static ConfigEntry<string> CfgEnabledIdsCsv;
    internal static ConfigEntry<int> CfgMinStamina;
    internal static ConfigEntry<string> CfgPaperPlaneMode;
    internal static ConfigFile CfgFile;

    public override void Load()
    {
        Log = base.Log;
        CfgFile = Config;

        CfgEnabled = Config.Bind("General", "Enabled", true,
            "总开关（ModCenter 启停直写）：false = 不注册帧循环且零行为，等效卸载");
        CfgOrderCsv = Config.Bind("Routine", "OrderCsv", RoutineCatalog.DefaultOrderCsv,
            "17 项日常任务执行顺序（逗号分隔内部 ID）");
        CfgEnabledIdsCsv = Config.Bind("Routine", "EnabledIdsCsv", RoutineCatalog.DefaultEnabledCsv,
            "已勾选启用的日常任务（逗号分隔内部 ID）");
        CfgMinStamina = Config.Bind("Routine", "MinStamina", 20,
            new ConfigDescription("精力低于此阈值时自动停止整轮", new AcceptableValueRange<int>(0, 100)));
        CfgPaperPlaneMode = Config.Bind("Routine", "PaperPlaneMode", "large",
            "默认制作纸飞机型号：large（大纸飞机，2纸）或 small（小纸飞机，1纸）");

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
