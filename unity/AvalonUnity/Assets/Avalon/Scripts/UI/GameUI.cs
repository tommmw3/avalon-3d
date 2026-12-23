using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Avalon.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// The whole on-screen interface: start menu, what is happening now, your secret info, the buttons for every
    /// decision (team, vote, mission, lady, assassin), hand buttons (pick up, flip, peek, put back, drop), log and game over.
    /// Built in code with uGUI on a screen-space-camera canvas, so it also shows up in camera screenshots.
    public partial class GameUI : MonoBehaviour
    {
        FirstPersonHands _hands; TablePresenter _pres;
        public static GameUI I;
        public bool ShowMenu = true;
        public int MenuPlayers = 5;

        Canvas _canvas; Font _font;
        GameObject _menu, _hud, _over;
        Text _prompt, _status, _log, _menuCount, _overTitle, _overText;
        RectTransform _actions, _handBar, _track;
        RectTransform _turn; Text _turnTx; int _turnLeader = -1; float _turnT = -9f;   // the big "new leader" banner that sweeps across
        GameObject _ribbon, _rejects, _roleCard; readonly Image[] _pips = new Image[5]; RawImage _roleArt; bool _peek;
        string _actionsKey = "", _handKey = "";
        readonly HashSet<int> _picked = new();
        readonly List<string> _logLines = new();
        GameController _boundGc;

        static readonly Color Gold = new(0.86f, 0.69f, 0.32f), Dark = new(0.07f, 0.07f, 0.09f, 0.78f),
                              Btn = new(0.15f, 0.16f, 0.20f, 0.96f), Chip = new(1f, 1f, 1f, 0.14f), Good = new(0.25f, 0.55f, 0.95f), Evil = new(0.85f, 0.25f, 0.22f);

        void Awake() {
            I = this;
            // Always open full screen at the display's own size: a saved small window size (from a test run or a resize) made the picture blurry and the clicks miss.
            // (now the saved window mode and resolution from the settings sheet, native size by default)
            GfxPrefs.ApplyDisplay();
            _font = Resources.Load<Font>("Fonts/EBGaramond"); if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = Application.isBatchMode ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;   // overlay in play: a camera canvas drifted off its camera (hand-rendered cameras) and every click missed
            var cs = gameObject.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            BuildMenu(); BuildHud(); BuildCardInfo(); BuildOver(); BuildSettings(); BuildHistory(); BuildLobby(); BuildShow(); BuildPause(); Vol.Get(0);
            _menu.SetActive(ShowMenu);
        }

        static readonly bool EscTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-esctest") >= 0;
        float _escWorst, _escNext; int _escStep;
        static readonly bool EscWatch = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-escwatch") >= 0;
        void EscHitTest(GameObject panel) {   // is every button on the sheet the top thing under the mouse?
            var es = EventSystem.current; var hits = new System.Collections.Generic.List<RaycastResult>();
            foreach (var b in panel.GetComponentsInChildren<Button>()) {
                var c = RectTransformUtility.WorldToScreenPoint(_canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera, ((RectTransform)b.transform).TransformPoint(((RectTransform)b.transform).rect.center));
                hits.Clear(); es.RaycastAll(new PointerEventData(es) { position = c }, hits);
                string top = hits.Count > 0 ? hits[0].gameObject.name : "nothing";
                bool ok = hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(b.transform);
                Debug.Log($"[Avalon] esctest button '{b.name}' at {c} -> top '{top}' {(ok ? "ok" : "BLOCKED")} es={es.name} sel={es.currentSelectedGameObject}");
            }
        }
        void EscTestTick() {   // -esctest: open the Esc menu, then settings, and log the slowest frame of each
            float t = Time.realtimeSinceStartup; _escWorst = Mathf.Max(_escWorst, Time.unscaledDeltaTime * 1000f);
            float[] at = { 8f, 26f, 32f, 38f, 44f };
            if (_escStep < at.Length && t > at[_escStep]) {
                Debug.Log($"[Avalon] esctest step {_escStep} worst frame {_escWorst:0} ms");
                _escWorst = 0;
                if (_escStep == 0) StartPressed();
                else if (_escStep == 1) EscPressed();
                else if (_escStep == 2) { EscHitTest(_pause); ShowPause(false); ShowSettings(true); }
                else if (_escStep == 3) { ShowSettings(false); EscPressed(); EscPressed(); }
                else { Debug.Log("[Avalon] esctest done"); Application.Quit(); }
                _escStep++;
            }
        }

        void TurnTick() {   // in fast with a little overshoot, a slow drift while you read, out the other side
            if (_turn == null) return;
            float k = Time.unscaledTime - _turnT; bool on = k < 2.4f;
            if (_turn.gameObject.activeSelf != on) _turn.gameObject.SetActive(on);
            if (!on) return;
            float x;
            if (k < 0.45f) { float e = k / 0.45f - 1f; x = Mathf.LerpUnclamped(-1600f, 0f, 1f + 2.70158f * e * e * e + 1.70158f * e * e); }
            else if (k < 2f) x = (k - 0.45f) * 14f;
            else { float e = (k - 2f) / 0.4f; x = 21.7f + e * e * 1700f; }
            _turn.anchoredPosition = new Vector2(x, 0f);
        }
        void LateUpdate() {
            FpsTick();
            TurnTick();
            if (EscTest) EscTestTick();
            if (EscWatch && _escStep < 5 && Time.realtimeSinceStartup > 12f) { _escStep = 5; EscHitTest(_menu); }
            if (EscWatch && Input.GetMouseButtonDown(0)) {   // log what a real click hits
                var es = EventSystem.current; var hits = new System.Collections.Generic.List<RaycastResult>();
                if (es != null) es.RaycastAll(new PointerEventData(es) { position = Input.mousePosition }, hits);
                var cam0 = _canvas.worldCamera; var rel = Display.RelativeMouseAt(Input.mousePosition);
                Debug.Log($"[Avalon] clickinfo displays={Display.displays.Length} rel={rel} render={Display.main.renderingWidth}x{Display.main.renderingHeight} sys={Display.main.systemWidth}x{Display.main.systemHeight} camTD={(cam0 ? cam0.targetDisplay : -1)} near={(cam0 ? cam0.nearClipPlane : 0)} far={(cam0 ? cam0.farClipPlane : 0)} plane={_canvas.planeDistance} cvs={_canvas.transform.position} camPos={(cam0 ? cam0.transform.position : Vector3.zero)} scale={_canvas.transform.lossyScale.x} menuOn={_menu.activeSelf}");
                Debug.Log($"[Avalon] click at {Input.mousePosition} screen {Screen.width}x{Screen.height} cam {(_canvas.worldCamera ? _canvas.worldCamera.pixelRect.ToString() : "none")} es={(es ? es.name + " " + es.currentInputModule : "none")} hits={hits.Count} top={(hits.Count > 0 ? hits[0].gameObject.name + "/" + hits[0].module : "-")}");
            }
            if (EscWatch) {   // -escwatch: log the UI state every 2 s while keys come from outside
                _escWorst = Mathf.Max(_escWorst, Time.unscaledDeltaTime * 1000f);
                if (Time.realtimeSinceStartup > _escNext) { _escNext = Time.realtimeSinceStartup + 2f;
                    Debug.Log($"[Avalon] escwatch t={Time.realtimeSinceStartup:0} worst={_escWorst:0}ms pause={_pause.activeSelf} settings={_settings.activeSelf} menu={_menu.activeSelf} trailer={Trailer} ingame={InGameNow} esc={Input.GetKey(KeyCode.Escape)}"); _escWorst = 0; }
                if (_escStep == 0 && Time.realtimeSinceStartup > 6f) { _escStep = 1; var ea = System.Environment.GetCommandLineArgs();
                    if (System.Array.IndexOf(ea, "-escgame") >= 0) StartPressed(); else if (System.Array.IndexOf(ea, "-esctrailer") >= 0) StartTrailer(); }
                if (Time.realtimeSinceStartup > 80f) Application.Quit();
            }
            if (Input.GetKeyDown(KeyCode.Escape)) { if (Trailer) EndTrailer(); else if (_histOn) ShowHistory(false); else EscPressed(); }
            if (_settings.activeSelf) RefreshSettings();
            var cam = Camera.main;
            if (cam != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera && _canvas.worldCamera != cam) { _canvas.worldCamera = cam; _canvas.planeDistance = cam.nearClipPlane + 0.02f; }
            ModePicTick();
            if (MiniTable.I != null) { _hud.SetActive(false); _over.SetActive(false); if (_isle != null && _isle.activeSelf) _isle.SetActive(false); if (_words != null && _words.activeSelf) _words.SetActive(false); RefreshOnline(); ScrimTick(); MiniTick(); return; }
            MiniTick();
            if (WordTable.I != null) { _hud.SetActive(false); _over.SetActive(false); if (_isle != null && _isle.activeSelf) _isle.SetActive(false); RefreshOnline(); ScrimTick(); WordsTick(); return; }
            if (_words != null && _words.activeSelf) _words.SetActive(false);
            if (IsleTable.I != null) { _hud.SetActive(false); _over.SetActive(false); RefreshOnline(); ScrimTick(); IsleTick(); return; }
            if (_isle != null && _isle.activeSelf) _isle.SetActive(false);
            var gc = GameController.I;
            if (gc != _boundGc) { if (gc != null) gc.Log += OnLog; _boundGc = gc; _logLines.Clear(); _picked.Clear(); }
            bool lobbyUp = RefreshOnline();
            bool playing = gc != null && gc.Game != null && !_menu.activeSelf && !lobbyUp;
            _hud.SetActive(playing);
            _over.SetActive(playing && !Trailer && gc.Game.Phase == Phase.GameOver);
            RefreshShow(gc, playing);
            if (_menuName) { var nm = NetSession.I != null ? NetSession.I.MyName : PlayerPrefs.GetString("avalon.name", ""); var mt = string.IsNullOrEmpty(nm) ? "" : "Playing as " + nm; if (_menuName.text != mt) _menuName.text = mt; }
            ScrimTick();
            if (!playing) { if (_histOn || _hist.activeSelf) { ShowHistory(false); _hist.SetActive(false); } return; }
            RefreshHud(gc);
            TagsTick(gc); RolesTick(gc); PlatesTick(gc); CrownTick(gc);
            HistoryTick(gc);
        }

        RawImage[] _mPic;
        void ModePicTick() {
            if (_mPic == null || !_menu.activeSelf) return;
            int sel = _miniTab != null ? 3 + MiniTable.All.FindIndex(m => m.Id == _miniTab) : _wordTab ? 2 : _isleTab ? 1 : 0; float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
            for (int i = 0; i < _mPic.Length; i++) {
                _mPic[i].color = i == sel ? Color.white : new Color(0.48f, 0.46f, 0.44f, 1f);
                var o = _mPic[i].GetComponent<Outline>(); o.effectColor = i == sel ? new Color(Gold.r, Gold.g, Gold.b, pulse) : new Color(0f, 0f, 0f, 0.55f);
                _mPic[i].rectTransform.localScale = Vector3.one * (i == sel ? 1.04f : 1f);
            }
        }
        void OnLog(string s) { _logLines.Add(s); if (_logLines.Count > 7) _logLines.RemoveAt(0); }

        // ---------------- menu
        void BuildMenu() {
            _menu = Panel(transform, "Menu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120, 1010), new Color(0.05f, 0.05f, 0.07f, 0.9f));
            var col = Column(_menu.transform, 12, 30);
            /* the game shelf: a picture card per game, six to a row, the chosen one lit and framed in gold */
            var grid = new GameObject("Games", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement)); grid.transform.SetParent(col, false);
            var gl = grid.GetComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(168, 116); gl.spacing = new Vector2(10, 10); gl.childAlignment = TextAnchor.UpperCenter;
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 6; grid.GetComponent<LayoutElement>().preferredHeight = 242;
            var pn = new List<string> { "avalon", "isle", "words" }; var pt = new List<string> { "Avalon", "Harbor Isle", "Word Trail" };
            var pa = new List<Action> { () => IsleMenuTab(false), () => IsleMenuTab(true), WordMenuTab };
            foreach (var m in MiniTable.All) { var id = m.Id; pn.Add(id); pt.Add(m.Name); pa.Add(() => MiniMenuTab(id)); }
            _mPic = new RawImage[pn.Count];
            for (int i = 0; i < pn.Count; i++) {
                var go = new GameObject("ModePic" + i, typeof(RectTransform), typeof(RawImage), typeof(Button)); go.transform.SetParent(grid.transform, false);
                var ri = go.GetComponent<RawImage>(); ri.texture = Resources.Load<Texture2D>("UI/mode_" + pn[i]);
                if (ri.texture == null) ri.texture = Texture2D.grayTexture;
                var b = go.GetComponent<Button>(); b.transition = Selectable.Transition.None; int k = i; b.onClick.AddListener(() => { Sfx.Ui("click"); pa[k](); });
                var ol = go.AddComponent<Outline>(); ol.effectDistance = new Vector2(3f, -3f); _mPic[i] = ri;
                var strip = new GameObject("Name", typeof(RectTransform), typeof(Image)); var srt = strip.GetComponent<RectTransform>(); srt.SetParent(go.transform, false);
                srt.anchorMin = Vector2.zero; srt.anchorMax = new Vector2(1f, 0f); srt.pivot = new Vector2(0.5f, 0f); srt.sizeDelta = new Vector2(0, 27); srt.anchoredPosition = Vector2.zero;
                var si = strip.GetComponent<Image>(); si.color = new Color(0f, 0f, 0f, 0.62f); si.raycastTarget = false;
                _raw = true; var nt = Label(srt, pt[i], 17, Color.white, TextAnchor.MiddleCenter, -1); _raw = false; Stretch(nt.rectTransform); nt.raycastTarget = false; nt.fontStyle = FontStyle.Bold;
            }
            var tabs = Row(col, 14, 54); tabs.gameObject.SetActive(false);   /* the old three tabs stay for their colours, hidden: the shelf above picks the game */   // which game: Avalon or Harbor Isle, on the same table
            _tabA = Button(tabs, "Avalon", () => IsleMenuTab(false), 220, true, 50);
            _tabC = Button(tabs, "Harbor Isle", () => IsleMenuTab(true), 220, false, 50);
            _tabW = Button(tabs, "Word Trail", WordMenuTab, 220, false, 50);
            _menuTitle = Label(col, "Avalon", 68, Gold, TextAnchor.MiddleCenter, 84);
            _menuSub = Label(col, "Good completes missions. Evil sabotages them.", 22, new Color(.85f, .85f, .85f), TextAnchor.MiddleCenter, 36);
            var row = Row(col, 16, 70);
            Label(row, "Players", 28, Color.white, TextAnchor.MiddleRight, 60, 160);
            Button(row, "−", () => SetPlayers(MenuPlayers - 1), 70, false);
            _menuCount = Label(row, "5", 36, Gold, TextAnchor.MiddleCenter, 60, 80);
            Button(row, "+", () => SetPlayers(MenuPlayers + 1), 70, false);
            var nr = Row(col, 14, 50); _menuName = Label(nr, "", 24, Gold, TextAnchor.MiddleRight, 50, 300);
            Button(nr, "Change name", () => ShowNamePanel(false), 190, false, 48); _trailerBtn = Button(nr, "Watch how to play", StartTrailer, 250, false, 48).gameObject;
            _rulesRow = Row(col, 14, 52).gameObject;
            _ruleA = Button(_rulesRow.transform, "Beginner island", () => IsleRules(true), 250, true, 48);
            _ruleB = Button(_rulesRow.transform, "Random island", () => IsleRules(false), 250, false, 48);
            WordMenuBuild(col);
            _rulesTx = Label(col, "", 20, new Color(.85f, .85f, .85f), TextAnchor.MiddleCenter, 58);
            Button(col, "Play with computer players", StartPressed, 420, true, 66);
            int before = col.childCount; BuildOnlineMenu(col);
            for (int i = before; i < col.childCount; i++) _onlineBits.Add(col.GetChild(i).gameObject);
            IsleMenuTab(_isleTab);
        }

        public void HideMenu() => _menu.SetActive(false);
        void SetPlayers(int n) {
            if (_wordTab && n != MenuPlayers) { int o = MenuPlayers; n = n < o ? (n - 1) / 2 * 2 : (n + 1) / 2 * 2; if (n == o) n += n > o ? 2 : -2; }
            if (_wordTab && n % 2 == 1) n++;
            var mi = _miniTab != null ? MiniTable.Find(_miniTab) : null;
            MenuPlayers = mi != null ? Mathf.Clamp(n, mi.Min, mi.Max) : _wordTab ? Mathf.Clamp(n, 4, 8) : _isleTab ? Mathf.Clamp(n, 3, 4) : Mathf.Clamp(n, 5, 10); _menuCount.text = MenuPlayers.ToString();
        }

        void StartPressed() {
            _menu.SetActive(false);
            if (_miniTab != null && Bootstrap.I != null) { Bootstrap.I.BeginMini(_miniTab, MenuPlayers); return; }
            if (_wordTab && Bootstrap.I != null) { Bootstrap.I.BeginWords(MenuPlayers, _wordParty); return; }
            if (_isleTab && Bootstrap.I != null) { Bootstrap.I.BeginIsle(MenuPlayers, _isleBeginner); return; }
            if (Bootstrap.I != null) Bootstrap.I.Begin(MenuPlayers);
            else GameController.I?.StartGame();
        }

        // ---------------- in-game HUD
        void BuildHud() {
            _hud = new GameObject("Hud", typeof(RectTransform)); _hud.transform.SetParent(transform, false); Stretch(_hud.GetComponent<RectTransform>());
            // one painted ribbon at the top: what is happening now, one short line
            var rb = new GameObject("Ribbon", typeof(RectTransform), typeof(Image)); rb.transform.SetParent(_hud.transform, false);
            var rr = rb.GetComponent<RectTransform>(); rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 1); rr.anchoredPosition = new Vector2(0, -10); rr.sizeDelta = new Vector2(1040, 104);
            var ri = rb.GetComponent<Image>(); ri.raycastTarget = false; Skin(ri, Ribbon, 1.54f); Depth(rb, 0.3f); _ribbon = rb;
            _prompt = Label(rb.transform, "", 27, InkC, TextAnchor.MiddleCenter, 0); Stretch(_prompt.rectTransform);
            _prompt.rectTransform.offsetMin = new Vector2(74, 22); _prompt.rectTransform.offsetMax = new Vector2(-74, -10);
            _prompt.resizeTextForBestFit = true; _prompt.resizeTextMinSize = 18; _prompt.resizeTextMaxSize = 31; _prompt.fontStyle = FontStyle.Bold;
            // a big ribbon that sweeps across the screen when the leader changes: whose turn it is, at a glance
            var tr = new GameObject("TurnRibbon", typeof(RectTransform), typeof(Image)); tr.transform.SetParent(_hud.transform, false);
            _turn = tr.GetComponent<RectTransform>(); _turn.anchorMin = _turn.anchorMax = _turn.pivot = new Vector2(0.5f, 0.64f); _turn.sizeDelta = new Vector2(980, 132);
            var tim = tr.GetComponent<Image>(); tim.raycastTarget = false; Skin(tim, Ribbon, 1.54f); Depth(tr, 0.5f);
            _turnTx = Label(tr.transform, "", 38, InkC, TextAnchor.MiddleCenter, 0); Stretch(_turnTx.rectTransform); _turnTx.fontStyle = FontStyle.Bold;
            _turnTx.rectTransform.offsetMin = new Vector2(90, 26); _turnTx.rectTransform.offsetMax = new Vector2(-90, -12);
            _turnTx.resizeTextForBestFit = true; _turnTx.resizeTextMinSize = 22; _turnTx.resizeTextMaxSize = 40; tr.SetActive(false);

            // mission medallions (top left): team size inside, the box's blue or red token once played
            var mt = new GameObject("Missions", typeof(RectTransform)).GetComponent<RectTransform>(); mt.SetParent(_hud.transform, false);
            mt.anchorMin = mt.anchorMax = mt.pivot = new Vector2(0, 1); mt.anchoredPosition = new Vector2(26, -22); mt.sizeDelta = new Vector2(380, 140);
            _track = mt;
            for (int i = 0; i < 5; i++) {
                var m = new GameObject($"M{i}", typeof(RectTransform), typeof(Image)); m.transform.SetParent(mt, false);
                var r = m.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(66, 66); r.anchoredPosition = new Vector2(33 + i * 74, -36);
                m.GetComponent<Image>().raycastTarget = false; Depth(m, 0.45f);
                var t = Label(m.transform, "", 26, InkC, TextAnchor.MiddleCenter, 0); Stretch(t.rectTransform); t.fontStyle = FontStyle.Bold;
                _raw = true; var f = Label(m.transform, "", 16, Cream, TextAnchor.UpperCenter, 0); _raw = false;
                var fr = f.rectTransform; fr.anchorMin = new Vector2(0, 0); fr.anchorMax = new Vector2(1, 0); fr.pivot = new Vector2(0.5f, 1); fr.sizeDelta = new Vector2(30, 22); fr.anchoredPosition = new Vector2(0, -1);
                f.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.95f);
            }
            _rejects = new GameObject("Rejects", typeof(RectTransform)); _rejects.transform.SetParent(mt, false);
            var rj = _rejects.GetComponent<RectTransform>(); rj.anchorMin = rj.anchorMax = rj.pivot = new Vector2(0, 1); rj.anchoredPosition = new Vector2(4, -98); rj.sizeDelta = new Vector2(360, 28);
            _raw = true; var rl = Label(_rejects.transform, "Rejected teams", 18, Cream, TextAnchor.MiddleLeft, 0); _raw = false;
            var rlr = rl.rectTransform; rlr.anchorMin = rlr.anchorMax = rlr.pivot = new Vector2(0, 0.5f); rlr.sizeDelta = new Vector2(150, 28); rl.horizontalOverflow = HorizontalWrapMode.Overflow; rlr.anchoredPosition = Vector2.zero;
            rl.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.95f);
            for (int i = 0; i < 5; i++) {
                var p = new GameObject($"P{i}", typeof(RectTransform), typeof(Image)); p.transform.SetParent(_rejects.transform, false);
                var pr = p.GetComponent<RectTransform>(); pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0, 0.5f); pr.sizeDelta = new Vector2(24, 24); pr.anchoredPosition = new Vector2(156 + i * 30, 0);
                _pips[i] = p.GetComponent<Image>(); _pips[i].raycastTarget = false;
            }

            // your character card (bottom left): click to look at it again with what you know
            var rc = new GameObject("RoleCard", typeof(RectTransform), typeof(RawImage), typeof(Button)); rc.transform.SetParent(_hud.transform, false);
            var rcr = rc.GetComponent<RectTransform>(); rcr.anchorMin = rcr.anchorMax = rcr.pivot = Vector2.zero; rcr.anchoredPosition = new Vector2(30, 30); rcr.sizeDelta = new Vector2(112, 158);
            _roleArt = rc.GetComponent<RawImage>(); rc.GetComponent<Button>().onClick.AddListener(() => _peek = !_peek); Depth(rc, 0.5f);
            var rf = new GameObject("Frame", typeof(RectTransform), typeof(Image)); rf.transform.SetParent(rc.transform, false); Stretch(rf.GetComponent<RectTransform>(), -4);
            var rfi = rf.GetComponent<Image>(); rfi.raycastTarget = false; Skin(rfi, Frame, 2.2f);
            _raw = true; var cl = Label(rc.transform, "Your card", 16, Cream, TextAnchor.MiddleCenter, 0); _raw = false;
            var clr = cl.rectTransform; clr.anchorMin = new Vector2(0, 1); clr.anchorMax = new Vector2(1, 1); clr.pivot = new Vector2(0.5f, 0); clr.sizeDelta = new Vector2(40, 24); clr.anchoredPosition = new Vector2(0, 6);
            cl.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.95f);
            _roleCard = rc; rc.SetActive(false);

            var ab = new GameObject("Actions", typeof(RectTransform)).GetComponent<RectTransform>(); ab.SetParent(_hud.transform, false);
            ab.anchorMin = ab.anchorMax = new Vector2(0.5f, 0); ab.pivot = new Vector2(0.5f, 0); ab.anchoredPosition = new Vector2(0, 30); ab.sizeDelta = new Vector2(1400, 64);
            Bar(ab, 12);
            _actions = ab;

            var hb = new GameObject("HandBar", typeof(RectTransform)).GetComponent<RectTransform>(); hb.SetParent(_hud.transform, false);
            hb.anchorMin = hb.anchorMax = new Vector2(0.5f, 0); hb.pivot = new Vector2(0.5f, 0); hb.anchoredPosition = new Vector2(0, 108); hb.sizeDelta = new Vector2(1200, 50);
            hb.anchoredPosition = new Vector2(0, 118);
            Bar(hb, 10);
            _handBar = hb;
        }

        void BuildOver() {
            _over = Panel(transform, "GameOver", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560, 660), new Color(0.04f, 0.04f, 0.06f, 0.92f));
            var col = Column(_over.transform, 12, 34);
            _overTitle = Label(col, "", 58, Gold, TextAnchor.MiddleCenter, 76);
            _overText = Label(col, "Everyone's characters", 24, Color.white, TextAnchor.MiddleCenter, 34);
            _overCards = Row(col, 14, 240, TextAnchor.UpperCenter);
            var row = Row(col, 20, 70);
            Button(row, "Play again", () => {
                if (!NetSession.InRoom) Bootstrap.I?.Begin(Bootstrap.I.Players);
                else if (NetSession.I.Mode == NetSession.Kind.Host) NetSession.I.HostStartGame();
                else OnLog("The host starts the next game.");
            }, 340, true, 66);
            Button(row, "Vote history", () => ShowHistory(true), 340, false, 66);
            Button(row, "Main menu", () => { NetSession.I?.Leave(); _menu.SetActive(true); }, 340, false, 66);
            _over.SetActive(false);
        }

        static string Seat(int s, int you) => s == you ? "you" : GameController.NameOf(s);
        static string SeatCap(int s, int you) => s == you ? "You" : GameController.NameOf(s);
        static string Pretty(object e) {
            var s = e.ToString(); var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++) { if (i > 0 && char.IsUpper(s[i])) sb.Append(' '); sb.Append(i > 0 ? char.ToLower(s[i]) : s[i]); }
            return sb.ToString();
        }
        static string List(IEnumerable<int> seats, int you) => string.Join(", ", seats.Select(s => Seat(s, you)));

        void RefreshHud(GameController gc) {
            var g = gc.Game; int you = gc.HumanSeats.Count > 0 ? gc.HumanSeats[0] : 0;
            if (g.Phase == Phase.GameOver) _turnLeader = -1;
            else if (g.LeaderSeat >= 0 && g.LeaderSeat != _turnLeader && (TableShow.I == null || TableShow.I.Now == TableShow.Stage.Play)) {
                _turnLeader = g.LeaderSeat; _turnT = Time.unscaledTime;
                _turnTx.text = _turnLeader == you ? "You are the leader now" : $"{gc.Who(_turnLeader)} is the leader now";
                Sfx.Ui(_turnLeader == you ? "you" : "turn", 0.8f);
            }
            var v = g.ViewFor(you);

            // what is happening now, in plain words
            string p = g.Phase switch {
                Phase.TeamProposal => g.LeaderSeat == you ? $"You lead: pick {g.CurrentMissionTeamSize()} players"
                                                          : $"{SeatCap(g.LeaderSeat, you)} is picking a team",
                Phase.TeamVote => "Approve or reject this team",
                Phase.Mission => g.CurrentMission != null && g.CurrentMission.Team.Contains(you) && v.MyMissionCard == MissionCard.None
                                    ? "Play your mission card in secret" : "The team is on the mission",
                Phase.LadyOfTheLake => g.LadySeat == you ? "Lady of the Lake: pick a player to check" : $"{SeatCap(g.LadySeat ?? 0, you)} uses the Lady of the Lake",
                Phase.Assassination => g.AssassinSeat() == you ? "Name Merlin to steal the win" : "The assassin is hunting for Merlin",
                Phase.GameOver => g.Winner == Winner.Good ? "Good wins" : "Evil wins",
                _ => ""
            };
            // the 5th team of a mission ("hammer"): one more reject and evil wins
            if (g.ConsecutiveRejects == 4 && g.Phase == Phase.TeamVote) p = "Last chance: if this team is rejected, evil wins";
            _prompt.text = p;

            var bnr = TableShow.I != null ? TableShow.I.Banner : "";
            _prompt.text = string.IsNullOrEmpty(bnr) ? p : bnr;
            if (_ribbon.activeSelf != (_prompt.text != "")) _ribbon.SetActive(_prompt.text != "");
            TickClock(g);

            for (int i = 0; i < 5; i++) {
                var m = _track.GetChild(i); var tx = m.GetComponentsInChildren<Text>();
                bool? r = i < g.Missions.Count ? g.Missions[i].Succeeded : null;
                bool now = r == null && i == g.MissionIndex && g.Phase != Phase.GameOver;
                m.GetComponent<Image>().sprite = Icon(r == true ? "medal_good" : r == false ? "medal_evil" : now ? "medal_now" : "medal_open");
                m.localScale = Vector3.one * (now ? 1.14f : 1f);
                tx[0].text = r == null ? Setup.MissionTeamSize(g.PlayerCount, i).ToString() : "";
                tx[1].text = r == null && Setup.FailsRequired(g.PlayerCount, i) > 1 ? "2 fails" : "";
            }
            bool rj = g.ConsecutiveRejects > 0 && g.Phase != Phase.GameOver;
            if (_rejects.activeSelf != rj) _rejects.SetActive(rj);
            for (int i = 0; i < 5; i++) _pips[i].sprite = Icon(i < g.ConsecutiveRejects ? "pip_on" : "pip_off");

            var tsh = TableShow.I; bool dealt = !Trailer && (tsh == null || tsh.Now == TableShow.Stage.Play);
            if (dealt && _roleArt.texture == null) CardFactory.ShowInUi(_roleArt, CardFactory.RoleArt(g.Roles[you], you));
            if (_roleCard.activeSelf != dealt) _roleCard.SetActive(dealt);

            RefreshActions(gc, g, you, v);
            RefreshHand(gc, you);
            if (g.Phase == Phase.GameOver) {
                _overTitle.text = g.Winner == Winner.Good ? "Good wins" : "Evil wins";
                _overTitle.color = g.Winner == Winner.Good ? Good : Evil;
                RefreshOverCards(g, you);
            }
        }

        void RefreshActions(GameController gc, Avalon.Core.Game g, int you, PrivateView v) {
            if (TableShow.Busy || Trailer) {   // wait for the table show (and never act during the trailer)
                if (_actionsKey != "busy") { _actionsKey = "busy"; foreach (Transform c in _actions) { c.gameObject.SetActive(false); Destroy(c.gameObject); } }
                return;
            }
            string key = $"{g.Phase}|{g.LeaderSeat}|{g.MissionIndex}|{string.Join(",", _picked)}|{v.MyMissionCard}|{g.CurrentProposal?.Votes.ContainsKey(you)}|{g.LadySeat}";
            if (key == _actionsKey) return;
            _actionsKey = key;
            foreach (Transform c in _actions) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            if (g.Phase != Phase.TeamProposal) _picked.Clear();
            switch (g.Phase) {
                case Phase.TeamProposal when g.LeaderSeat == you:
                    int need = g.CurrentMissionTeamSize();
                    for (int s = 0; s < g.PlayerCount; s++) {
                        int seat = s; bool on = _picked.Contains(s);
                        Button(_actions, (on ? "✔ " : "") + SeatCap(s, you), () => { if (!_picked.Remove(seat) && _picked.Count < need) _picked.Add(seat); }, 120, on);
                    }
                    var go = Button(_actions, $"Propose team ({_picked.Count}/{need})", () => { if (_picked.Count == need) gc.HumanProposeTeam(you, _picked.OrderBy(x => x).ToArray()); _picked.Clear(); }, 260, true);
                    go.interactable = _picked.Count == need;
                    break;
                case Phase.TeamVote when g.CurrentProposal != null && !g.CurrentProposal.Votes.ContainsKey(you):
                    PieceButton(_actions, "Approve", "token_approve", () => gc.HumanVote(you, Vote.Approve), 118, 118, true);
                    PieceButton(_actions, "Reject", "token_reject", () => gc.HumanVote(you, Vote.Reject), 118, 118, false);
                    break;
                case Phase.Mission when g.CurrentMission != null && g.CurrentMission.Team.Contains(you) && v.MyMissionCard == MissionCard.None:
                    PieceButton(_actions, "Success", "quest_success", () => gc.HumanPlayMissionCard(you, MissionCard.Success), 96, 140, true);
                    if (RoleInfo.AlignmentOf(v.MyRole) == Alignment.Evil) PieceButton(_actions, "Fail", "quest_fail", () => gc.HumanPlayMissionCard(you, MissionCard.Fail), 96, 140, false);
                    break;
                case Phase.LadyOfTheLake when g.LadySeat == you:
                    for (int s = 0; s < g.PlayerCount; s++) if (g.CanLadyTarget(s) && s != you) { int t = s; Button(_actions, SeatCap(s, you), () => gc.HumanUseLady(you, t), 120, false); }
                    break;
                case Phase.Assassination when g.AssassinSeat() == you:
                    for (int s = 0; s < g.PlayerCount; s++) if (s != you) { int t = s; Button(_actions, SeatCap(s, you), () => gc.HumanAssassinate(you, t), 120, false); }
                    break;
            }
        }

        void RefreshHand(GameController gc, int you) {
            if (_hands == null) _hands = FindAnyObjectByType<FirstPersonHands>();   // cached: no scene search every frame
            if (_pres == null) _pres = FindAnyObjectByType<TablePresenter>();
            var hands = _hands; var pres = _pres;
            if (hands == null) return;
            RefreshCardInfo(hands);
            string key = hands.IsHolding ? "hold" + hands.PeekOn : hands.IsIdle ? "idle" : "busy";
            if (key == _handKey) return;
            _handKey = key;
            foreach (Transform c in _handBar) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            CardBehaviour mine = null;
            if (pres != null) pres.RoleCards.TryGetValue(you, out mine);
            if (mine == null && Bootstrap.I != null) mine = Bootstrap.I.MyRoleCard;
            if (ItemButtons && hands.IsIdle && mine != null)
                Button(_handBar, "Pick up my role card", () => hands.Grab(mine), 300, false, 50);
            if (ItemButtons && hands.IsHolding) {
                Button(_handBar, "Flip (F)", hands.Flip, 170, false, 50);
                Button(_handBar, hands.PeekOn ? "Stop peeking" : "Peek (space)", () => { hands.PeekOn = !hands.PeekOn; _handKey = ""; }, 200, hands.PeekOn, 50);
                Button(_handBar, "Put back (click)", hands.Release, 220, false, 50);
                Button(_handBar, "Drop (G)", hands.DropCard, 170, false, 50);
            }
        }

        public static bool ItemButtons = false;   // no on-screen card buttons: click / F / Space / G

        /// Test hook: press the visible button whose label starts with this text. Returns false if none.
        public bool Press(string label) {
            foreach (var b in GetComponentsInChildren<Button>(false))   // an exact match first ("You" must not hit "Your card")
                if (b.interactable && string.Equals(BtnText(b).TrimStart('✔', ' '), label, StringComparison.OrdinalIgnoreCase)) { b.onClick.Invoke(); return true; }
            foreach (var b in GetComponentsInChildren<Button>(false))
                if (b.interactable && BtnText(b).TrimStart('✔', ' ').StartsWith(label, StringComparison.OrdinalIgnoreCase)) { b.onClick.Invoke(); return true; }
            return false;
        }
        public string Labels() => string.Join(" | ", GetComponentsInChildren<Button>(false).Select(b => BtnText(b)));
        static string BtnText(Button b) { var t = b.GetComponentInChildren<Text>(); return t != null ? t.text : b.name; }

        // ---------------- tiny uGUI helpers
        static Sprite _round;
        /// 9-sliced rounded rectangle made in code (anti-aliased edge), used by every panel and button.
        static Sprite Round {
            get {
                if (_round != null) return _round;
                const int S = 64; const float R = 22f;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) {
                    float cx = Mathf.Clamp(x + 0.5f, R, S - R), cy = Mathf.Clamp(y + 0.5f, R, S - R);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(R - d + 0.5f) * 255));
                }
                tex.SetPixels32(px); tex.Apply();
                return _round = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(R + 2, R + 2, R + 2, R + 2));
            }
        }
        static Sprite _circle;
        /// A soft-edged white disc, made once, for masking round pieces.
        static Sprite Circle() {
            if (_circle != null) return _circle;
            const int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(n / 2f - 1f - d) * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
        static void Rounded(Image img, float radiusScale = 1.8f) { img.sprite = Round; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = radiusScale; }
        // painted skins (Resources/UI, made by work/make_ui.py): parchment panels, gold and burgundy buttons, gold frames
        static Sprite _parch, _gold, _red, _frame;
        static Sprite Load(string n, ref Sprite cache, float border) {
            if (cache != null) return cache;
            var t = Resources.Load<Texture2D>("UI/" + n); if (t == null) return Round;
            t.wrapMode = TextureWrapMode.Clamp;
            return cache = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }
        public static Sprite Parchment => Load("parchment", ref _parch, 56);
        public static Sprite GoldBtn => Load("btn_gold", ref _gold, 40);
        public static Sprite RedBtn => Load("btn_red", ref _red, 40);
        public static Sprite Frame => Load("frame", ref _frame, 24);
        static Sprite _ribbonS; static readonly System.Collections.Generic.Dictionary<string, Sprite> _icons = new();
        public static Sprite Ribbon {
            get {
                if (_ribbonS != null) return _ribbonS;
                var t = Resources.Load<Texture2D>("UI/ribbon"); if (t == null) return Round; t.wrapMode = TextureWrapMode.Clamp;
                return _ribbonS = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(120, 0, 120, 0));
            }
        }
        public static Sprite Icon(string n) {
            if (_icons.TryGetValue(n, out var sp)) return sp;
            var t = Resources.Load<Texture2D>("UI/" + n); if (t == null) return Round;
            return _icons[n] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }
        public static void Skin(Image img, Sprite s, float scale) { img.sprite = s; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = scale; }
        static readonly Color InkC = new(0.20f, 0.12f, 0.06f), InkHead = new(0.50f, 0.13f, 0.07f), Cream = new(1f, 0.94f, 0.80f);
        bool _raw;
        /// Text on parchment: whites and greys become brown ink, gold headings become a deep red ink.
        Color Ink(Color c) {
            if (_raw) return c;
            Color.RGBToHSV(c, out _, out float s, out float v);
            if (s < 0.2f && v > 0.5f) return new Color(InkC.r, InkC.g, InkC.b, c.a);
            if (c == Gold) return InkHead;
            return c;
        }
        static void Depth(GameObject go, float alpha = 0.45f) { var s = go.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, alpha); s.effectDistance = new Vector2(0, -4); }

        void Bar(RectTransform rt, float spacing) {
            var img = rt.gameObject.AddComponent<Image>(); img.color = new Color(1f, 1f, 1f, 0.92f); Skin(img, Parchment, 2.2f); Depth(rt.gameObject, 0.3f);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = spacing; h.padding = new RectOffset(18, 18, 12, 12);
            h.childAlignment = TextAnchor.MiddleCenter; h.childForceExpandWidth = h.childForceExpandHeight = false; h.childControlWidth = h.childControlHeight = true;
            var f = rt.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            rt.gameObject.AddComponent<HideWhenEmpty>();
        }

        /// The backing pill disappears when the bar has no buttons.
        class HideWhenEmpty : MonoBehaviour {
            Image _img; Shadow _sh;
            void Awake() { _img = GetComponent<Image>(); _sh = GetComponent<Shadow>(); }
            void LateUpdate() {
                bool any = false; foreach (Transform c in transform) if (c.gameObject.activeSelf) { any = true; break; }
                _img.enabled = any; if (_sh) _sh.enabled = any;
            }
        }

        /// Hover grows the button a touch, pressing squashes it (smooth, unscaled time).
        class ButtonFx : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler,
                                       UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler {
            float _goal = 1f, _s = 1f; bool _over;
            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { _over = true; _goal = 1.05f; }
            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { _over = false; _goal = 1f; }
            public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { _goal = 0.94f; }
            public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { _goal = _over ? 1.05f : 1f; }
            void Update() { _s = Mathf.Lerp(_s, _goal, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime)); transform.localScale = new Vector3(_s, _s, 1); }
        }
        GameObject Panel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color c) {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(aMin.x, aMin.y == aMax.y ? aMin.y : 0.5f);
            if (aMin == new Vector2(0.5f, 0.5f)) rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.color = c; Rounded(img, size.x < 80 ? 3f : 1.4f);
            Color.RGBToHSV(c, out _, out _, out float val);
            if (val < 0.3f) { img.color = new Color(1f, 1f, 1f, 0.96f); Skin(img, Parchment, size.x < 80 ? 3.2f : 1.3f); }
            if (c.a > 0.5f && size.x >= 80) Depth(go, 0.5f);
            return go;
        }
        static void Stretch(RectTransform rt, float pad = 0) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad); }
        RectTransform Column(Transform parent, float spacing, int pad) {
            var rt = new GameObject("Col", typeof(RectTransform)).GetComponent<RectTransform>(); rt.SetParent(parent, false); Stretch(rt);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = spacing; v.padding = new RectOffset(pad, pad, pad, pad);
            v.childAlignment = TextAnchor.UpperCenter; v.childForceExpandHeight = false; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandWidth = true;
            return rt;
        }
        RectTransform Row(Transform parent, float spacing, float h, TextAnchor align = TextAnchor.MiddleCenter) {
            var rt = new GameObject("Row", typeof(RectTransform)).GetComponent<RectTransform>(); rt.SetParent(parent, false);
            var hl = rt.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = spacing; hl.childAlignment = align; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            hl.childControlWidth = true; hl.childControlHeight = true;
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = h;
            return rt;
        }
        Text Label(Transform parent, string text, int size, Color c, TextAnchor a, float h, float w = -1) {
            var go = new GameObject("Text", typeof(RectTransform), typeof(LocText)); go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>(); t.font = _font; t.fontSize = Mathf.RoundToInt(size * 1.12f); t.color = Ink(c); t.alignment = a; t.text = text; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var le = go.AddComponent<LayoutElement>(); if (h > 0) le.preferredHeight = h; if (w > 0) le.preferredWidth = w;
            ((LocText)t).Rebase();
            return t;
        }
        /// A real game piece (vote token, quest card) as the button, its name on a small plate under it.
        Button PieceButton(Transform parent, string label, string box, Action onClick, float w, float h, bool primary) {
            var go = new GameObject(label, typeof(RectTransform), typeof(Button)); go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = Mathf.Max(w, 150); le.preferredHeight = h + 34;
            Transform holder = go.transform;
            if (Mathf.Approximately(w, h)) {   // round vote tokens: clip the square photo to the token's disc
                var disc = new GameObject("Disc", typeof(RectTransform), typeof(Image), typeof(Mask)); disc.transform.SetParent(go.transform, false);
                var dr = disc.GetComponent<RectTransform>(); dr.anchorMin = dr.anchorMax = dr.pivot = new Vector2(0.5f, 1f); dr.sizeDelta = new Vector2(w, h); dr.anchoredPosition = Vector2.zero;
                disc.GetComponent<Image>().sprite = Circle(); disc.GetComponent<Mask>().showMaskGraphic = false;
                holder = disc.transform;
            }
            var pc = new GameObject("Piece", typeof(RectTransform), typeof(RawImage)); pc.transform.SetParent(holder, false);
            var pr = pc.GetComponent<RectTransform>(); pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 1f); pr.sizeDelta = new Vector2(w, h); pr.anchoredPosition = Vector2.zero;
            if (holder != go.transform) { pr.sizeDelta = new Vector2(w * 1.06f, h * 1.06f); pr.anchoredPosition = new Vector2(0, h * 0.03f); }
            var ri = pc.GetComponent<RawImage>(); ri.texture = Resources.Load<Texture2D>("Box/" + box);
            pc.AddComponent<Shadow>().effectDistance = new Vector2(3, -4);
            var b = go.GetComponent<Button>(); b.targetGraphic = ri; b.onClick.AddListener(() => onClick());
            var cb = b.colors; cb.highlightedColor = new Color(1.25f, 1.2f, 1.1f); cb.selectedColor = Color.white; cb.pressedColor = new Color(.75f, .75f, .75f); cb.fadeDuration = 0.08f; b.colors = cb;
            go.AddComponent<ButtonFx>();
            var plate = new GameObject("Plate", typeof(RectTransform), typeof(Image)); plate.transform.SetParent(go.transform, false);
            var plr = plate.GetComponent<RectTransform>(); plr.anchorMin = plr.anchorMax = plr.pivot = new Vector2(0.5f, 0f); plr.sizeDelta = new Vector2(150, 34); plr.anchoredPosition = Vector2.zero;
            var pli = plate.GetComponent<Image>(); pli.raycastTarget = false; Skin(pli, primary ? GoldBtn : RedBtn, 3.2f);
            _raw = true; var t = Label(plate.transform, label, 19, primary ? new Color(.22f, .12f, .03f) : new Color(1f, .93f, .8f), TextAnchor.MiddleCenter, 34); _raw = false;
            if (!primary) { var ol = t.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(.18f, .03f, .02f, .8f); ol.effectDistance = new Vector2(1, -1); }
            var tr = t.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero; t.fontStyle = FontStyle.Bold;
            return b;
        }

        Button Button(Transform parent, string label, Action onClick, float w, bool primary, float h = 58) {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>(); img.color = Color.white; Skin(img, primary ? GoldBtn : RedBtn, 2.4f);
            Depth(go, 0.5f);
            var b = go.GetComponent<Button>(); b.onClick.AddListener(() => { Sfx.Ui("click", 0.6f); onClick(); });
            var cb = b.colors; cb.highlightedColor = new Color(1.35f, 1.35f, 1.35f); cb.selectedColor = Color.white; cb.pressedColor = new Color(.78f, .78f, .78f);
            cb.disabledColor = new Color(.55f, .55f, .55f, .55f); cb.fadeDuration = 0.08f; b.colors = cb;
            go.AddComponent<ButtonFx>();
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = w; le.preferredHeight = h;
            // "Flip (F)" → "Flip" + a key chip [F]; counts like "(2/4)" stay in the text.
            string main = label, key = null;
            int open = label.LastIndexOf(" (");
            if (open > 0 && label.EndsWith(")") && !label.Contains("/")) { main = label.Substring(0, open); key = label.Substring(open + 2, label.Length - open - 3); }
            var row = go.AddComponent<HorizontalLayoutGroup>(); row.spacing = 10; row.padding = new RectOffset(14, 14, 0, 0);
            row.childAlignment = TextAnchor.MiddleCenter; row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = false;
            var ink = primary ? new Color(.22f, .12f, .03f) : Cream;
            _raw = true; var t = Label(go.transform, main, (int)(h * 0.40f), ink, TextAnchor.MiddleCenter, h);
            t.horizontalOverflow = HorizontalWrapMode.Overflow; if (primary) t.fontStyle = FontStyle.Bold;
            if (key != null) {
                var chip = new GameObject("Key", typeof(RectTransform), typeof(Image)); chip.transform.SetParent(go.transform, false);
                var ci = chip.GetComponent<Image>(); ci.color = primary ? new Color(0, 0, 0, 0.18f) : Chip; Rounded(ci, 4f);
                var cl = chip.AddComponent<HorizontalLayoutGroup>(); cl.padding = new RectOffset(8, 8, 2, 2); cl.childControlWidth = cl.childControlHeight = true; cl.childAlignment = TextAnchor.MiddleCenter;
                cl.childForceExpandWidth = cl.childForceExpandHeight = false;
                var cle = chip.AddComponent<LayoutElement>(); cle.minWidth = 28; cle.preferredHeight = h * 0.52f; cle.flexibleWidth = 0; cle.flexibleHeight = 0;
                cle.preferredWidth = Mathf.Max(28, 18 + key.Length * h * 0.19f);
                var kt = Label(chip.transform, key, (int)(h * 0.30f), new Color(ink.r, ink.g, ink.b, 0.85f), TextAnchor.MiddleCenter, h * 0.5f);
                kt.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            _raw = false; return b;
        }
    }
}
