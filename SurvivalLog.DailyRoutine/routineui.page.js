(function () {
  if (window.__DrInstalled) return;
  window.__DrInstalled = true;

  var MSG_TYPE = 'DAILY_ROUTINE';
  var PAGE_ID = 'CoreUI1';
  var TOAST_MS = 3600;

  var CSS = ''
    + '#drEntryWrap{display:none;align-items:center;gap:6px;position:relative;z-index:102;font-family:"Microsoft YaHei","PingFang SC","Noto Sans SC",sans-serif;}'
    + '#drEntryWrap.on{display:inline-flex;}'
    + '#drEntryWrap.floating{position:fixed;left:14px;bottom:298px;}'
    + '#drEntryWrap button{font-family:inherit;cursor:pointer;}'
    + '#drEntryWrap button:focus-visible,#drRoot button:focus-visible,#drRoot input:focus-visible,#drRoot select:focus-visible{outline:2px solid #ffd54f;outline-offset:2px;}'
    + '#drPillMain{position:relative;width:45px;height:45px;padding:0;flex-direction:column;gap:1px;overflow:visible;}'
    + '#drPillMain .dr-main-ico{display:inline-flex;align-items:center;justify-content:center;line-height:1;}'
    + '#drPillMain .dr-main-sub{font-size:10px;line-height:1;font-weight:700;font-variant-numeric:tabular-nums;color:#ffd54f;display:none;}'
    + '#drEntryWrap.running #drPillMain{border-color:#FFC107;color:#ffd54f;box-shadow:0 0 8px rgba(255,193,7,0.35),0 2px 4px rgba(0,0,0,0.4);}'
    + '#drEntryWrap.running #drPillMain .dr-main-sub{display:block;}'
    + '#drPillMain .dr-tip{display:none;position:absolute;left:52px;top:50%;transform:translateY(-50%);padding:6px 10px;border-radius:6px;background:rgba(24,26,32,0.96);border:1px solid rgba(255,255,255,0.16);box-shadow:0 6px 18px rgba(0,0,0,0.5);white-space:nowrap;pointer-events:none;text-align:left;z-index:130;}'
    + '#drPillMain:hover .dr-tip{display:block;}'
    + '#drPillMain .dr-tip-n{font-size:12px;font-weight:700;color:#ffd54f;line-height:1.3;}'
    + '#drPillMain .dr-tip-d{font-size:11px;color:#cbd5e1;line-height:1.3;margin-top:2px;}'
    + '#drPillGear{width:26px;height:26px;padding:0;font-size:13px;color:#cfd5df;flex-shrink:0;}'
    + '#drPillGear.open{border-color:rgba(255,213,79,0.65);color:#ffd54f;background-color:rgba(70,64,46,0.94);}'
    + '#drRoot{position:fixed;inset:0;pointer-events:none;z-index:120;font-family:"Microsoft YaHei","PingFang SC","Noto Sans SC",sans-serif;color:#f4f6f9;font-size:11.5px;line-height:1.35;}'
    + '#drRoot *{box-sizing:border-box;}'
    + '#drRoot button,#drRoot input,#drRoot select{font:inherit;color:inherit;}'
    + '#drRoot button{cursor:pointer;}'
    + '#drRoot button:disabled,#drRoot input:disabled,#drRoot select:disabled{opacity:.42;cursor:not-allowed;}'
    + '#drPanel{position:fixed;left:84px;bottom:72px;width:326px;max-height:min(440px,calc(100vh - 88px));display:none;flex-direction:column;border-radius:10px;background:rgba(26,29,36,0.94);border:1px solid rgba(255,255,255,0.15);box-shadow:0 14px 36px rgba(0,0,0,0.62);backdrop-filter:blur(12px);pointer-events:auto;overflow:hidden;z-index:123;}'
    + '#drPanel.open{display:flex;}'
    + '#drPanel .dr-head{flex:0 0 auto;display:flex;align-items:center;gap:6px;padding:6px 10px;border-bottom:1px solid rgba(255,255,255,0.08);background:rgba(255,255,255,0.02);}'
    + '#drPanel .dr-head-ico{width:21px;height:21px;border-radius:6px;background:rgba(255,213,79,0.14);border:1px solid rgba(255,213,79,0.36);color:#ffd54f;display:flex;align-items:center;justify-content:center;}'
    + '#drPanel .dr-head-title{font-size:12.5px;font-weight:700;color:#f4f6f9;}'
    + '#drPanel .dr-head-count{font-size:10.5px;color:#8a94a3;font-variant-numeric:tabular-nums;}'
    + '#drPanel .dr-badge{margin-left:auto;font-size:10px;padding:1px 7px;border-radius:999px;border:1px solid rgba(255,255,255,0.14);color:#b9c1cc;background:rgba(255,255,255,0.05);}'
    + '#drPanel .dr-badge.running{border-color:rgba(255,213,79,0.6);color:#ffd54f;background:rgba(255,213,79,0.12);}'
    + '#drPanel .dr-badge.completed{border-color:rgba(34,197,94,0.55);color:#86efac;background:rgba(34,197,94,0.12);}'
    + '#drPanel .dr-badge.stopped{border-color:rgba(239,68,68,0.55);color:#fca5a5;background:rgba(239,68,68,0.12);}'
    + '#drPanel .dr-close{width:22px;height:22px;padding:0;border-radius:5px;border:1px solid transparent;background:transparent;color:#8a94a3;display:flex;align-items:center;justify-content:center;}'
    + '#drPanel .dr-close:hover{background:rgba(255,255,255,0.09);color:#fff;border-color:rgba(255,255,255,0.12);}'
    + '#drPanel .dr-controls{flex:0 0 auto;padding:6px 10px;border-bottom:1px solid rgba(255,255,255,0.08);display:flex;flex-direction:column;gap:5px;background:rgba(0,0,0,0.16);}'
    + '#drPanel .dr-ctrl-row{display:flex;align-items:center;gap:6px;font-size:11px;color:#b9c1cc;}'
    + '#drPanel .dr-ctrl-row input[type=range]{flex:1;accent-color:#ffd54f;cursor:pointer;}'
    + '#drPanel .dr-num{min-width:24px;text-align:right;color:#f4f6f9;font-weight:700;font-variant-numeric:tabular-nums;}'
    + '#drPanel .dr-links{display:flex;align-items:center;gap:4px;}'
    + '#drPanel .dr-link{padding:2px 5px;border-radius:4px;border:1px solid rgba(255,255,255,0.1);background:rgba(255,255,255,0.04);color:#b9c1cc;font-size:10px;white-space:nowrap;}'
    + '#drPanel .dr-link:hover:not(:disabled){border-color:#ffd54f;color:#ffd54f;}'
    + '#drPanel .dr-link.smart{border-color:rgba(255,213,79,0.45);color:#ffd54f;background:rgba(255,213,79,0.1);}'
    + '#drPanel .dr-link.smart:hover:not(:disabled){border-color:#ffd54f;background:rgba(255,213,79,0.2);}'
    + '#drPanel .dr-link.smart.on{border-color:#ffd54f;color:#1a1a1a;background:linear-gradient(180deg,#ffd54f 0%,#f5b800 100%);font-weight:700;}'
    + '#drPanel .dr-link.smart.on:hover:not(:disabled){background:#ffe082;color:#1a1a1a;}'
    + '#drPanel .dr-hint{margin-left:auto;font-size:9.5px;color:#8a94a3;white-space:nowrap;}'
    + '#drPanel .dr-smart-note{display:none;padding:3px 7px;border-radius:5px;font-size:10px;line-height:1.3;color:#fde68a;background:rgba(255,213,79,0.1);border:1px solid rgba(255,213,79,0.28);}'
    + '#drPanel .dr-smart-note.on{display:block;}'
    + '#drPanel .dr-list{flex:1 1 auto;min-height:0;overflow-y:auto;padding:4px 6px;display:flex;flex-direction:column;gap:3px;scrollbar-width:thin;scrollbar-color:rgba(255,255,255,0.22) transparent;}'
    + '#drPanel .dr-list::-webkit-scrollbar{width:5px;height:5px;}'
    + '#drPanel .dr-list::-webkit-scrollbar-track{background:transparent;}'
    + '#drPanel .dr-list::-webkit-scrollbar-thumb{background:rgba(255,255,255,0.2);border-radius:3px;}'
    + '#drPanel .dr-list::-webkit-scrollbar-thumb:hover{background:rgba(255,213,79,0.52);}'
    + '#drPanel .dr-list::-webkit-scrollbar-corner{background:transparent;}'
    + '#drPanel .dr-row{position:relative;min-height:27px;display:flex;align-items:center;gap:5px;padding:2px 6px;border-radius:6px;background:rgba(255,255,255,0.04);border:1px solid rgba(255,255,255,0.05);}'
    + '#drPanel .dr-row:hover{background:rgba(255,255,255,0.09);}'
    + '#drPanel .dr-row.disabled{opacity:.52;}'
    + '#drPanel .dr-row.running{background:rgba(255,213,79,0.12);border-color:rgba(255,213,79,0.55);box-shadow:inset 2px 0 0 #ffd54f;}'
    + '#drPanel .dr-row.done{background:rgba(34,197,94,0.08);border-color:rgba(34,197,94,0.28);}'
    + '#drPanel .dr-row.skipped{background:rgba(148,163,184,0.07);border-color:rgba(148,163,184,0.22);}'
    + '#drPanel .dr-row.aborted{background:rgba(239,68,68,0.08);border-color:rgba(239,68,68,0.35);}'
    + '#drPanel .dr-row.dragging{opacity:.42;border-style:dashed;border-color:#ffd54f;}'
    + '#drPanel .dr-row.drop-before::before,#drPanel .dr-row.drop-after::after{content:"";position:absolute;left:5px;right:5px;height:2px;background:#ffd54f;border-radius:2px;pointer-events:none;z-index:3;}'
    + '#drPanel .dr-row.drop-before::before{top:-2px;}'
    + '#drPanel .dr-row.drop-after::after{bottom:-2px;}'
    + '#drPanel .dr-grip{width:11px;height:18px;display:flex;align-items:center;justify-content:center;color:#8a94a3;cursor:grab;flex-shrink:0;}'
    + '#drPanel .dr-idx{width:16px;font-size:10px;color:#8a94a3;text-align:center;font-variant-numeric:tabular-nums;flex-shrink:0;}'
    + '#drPanel .dr-chk{width:13px;height:13px;accent-color:#ffd54f;cursor:pointer;flex-shrink:0;}'
    + '#drPanel .dr-name{font-size:11.5px;color:#f4f6f9;white-space:nowrap;flex-shrink:0;}'
    + '#drPanel .dr-tag{font-size:9.5px;padding:1px 4px;border-radius:4px;border:1px solid rgba(255,255,255,0.1);color:#8a94a3;background:rgba(255,255,255,0.04);white-space:nowrap;}'
    + '#drPanel .dr-tag.power{border-color:rgba(56,189,248,0.35);color:#7dd3fc;background:rgba(56,189,248,0.08);}'
    + '#drPanel .dr-tag.item{border-color:rgba(245,158,11,0.38);color:#fcd34d;background:rgba(245,158,11,0.09);}'
    + '#drPanel .dr-tag.pet{border-color:rgba(167,139,250,0.38);color:#c4b5fd;background:rgba(167,139,250,0.09);}'
    + '#drPanel .dr-tag.missing{border-color:rgba(148,163,184,0.34);color:#94a3b8;background:rgba(148,163,184,0.1);}'
    + '#drPanel .dr-tag.manual{border-color:rgba(248,113,113,0.34);color:#fca5a5;background:rgba(239,68,68,0.1);}'
    + '#drPanel .dr-select{height:20px;padding:0 4px;border-radius:4px;border:1px solid rgba(245,158,11,0.45);background:rgba(20,23,30,0.95);color:#fcd34d;font-size:10px;line-height:18px;cursor:pointer;outline:none;max-width:84px;}'
    + '#drPanel .dr-select option{background:#181b22;color:#f4f6f9;}'
    + '#drPanel .dr-right{margin-left:auto;display:flex;align-items:center;gap:3px;min-width:0;}'
    + '#drPanel .dr-st{font-size:9.5px;padding:1px 5px;border-radius:999px;white-space:nowrap;max-width:96px;overflow:hidden;text-overflow:ellipsis;}'
    + '#drPanel .dr-st.running{background:rgba(255,213,79,0.18);color:#ffd54f;}'
    + '#drPanel .dr-st.done{background:rgba(34,197,94,0.16);color:#86efac;}'
    + '#drPanel .dr-st.skipped{background:rgba(148,163,184,0.16);color:#cbd5e1;}'
    + '#drPanel .dr-st.aborted{background:rgba(239,68,68,0.18);color:#fca5a5;}'
    + '#drPanel .dr-mv{width:19px;height:19px;padding:0;border-radius:4px;border:1px solid rgba(255,255,255,0.1);background:rgba(255,255,255,0.03);color:#b9c1cc;display:inline-flex;align-items:center;justify-content:center;}'
    + '#drPanel .dr-mv:hover:not(:disabled){border-color:#ffd54f;color:#ffd54f;background:rgba(255,213,79,0.1);}'
    + '#drPanel .dr-foot{flex:0 0 auto;padding:6px 10px;border-top:1px solid rgba(255,255,255,0.08);background:rgba(0,0,0,0.22);display:flex;align-items:center;gap:8px;}'
    + '#drPanel .dr-sum{flex:1;min-width:0;font-size:10.5px;color:#b9c1cc;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}'
    + '#drPanel .dr-sum.warn{color:#fca5a5;}'
    + '#drPanel .dr-cta{flex:0 0 auto;height:28px;padding:0 11px;border-radius:6px;border:1px solid rgba(255,213,79,0.6);background:linear-gradient(180deg,#ffd54f 0%,#ffc107 100%);color:#1a1a1a;font-size:11.5px;font-weight:700;display:inline-flex;align-items:center;gap:5px;}'
    + '#drPanel .dr-cta.stop{background:rgba(239,68,68,0.18);border-color:#ef4444;color:#fecaca;}'
    + '#drToast{position:fixed;top:14vh;left:50%;transform:translateX(-50%);z-index:125;display:none;max-width:80vw;padding:6px 14px;border-radius:7px;background:rgba(24,26,32,0.96);border:1px solid rgba(255,213,79,0.38);color:#f4f6f9;font-size:11.5px;line-height:1.4;text-align:center;box-shadow:0 8px 24px rgba(0,0,0,0.5);pointer-events:none;white-space:normal;}'
    + '#drToast.show{display:block;}'
    + '#drToast.warn{border-color:rgba(239,68,68,0.55);color:#fecaca;}'
    + '#drToast.ok{border-color:rgba(34,197,94,0.55);color:#dcfce7;}'
    + '@media (prefers-reduced-motion:reduce){#drRoot *,#drEntryWrap *{transition:none!important;animation:none!important;}}';

  var ICO_PLAY_SQ = '<svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round"><path d="M9 11l3 3L22 4"/><path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11"/></svg>';
  var ICO_STOP_SQ = '<svg width="14" height="14" viewBox="0 0 24 24" fill="currentColor"><rect x="5" y="5" width="14" height="14" rx="2"/></svg>';
  var ICO_PLAY = '<svg width="11" height="11" viewBox="0 0 24 24" fill="currentColor"><path d="M8 5v14l11-7z"/></svg>';
  var ICO_STOP = '<svg width="10" height="10" viewBox="0 0 24 24" fill="currentColor"><rect x="6" y="6" width="12" height="12" rx="1.5"/></svg>';
  var ICO_GEAR = '<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06A1.65 1.65 0 0 0 4.6 15a1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06A1.65 1.65 0 0 0 9 4.6a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06A1.65 1.65 0 0 0 19.4 9c.2.64.78 1.09 1.45 1.1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/></svg>';
  var ICO_GRIP = '<svg width="9" height="12" viewBox="0 0 10 14" fill="currentColor"><circle cx="3" cy="3" r="1.1"/><circle cx="7" cy="3" r="1.1"/><circle cx="3" cy="7" r="1.1"/><circle cx="7" cy="7" r="1.1"/><circle cx="3" cy="11" r="1.1"/><circle cx="7" cy="11" r="1.1"/></svg>';
  var ICO_UP = '<svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"><path d="M18 15l-6-6-6 6"/></svg>';
  var ICO_DOWN = '<svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"><path d="M6 9l6 6 6-6"/></svg>';
  var ICO_CHECK = '<svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M9 11l3 3L22 4"/><path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11"/></svg>';
  var ICO_CLOSE = '<svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 6L6 18M6 6l12 12"/></svg>';

  var root = null, pillWrap = null, pillMain = null, pillGear = null, pillTipName = null, pillTipDesc = null, panel = null, toast = null;
  var panelOpen = false, toastTimer = null, dragSrcId = null, dragScrollSpeed = 0, dragScrollRaf = 0, dragListEl = null, curState = null;

  function stopDragScroll() {
    dragScrollSpeed = 0;
    if (dragScrollRaf) { cancelAnimationFrame(dragScrollRaf); dragScrollRaf = 0; }
  }
  function tickDragScroll() {
    if (!dragSrcId || !dragListEl || !dragScrollSpeed) { dragScrollRaf = 0; return; }
    dragListEl.scrollTop += dragScrollSpeed;
    dragScrollRaf = requestAnimationFrame(tickDragScroll);
  }
  function updateDragScroll(clientY) {
    if (!dragSrcId || !dragListEl) { stopDragScroll(); return; }
    var rect = dragListEl.getBoundingClientRect(), zone = 48, speed = 0;
    if (clientY < rect.top + zone) speed = -Math.max(4, Math.min(16, Math.ceil((rect.top + zone - clientY) / 3)));
    else if (clientY > rect.bottom - zone) speed = Math.max(4, Math.min(16, Math.ceil((clientY - (rect.bottom - zone)) / 3)));
    dragScrollSpeed = speed;
    if (speed && !dragScrollRaf) dragScrollRaf = requestAnimationFrame(tickDragScroll);
    else if (!speed) stopDragScroll();
  }

  function send(cmd, payload) {
    var data = { cmd: cmd };
    if (payload) {
      for (var k in payload) {
        if (Object.prototype.hasOwnProperty.call(payload, k)) data[k] = payload[k];
      }
    }
    window.parent.postMessage({ type: MSG_TYPE, data: data, sourcePageId: PAGE_ID }, '*');
  }

  function ensureDom() {
    if (root || !document.body) return;

    var st = document.createElement('style');
    st.id = 'drStyle';
    st.textContent = CSS;
    (document.head || document.documentElement).appendChild(st);

    // 入口按钮组：直接并排放置两颗官方风格按钮，悬停提示采用绝对定位气泡不占布局流
    pillWrap = document.createElement('div');
    pillWrap.id = 'drEntryWrap';
    pillWrap.innerHTML = ''
      + '<button id="drPillMain" class="ui-btn icon-sq interactive-btn" type="button" data-interactive aria-label="一键日常" title="一键日常：点击按顺序执行">'
      + '<span class="dr-main-ico">' + ICO_PLAY_SQ + '</span>'
      + '<span class="dr-main-sub">0/0</span>'
      + '<div class="dr-tip"><div id="drTipName" class="dr-tip-n">一键日常</div><div id="drTipDesc" class="dr-tip-d">点击按顺序执行日常任务</div></div>'
      + '</button>'
      + '<button id="drPillGear" class="ui-btn interactive-btn" type="button" data-interactive aria-label="日常配置" title="日常配置">' + ICO_GEAR + '</button>';

    pillMain = pillWrap.querySelector('#drPillMain');
    pillGear = pillWrap.querySelector('#drPillGear');
    pillTipName = pillWrap.querySelector('#drTipName');
    pillTipDesc = pillWrap.querySelector('#drTipDesc');

    // 配置面板与 Toast 独立挂在 #drRoot（pointer-events: none 不挡场景）
    root = document.createElement('div');
    root.id = 'drRoot';
    root.innerHTML = ''
      + '<section id="drPanel" data-interactive role="dialog" aria-label="一键日常配置面板">'
      + '<header class="dr-head">'
      + '<div class="dr-head-ico" aria-hidden="true">' + ICO_CHECK + '</div>'
      + '<span class="dr-head-title">一键日常</span>'
      + '<span id="drCount" class="dr-head-count">0/33</span>'
      + '<span id="drBadge" class="dr-badge">空闲</span>'
      + '<button id="drClose" class="dr-close" type="button" data-interactive aria-label="收起面板">' + ICO_CLOSE + '</button>'
      + '</header>'
      + '<div class="dr-controls">'
      + '<div class="dr-ctrl-row"><span>精力下限</span><input id="drMinStam" type="range" min="0" max="100" step="5" value="20" data-interactive><span id="drMinStamVal" class="dr-num">20</span></div>'
      + '<div class="dr-links">'
      + '<button id="drAllOn" class="dr-link" type="button" data-interactive>全选</button>'
      + '<button id="drAllOff" class="dr-link" type="button" data-interactive>全不选</button>'
      + '<button id="drReset" class="dr-link" type="button" data-interactive>默认顺序</button>'
      + '<button id="drSmartSort" class="dr-link smart" type="button" data-interactive aria-pressed="false" title="开启后每次执行前自动重排；不想执行的项取消勾选即可禁用">智能排序</button>'
      + '<span id="drHint" class="dr-hint">拖拽调序</span>'
      + '</div><div id="drSmartNote" class="dr-smart-note" role="note">每次执行前会自动重排；不想执行的项直接取消勾选即可禁用</div></div>'
      + '<div id="drList" class="dr-list" role="list"></div>'
      + '<footer class="dr-foot">'
      + '<div id="drSum" class="dr-sum"></div>'
      + '<button id="drCta" class="dr-cta" type="button" data-interactive></button>'
      + '</footer></section>'
      + '<div id="drToast" role="status" aria-live="polite"></div>';

    document.body.appendChild(root);
    panel = root.querySelector('#drPanel');
    toast = root.querySelector('#drToast');

    mountPillIntoVerticalTools();

    function toggleRun() { send(curState && curState.phase === 'running' ? 'stop' : 'start'); }
    pillMain.addEventListener('click', toggleRun);
    pillGear.addEventListener('click', function () { panelOpen = !panelOpen; renderChrome(); });
    root.querySelector('#drClose').addEventListener('click', function () { panelOpen = false; renderChrome(); });
    root.querySelector('#drCta').addEventListener('click', toggleRun);
    var minStamEl = root.querySelector('#drMinStam');
    minStamEl.addEventListener('change', function () { send('setMinStamina', { value: parseInt(this.value, 10) || 0 }); });
    minStamEl.addEventListener('input', function () { root.querySelector('#drMinStamVal').textContent = this.value; });
    root.querySelector('#drAllOn').addEventListener('click', function () {
      if (curState && curState.tasks) send('setEnabled', { value: curState.tasks.map(function (t) { return t.id; }).join(',') });
    });
    root.querySelector('#drAllOff').addEventListener('click', function () { send('setEnabled', { value: '' }); });
    root.querySelector('#drReset').addEventListener('click', function () { send('resetOrder'); });
    root.querySelector('#drSmartSort').addEventListener('click', function () { send('smartSort'); });
    dragListEl = root.querySelector('#drList');
    dragListEl.addEventListener('dragover', function (e) { if (dragSrcId) { e.preventDefault(); updateDragScroll(e.clientY); } });
    dragListEl.addEventListener('drop', stopDragScroll);
    window.addEventListener('dragend', function () { dragSrcId = null; stopDragScroll(); });
  }

  function mountPillIntoVerticalTools() {
    if (!pillWrap) return;
    var tools = document.querySelector('.vertical-tools');
    if (tools) {
      if (pillWrap.parentNode !== tools) {
        pillWrap.classList.remove('floating');
        tools.insertBefore(pillWrap, tools.firstChild);
      }
    } else if (pillWrap.parentNode !== document.body && document.body) {
      pillWrap.classList.add('floating');
      document.body.appendChild(pillWrap);
    }
  }

  function renderChrome() {
    if (!curState || !pillWrap || !pillMain || !pillGear || !panel) return;
    var visible = !!curState.visible;
    var running = curState.phase === 'running';
    pillWrap.classList.toggle('on', visible);
    pillWrap.classList.toggle('running', running);
    if (!visible) panelOpen = false;
    panel.classList.toggle('open', visible && panelOpen);
    pillGear.classList.toggle('open', visible && panelOpen);

    var doneAll = (curState.done | 0) + (curState.skipped | 0);
    var icoEl = pillMain.querySelector('.dr-main-ico');
    var subEl = pillMain.querySelector('.dr-main-sub');
    if (icoEl) icoEl.innerHTML = running ? ICO_STOP_SQ : ICO_PLAY_SQ;
    if (subEl) subEl.textContent = doneAll + '/' + (curState.total | 0);
    pillMain.title = running ? ('停止日常（' + doneAll + '/' + (curState.total | 0) + '）') : '一键日常：点击按顺序执行';
    if (pillTipName) pillTipName.textContent = running ? '停止日常' : '一键日常';
    if (pillTipDesc) pillTipDesc.textContent = running ? ('执行中 ' + doneAll + '/' + (curState.total | 0) + '，点击立即停止') : '点击按顺序执行日常任务';
  }

  function reorder(fromIdx, toIdx) {
    if (!curState || !curState.tasks) return;
    if (fromIdx < 0 || toIdx < 0 || fromIdx >= curState.tasks.length || toIdx >= curState.tasks.length || fromIdx === toIdx) return;
    var ids = curState.tasks.map(function (t) { return t.id; });
    var moved = ids.splice(fromIdx, 1)[0];
    ids.splice(toIdx, 0, moved);
    send('setOrder', { value: ids.join(',') });
  }

  function renderState(s) {
    ensureDom();
    if (!root || !s) return;
    curState = s;
    mountPillIntoVerticalTools();
    renderChrome();

    var tasks = s.tasks || [];
    var running = s.phase === 'running';
    var enabledIds = [];
    for (var i = 0; i < tasks.length; i++) {
      if (tasks[i].enabled) enabledIds.push(tasks[i].id);
    }

    root.querySelector('#drCount').textContent = enabledIds.length + '/' + tasks.length;
    var minEl = root.querySelector('#drMinStam');
    minEl.value = s.minStamina;
    minEl.disabled = running;
    root.querySelector('#drMinStamVal').textContent = s.minStamina;

    root.querySelector('#drAllOn').disabled = running;
    root.querySelector('#drAllOff').disabled = running;
    root.querySelector('#drReset').disabled = running;
    var smartBtn = root.querySelector('#drSmartSort');
    smartBtn.disabled = running;
    var autoSort = !!s.autoSmartSort;
    smartBtn.classList.toggle('on', autoSort);
    smartBtn.setAttribute('aria-pressed', autoSort ? 'true' : 'false');
    smartBtn.textContent = autoSort ? '智能排序 · 开' : '智能排序';
    var hintEl = root.querySelector('#drHint');
    if (hintEl) hintEl.textContent = autoSort ? '执行前自动重排' : '拖拽调序';
    var noteEl = root.querySelector('#drSmartNote');
    if (noteEl) noteEl.classList.toggle('on', autoSort);

    var badge = root.querySelector('#drBadge');
    var sum = root.querySelector('#drSum');
    var cta = root.querySelector('#drCta');
    sum.className = 'dr-sum';
    if (running) {
      badge.className = 'dr-badge running';
      badge.textContent = '执行中';
      sum.textContent = '完成 ' + s.done + ' · 跳过 ' + s.skipped + ' · 共 ' + s.total;
      cta.className = 'dr-cta stop';
      cta.innerHTML = ICO_STOP + '<span>停止执行</span>';
    } else if (s.phase === 'completed') {
      badge.className = 'dr-badge completed';
      badge.textContent = '已完成';
      sum.textContent = '本轮完成 ' + s.done + ' 项 · 跳过 ' + s.skipped + ' 项';
      cta.className = 'dr-cta';
      cta.innerHTML = ICO_PLAY + '<span>再次执行</span>';
    } else if (s.phase === 'stopped') {
      badge.className = 'dr-badge stopped';
      badge.textContent = '已停止';
      sum.className = 'dr-sum warn';
      sum.textContent = s.stopReason || '已停止';
      cta.className = 'dr-cta';
      cta.innerHTML = ICO_PLAY + '<span>重新执行</span>';
    } else {
      badge.className = 'dr-badge';
      badge.textContent = '空闲';
      sum.textContent = '已勾选 ' + enabledIds.length + ' 项 · 精力 ' + (s.stamina >= 0 ? s.stamina : '--');
      cta.className = 'dr-cta';
      cta.innerHTML = ICO_PLAY + '<span>一键执行</span>';
    }

    var list = root.querySelector('#drList');
    var prevScroll = list.scrollTop;
    list.innerHTML = '';
    tasks.forEach(function (t, idx) {
      var row = document.createElement('div');
      row.className = 'dr-row' + (t.enabled ? '' : ' disabled') + (t.status && t.status !== 'pending' ? ' ' + t.status : '');
      row.setAttribute('role', 'listitem');
      row.setAttribute('data-interactive', '');
      row.draggable = !running;

      var grip = document.createElement('span');
      grip.className = 'dr-grip';
      grip.innerHTML = ICO_GRIP;

      var num = document.createElement('span');
      num.className = 'dr-idx';
      num.textContent = (idx + 1 < 10 ? '0' : '') + (idx + 1);

      var chk = document.createElement('input');
      chk.type = 'checkbox';
      chk.className = 'dr-chk';
      chk.checked = !!t.enabled;
      chk.disabled = running;
      chk.setAttribute('data-interactive', '');
      chk.setAttribute('aria-label', '启用 ' + t.name);
      chk.addEventListener('change', function () {
        var next = tasks.filter(function (x) {
          return x.id === t.id ? chk.checked : x.enabled;
        }).map(function (x) { return x.id; });
        send('setEnabled', { value: next.join(',') });
      });

      var nm = document.createElement('span');
      nm.className = 'dr-name';
      nm.textContent = t.name;

      function makeTag(cls, txt) {
        var el = document.createElement('span');
        el.className = 'dr-tag' + (cls ? ' ' + cls : '');
        el.textContent = txt || '';
        return el;
      }

      var extraEl, flagEl = null;
      var statusTag = t.missing ? makeTag('missing', '缺家具') : (t.manualOff && !t.enabled ? makeTag('manual', '已禁用') : null);
      if (t.id === 'craft_paper_plane') {
        extraEl = document.createElement('select');
        extraEl.className = 'dr-select';
        extraEl.disabled = running;
        extraEl.setAttribute('data-interactive', '');
        extraEl.setAttribute('aria-label', '选择纸飞机型号');
        extraEl.innerHTML = '<option value="large">大纸飞机 (2纸)</option><option value="small">纸飞机 (1纸)</option>';
        extraEl.value = s.planeMode === 'small' ? 'small' : 'large';
        extraEl.addEventListener('mousedown', function (e) { e.stopPropagation(); });
        extraEl.addEventListener('click', function (e) { e.stopPropagation(); });
        extraEl.addEventListener('dragstart', function (e) { e.preventDefault(); e.stopPropagation(); });
        extraEl.addEventListener('change', function () { send('setPlaneMode', { value: extraEl.value }); });
        flagEl = statusTag;
      } else {
        extraEl = statusTag || makeTag(t.tagCls, t.tag);
      }
      if (t.missing) row.title = '家里暂未找到对应家具（智能排序会自动取消并沉底）';
      else if (t.manualOff && !t.enabled) row.title = '已手动禁用（智能排序不会自动勾回）';

      var right = document.createElement('div');
      right.className = 'dr-right';

      if (t.status && t.status !== 'pending') {
        var stEl = document.createElement('span');
        stEl.className = 'dr-st ' + t.status;
        stEl.textContent = t.reason || t.status;
        stEl.title = t.reason || '';
        right.appendChild(stEl);
      } else {
        var up = document.createElement('button');
        up.type = 'button';
        up.className = 'dr-mv';
        up.disabled = running || idx === 0;
        up.setAttribute('data-interactive', '');
        up.setAttribute('aria-label', t.name + ' 上移');
        up.innerHTML = ICO_UP;
        up.addEventListener('click', function () { reorder(idx, idx - 1); });

        var dn = document.createElement('button');
        dn.type = 'button';
        dn.className = 'dr-mv';
        dn.disabled = running || idx === tasks.length - 1;
        dn.setAttribute('data-interactive', '');
        dn.setAttribute('aria-label', t.name + ' 下移');
        dn.innerHTML = ICO_DOWN;
        dn.addEventListener('click', function () { reorder(idx, idx + 1); });

        right.appendChild(up);
        right.appendChild(dn);
      }

      row.appendChild(grip);
      row.appendChild(num);
      row.appendChild(chk);
      row.appendChild(nm);
      row.appendChild(extraEl);
      if (flagEl) row.appendChild(flagEl);
      row.appendChild(right);

      row.addEventListener('dragstart', function (e) {
        if (running) { e.preventDefault(); return; }
        dragSrcId = t.id; row.classList.add('dragging');
        if (e.dataTransfer) { e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', t.id); }
      });
      row.addEventListener('dragend', function () {
        dragSrcId = null; stopDragScroll(); row.classList.remove('dragging');
        list.querySelectorAll('.drop-before,.drop-after').forEach(function (el) { el.classList.remove('drop-before', 'drop-after'); });
      });
      row.addEventListener('dragover', function (e) {
        if (running || !dragSrcId || dragSrcId === t.id) return;
        e.preventDefault();
        var rect = row.getBoundingClientRect();
        var before = (e.clientY - rect.top) < rect.height / 2;
        row.classList.toggle('drop-before', before);
        row.classList.toggle('drop-after', !before);
      });
      row.addEventListener('dragleave', function () {
        row.classList.remove('drop-before', 'drop-after');
      });
      row.addEventListener('drop', function (e) {
        if (running || !dragSrcId || dragSrcId === t.id) return;
        e.preventDefault();
        var rect = row.getBoundingClientRect();
        var before = (e.clientY - rect.top) < rect.height / 2;
        var fromIdx = tasks.findIndex(function (x) { return x.id === dragSrcId; });
        var toIdx = idx + (before ? 0 : 1);
        if (fromIdx < toIdx) toIdx -= 1;
        row.classList.remove('drop-before', 'drop-after');
        reorder(fromIdx, toIdx);
      });

      list.appendChild(row);
    });
    list.scrollTop = prevScroll;
  }

  function showToast(msg, kind) {
    ensureDom();
    if (!toast) return;
    toast.textContent = msg || '';
    toast.className = 'show' + (kind ? ' ' + kind : '');
    if (toastTimer) clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { toast.className = ''; }, TOAST_MS);
  }

  window.__drSync = renderState;
  window.__drToast = function (p) {
    if (!p) return;
    showToast(p.text || '', p.kind || '');
  };
})();
