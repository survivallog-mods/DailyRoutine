using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using GameCore.HotUpdate;
using GameCore.HotUpdate.ReduxUI;
using Il2CppInterop.Runtime;
using UnityEngine;
using Vuplex.WebView;

namespace SurvivalLog.DailyRoutine;

internal static class RoutineUi
{
    private const string ResourceName = "SurvivalLog.DailyRoutine.routineui.page.js";
    private const string PageId = "CoreUI1";
    private const string MsgType = "DAILY_ROUTINE";
    private const string ReadyPrefix = "2\x1E" + PageId + "\x1E";
    private const string MsgPrefix = "3\x1E" + PageId + "\x1E" + MsgType + "\x1E";

    private static string _pageJsJson;
    private static bool _installed;
    private static bool _callbackBound;
    private static bool _forceInject = true;
    private static float _nextCheckAt;
    private static float _nextMissingScanAt;
    private static int _lastVersion = -1;
    private static int _lastStamina = int.MinValue;
    private static bool _lastVisible;
    private static string _lastCfgSig = "";
    private static HashSet<string> _cachedMissingIds;
    private static string _cachedMissingSig = "";
    private static string _lastErrLogged;
    private static IntPtr _webViewPtr;
    private static IntPtr _boundVmPtr;
    private static IWebView _webView;
    private static Il2CppSystem.EventHandler<EventArgs<string>> _webMessageHandler;
    private static Il2CppSystem.Action<string> _callbackHandler;

    internal static void Install()
    {
        if (_installed || !DailyRoutinePlugin.CfgEnabled.Value) return;
        _installed = true;
    }

    internal static void UpdateCachedMissing(HashSet<string> missingIds)
    {
        _cachedMissingIds = missingIds;
        if (missingIds == null || missingIds.Count == 0) _cachedMissingSig = "";
        else _cachedMissingSig = string.Join(",", RoutineCatalog.All.Select(t => t.Id).Where(missingIds.Contains));
        _nextMissingScanAt = Time.unscaledTime + 2f;
    }

