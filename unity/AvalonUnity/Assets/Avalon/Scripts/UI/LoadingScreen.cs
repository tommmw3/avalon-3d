#nullable disable
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// The loading screen shown while the table and the city are built: the box art with a slow push-in, a rotating
    /// rules tip with its character card, the stage being loaded, a progress bar and a spinner. Fades out when done.
    public class LoadingScreen : MonoBehaviour
    {
        public static LoadingScreen I;
        static readonly string[] Stages = { "Setting the table", "Lighting the city", "Seating the players", "Ready" };
        static readonly string[] Tips = {
            "Merlin knows who is evil, but if the assassin finds Merlin at the end, evil wins.",
            "Percival sees Merlin and Morgana, but cannot tell which one is which.",
            "Mordred is hidden from Merlin, so even Merlin can trust the wrong knight.",
            "Oberon is evil, but does not know the other evil players, and they do not know him.",
            "Loyal servants know nothing at the start: watch who votes for which team.",
            "If five teams in a row are rejected, evil wins the game.",
            "Hold the right mouse button to look around, and press C to change the view.",
            "Press Esc at any time to change the resolution, quality and frame rate.",
        };
        static readonly string[] TipArt = { "char_merlin", "char_percival", "char_mordred", "char_oberon", "char_loyal1", "token_reject", "char_loyal3", "char_assassin" };
        static readonly Color Gold = new Color(0.93f, 0.76f, 0.38f), Cream = new Color(1f, 0.95f, 0.84f);

        RawImage _bg, _tipArt; RectTransform _fill, _spin; Text _stage, _pct, _tip; CanvasGroup _group, _tipGroup;
        Font _font; float _shown, _target, _t0, _tipT, _fade = -1, _fadeLen = 0.6f; int _stageI, _tipI; bool _frozen;

        public static LoadingScreen Show() {
            if (I != null) return I;
            var go = new GameObject("Loading screen"); I = go.AddComponent<LoadingScreen>(); I.Build(); return I;
        }
        /// Move the bar towards this fraction and show this stage.
        public void Target(float f, int stage) { _target = Mathf.Max(_target, Mathf.Clamp01(f)); _stageI = Mathf.Clamp(stage, 0, Stages.Length - 1); }
        public void FadeOut(float len) { if (_fade < 0) { _fade = 0; _fadeLen = len; } }
        /// A still picture for screenshots: the bar at f, this stage, no animation.
        public void Freeze(float f, int stage) { _frozen = true; _target = _shown = f; _stageI = stage; Draw(); }

        void Build() {
            _font = Resources.Load<Font>("Fonts/EBGaramond"); if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();   // swallows clicks while loading
            _group = gameObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)transform;

            var black = Img(root, "Black", null, Color.black); Stretch(black.rectTransform);
            _bg = Img(root, "Art", Resources.Load<Texture2D>("Box/box_lid"), Color.white); Stretch(_bg.rectTransform);
            var dim = Img(root, "Dim", null, new Color(0.02f, 0.015f, 0.03f, 0.22f)); Stretch(dim.rectTransform);
            var vig = Img(root, "Vignette", Radial(), new Color(0, 0, 0, 0.9f)); Stretch(vig.rectTransform);
            var low = Img(root, "Bottom shade", Vertical(), new Color(0.01f, 0.01f, 0.02f, 0.96f));
            Place(low.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 430));

            // tip card, bottom left
            var card = new GameObject("Tip", typeof(RectTransform)).GetComponent<RectTransform>(); card.SetParent(root, false);
            Place(card, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(90, 120), new Vector2(980, 200));
            _tipGroup = card.gameObject.AddComponent<CanvasGroup>();
            var frame = Img(card, "Card frame", null, Gold);
            Place(frame.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(-4, -4), new Vector2(145, 203));
            _tipArt = Img(card, "Card art", null, Color.white);
            Place(_tipArt.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(137, 195));
            frame.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);
            var head = Txt(card, "Tip", 30, Gold, TextAnchor.LowerLeft); head.fontStyle = FontStyle.Bold;
            Place(head.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(172, 150), new Vector2(700, 44));
            var rule = Img(card, "Rule", null, new Color(Gold.r, Gold.g, Gold.b, 0.55f));
            Place(rule.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(172, 146), new Vector2(420, 2));
            _tip = Txt(card, "", 31, Cream, TextAnchor.UpperLeft);
            Place(_tip.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(172, 0), new Vector2(800, 136));
            _tip.alignment = TextAnchor.UpperLeft; ((LocText)_tip).Rebase();

            // progress: stage text and percent over a thin gold bar, spinner at the right
            var bar = Img(root, "Bar", null, new Color(1f, 1f, 1f, 0.12f));
            Place(bar.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(-45, 62), new Vector2(-270, 8));
            var fill = Img(bar.rectTransform, "Fill", null, Gold); _fill = fill.rectTransform;
            _fill.anchorMin = Vector2.zero; _fill.anchorMax = new Vector2(0, 1); _fill.offsetMin = _fill.offsetMax = Vector2.zero;
            var glow = fill.gameObject.AddComponent<Outline>(); glow.effectColor = new Color(1f, 0.8f, 0.4f, 0.35f); glow.effectDistance = new Vector2(0, 2);
            _stage = Txt(root, "", 30, Cream, TextAnchor.LowerLeft);
            Place(_stage.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(90, 80), new Vector2(900, 44));
            _pct = Txt(root, "", 30, Gold, TextAnchor.LowerRight); ((LocText)_pct).NoTranslate = true; _pct.fontStyle = FontStyle.Bold;
            Place(_pct.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-180, 80), new Vector2(240, 44));
            var sp = Img(root, "Spinner", Ring(), Gold); _spin = sp.rectTransform;
            Place(_spin, new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-118, 70), new Vector2(54, 54));

            _t0 = Time.realtimeSinceStartup; _tipI = Mathf.Abs(System.Environment.TickCount) % Tips.Length; ShowTip();
            _target = _shown = 0.02f; Draw();
        }

        void Update() {
            if (_frozen) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f), t = Time.realtimeSinceStartup - _t0;
            _shown = Mathf.MoveTowards(Mathf.Lerp(_shown, _target, 1f - Mathf.Exp(-6f * dt)), _target, dt * 0.05f);
            _spin.localRotation = Quaternion.Euler(0, 0, -t * 300f);
            _tipT += dt;
            if (_tipT > 6f) { _tipT = 0; _tipI = (_tipI + 1) % Tips.Length; ShowTip(); }
            _tipGroup.alpha = Mathf.Clamp01(_tipT / 0.4f);
            Draw(t);
            if (_fade >= 0) {
                _fade += dt; _group.alpha = 1f - Mathf.SmoothStep(0, 1, _fade / _fadeLen);
                if (_fade >= _fadeLen) { if (I == this) I = null; Destroy(gameObject); }
            }
        }
        void OnDestroy() { if (I == this) I = null; }

        void Draw(float t = 0) {
            _fill.anchorMax = new Vector2(Mathf.Clamp01(_shown), 1);
            var st = Loc.T(Stages[_stageI]) + (_stageI < Stages.Length - 1 ? "…" : "");
            ((LocText)_stage).NoTranslate = true; ((LocText)_stage).MixedScripts = true;
            if (_stage.text != st) _stage.text = st;
            var p = Mathf.RoundToInt(_shown * 100f) + "%"; if (_pct.text != p) _pct.text = p;
            Cover(t);
        }
        /// Fill the screen with the art (cropping its frame border and the line at the bottom), keeping the title in view,
        /// with a slow push-in.
        void Cover(float t) {
            const float x0 = 0.035f, x1 = 0.965f, yTop = 0.965f, yLow = 0.1f, texA = 2048f / 1440f;
            float scr = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            float w = x1 - x0, h = w * texA / scr;
            if (h > yTop - yLow) { h = yTop - yLow; w = h * scr / texA; }
            float z = 1f - 0.05f * Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 14f));
            float cw = w * z, ch = h * z, cx = 0.5f, top = yTop - (h - ch) * 0.25f;
            _bg.uvRect = new Rect(cx - cw / 2, top - ch, cw, ch);
        }
        void ShowTip() {
            _tip.text = Tips[_tipI];
            var tex = Resources.Load<Texture2D>("Box/" + TipArt[_tipI]); _tipArt.texture = tex;
            _tipArt.color = tex ? Color.white : new Color(0, 0, 0, 0);
        }

        RawImage Img(Transform p, string name, Texture tex, Color c) {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(p, false);
            var r = go.GetComponent<RawImage>(); r.texture = tex; r.color = c; r.raycastTarget = name == "Black"; return r;
        }
        Text Txt(Transform p, string s, int size, Color c, TextAnchor a) {
            var go = new GameObject("Text", typeof(RectTransform), typeof(LocText)); go.transform.SetParent(p, false);
            var t = go.GetComponent<LocText>(); t.font = _font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = false;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(2, -2);
            t.Rebase(); return t;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        static void Place(RectTransform r, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size) {
            r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
        }
        static Texture2D Radial() {
            const int n = 128; var tx = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
                float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1, d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1.35f, d))));
            }
            tx.SetPixels32(px); tx.Apply(); return tx;
        }
        static Texture2D Vertical() {
            const int n = 64; var tx = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) tx.SetPixel(0, y, new Color(1, 1, 1, Mathf.Pow(1f - y / (n - 1f), 1.6f)));
            tx.Apply(); return tx;
        }
        static Texture2D Ring() {
            const int n = 64; var tx = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
                float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f, r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                float ang = (Mathf.Atan2(dy, dx) / (2 * Mathf.PI) + 1f) % 1f;            // tail fades round the ring
                float band = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.12f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * band * Mathf.Clamp01(ang * 1.25f)));
            }
            tx.SetPixels32(px); tx.Apply(); return tx;
        }
    }
}
