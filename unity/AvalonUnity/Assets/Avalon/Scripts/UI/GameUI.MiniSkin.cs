using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// Each table game gets the look of its real-world box: its own fonts and colours, and the paper it is played with
    /// (title deed cards and Fortune cards for Landlords, the chess score sheet, the poker pot, the hearts score pad...).
    public partial class GameUI
    {
        class MTheme { public Font Head, Body, Hand; public Color Panel, Ink, Accent, AccentInk, Btn, BtnInk, Hi; }
        MTheme _th;
        static readonly Dictionary<string, Font> _fonts = new();
        static void SetFont(Text t, Font f) { t.font = f; if (t is LocText lt) lt.Rebase(); }
        static Font F(string n) { if (!_fonts.TryGetValue(n, out var f)) { f = Resources.Load<Font>("Fonts/" + n); _fonts[n] = f; } return f; }

        MTheme ThemeFor(string id)
        {
            Font arch = F("ArchivoBlack-Regular"), ques = F("Poppins-Medium"), lil = F("LilitaOne-Regular"), hand = F("PatrickHand-Regular");
            switch (id) {
                case "landlords": return new MTheme { Head = arch, Body = ques, Hand = ques, Panel = new(0.97f, 0.96f, 0.91f, 0.97f), Ink = new(0.08f, 0.08f, 0.08f), Accent = new(0.80f, 0.11f, 0.12f), AccentInk = Color.white, Btn = new(0.97f, 0.96f, 0.91f), BtnInk = new(0.08f, 0.08f, 0.08f), Hi = new(0.80f, 0.92f, 0.82f, 0.9f) };
                case "checkers": return new MTheme { Head = arch, Body = ques, Hand = ques, Panel = new(0.11f, 0.11f, 0.12f, 0.93f), Ink = new(0.95f, 0.95f, 0.95f), Accent = new(0.78f, 0.14f, 0.12f), AccentInk = Color.white, Btn = new(0.22f, 0.22f, 0.24f), BtnInk = Color.white, Hi = new(0.78f, 0.14f, 0.12f, 0.45f) };
                case "racehome": return new MTheme { Head = lil, Body = lil, Hand = lil, Panel = new(0.98f, 0.98f, 1f, 0.96f), Ink = new(0.17f, 0.18f, 0.32f), Accent = new(0.22f, 0.36f, 0.86f), AccentInk = Color.white, Btn = Color.white, BtnInk = new(0.17f, 0.18f, 0.32f), Hi = new(1f, 0.86f, 0.25f, 0.55f) };
                case "chess": return new MTheme { Head = arch, Body = ques, Hand = hand, Panel = new(0.97f, 0.95f, 0.89f, 0.97f), Ink = new(0.12f, 0.10f, 0.08f), Accent = new(0.36f, 0.22f, 0.12f), AccentInk = new(0.98f, 0.94f, 0.84f), Btn = new(0.99f, 0.97f, 0.92f), BtnInk = new(0.20f, 0.14f, 0.08f), Hi = new(0.85f, 0.72f, 0.45f, 0.45f) };
                case "poker": return new MTheme { Head = arch, Body = ques, Hand = ques, Panel = new(0.05f, 0.06f, 0.06f, 0.92f), Ink = new(0.95f, 0.95f, 0.92f), Accent = new(0.85f, 0.68f, 0.26f), AccentInk = new(0.10f, 0.08f, 0.02f), Btn = new(0.12f, 0.14f, 0.14f), BtnInk = new(0.95f, 0.95f, 0.92f), Hi = new(0.85f, 0.68f, 0.26f, 0.30f) };
                case "blackjack": return new MTheme { Head = arch, Body = ques, Hand = ques, Panel = new(0.10f, 0.05f, 0.05f, 0.92f), Ink = new(0.98f, 0.95f, 0.88f), Accent = new(0.90f, 0.74f, 0.30f), AccentInk = new(0.14f, 0.08f, 0.02f), Btn = new(0.55f, 0.08f, 0.10f), BtnInk = Color.white, Hi = new(0.90f, 0.74f, 0.30f, 0.30f) };
                case "hearts": return new MTheme { Head = arch, Body = ques, Hand = hand, Panel = new(0.99f, 0.99f, 0.97f, 0.97f), Ink = new(0.12f, 0.12f, 0.16f), Accent = new(0.80f, 0.08f, 0.16f), AccentInk = Color.white, Btn = Color.white, BtnInk = new(0.12f, 0.12f, 0.16f), Hi = new(0.80f, 0.08f, 0.16f, 0.16f) };
                default: return new MTheme { Head = lil, Body = lil, Hand = lil, Panel = new(0.06f, 0.20f, 0.28f, 0.93f), Ink = Color.white, Accent = new(0.98f, 0.80f, 0.30f), AccentInk = new(0.10f, 0.16f, 0.20f), Btn = new(0.10f, 0.30f, 0.40f), BtnInk = Color.white, Hi = new(0.98f, 0.80f, 0.30f, 0.35f) };
            }
        }

        // ---------- small building blocks ----------
        Image Box(Transform p, string name, Color c, float radius = 1.4f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(p, false);
            var img = go.GetComponent<Image>(); img.color = c; Rounded(img, radius); img.raycastTarget = false; return img;
        }
        /// pos is the element's centre, or with edge its corner/edge on the anchor (for panels hugging a screen side)
        static RectTransform Place(Component c, Vector2 anchor, Vector2 pos, Vector2 size, bool edge = false)
        {
            var rt = c.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = anchor; rt.pivot = edge ? anchor : new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = size; return rt;
        }
        Text T(Transform p, string s, Font f, int size, Color c, TextAnchor a)
        {
            _raw = true; var t = Label(p, s, size, c, a, -1); _raw = false;
            SetFont(t, f); t.fontSize = size; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; return t;
        }
        Text TAt(Transform p, string s, Font f, int size, Color c, TextAnchor a, Vector2 anchor, Vector2 pos, Vector2 sz) { var t = T(p, s, f, size, c, a); Place(t, anchor, pos, sz); return t; }
        static readonly Dictionary<string, Texture2D> _pipTex = new();
        /// a die face (or a domino half) drawn in code: n pips on a rounded square
        static Texture2D PipTex(int n, Color bg, Color pip)
        {
            string key = n + "/" + bg + "/" + pip; if (_pipTex.TryGetValue(key, out var tx)) return tx;
            Vector2[][] sp = { new Vector2[0], new[] { new Vector2(.5f, .5f) }, new[] { new Vector2(.28f, .72f), new Vector2(.72f, .28f) }, new[] { new Vector2(.26f, .74f), new Vector2(.5f, .5f), new Vector2(.74f, .26f) },
                new[] { new Vector2(.28f, .28f), new Vector2(.28f, .72f), new Vector2(.72f, .28f), new Vector2(.72f, .72f) }, new[] { new Vector2(.27f, .27f), new Vector2(.27f, .73f), new Vector2(.73f, .27f), new Vector2(.73f, .73f), new Vector2(.5f, .5f) },
                new[] { new Vector2(.28f, .24f), new Vector2(.28f, .5f), new Vector2(.28f, .76f), new Vector2(.72f, .24f), new Vector2(.72f, .5f), new Vector2(.72f, .76f) } };
            int S = 96; tx = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "pip" + n, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) {
                var p = new Vector2((x + 0.5f) / S, (y + 0.5f) / S);
                var q = new Vector2(Mathf.Max(0f, Mathf.Abs(p.x - 0.5f) - 0.32f), Mathf.Max(0f, Mathf.Abs(p.y - 0.5f) - 0.32f));
                float a = Mathf.Clamp01((0.16f - q.magnitude) * S);   /* rounded corners */
                float shade = 1f - Mathf.Clamp01((0.5f - p.y) * 0.25f);
                var c = bg * shade; c.a = a;
                foreach (var s in sp[Mathf.Clamp(n, 0, 6)]) { float d = (p - s).magnitude; float k = Mathf.Clamp01((0.085f - d) * S * 0.9f); c = Color.Lerp(c, new Color(pip.r, pip.g, pip.b, a), k); }
                px[y * S + x] = c;
            }
            tx.SetPixels(px); tx.Apply(); _pipTex[key] = tx; return tx;
        }
        RawImage Pip(Transform p, int n, Color bg, Color pip, Vector2 anchor, Vector2 pos, float size)
        {
            var go = new GameObject("Die", typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(p, false);
            var ri = go.GetComponent<RawImage>(); ri.texture = PipTex(n, bg, pip); ri.raycastTarget = false; Place(ri, anchor, pos, new Vector2(size, size));
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.45f); sh.effectDistance = new Vector2(2f, -3f);
            return ri;
        }
        static readonly Color Ivory = new(0.97f, 0.95f, 0.88f), PipInk = new(0.08f, 0.08f, 0.10f);

        // ---------- restyle the shared HUD, then add the game's own paper ----------
        void MiniSkinBuild(MiniTable mt)
        {
            _th = ThemeFor(mt.Meta.Id); var th = _th;
            foreach (var img in _mini.GetComponentsInChildren<Image>(true)) {
                if (img.sprite == Parchment) { Rounded(img, 1.2f); img.color = th.Panel; }
                if (img.gameObject.name == "MiniRibbon") { Rounded(img, 1.0f); img.color = th.Accent; img.rectTransform.sizeDelta = new Vector2(820, 70); }
            }
            foreach (var t in _mini.GetComponentsInChildren<Text>(true)) { SetFont(t, th.Body); if (t.color.a > 0.05f && t != _mHint) t.color = th.Ink; }
            _mStatus.color = th.AccentInk; SetFont(_mStatus, th.Head); _mStatus.rectTransform.parent.GetComponent<RectTransform>().offsetMin = new Vector2(40, 8);
            SetFont(_mCap, th.Head); _mCap.color = th.Accent; _mCap.fontStyle = FontStyle.Normal;
            SetFont(_mFlash, th.Head); SetFont(_mOverTx, th.Head); _mOverTx.color = th.Accent; SetFont(_mHint, th.Body);
            if (mt is CheckersTable) {   /* the colour bars are the piece colours */
                var bars = _mini.GetComponentsInChildren<Image>(true).Where(i => i.gameObject.name == "Colour").ToList();
                if (bars.Count >= 2) { bars[0].color = new Color(0.78f, 0.13f, 0.11f); bars[1].color = new Color(0.12f, 0.12f, 0.13f); bars[1].GetComponent<Image>().gameObject.AddComponent<Outline>().effectColor = new Color(1, 1, 1, 0.5f); }
            }
            foreach (var b in _mini.GetComponentsInChildren<Button>(true)) MiniSkinBtn(b, b.gameObject.name == "Play again");
            _deedAt = -2; _chSheet = null; _pkPot = null; _bjDealer = null; _hrCells = null; _rhDie = null; _doEnds = null; _deed = null; _card = null;
            switch (mt) {
                case LandlordsTable ll: BuildDeed(); BuildCard(); break;
                case ChessTable: BuildSheet(); break;
                case PokerTable: BuildPot(); break;
                case BlackjackTable: BuildShoeCard(); break;
                case HeartsTable: BuildHeartsPad(); break;
                case RaceHomeTable: BuildRhDie(); break;
                case DominoesTable: BuildEnds(); break;
            }
        }
        void MiniSkinBtn(Button b, bool primary)
        {
            if (_th == null) return;
            var img = b.GetComponent<Image>(); Rounded(img, 1.6f); img.color = primary ? _th.Accent : _th.Btn;
            if (!primary) { var ol = b.gameObject.GetComponent<Outline>() ?? b.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(_th.Ink.r, _th.Ink.g, _th.Ink.b, 0.55f); ol.effectDistance = new Vector2(1.5f, -1.5f); }
            foreach (var t in b.GetComponentsInChildren<Text>(true)) { SetFont(t, primary ? _th.Head : _th.Body); t.color = primary ? _th.AccentInk : _th.BtnInk; t.fontStyle = FontStyle.Normal; }
        }
        void MiniSkinTick(MiniTable mt)
        {
            if (_th == null) return;
            int cur = mt.Winner >= 0 ? mt.Winner : mt.Current;
            for (int s = 0; s < mt.N; s++) {
                _mPBg[s].color = s == cur ? _th.Hi : new Color(1f, 1f, 1f, 0f);
                _mPName[s].color = mt.Out(s) ? new Color(_th.Ink.r, _th.Ink.g, _th.Ink.b, 0.4f) : _th.Ink; _mPScore[s].color = _th.Ink;
                var nf = s == cur ? _th.Head : _th.Body; if (_mPName[s].font != nf) SetFont(_mPName[s], nf); _mPName[s].fontStyle = FontStyle.Normal;
            }
            _mFlash.color = new Color(1f, 1f, 1f, _mFlash.color.a);
            switch (mt) {
                case LandlordsTable ll: TickDeed(ll); TickCard(ll); break;
                case ChessTable ch: TickSheet(ch); break;
                case PokerTable pk: TickPot(pk); break;
                case BlackjackTable bj: TickShoeCard(bj); break;
                case HeartsTable ht: TickHeartsPad(ht); break;
                case CheckersTable ck: _mCap.text = $"Checkers · move {ck.Ply / 2 + 1}"; break;
                case RaceHomeTable rh: TickRhDie(rh); break;
                case DominoesTable dm: TickEnds(dm); break;
            }
        }

        // ---------- Landlords: the title deed of the square in play, and the Fortune card ----------
        RectTransform _deed; int _deedAt = -2; float _deedPop;
        void BuildDeed()
        {
            var card = Box(_mini.transform, "Deed", Color.white, 2.6f);
            _deed = Place(card, new Vector2(1f, 0.5f), new Vector2(-34, 40), new Vector2(300, 440), true);
            card.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(4, -6);
            var ol = card.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0, 0, 0, 0.85f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            _deed.gameObject.SetActive(false);
        }
        void TickDeed(LandlordsTable ll)
        {
            int at = ll.Focus;
            if (at != _deedAt) {
                _deedAt = at; _deedPop = Time.unscaledTime;
                foreach (Transform c in _deed) Destroy(c.gameObject);
                _deed.gameObject.SetActive(at >= 0);
                if (at < 0) return;
                string rows = ll.Deed(at, out string title, out string kind, out int owner);
                var band = ll.LotCol(at); bool dark = band.grayscale < 0.55f;
                var hb = Box(_deed, "Band", band, 2f); Place(hb, new Vector2(0.5f, 1f), new Vector2(0, -54), new Vector2(276, 84));
                var ho = hb.gameObject.AddComponent<Outline>(); ho.effectColor = new Color(0, 0, 0, 0.8f); ho.effectDistance = new Vector2(1.2f, -1.2f);
                var ink = dark ? Color.white : new Color(0.08f, 0.08f, 0.08f);
                TAt(hb.transform, kind == "rail" ? "Station" : kind == "util" ? "Utility" : "Title deed", _th.Body, 15, ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -17), new Vector2(260, 22));
                TAt(hb.transform, title, _th.Head, 25, ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -53), new Vector2(268, 46));
                float y = -108f;
                foreach (var line in rows.Split('\n')) {
                    if (line.Length == 0) { y -= 8f; continue; }
                    var parts = line.Split('|'); bool full = parts.Length < 2 || parts[1].Length == 0;
                    if (full) { var t = TAt(_deed, parts[0], _th.Body, 16, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, y - 23), new Vector2(262, 46)); y -= 46f; continue; }
                    TAt(_deed, parts[0], _th.Body, 17, _th.Ink, TextAnchor.MiddleLeft, new Vector2(0.5f, 1f), new Vector2(-38, y - 12), new Vector2(190, 24));
                    TAt(_deed, parts[1], _th.Body, 17, _th.Ink, TextAnchor.MiddleRight, new Vector2(0.5f, 1f), new Vector2(84, y - 12), new Vector2(100, 24));
                    y -= 24f;
                }
                var own = TAt(_deed, owner < 0 ? "For sale" : "Owned by " + (owner == ll.Me ? "you" : ll.Name(owner)), _th.Head, 16, owner < 0 ? new Color(0.1f, 0.45f, 0.2f) : MiniTable.Col(owner) * 0.8f, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(270, 28));
                own.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, owner < 0 ? 0f : 0.35f);
            }
            if (at >= 0) { float k = Mathf.Clamp01((Time.unscaledTime - _deedPop) * 6f); _deed.localScale = Vector3.one * (0.9f + 0.1f * (1f - (1f - k) * (1f - k))); _deed.localRotation = Quaternion.Euler(0, 0, (1f - k) * 4f); }
        }
        RectTransform _card; Text _cardTx; float _cardShown = -10f;
        void BuildCard()
        {
            var c = Box(_mini.transform, "Fortune", new Color(0.97f, 0.56f, 0.16f), 2.6f);
            _card = Place(c, new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(520, 270));
            c.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(5, -8);
            var inner = Box(_card, "Inner", new Color(1f, 0.93f, 0.80f), 2.2f); var irt = inner.rectTransform; Stretch(irt, 12);
            TAt(_card, "?", _th.Head, 150, new Color(0.80f, 0.11f, 0.12f), TextAnchor.MiddleCenter, new Vector2(0f, 0.5f), new Vector2(92, 0), new Vector2(140, 220)).rectTransform.localRotation = Quaternion.Euler(0, 0, 12);
            TAt(_card, "Fortune", _th.Head, 34, new Color(0.08f, 0.08f, 0.08f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(60, -38), new Vector2(320, 50));
            _cardTx = TAt(_card, "", _th.Body, 26, new Color(0.08f, 0.08f, 0.08f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(60, -24), new Vector2(330, 150));
            _card.gameObject.SetActive(false);
        }
        void TickCard(LandlordsTable ll)
        {
            float age = Time.time - ll.CardT, life = 1.4f + 1.6f / Mathf.Max(0.6f, ll.Speed);
            bool on = age < life && ll.LastCard.Length > 0;
            if (_card.gameObject.activeSelf != on) _card.gameObject.SetActive(on);
            if (!on) return;
            _cardTx.text = ll.LastCard;
            float k = Mathf.Clamp01(age * 5f), o = Mathf.Clamp01((life - age) * 5f);
            _card.localScale = Vector3.one * (0.6f + 0.4f * k) * (0.85f + 0.15f * o);
            _card.localRotation = Quaternion.Euler(0, (1f - k) * 90f, (1f - k) * -8f);
        }

        // ---------- Chess: the score sheet, two clocks ----------
        Text _chSheet, _chClockW, _chClockB;
        void BuildSheet()
        {
            var p = Box(_mini.transform, "Sheet", _th.Panel, 1.2f); var rt = Place(p, new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(250, 430), true);
            p.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -5);
            TAt(rt, "Score sheet", _th.Head, 22, _th.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(230, 30));
            var line = Box(rt, "Rule", new Color(_th.Accent.r, _th.Accent.g, _th.Accent.b, 0.5f), 0f); Place(line, new Vector2(0.5f, 1f), new Vector2(0, -44), new Vector2(214, 2));
            _chSheet = TAt(rt, "", _th.Hand, 22, _th.Ink, TextAnchor.UpperLeft, new Vector2(0.5f, 1f), new Vector2(0, -224), new Vector2(214, 352));
            _chSheet.lineSpacing = 0.92f;
            var cw = Box(rt, "ClockW", new Color(0.96f, 0.94f, 0.88f), 1.2f); cw.gameObject.SetActive(false); Place(cw, new Vector2(0f, 0f), new Vector2(66, 40), new Vector2(104, 46));
            var cb = Box(rt, "ClockB", new Color(0.13f, 0.11f, 0.10f), 1.2f); cb.gameObject.SetActive(false); Place(cb, new Vector2(1f, 0f), new Vector2(-66, 40), new Vector2(104, 46));
            _chClockW = TAt(cw.transform, "", _th.Head, 24, new Color(0.1f, 0.1f, 0.1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100, 40));
            _chClockB = TAt(cb.transform, "", _th.Head, 24, new Color(0.95f, 0.93f, 0.88f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100, 40));
        }
        static string Mmss(float t) { t = Mathf.Max(0f, t); return $"{(int)t / 60}:{(int)t % 60:00}"; }
        void TickSheet(ChessTable ch)
        {
            _mCap.text = $"Chess · move {ch.Ply / 2 + 1}";
            if (_chSheet == null) return;
            var m = ch.Moves; int rows = (m.Count + 1) / 2, from = Mathf.Max(0, rows - 14);
            var sb = new System.Text.StringBuilder();
            for (int r = from; r < rows; r++) sb.Append($"{r + 1}.".PadRight(4)).Append(m[2 * r].PadRight(8)).Append(2 * r + 1 < m.Count ? m[2 * r + 1] : "").Append('\n');
            _chSheet.text = sb.ToString();
            _chClockW.text = Mmss(ch.Clock[0]); _chClockB.text = Mmss(ch.Clock[1]);
            int t = ch.Current; _chClockW.fontSize = t == 0 ? 26 : 22; _chClockB.fontSize = t == 1 ? 26 : 22;
            _chClockW.color = ch.Clock[0] < 30f ? new Color(0.8f, 0.1f, 0.1f) : new Color(0.1f, 0.1f, 0.1f);
        }

        // ---------- Poker: the pot, the street and your best hand ----------
        Text _pkPot, _pkStage, _pkHand;
        void BuildPot()
        {
            var p = Box(_mini.transform, "Pot", _th.Panel, 1.6f); var rt = Place(p, new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(260, 176), true);
            p.gameObject.AddComponent<Outline>().effectColor = new Color(_th.Accent.r, _th.Accent.g, _th.Accent.b, 0.8f);
            _pkStage = TAt(rt, "", _th.Body, 18, _th.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(240, 26));
            _pkPot = TAt(rt, "", _th.Head, 40, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -68), new Vector2(240, 50));
            _pkHand = TAt(rt, "", _th.Body, 20, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(240, 48));
        }
        void TickPot(PokerTable pk)
        {
            _mCap.text = $"Hold'em · hand {Mathf.Max(1, pk.HandNo)}/{PokerTable.MaxHands}";
            if (_pkPot == null) return;
            _pkStage.text = $"{PokerTable.StageName[Mathf.Clamp(pk.Stage, 0, 4)]} · blinds {pk.SB}/{pk.BB}";
            _pkPot.text = $"Pot {pk.Pot:N0}";
            string h = pk.MyHandName(); int tc = pk.Stack != null && pk.Current == pk.Me ? pk.ToCall(pk.Me) : 0;
            _pkHand.text = (h != "" ? "You have " + h.ToLowerInvariant() : "") + (tc > 0 ? (h != "" ? "\n" : "") + $"{tc} to call" : "");
        }

        // ---------- Blackjack: the dealer's total and yours, and the felt print ----------
        Text _bjDealer, _bjMine;
        void BuildShoeCard()
        {
            var p = Box(_mini.transform, "Totals", _th.Panel, 1.6f); var rt = Place(p, new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(260, 176), true);
            p.gameObject.AddComponent<Outline>().effectColor = new Color(_th.Accent.r, _th.Accent.g, _th.Accent.b, 0.8f);
            TAt(rt, "Blackjack pays 3 to 2", _th.Head, 18, _th.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(240, 26));
            TAt(rt, "Dealer stands on all 17s", _th.Body, 15, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -44), new Vector2(240, 22));
            _bjDealer = TAt(rt, "", _th.Head, 24, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0, 76), new Vector2(240, 34));
            _bjMine = TAt(rt, "", _th.Head, 24, _th.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0, 34), new Vector2(240, 34));
        }
        void TickShoeCard(BlackjackTable bj)
        {
            _mCap.text = $"Blackjack · {Mathf.Max(1, bj.Round)}/{BlackjackTable.Rounds}";
            if (_bjDealer == null || bj.Hands == null) return;
            _bjDealer.text = bj.Dealer.Count == 0 ? "Dealer" : $"Dealer {bj.DealerShows}";
            var mine = bj.Hands[bj.Me].Where(h => h.Cards.Count > 0).Select(h => BlackjackTable.Natural(h) ? "blackjack" : BlackjackTable.Value(h).ToString()).ToList();
            _bjMine.text = mine.Count == 0 ? $"Bank {bj.Bank[bj.Me]:N0}" : "You " + string.Join(" / ", mine);
        }

        // ---------- Hearts: the score pad ----------
        Text[,] _hrCells; Text[] _hrTot;
        void BuildHeartsPad()
        {
            var p = Box(_mini.transform, "Pad", _th.Panel, 1.2f); var rt = Place(p, new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(300, 330), true);
            p.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -5);
            TAt(rt, "Hearts \u2665 score", _th.Head, 22, _th.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(280, 30));
            _hrCells = new Text[8, 4]; _hrTot = new Text[4];
            var mt = MiniTable.I;
            for (int s = 0; s < 4; s++) {
                float x = -105 + s * 70;
                TAt(rt, mt != null ? mt.Name(s) : "", _th.Body, 15, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(x, -52), new Vector2(68, 22));
                for (int r = 0; r < 8; r++) _hrCells[r, s] = TAt(rt, "", _th.Hand, 21, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(x, -78 - r * 26), new Vector2(68, 26));
                _hrTot[s] = TAt(rt, "", _th.Head, 22, _th.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(x, 22), new Vector2(68, 30));
            }
            var line = Box(rt, "Rule", new Color(_th.Ink.r, _th.Ink.g, _th.Ink.b, 0.4f), 0f); Place(line, new Vector2(0.5f, 0f), new Vector2(0, 42), new Vector2(276, 2));
            for (int k = 1; k < 4; k++) { var v = Box(rt, "Col", new Color(_th.Ink.r, _th.Ink.g, _th.Ink.b, 0.18f), 0f); Place(v, new Vector2(0.5f, 0.5f), new Vector2(-140 + k * 70, -10), new Vector2(1.5f, 260)); }
        }
        void TickHeartsPad(HeartsTable ht)
        {
            _mCap.text = ht.Passing ? $"Hand {ht.HandNo} · pass {HeartsTable.PassName[ht.PassDir]}" : $"Hand {Mathf.Max(1, ht.HandNo)} · trick {Mathf.Min(13, ht.Tricks + 1)}";
            if (_hrCells == null || ht.Total == null) return;
            int hands = ht.HandScores.Count / 4, from = Mathf.Max(0, hands - 8);
            for (int r = 0; r < 8; r++) for (int s = 0; s < 4; s++) {
                int h = from + r; int[] run = new int[4];
                if (h < hands) { int sum = 0; for (int k = 0; k <= h; k++) sum += ht.HandScores[k * 4 + s]; _hrCells[r, s].text = sum.ToString(); }
                else _hrCells[r, s].text = "";
            }
            for (int s = 0; s < 4; s++) _hrTot[s].text = ht.Taken[s] > 0 ? $"+{ht.Taken[s]}" : ht.Total[s].ToString();
        }

        // ---------- Race Home: the big die by the current player's colour ----------
        RawImage _rhDie; Image _rhRim; Text _rhWho;
        void BuildRhDie()
        {
            _rhRim = Box(_mini.transform, "DieCard", _th.Panel, 1.6f); var rt = Place(_rhRim, new Vector2(1f, 0f), new Vector2(-24, 92), new Vector2(200, 190), true);
            _rhRim.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -5);
            _rhWho = TAt(rt, "", _th.Head, 22, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(190, 32));
            _rhDie = Pip(rt, 6, Color.white, PipInk, new Vector2(0.5f, 0f), new Vector2(0, 74), 104);
        }
        void TickRhDie(RaceHomeTable rh)
        {
            int cur = rh.Current; if (cur < 0) cur = rh.Winner >= 0 && rh.Winner < rh.N ? rh.Winner : 0;
            var col = MiniTable.Col(cur);
            _rhRim.color = Color.Lerp(col, Color.white, 0.15f);
            _rhWho.text = cur == rh.Me ? "Your roll" : rh.Name(cur); _rhWho.color = col.grayscale > 0.6f ? _th.Ink : Color.white;
            int v = Mathf.Clamp(rh.LastRoll, 1, 6); _rhDie.texture = PipTex(v, Color.white, v == 6 ? new Color(0.8f, 0.1f, 0.1f) : PipInk);
            _rhDie.color = rh.Rolled ? Color.white : new Color(1, 1, 1, 0.55f);
        }

        // ---------- Dominoes: the two open ends and the boneyard ----------
        RawImage[] _doEnds; Text _doBone;
        void BuildEnds()
        {
            var p = Box(_mini.transform, "Ends", _th.Panel, 1.4f); var rt = Place(p, new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(300, 196), true);
            p.gameObject.AddComponent<Outline>().effectColor = new Color(_th.Accent.r, _th.Accent.g, _th.Accent.b, 0.7f);
            TAt(rt, "Open ends", _th.Head, 22, _th.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(280, 30));
            var tile = Box(rt, "Tile", new Color(0.12f, 0.12f, 0.12f), 2f); Place(tile, new Vector2(0.5f, 1f), new Vector2(0, -90), new Vector2(158, 82));
            _doEnds = new[] { Pip(tile.transform, 0, Ivory, PipInk, new Vector2(0.5f, 0.5f), new Vector2(-39, 0), 76), Pip(tile.transform, 0, Ivory, PipInk, new Vector2(0.5f, 0.5f), new Vector2(39, 0), 76) };
            _doBone = TAt(rt, "", _th.Body, 18, _th.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(280, 28));
        }
        void TickEnds(DominoesTable dm)
        {
            bool open = dm.LeftEnd >= 0;
            _doEnds[0].texture = PipTex(open ? dm.LeftEnd : 0, Ivory, PipInk); _doEnds[1].texture = PipTex(open ? dm.RightEnd : 0, Ivory, PipInk);
            _doBone.text = open ? $"{dm.Bone} tiles in the boneyard" : "Empty table: any tile";
        }
    }
}
