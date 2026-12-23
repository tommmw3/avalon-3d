using System.Collections.Generic;
using Avalon.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// What your character secretly knows stays on screen all game: a small badge floats over each player you know about
    /// (Merlin and the evil team see "Evil", Percival sees "Merlin or Morgana"), not only in the reveal at the start.
    public partial class GameUI
    {
        class KnowTag { public int Seat; public RectTransform Rt; public CanvasGroup Cg; public float A; }
        readonly List<KnowTag> _tags = new();
        object _tagGame; RectTransform _tagRoot;
        public int KnowTagsShown { get; private set; }
        public string KnowTagsDebug => $"built {_tags.Count} root {(_tagRoot != null)} trailer {Trailer} reveal {_reveal.activeSelf} nohead {_tNoHead} off {_tOff} {_tLast} a {(_tags.Count > 0 ? _tags[0].A : -1):F2} act {(_tags.Count > 0 && _tags[0].Rt.gameObject.activeInHierarchy)} pill {PillSize()} text '{(_tags.Count > 0 ? _tags[0].Rt.GetComponentInChildren<Text>(true).text : "")}'";
        string PillSize() { var k = _tags.Find(x => x.A > 0.5f); return k != null ? ((RectTransform)k.Rt.Find("Pill")).rect.size.ToString() : "-"; }
        int _tNoHead, _tOff; string _tLast = "";

        static readonly Color TagEvil = new(0.93f, 0.30f, 0.26f), TagMm = new(0.68f, 0.48f, 1f);

        /// place the badges for the camera as it is right now (test shots turn the camera between frames)
        public void TagsNow() { _tagSnap = true; TagsTick(GameController.I); PlatesTick(GameController.I); CrownTick(GameController.I); _tagSnap = false; }
        bool _tagSnap;
        void TagsTick(GameController gc) {
            var g = gc != null ? gc.Game : null;
            if (!ReferenceEquals(g, _tagGame)) { _tagGame = g; BuildTags(gc); }
            if (_tags.Count == 0) { KnowTagsShown = 0; return; }
            var cam = Camera.main; var bots = SeatedBots.I;
            bool show = g != null && !Trailer && !_reveal.activeSelf && g.Phase != Phase.GameOver && cam != null && bots != null;
            float k = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            int shown = 0; _tNoHead = _tOff = 0;
            foreach (var t in _tags) {
                bool on = show; Vector2 vp = new Vector2(0.5f, 0.5f); float scale = 1f;
                var head = on ? bots.HeadOf(t.Seat) : null;
                if (head == null) { on = false; if (show) _tNoHead++; }
                else {
                    var world = head.position + Vector3.up * 0.26f;
                    var v = cam.WorldToViewportPoint(world);   // 0..1 across the view: the same at any resolution
                    _tLast = $"vp {v.x:F2},{v.y:F2},{v.z:F2}";
                    if (v.z < 0.15f || v.x < -0.03f || v.x > 1.03f || v.y < -0.05f || v.y > 0.84f) { on = false; _tOff++; }   // up in the HUD strip: hidden, not piled on the mission track
                    else {
                        vp = new Vector2(v.x, Mathf.Min(v.y, 0.93f));   // a head at the top of the view: the badge waits just under the edge
                        scale = Mathf.Clamp(2.2f / Mathf.Max(0.3f, v.z), 0.75f, 1.0f);
                    }
                }
                t.A = _tagSnap ? (on ? 1f : 0f) : Mathf.Lerp(t.A, on ? 1f : 0f, k);
                if (on) {
                    float bob = Mathf.Sin(Time.unscaledTime * 1.6f + t.Seat) * 2.5f;
                    t.Rt.anchorMin = t.Rt.anchorMax = vp; t.Rt.anchoredPosition = new Vector2(0f, bob);
                    t.Rt.localScale = Vector3.one * scale * Mathf.Lerp(0.85f, 1f, t.A);
                    shown++;
                }
                t.Cg.alpha = t.A;
                if (t.Rt.gameObject.activeSelf != (t.A > 0.01f)) {
                    t.Rt.gameObject.SetActive(t.A > 0.01f);
                    if (t.A > 0.01f) SizeTag(t);   // just switched on (and translated): size the badge to its text now
                }
            }
            KnowTagsShown = shown;
        }

        void BuildTags(GameController gc) {
            foreach (var t in _tags) if (t.Rt != null) Destroy(t.Rt.gameObject);
            _tags.Clear();
            var g = gc != null ? gc.Game : null;
            if (g == null || gc.HumanSeats == null || gc.HumanSeats.Count == 0) return;
            if (_tagRoot == null) {   // under every other HUD piece, so prompts and buttons stay on top
                var go = new GameObject("KnowTags", typeof(RectTransform)); go.transform.SetParent(_hud.transform, false);
                _tagRoot = go.GetComponent<RectTransform>(); Stretch(_tagRoot); go.transform.SetAsFirstSibling();
            }
            int me = gc.HumanSeats[0];
            foreach (var (seat, hint) in Knowledge.SeenBy(me, g.Roles)) {
                bool evil = hint == Knowledge.Hint.Evil;
                _tags.Add(MakeTag(seat, GameController.NameOf(seat), evil ? "Evil" : "Merlin or Morgana", evil ? TagEvil : TagMm));
            }
        }

        /// lays the badge out by hand from the measured text, so it is right in the very frame it appears
        static void SizeTag(KnowTag t) {
            var pill = (RectTransform)t.Rt.Find("Pill"); if (pill == null) return;
            foreach (var lg in pill.GetComponentsInChildren<LayoutGroup>(true)) lg.enabled = false;
            var csf = pill.GetComponent<ContentSizeFitter>(); if (csf) csf.enabled = false;
            var gem = (RectTransform)pill.Find("Gem"); var col = (RectTransform)pill.Find("Text");
            var n = (RectTransform)col.GetChild(0); var tg = (RectTransform)col.GetChild(1);
            var nt = n.GetComponent<Text>(); var tt = tg.GetComponent<Text>();
            float tw = Mathf.Ceil(Mathf.Max(nt.preferredWidth, tt.preferredWidth)) + 2f, nh = 28f, th = 24f, ch = nh + th - 4f;
            const float padL = 16f, padR = 24f, padT = 9f, padB = 10f, gemW = 24f, gap = 13f;
            pill.sizeDelta = new Vector2(padL + gemW + gap + tw + padR, padT + ch + padB);
            gem.anchorMin = gem.anchorMax = new Vector2(0f, 0.5f); gem.pivot = new Vector2(0.5f, 0.5f); gem.sizeDelta = new Vector2(gemW, gemW); gem.anchoredPosition = new Vector2(padL + gemW * 0.5f, 0f);
            col.anchorMin = col.anchorMax = new Vector2(0f, 0.5f); col.pivot = new Vector2(0f, 0.5f); col.sizeDelta = new Vector2(tw, ch); col.anchoredPosition = new Vector2(padL + gemW + gap, 0f);
            n.anchorMin = new Vector2(0f, 1f); n.anchorMax = new Vector2(1f, 1f); n.pivot = new Vector2(0f, 1f); n.sizeDelta = new Vector2(0f, nh); n.anchoredPosition = Vector2.zero;
            tg.anchorMin = new Vector2(0f, 0f); tg.anchorMax = new Vector2(1f, 0f); tg.pivot = new Vector2(0f, 0f); tg.sizeDelta = new Vector2(0f, th); tg.anchoredPosition = Vector2.zero;
        }

        KnowTag MakeTag(int seat, string name, string tag, Color c) {
            var root = new GameObject("Tag_" + seat, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            root.SetParent(_tagRoot, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f); root.pivot = new Vector2(0.5f, 0f); root.sizeDelta = new Vector2(10, 10);
            var cg = root.GetComponent<CanvasGroup>(); cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false;

            // the little pointer under the badge, aimed at the player's head
            var tip = new GameObject("Tip", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); tip.SetParent(root, false);
            tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 0f); tip.sizeDelta = new Vector2(20, 20); tip.anchoredPosition = new Vector2(0f, 0f);
            tip.localRotation = Quaternion.Euler(0, 0, 45f);
            var ti = tip.GetComponent<Image>(); ti.color = new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 0.95f); ti.raycastTarget = false;

            var pill = new GameObject("Pill", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            pill.SetParent(root, false);
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 0f); pill.pivot = new Vector2(0.5f, 0f); pill.anchoredPosition = new Vector2(0f, 9f);
            var pi = pill.GetComponent<Image>(); pi.color = new Color(0.06f, 0.05f, 0.07f, 0.88f); Rounded(pi, 3.4f); pi.raycastTarget = false;
            var ol = pill.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(c.r, c.g, c.b, 0.9f); ol.effectDistance = new Vector2(2.2f, -2.2f);
            var sh = pill.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.45f); sh.effectDistance = new Vector2(0f, -4f);
            var hl = pill.GetComponent<HorizontalLayoutGroup>(); hl.padding = new RectOffset(12, 18, 6, 7); hl.spacing = 9; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var fit = pill.GetComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // a glowing gem in the badge's colour
            var gem = new GameObject("Gem", typeof(RectTransform), typeof(Image), typeof(LayoutElement)); gem.transform.SetParent(pill, false);
            var gle = gem.GetComponent<LayoutElement>(); gle.preferredWidth = gle.preferredHeight = 16; gle.minWidth = 16;
            var gi = gem.GetComponent<Image>(); gi.sprite = Circle(); gi.color = c; gi.raycastTarget = false;
            var glow = new GameObject("Glow", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); glow.SetParent(gem.transform, false);
            glow.anchorMin = glow.anchorMax = new Vector2(0.5f, 0.5f); glow.sizeDelta = new Vector2(46, 46);
            var gwi = glow.GetComponent<Image>(); gwi.sprite = Circle(); gwi.color = new Color(c.r, c.g, c.b, 0.28f); gwi.raycastTarget = false; glow.SetAsFirstSibling();

            var col = new GameObject("Text", typeof(RectTransform), typeof(VerticalLayoutGroup)); col.transform.SetParent(pill, false);
            var vl = col.GetComponent<VerticalLayoutGroup>(); vl.spacing = -3; vl.childAlignment = TextAnchor.MiddleLeft;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = vl.childForceExpandHeight = false;
            _raw = true;
            var n = Label(col.transform, name, 22, new Color(1f, 0.96f, 0.9f), TextAnchor.MiddleLeft, 21); n.fontStyle = FontStyle.Bold; n.horizontalOverflow = HorizontalWrapMode.Overflow;
            var t = Label(col.transform, tag, 18, Color.Lerp(c, Color.white, 0.25f), TextAnchor.MiddleLeft, 19); t.horizontalOverflow = HorizontalWrapMode.Overflow;
            _raw = false;
            n.raycastTarget = t.raycastTarget = false;
            root.gameObject.SetActive(false);
            return new KnowTag { Seat = seat, Rt = root, Cg = cg };
        }
    }
}