    internal static void FastPoll()
    {
        if (!DailyRoutinePlugin.CfgEnabled.Value) return;
        bool urgent = RoutineRunner.Version != _lastVersion;
        if (!urgent && Time.unscaledTime < _nextCheckAt) return;
        _nextCheckAt = Time.unscaledTime + 0.25f;

        AttachWebView();
        if (!BindCallback()) return;

        var web = _webView;
        if (web == null) return;

        bool visible = HomeContext.IsPostDisasterHome(out var world, out var role);
        int stamina = visible ? (int)HomeContext.GetStamina(role) : -1;
        if (!visible)
        {
            _cachedMissingIds = null;
            _cachedMissingSig = "";
        }
        else if (_cachedMissingIds == null || Time.unscaledTime >= _nextMissingScanAt)
        {
            UpdateCachedMissing(RoutineSmartSort.ScanMissingIds(world, role));
        }

        string cfgSig = DailyRoutinePlugin.CfgOrderCsv.Value + "|" + DailyRoutinePlugin.CfgEnabledIdsCsv.Value
            + "|" + DailyRoutinePlugin.CfgMinStamina.Value + "|" + DailyRoutinePlugin.CfgPaperPlaneMode.Value
            + "|" + (DailyRoutinePlugin.CfgAutoSmartSort.Value ? "1" : "0")
            + "|" + DailyRoutinePlugin.CfgManualDisabledIdsCsv.Value
            + "|" + _cachedMissingSig;

        if (!_forceInject
            && visible == _lastVisible
            && stamina == _lastStamina
            && cfgSig == _lastCfgSig
            && RoutineRunner.Version == _lastVersion)
        {
            return;
        }

        if (_pageJsJson == null && !LoadPageJs()) return;

        var manualDisabled = RoutineCatalog.NormalizeIdSet(DailyRoutinePlugin.CfgManualDisabledIdsCsv.Value);
        string json = RoutineRunner.State.SnapshotJson(
            DailyRoutinePlugin.CfgOrderCsv.Value,
            DailyRoutinePlugin.CfgEnabledIdsCsv.Value,
            DailyRoutinePlugin.CfgMinStamina.Value,
            DailyRoutinePlugin.CfgPaperPlaneMode.Value,
            stamina,
            visible,
            DailyRoutinePlugin.CfgAutoSmartSort.Value,
            _cachedMissingIds,
            manualDisabled);

        bool needInject = _forceInject;
        string retryStmt = needInject
            ? "if(window.vuplex&&window.vuplex.postMessage)window.vuplex.postMessage('3\\x1E" + PageId + "\\x1E" + MsgType + "\\x1E{\"cmd\":\"retry\"}');"
            : "";
        string script =
            "(function(){try{var f=document.getElementById('" + PageId + "');" +
            "var w=f&&f.contentWindow;var d=w&&w.document;" +
            "if(!f||!w||!d||!d.body||w.location.href==='about:blank'){" + retryStmt + "return;}" +
            "if(!w.__DrInstalled){w.eval(" + _pageJsJson + ");}" +
            "if(typeof w.__drSync==='function')w.__drSync(" + json + ");" +
            "}catch(e){try{if(window.vuplex&&window.vuplex.postMessage)window.vuplex.postMessage('3\\x1E" + PageId + "\\x1E" + MsgType + "\\x1E'+JSON.stringify({cmd:'err',msg:e&&e.message?e.message:String(e)}));}catch(_){}}})()";

        _forceInject = false;
        _lastVisible = visible;
        _lastStamina = stamina;
        _lastCfgSig = cfgSig;
        _lastVersion = RoutineRunner.Version;

        try
        {
            web.ExecuteJavaScript(script, null);
        }
        catch (Exception e)
        {
            _forceInject = true;
            DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.UI] ExecuteJavaScript 异常: " + e.Message);
        }
    }

    internal static void PushToast(string text, string kind = "")
    {
        try
        {
            var web = GetWebView();
            if (web == null) return;
            var payload = "{\"text\":\"" + RoutineRunState.EscapeJson(text ?? "") + "\",\"kind\":\"" + RoutineRunState.EscapeJson(kind ?? "") + "\"}";
            var script =
                "(function(){var f=document.getElementById('" + PageId + "');var w=f&&f.contentWindow;" +
                "if(w&&w.__DrInstalled&&typeof w.__drToast==='function')w.__drToast(" + payload + ");})()";
            web.ExecuteJavaScript(script, null);
        }
        catch { }
    }

    private static void AttachWebView()
    {
        var web = GetWebView();
        if (web == null) return;
        if (web.Pointer == _webViewPtr) return;
        DetachWebView();
        try
        {
            _webMessageHandler ??= DelegateSupport.ConvertDelegate<Il2CppSystem.EventHandler<EventArgs<string>>>(
                new Action<Il2CppSystem.Object, EventArgs<string>>(OnWebMessage));
            web.add_MessageEmitted(_webMessageHandler);
            _webView = web;
            _webViewPtr = web.Pointer;
            _forceInject = true;
        }
        catch { }
    }

    private static void DetachWebView()
    {
        if (_webView != null && _webMessageHandler != null)
        {
            try { _webView.remove_MessageEmitted(_webMessageHandler); } catch { }
        }
        _webView = null;
        _webViewPtr = IntPtr.Zero;
        _boundVmPtr = IntPtr.Zero;
        _callbackBound = false;
    }

    private static bool BindCallback()
    {
        bool pagePresent = false;
        try
        {
            if (!BaseSingleton<ReduxUISystem>.IsInstanceCreated) return false;
            var map = BaseSingleton<ReduxUISystem>.Instance?.GetWebUILayer()?.PageMap;
            if (map == null || !map.TryGetValue(PageId, out var vm) || vm == null) return false;
            pagePresent = true;
            if (vm.Pointer == _boundVmPtr && _callbackBound
                && vm.callbackMap != null && vm.callbackMap.ContainsKey(MsgType))
                return true;

            _callbackHandler ??= DelegateSupport.ConvertDelegate<Il2CppSystem.Action<string>>(
                new Action<string>(OnMessage));
            vm.RegisterCallback(MsgType, _callbackHandler);
            _boundVmPtr = vm.Pointer;
            _callbackBound = true;
            return true;
        }
        catch { _callbackBound = false; return pagePresent; }
    }

    private static void OnWebMessage(Il2CppSystem.Object sender, EventArgs<string> e)
    {
        var msg = e?.Value;
        if (string.IsNullOrEmpty(msg) || msg.Length < 2 || msg[1] != '\x1E') return;
        if ((msg[0] == '2' && msg.StartsWith(ReadyPrefix, StringComparison.Ordinal)) || msg[0] == '1')
        {
            _boundVmPtr = IntPtr.Zero;
            _callbackBound = false;
            _forceInject = true;
            return;
        }
        if (!_callbackBound && msg[0] == '3' && msg.StartsWith(MsgPrefix, StringComparison.Ordinal))
        {
            OnMessage(msg.Substring(MsgPrefix.Length));
        }
    }

    private static void OnMessage(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        var cmd = MatchString(json, "cmd");
        if (cmd == "retry")
        {
            _forceInject = true;
            return;
        }
        if (cmd == "err")
        {
            var errMsg = MatchString(json, "msg") ?? "";
            if (!string.Equals(errMsg, _lastErrLogged, StringComparison.Ordinal))
            {
                _lastErrLogged = errMsg;
                DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.UI] 脚本异常: " + errMsg);
            }
            return;
        }
        DailyRoutinePlugin.Log?.LogInfo("[DailyRoutine.UI] cmd=" + cmd);
        switch (cmd)
        {
            case "start":
                RoutineRunner.Start();
                break;
            case "stop":
                RoutineRunner.StopManual("已手动停止");
                break;
            case "setOrder":
                if (RoutineRunner.IsRunning()) return;
                var ord = RoutineCatalog.NormalizeOrder(MatchString(json, "value"));
                DailyRoutinePlugin.CfgOrderCsv.Value = string.Join(",", ord);
                bool turnedOffAuto = DailyRoutinePlugin.CfgAutoSmartSort.Value;
                if (turnedOffAuto) DailyRoutinePlugin.CfgAutoSmartSort.Value = false;
                DailyRoutinePlugin.SaveConfig();
                RoutineRunner.Bump();
                if (turnedOffAuto) PushToast("已切换为手动排序", "");
                break;
            case "setEnabled":
                if (RoutineRunner.IsRunning()) return;
                var enRaw = MatchString(json, "value");
                var prevEn = RoutineCatalog.NormalizeEnabled(DailyRoutinePlugin.CfgEnabledIdsCsv.Value);
                var en = RoutineCatalog.NormalizeEnabled(enRaw ?? "");
                var prevManual = RoutineCatalog.NormalizeIdSet(DailyRoutinePlugin.CfgManualDisabledIdsCsv.Value);
                var nextManual = RoutineCatalog.UpdateManualDisabled(prevEn, en, prevManual, _cachedMissingIds);
                DailyRoutinePlugin.CfgManualDisabledIdsCsv.Value = string.Join(",", RoutineCatalog.All.Select(t => t.Id).Where(nextManual.Contains));
                DailyRoutinePlugin.CfgEnabledIdsCsv.Value = string.Join(",", en);
                if (DailyRoutinePlugin.CfgAutoSmartSort.Value && HomeContext.IsPostDisasterHome(out var ew, out var er))
                {
                    RoutineSmartSort.ApplySmartSort(ew, er, out _, out _, out _, out _, out var freshMissing);
                    UpdateCachedMissing(freshMissing);
                }
                else
                {
                    DailyRoutinePlugin.SaveConfig();
                }
                RoutineRunner.Bump();
                break;
            case "setMinStamina":
                if (RoutineRunner.IsRunning()) return;
                var ms = Regex.Match(json, "\"value\"\\s*:\\s*(-?\\d+)");
                if (ms.Success && int.TryParse(ms.Groups[1].Value, out int v))
                {
                    DailyRoutinePlugin.CfgMinStamina.Value = RoutineCatalog.ClampMinStamina(v);
                    DailyRoutinePlugin.SaveConfig();
                    RoutineRunner.Bump();
                }
                break;
            case "setPlaneMode":
                if (RoutineRunner.IsRunning()) return;
                DailyRoutinePlugin.CfgPaperPlaneMode.Value = RoutineCatalog.NormalizePlaneMode(MatchString(json, "value"));
                DailyRoutinePlugin.SaveConfig();
                RoutineRunner.Bump();
                break;
            case "resetOrder":
                if (RoutineRunner.IsRunning()) return;
                DailyRoutinePlugin.CfgOrderCsv.Value = RoutineCatalog.DefaultOrderCsv;
                DailyRoutinePlugin.CfgAutoSmartSort.Value = false;
                DailyRoutinePlugin.SaveConfig();
                RoutineRunner.Bump();
                PushToast("已恢复推荐默认顺序（手动排序）", "ok");
                break;
            case "smartSort":
                if (RoutineRunner.IsRunning()) return;
                if (DailyRoutinePlugin.CfgAutoSmartSort.Value)
                {
                    DailyRoutinePlugin.CfgAutoSmartSort.Value = false;
                    DailyRoutinePlugin.SaveConfig();
                    RoutineRunner.Bump();
                    PushToast("已关闭自动智能排序，可手动拖拽调序", "");
                    break;
                }
                if (!HomeContext.IsPostDisasterHome(out var sw, out var sr))
                {
                    PushToast("仅灾后家内可开启智能排序", "warn");
                    break;
                }
                DailyRoutinePlugin.CfgAutoSmartSort.Value = true;
                RoutineSmartSort.ApplySmartSort(sw, sr, out int located, out int missingCnt, out _, out int restoredCnt, out var smartMissing);
                UpdateCachedMissing(smartMissing);
                RoutineRunner.Bump();
                var tip = $"已开启智能排序（可用 {located} 项";
                if (missingCnt > 0) tip += $"，缺家具 {missingCnt} 项";
                if (restoredCnt > 0) tip += $"，恢复 {restoredCnt} 项";
                PushToast(tip + "）：每次执行前自动重排，不想做的取消勾选即可禁用", "ok");
                break;
        }
    }

    private static string MatchString(string json, string key)
    {
        var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
        return m.Success ? m.Groups[1].Value : null;
    }

    private static bool LoadPageJs()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
            if (stream == null)
            {
                DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.UI] 内嵌资源缺失: " + ResourceName);
                return false;
            }
            using var reader = new StreamReader(stream, Encoding.UTF8);
            _pageJsJson = "\"" + RoutineRunState.EscapeJson(reader.ReadToEnd()) + "\"";
            return true;
        }
        catch (Exception e)
        {
            DailyRoutinePlugin.Log?.LogWarning("[DailyRoutine.UI] 读取脚本失败: " + e.Message);
            return false;
        }
    }

    private static IWebView GetWebView()
    {
        try
        {
            if (!BaseSingleton<ReduxUISystem>.IsInstanceCreated) return null;
            return BaseSingleton<ReduxUISystem>.Instance?.GetWebUILayer()?.canvasWebViewPrefab?.WebView;
        }
        catch { return null; }
    }
}
