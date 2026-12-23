#nullable disable
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// The settings sheet's tabs and its display, graphics and controls pages (laid out like the video settings of big PC
    /// games: every value on a plate with arrows, changes apply at once), plus the fps counter.
    public partial class GameUI
    {
        static readonly string[] TabNames = { "Display", "Graphics", "Audio", "Controls", "Game" };
        readonly RectTransform[] _pages = new RectTransform[5];
        readonly Text[] _tabText = new Text[5];
        readonly Image[] _tabLine = new Image[5];
        int _tab;
        Text _gWin, _gRes, _gVsync, _gCap, _gFps, _gPreset, _gShadows, _gAA, _gTex, _gView, _gSens, _gInv, _gEdge, _gFov, _gGpu;
        Text _fpsText; float _fpsAcc; int _fpsFrames, _viewTick;
        const float PageH = 670f;

        void BuildTabs(RectTransform col) {
            var row = Row(col, 8, 58);
            for (int i = 0; i < TabNames.Length; i++) {
                int k = i;
                var go = new GameObject("Tab " + TabNames[i], typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(row, false);
                var img = go.GetComponent<Image>(); img.color = new Color(0.30f, 0.18f, 0.08f, 0.10f); Rounded(img, 2.5f);
                var b = go.GetComponent<Button>(); b.onClick.AddListener(() => { Sfx.Ui("click", 0.6f); SettingsTab(k); });
                var cb = b.colors; cb.highlightedColor = new Color(1.6f, 1.6f, 1.6f); cb.pressedColor = new Color(.8f, .8f, .8f); cb.selectedColor = Color.white; b.colors = cb;
                var le = go.AddComponent<LayoutElement>(); le.preferredWidth = 186; le.preferredHeight = 58;
                _raw = true; var t = Label(go.transform, TabNames[i], 28, InkC, TextAnchor.MiddleCenter, 0); _raw = false;
                Stretch(t.rectTransform, 4); t.fontStyle = FontStyle.Bold; t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = t.fontSize;
                var line = new GameObject("Underline", typeof(RectTransform), typeof(Image)); line.transform.SetParent(go.transform, false);
                var lr = (RectTransform)line.transform; lr.anchorMin = new Vector2(0.12f, 0); lr.anchorMax = new Vector2(0.88f, 0); lr.pivot = new Vector2(0.5f, 0);
                lr.sizeDelta = new Vector2(0, 4); lr.anchoredPosition = new Vector2(0, 3);
                var li = line.GetComponent<Image>(); li.color = InkHead; li.raycastTarget = false;
                _tabText[i] = t; _tabLine[i] = li;
            }
            for (int i = 0; i < _pages.Length; i++) {
                var rt = new GameObject("Page " + TabNames[i], typeof(RectTransform)).GetComponent<RectTransform>(); rt.SetParent(col, false);
                var v = rt.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 10; v.childAlignment = TextAnchor.UpperCenter;
                v.childForceExpandHeight = false; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandWidth = true;
                var le = rt.gameObject.AddComponent<LayoutElement>(); le.minHeight = PageH; le.preferredHeight = PageH;
                _pages[i] = rt;
            }
            BuildDisplayPage(_pages[0]); BuildGraphicsPage(_pages[1]); BuildControlsPage(_pages[3]);
        }

        public void SettingsTab(int i) {
            _tab = Mathf.Clamp(i, 0, _pages.Length - 1);
            for (int k = 0; k < _pages.Length; k++) {
                if (_pages[k]) _pages[k].gameObject.SetActive(k == _tab);
                if (_tabText[k]) _tabText[k].color = k == _tab ? InkHead : new Color(InkC.r, InkC.g, InkC.b, 0.62f);
                if (_tabLine[k]) _tabLine[k].enabled = k == _tab;
            }
        }

        Text Hint(Transform col, string text) {
            var t = Label(col, text, 21, Color.white, TextAnchor.MiddleCenter, 34); t.fontStyle = FontStyle.Italic; return t;
        }
        static int Step(int v, int d, int n) => Mathf.Clamp(v + d, 0, n - 1);
        static void Done() => GfxPrefs.Save();

        void BuildDisplayPage(Transform p) {
            SectionHead(p, "Display");
            _gWin = Selector(p, "Window mode", () => SetWin(-1), () => SetWin(1));
            _gRes = Selector(p, "Resolution", () => SetRes(-1), () => SetRes(1));
            _gVsync = Selector(p, "Vsync", ToggleVsync, ToggleVsync);
            _gCap = Selector(p, "Frame rate limit", () => SetCap(-1), () => SetCap(1));
            _gFps = Selector(p, "Show fps", ToggleFps, ToggleFps);
            Hint(p, "Turn vsync off to use the frame rate limit.");
            Hint(p, "Changes apply at once and are saved on this computer.");
        }
        void BuildGraphicsPage(Transform p) {
            SectionHead(p, "Graphics");
            _gPreset = Selector(p, "Quality preset", () => SetPreset(-1), () => SetPreset(1));
            _gShadows = Selector(p, "Shadows", () => SetQ(0, -1), () => SetQ(0, 1));
            _gAA = Selector(p, "Anti-aliasing", () => SetQ(1, -1), () => SetQ(1, 1));
            _gTex = Selector(p, "Textures", () => SetQ(2, -1), () => SetQ(2, 1));
            _gView = Selector(p, "View distance", () => SetQ(3, -1), () => SetQ(3, 1));
            var r = Row(p, 22, 62);
            Button(r, "Auto-detect", AutoDetect, 250, false, 54);
            _gGpu = Label(r, "", 22, Color.white, TextAnchor.MiddleLeft, 54, 560);
            var gl = (LocText)_gGpu; gl.NoTranslate = true; gl.MixedScripts = true; gl.resizeTextForBestFit = true; gl.resizeTextMinSize = 14; gl.resizeTextMaxSize = gl.fontSize; gl.Relocalize();
            Hint(p, "Auto-detect picks the best quality for your graphics card.");
        }
        void BuildControlsPage(Transform p) {
            SectionHead(p, "Controls");
            _gSens = Selector(p, "Mouse sensitivity", () => SetSens(-1), () => SetSens(1));
            _gInv = Selector(p, "Invert mouse", () => { GfxPrefs.InvertY ^= 1; Done(); }, () => { GfxPrefs.InvertY ^= 1; Done(); });
            _gEdge = Selector(p, "Edge turning", () => { GfxPrefs.EdgeTurn ^= 1; Done(); }, () => { GfxPrefs.EdgeTurn ^= 1; Done(); });
            _gFov = Selector(p, "Field of view", () => SetFov(-1), () => SetFov(1));
            Hint(p, "Hold the right mouse button to look around, and press C to change the view.");
        }

        void SetWin(int d) { GfxPrefs.Win = Step(GfxPrefs.Win, d, 3); GfxPrefs.ApplyDisplay(); Done(); }
        void SetRes(int d) {
            var list = GfxPrefs.Resolutions(); var cur = GfxPrefs.CurrentRes();
            int best = 0; long bd = long.MaxValue;
            for (int i = 0; i < list.Length; i++) { long dd = Mathf.Abs(list[i].x - cur.x) + (long)Mathf.Abs(list[i].y - cur.y); if (dd < bd) { bd = dd; best = i; } }
            var pick = list[Step(best, d, list.Length)];
            bool native = pick.x == Display.main.systemWidth && pick.y == Display.main.systemHeight;
            GfxPrefs.ResW = native ? 0 : pick.x; GfxPrefs.ResH = native ? 0 : pick.y;
            GfxPrefs.ApplyDisplay(); Done();
        }
        void ToggleVsync() { GfxPrefs.VSync = 1 - GfxPrefs.VSync; GfxPrefs.ApplyFrame(); Done(); }
        void SetCap(int d) { GfxPrefs.Cap = Step(GfxPrefs.Cap, d, GfxPrefs.Caps.Length); GfxPrefs.VSync = 0; GfxPrefs.ApplyFrame(); Done(); }
        void ToggleFps() { GfxPrefs.ShowFps ^= 1; Done(); }
        void SetPreset(int d) {
            int cur = GfxPrefs.Preset > 3 ? (d > 0 ? -1 : 4) : GfxPrefs.Preset;
            GfxPrefs.UsePreset(Mathf.Clamp(cur + d, 0, 3)); GfxPrefs.ApplyQuality(); Done();
        }
        void SetQ(int which, int d) {
            if (which == 0) GfxPrefs.Shadows = Step(GfxPrefs.Shadows, d, 5);
            else if (which == 1) GfxPrefs.AA = Step(GfxPrefs.AA, d, 4);
            else if (which == 2) GfxPrefs.Tex = Step(GfxPrefs.Tex, d, 4);
            else GfxPrefs.View = Step(GfxPrefs.View, d, 4);
            GfxPrefs.Preset = 4;
            for (int p = 0; p < 4; p++) {   // a hand-picked mix that equals a preset shows that preset's name
                int s = GfxPrefs.Shadows, a = GfxPrefs.AA, t = GfxPrefs.Tex, v = GfxPrefs.View;
                GfxPrefs.UsePreset(p);
                bool same = s == GfxPrefs.Shadows && a == GfxPrefs.AA && t == GfxPrefs.Tex && v == GfxPrefs.View;
                GfxPrefs.Shadows = s; GfxPrefs.AA = a; GfxPrefs.Tex = t; GfxPrefs.View = v; GfxPrefs.Preset = same ? p : 4;
                if (same) break;
            }
            GfxPrefs.ApplyQuality(); Done();
        }
        void AutoDetect() { GfxPrefs.UsePreset(GfxPrefs.Detect()); GfxPrefs.ApplyQuality(); Done(); }
        void SetSens(int d) { GfxPrefs.Sens = Mathf.Clamp(Mathf.Round((GfxPrefs.Sens + d * 0.1f) * 10f) / 10f, 0.2f, 3f); Done(); }
        void SetFov(int d) {
            GfxPrefs.Fov = Mathf.Clamp(GfxPrefs.Fov + d * 2f, 40f, 80f);
            if (FirstPersonSeat.I != null) FirstPersonSeat.I.SetBaseFov(GfxPrefs.Fov);
            Done();
        }

        static void SetT(Text t, string s) { if (t && t.text != s) t.text = s; }
        static string OnOff(int v) => v != 0 ? "On" : "Off";
        void RefreshGfx() {
            if (_gWin == null) return;
            SetT(_gWin, GfxPrefs.WinNames[GfxPrefs.Win]);
            int w = GfxPrefs.ResW > 0 ? GfxPrefs.ResW : Screen.width, h = GfxPrefs.ResW > 0 ? GfxPrefs.ResH : Screen.height;
            SetT(_gRes, w + " × " + h);
            SetT(_gVsync, OnOff(GfxPrefs.VSync));
            int cap = GfxPrefs.Caps[GfxPrefs.Cap];
            SetT(_gCap, GfxPrefs.VSync != 0 ? "Synced to screen" : cap == 0 ? "Unlimited" : cap + " fps");
            SetT(_gFps, OnOff(GfxPrefs.ShowFps));
            SetT(_gPreset, GfxPrefs.PresetNames[GfxPrefs.Preset]);
            SetT(_gShadows, GfxPrefs.ShadowNames[GfxPrefs.Shadows]);
            SetT(_gAA, GfxPrefs.AANames[GfxPrefs.AA]);
            SetT(_gTex, GfxPrefs.TexNames[GfxPrefs.Tex]);
            SetT(_gView, GfxPrefs.ViewNames[GfxPrefs.View]);
            SetT(_gGpu, string.Format(Loc.T("Graphics card: {0}"), SystemInfo.graphicsDeviceName));
            SetT(_gSens, GfxPrefs.Sens.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            SetT(_gInv, OnOff(GfxPrefs.InvertY));
            SetT(_gEdge, OnOff(GfxPrefs.EdgeTurn));
            SetT(_gFov, Mathf.RoundToInt(GfxPrefs.Fov) + "°");
        }

        /// Called every frame: the optional fps counter (top right), and the view distance kept on the camera.
        void FpsTick() {
            if (++_viewTick % 30 == 0) GfxPrefs.ApplyView();
            _fpsAcc += Time.unscaledDeltaTime; _fpsFrames++;
            if (GfxPrefs.ShowFps == 0) {
                if (_fpsText && _fpsText.gameObject.activeSelf) _fpsText.gameObject.SetActive(false);
                if (_fpsAcc > 0.5f) { _fpsAcc = 0; _fpsFrames = 0; }
                return;
            }
            if (_fpsText == null) {
                _raw = true; _fpsText = Label(transform, "", 22, Color.white, TextAnchor.UpperRight, 0); _raw = false;
                ((LocText)_fpsText).NoTranslate = true; _fpsText.fontStyle = FontStyle.Bold; _fpsText.raycastTarget = false;
                _fpsText.horizontalOverflow = HorizontalWrapMode.Overflow;
                var rt = _fpsText.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0);   // bottom right, above the Votes and Menu buttons
                rt.sizeDelta = new Vector2(260, 34); rt.anchoredPosition = new Vector2(-24, 150);
                var o = _fpsText.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.85f); o.effectDistance = new Vector2(1.5f, -1.5f);
            }
            if (!_fpsText.gameObject.activeSelf) _fpsText.gameObject.SetActive(true);
            if (_fpsText.transform.GetSiblingIndex() != transform.childCount - 1) _fpsText.transform.SetAsLastSibling();
            if (_fpsAcc >= 0.5f) {
                float fps = _fpsFrames / _fpsAcc, ms = _fpsAcc * 1000f / _fpsFrames;
                _fpsText.text = Mathf.RoundToInt(fps) + " fps  " + ms.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms";
                _fpsText.color = fps >= 55 ? new Color(0.55f, 1f, 0.55f) : fps >= 30 ? new Color(1f, 0.85f, 0.35f) : new Color(1f, 0.45f, 0.4f);
                _fpsAcc = 0; _fpsFrames = 0;
            }
        }
    }
}
