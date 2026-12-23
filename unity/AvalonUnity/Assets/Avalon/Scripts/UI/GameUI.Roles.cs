using System.Collections.Generic;
using System.Linq;
using Avalon.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game {
    /// "Roles in this game": the character cards in play (good framed blue, evil red, a count for repeats)
    /// and how many are on each side, under the mission track, all game long.
    public partial class GameUI {
        RectTransform _rolesPanel, _rolesCards; object _rolesGame; bool _rolesOpen; float _rolesUntil, _rolesFull; Text _rolesSign;
        public bool RolesOpen => _rolesCards != null && _rolesCards.gameObject.activeSelf;
        static readonly Color SideGood = new(0.36f, 0.62f, 1f), SideEvil = new(0.93f, 0.30f, 0.26f);

        void RolesTick(GameController gc) {
            var g = gc != null ? gc.Game : null;
            if (ReferenceEquals(g, _rolesGame)) {
                if (_rolesCards == null) return;
                // folded to one line unless you open it (shown by itself for the first seconds of a game)
                bool open = _rolesOpen || Time.unscaledTime < _rolesUntil;
                if (_rolesCards.gameObject.activeSelf != open) {
                    _rolesCards.gameObject.SetActive(open);
                    _rolesPanel.sizeDelta = new Vector2(_rolesPanel.sizeDelta.x, open ? _rolesFull : 42f);
                    _rolesSign.text = open ? "-" : "+";
                }
                return;
            }
            _rolesGame = g;
            if (_rolesPanel != null) Destroy(_rolesPanel.gameObject);
            _rolesPanel = null;
            if (g == null) return;
            BuildRoles(g); _rolesOpen = false; _rolesUntil = 0f;   // starts folded: one line, opened by a click
        }

        void BuildRoles(Avalon.Core.Game g) {
            var roles = g.Roles.ToList();
            // good first, then evil; the special characters before the plain ones
            var groups = roles.GroupBy(r => r).OrderBy(x => RoleInfo.AlignmentOf(x.Key) == Alignment.Good ? 0 : 1)
                              .ThenBy(x => x.Key == Role.LoyalServant || x.Key == Role.MinionOfMordred ? 1 : 0).ToList();
            int good = roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Good), evil = roles.Count - good;
            const float cw = 62f, ch = 84f, gap = 10f, pad = 14f;
            float w = Mathf.Max(360f, pad * 2 + groups.Count * (cw + gap) - gap);

            var p = new GameObject("RolesInGame", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            p.SetParent(_hud.transform, false); p.SetSiblingIndex(1);
            p.anchorMin = p.anchorMax = p.pivot = new Vector2(0, 1); p.anchoredPosition = new Vector2(24, -160); p.sizeDelta = new Vector2(w, 42 + ch + 30);
            var bg = p.GetComponent<Image>(); bg.color = new Color(0.05f, 0.04f, 0.05f, 0.62f); Rounded(bg, 3f);
            var btn = p.gameObject.AddComponent<Button>(); btn.targetGraphic = bg; btn.onClick.AddListener(() => { Sfx.Ui("click", 0.5f); _rolesOpen = !RolesOpen; _rolesUntil = 0f; });
            _rolesPanel = p; _rolesFull = 42 + ch + 30;
            _rolesCards = new GameObject("Cards", typeof(RectTransform)).GetComponent<RectTransform>(); _rolesCards.SetParent(p, false);
            _rolesCards.anchorMin = Vector2.zero; _rolesCards.anchorMax = Vector2.one; _rolesCards.offsetMin = _rolesCards.offsetMax = Vector2.zero;
            _raw = true; _rolesSign = Label(p, "-", 24, Gold, TextAnchor.MiddleCenter, 0); _raw = false;
            var sr = _rolesSign.rectTransform; sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(1, 1); sr.sizeDelta = new Vector2(22, 32); sr.anchoredPosition = new Vector2(-6, -4);

            _raw = true;
            var head = Label(p, "Roles in this game", 20, Cream, TextAnchor.MiddleLeft, 0); _raw = false;
            var hr = head.rectTransform; hr.anchorMin = hr.anchorMax = hr.pivot = new Vector2(0, 1); hr.sizeDelta = new Vector2(w * 0.5f, 32); hr.anchoredPosition = new Vector2(pad, -5);
            head.horizontalOverflow = HorizontalWrapMode.Overflow;
            // the split, right-aligned: "Good 6  Evil 4"
            float x = -pad - 20f;
            x = SideChip(p, "Evil", evil, SideEvil, x);
            SideChip(p, "Good", good, SideGood, x - 6f);

            for (int i = 0; i < groups.Count; i++) {
                var r = groups[i].Key; int n = groups[i].Count();
                bool isGood = RoleInfo.AlignmentOf(r) == Alignment.Good; var c = isGood ? SideGood : SideEvil;
                var fr = new GameObject(r.ToString(), typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); fr.SetParent(_rolesCards, false);
                fr.anchorMin = fr.anchorMax = fr.pivot = new Vector2(0, 1); fr.sizeDelta = new Vector2(cw, ch); fr.anchoredPosition = new Vector2(pad + i * (cw + gap), -40);
                var fi = fr.GetComponent<Image>(); fi.color = c; Rounded(fi, 1.6f); fi.raycastTarget = false;
                var art = new GameObject("Art", typeof(RectTransform), typeof(RawImage)).GetComponent<RectTransform>(); art.SetParent(fr, false);
                art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one; art.offsetMin = new Vector2(2.5f, 2.5f); art.offsetMax = new Vector2(-2.5f, -2.5f);
                var ai = art.GetComponent<RawImage>(); ai.texture = Resources.Load<Texture2D>("Box/" + CardFactory.RoleArt(r)); ai.raycastTarget = false;
                ai.uvRect = new Rect(0.08f, 0.30f, 0.84f, 0.62f);   // the face part of the card, not its text box
                if (n > 1) {
                    var cb = new GameObject("Count", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); cb.SetParent(fr, false);
                    cb.anchorMin = cb.anchorMax = cb.pivot = new Vector2(1, 0); cb.sizeDelta = new Vector2(30, 28); cb.anchoredPosition = new Vector2(7, -7);
                    var ci = cb.GetComponent<Image>(); ci.color = new Color(0.07f, 0.06f, 0.08f, 0.95f); Rounded(ci, 2f); ci.raycastTarget = false;
                    cb.gameObject.AddComponent<Outline>().effectColor = new Color(c.r, c.g, c.b, 0.9f);
                    _raw = true; var ct = Label(cb, "x" + n, 18, Color.white, TextAnchor.MiddleCenter, 0); _raw = false; Stretch(ct.rectTransform); ct.fontStyle = FontStyle.Bold;
                }
                // the role's name under the card, small
                _raw = true; var nm = Label(fr, Pretty(r), 15, new Color(1f, 0.95f, 0.86f, 0.95f), TextAnchor.UpperCenter, 0); _raw = false;
                var nr = nm.rectTransform; nr.anchorMin = new Vector2(0.5f, 0); nr.anchorMax = new Vector2(0.5f, 0); nr.pivot = new Vector2(0.5f, 1); nr.sizeDelta = new Vector2(cw + gap, 26); nr.anchoredPosition = new Vector2(0, -1);
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 10; nm.resizeTextMaxSize = 15; nm.horizontalOverflow = HorizontalWrapMode.Wrap;
                nm.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
            }
        }

        // the crown floats over the leader's head in the room (above their badge when they have one)
        RectTransform _crown; CanvasGroup _crownCg; float _crownA; int _crownSeat = -1;
        public string CrownDebug => $"seat {_crownSeat} a {_crownA:F2} at {(_crown != null ? _crown.anchorMin.ToString() : "-")}";
        void CrownTick(GameController gc) {
            var g = gc != null ? gc.Game : null; var cam = Camera.main; var bots = SeatedBots.I;
            if (_crown == null && _hud != null) {
                _crown = new GameObject("LeaderCrown", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>(); _crown.SetParent(_hud.transform, false);
                _crown.pivot = new Vector2(0.5f, 0f); _crown.sizeDelta = new Vector2(46, 46); _crownCg = _crown.GetComponent<CanvasGroup>(); _crownCg.blocksRaycasts = false;
                var glow = new GameObject("Glow", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); glow.SetParent(_crown, false);
                glow.anchorMin = glow.anchorMax = new Vector2(0.5f, 0.5f); glow.sizeDelta = new Vector2(66, 66);
                var gi = glow.GetComponent<Image>(); gi.sprite = Circle(); gi.color = new Color(1f, 0.78f, 0.3f, 0.28f); gi.raycastTarget = false;
                var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); ic.SetParent(_crown, false);
                ic.anchorMin = Vector2.zero; ic.anchorMax = Vector2.one; ic.offsetMin = ic.offsetMax = Vector2.zero;
                var ii = ic.GetComponent<Image>(); ii.sprite = Icon("medal_leader"); ii.preserveAspect = true; ii.raycastTarget = false;
                ic.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
            }
            if (_crown == null) return;
            bool on = g != null && !Trailer && !_reveal.activeSelf && g.Phase != Phase.GameOver && cam != null && bots != null;
            Vector2 vp = Vector2.zero; float scale = 1f;
            if (on) {
                _crownSeat = g.LeaderSeat;
                var head = bots.HeadOf(g.LeaderSeat);
                if (head == null) on = false;
                else {
                    var v = cam.WorldToViewportPoint(head.position + Vector3.up * 0.26f);
                    if (v.z < 0.15f || v.x < -0.03f || v.x > 1.03f || v.y < -0.05f || v.y > 0.84f) on = false;
                    else { vp = new Vector2(v.x, Mathf.Min(v.y, 0.93f)); scale = Mathf.Clamp(2.2f / Mathf.Max(0.3f, v.z), 0.75f, 1.0f); }
                }
            }
            _crownA = _tagSnap ? (on ? 1f : 0f) : Mathf.MoveTowards(_crownA, on ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            _crownCg.alpha = _crownA;
            if (on) {
                // sit above the know-badge if this seat has one showing
                float lift = 40f * scale;   // above the name tag
                foreach (var t in _tags) if (t.Seat == g.LeaderSeat && t.A > 0.3f) { var pl = (RectTransform)t.Rt.Find("Pill"); lift = ((pl ? pl.sizeDelta.y : 60f) + 14f) * scale; }
                _crown.anchorMin = _crown.anchorMax = vp;
                _crown.anchoredPosition = new Vector2(0f, lift + Mathf.Sin(Time.unscaledTime * 2f) * 3f);
                _crown.localScale = Vector3.one * scale;
            }
        }

        // one small name tag over every other player, like most table games, instead of a list of faces at the side
        class Plate { public int Seat; public RectTransform Rt; public CanvasGroup Cg; public float A; }
        readonly System.Collections.Generic.List<Plate> _plates = new System.Collections.Generic.List<Plate>();
        RectTransform _plateRoot; object _platesGame;
        public int PlatesShown { get; private set; }
        void PlatesTick(GameController gc) {
            var g = gc != null ? gc.Game : null; var cam = Camera.main; var bots = SeatedBots.I;
            if (_hud == null) return;
            if (!ReferenceEquals(g, _platesGame)) {
                _platesGame = g;
                foreach (var p in _plates) if (p.Rt) Destroy(p.Rt.gameObject);
                _plates.Clear();
                if (g != null) {
                    if (_plateRoot == null) {
                        var go = new GameObject("NamePlates", typeof(RectTransform)); go.transform.SetParent(_hud.transform, false);
                        _plateRoot = go.GetComponent<RectTransform>(); Stretch(_plateRoot); go.transform.SetAsFirstSibling();
                    }
                    int me = gc.HumanSeats != null && gc.HumanSeats.Count > 0 ? gc.HumanSeats[0] : -1;
                    for (int s = 0; s < g.PlayerCount; s++) if (s != me) _plates.Add(MakePlate(s, GameController.NameOf(s)));
                }
            }
            bool any = g != null && !Trailer && !_reveal.activeSelf && g.Phase != Phase.GameOver && cam != null && bots != null;
            int shown = 0;
            foreach (var p in _plates) {
                bool on = any; Vector2 vp = Vector2.zero; float scale = 1f;
                if (on) foreach (var t in _tags) if (t.Seat == p.Seat && t.A > 0.05f) on = false;   // the know-badge already names them
                var head = on ? bots.HeadOf(p.Seat) : null;
                if (head == null) on = false;
                else {
                    var v = cam.WorldToViewportPoint(head.position + Vector3.up * 0.26f);
                    if (v.z < 0.15f || v.x < -0.03f || v.x > 1.03f || v.y < -0.05f || v.y > 1.05f) on = false;
                    else { vp = new Vector2(v.x, Mathf.Min(v.y, 0.8f));  /* a tall player's tag stays under the top bar */ scale = Mathf.Clamp(2.2f / Mathf.Max(0.3f, v.z), 0.75f, 1.0f); }
                }
                p.A = _tagSnap ? (on ? 1f : 0f) : Mathf.MoveTowards(p.A, on ? 1f : 0f, Time.unscaledDeltaTime * 5f);
                p.Cg.alpha = p.A;
                if (p.Rt.gameObject.activeSelf != (p.A > 0f)) p.Rt.gameObject.SetActive(p.A > 0f);
                if (on) { p.Rt.anchorMin = p.Rt.anchorMax = vp; p.Rt.localScale = Vector3.one * scale; shown++; }
            }
            PlatesShown = shown;
        }

        Plate MakePlate(int seat, string name) {
            var root = new GameObject("Plate_" + seat, typeof(RectTransform), typeof(CanvasGroup), typeof(Image)).GetComponent<RectTransform>();
            root.SetParent(_plateRoot, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f); root.pivot = new Vector2(0.5f, 0f);
            var cg = root.GetComponent<CanvasGroup>(); cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false;
            var bg = root.GetComponent<Image>(); bg.color = new Color(0.06f, 0.05f, 0.07f, 0.72f); Rounded(bg, 3.4f); bg.raycastTarget = false;
            _raw = true;
            var n = Label(root, name, 21, new Color(1f, 0.96f, 0.9f), TextAnchor.MiddleCenter, 30); n.fontStyle = FontStyle.Bold; n.horizontalOverflow = HorizontalWrapMode.Overflow; n.raycastTarget = false;
            _raw = false;
            var nr = n.rectTransform; nr.anchorMin = Vector2.zero; nr.anchorMax = Vector2.one; nr.offsetMin = nr.offsetMax = Vector2.zero;
            root.sizeDelta = new Vector2(Mathf.Ceil(n.preferredWidth) + 26f, 34f);
            root.gameObject.SetActive(false);
            return new Plate { Seat = seat, Rt = root, Cg = cg };
        }

        /// a "Good 6" chip ending at x (from the right edge); returns where the next one should end
        float SideChip(RectTransform p, string word, int n, Color c, float x) {
            var chip = new GameObject(word, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); chip.SetParent(p, false);
            _raw = true;
            var t = Label(chip, word, 19, Color.Lerp(c, Color.white, 0.35f), TextAnchor.MiddleLeft, 0);
            var num = Label(chip, n.ToString(), 21, Color.white, TextAnchor.MiddleRight, 0);
            _raw = false;
            t.horizontalOverflow = num.horizontalOverflow = HorizontalWrapMode.Overflow; num.fontStyle = FontStyle.Bold;
            float tw = Mathf.Ceil(t.preferredWidth), nw = Mathf.Ceil(num.preferredWidth), cw2 = 10 + tw + 6 + nw + 10;
            chip.anchorMin = chip.anchorMax = chip.pivot = new Vector2(1, 1); chip.sizeDelta = new Vector2(cw2, 30); chip.anchoredPosition = new Vector2(x, -6);
            var ci = chip.GetComponent<Image>(); ci.color = new Color(c.r * 0.30f, c.g * 0.30f, c.b * 0.30f, 0.9f); Rounded(ci, 2.2f); ci.raycastTarget = false;
            var tr = t.rectTransform; tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0, 0.5f); tr.sizeDelta = new Vector2(tw, 28); tr.anchoredPosition = new Vector2(10, 0);
            var nr = num.rectTransform; nr.anchorMin = nr.anchorMax = nr.pivot = new Vector2(1, 0.5f); nr.sizeDelta = new Vector2(nw, 28); nr.anchoredPosition = new Vector2(-10, 0);
            return x - cw2;
        }
    }
}
