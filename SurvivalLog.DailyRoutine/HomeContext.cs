using System;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.Battle.Show;

namespace SurvivalLog.DailyRoutine;

internal static class HomeContext
{
    internal static bool IsPostDisasterHome(out BattleLogicWorld world, out LeadingRole role)
    {
        world = null;
        role = null;
        try
        {
            if (!BaseSingleton<BattleLogicWorld>.IsInstanceCreated) return false;
            world = BaseSingleton<BattleLogicWorld>.Instance;
            if (world == null) return false;

            var gtm = world._GameTimeManager;
            if (gtm == null || gtm.WorldStateType != WorldStateType.PostDisaster) return false;

            var am = world._AgentManager;
            if (am == null) return false;

            role = am.GetLeadingRole();
            if (role == null) return false;

            int mapId = CurrentMapId(am);
            return mapId > 0 && am.IsHomeMap(mapId);
        }
        catch
        {
            world = null;
            role = null;
            return false;
        }
    }

    internal static int CurrentMapId(AgentManager am)
    {
        try
        {
            if (BaseSingleton<BattleShowWorld>.IsInstanceCreated)
            {
                var show = BaseSingleton<BattleShowWorld>.Instance;
                if (show != null && show._mapConfigId > 0) return show._mapConfigId;
            }
        }
        catch { }

        try
        {
            if (am != null) return am.GetHomeMapId();
        }
        catch { }

        return 0;
    }

    internal static float GetStamina(LeadingRole role)
    {
        if (role == null) return -1f;
        try
        {
            var attr = AgentTools.GetAgentComponent<AttributeComponent>(role);
            if (attr == null) return -1f;
            return attr.GetTotalValue_Float(AttrName.Stamina);
        }
        catch
        {
            return -1f;
        }
    }

    internal static bool IsPowerOff(BattleLogicWorld world)
    {
        try
        {
            return world?._PowerManager?.IsPowerOff() == true;
        }
        catch
        {
            return false;
        }
    }

    internal static bool IsWorldPaused(BattleLogicWorld world)
    {
        try
        {
            return world != null && world.IsPause;
        }
        catch
        {
            return false;
        }
    }

    internal static IntPtr CurrentWorldPointer()
    {
        try
        {
            if (!BaseSingleton<BattleLogicWorld>.IsInstanceCreated) return IntPtr.Zero;
            var w = BaseSingleton<BattleLogicWorld>.Instance;
            return w != null ? w.Pointer : IntPtr.Zero;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }
}
