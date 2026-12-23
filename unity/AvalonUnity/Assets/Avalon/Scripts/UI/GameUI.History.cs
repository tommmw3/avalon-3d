#nullable disable
using System.Linq;
using Avalon.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// Vote history ledger: names across the top, one line per voted team grouped under its mission.
    /// Green seal = approve, red seal = reject, seal on the team token = on the team, crown medal = leader.
    /// Also the end-of-game line-up of everyone's character cards.
    public partial class GameUI
    {
        GameObject _hist, _histBtn, _histBtnRow; Text _histTitle; bool _histOn, _histHeld; RectTransform _histGrid; Text _histEmpty; int _histKey = -1;
        RectTransform _overCards; int _overKey = -1;
        static readonly Color VoteYes = new Color(0.22f, 0.56f, 0.26f), VoteNo = new Color(0.66f, 0.15f, 0.12f), TeamRing = new Color(1f, 0.80f, 0.30f);

        void BuildHistory() {
            _histBtn = Button(_hud.transform, "Votes (Tab)", () => ShowHistory(!_histOn), 230, false, 54).gameObject;
            var hr = _histBtn.GetComponent<RectTransform>(); hr.anchorMin = hr.anchorMax = hr.pivot = new Vector2(1, 0); hr.anchoredPosition = new Vector2(-24, 90); hr.sizeDelta = new Vector2(230, 54);

            _hist = Panel(transform, "History", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 880), new Color(0.05f, 0.05f, 0.07f, 0.96f));
            var col = Column(_hist.transform, 8, 44);
            _histTitle = Label(col, "Vote history", 54, Gold, TextAnchor.MiddleCenter, 70); _histTitle.fontStyle = FontStyle.Bold;
            Rule(col, 0.55f);
            _histGrid = new GameObject("Ledger", typeof(RectTransform)).GetComponent<RectTransform>(); _histGrid.SetParent(col, false);
            var v = _histGrid.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 2; v.childAlignment = TextAnchor.UpperCenter;
            v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            _histGridLe = _histGrid.gameObject.AddComponent<LayoutElement>(); _histGridLe.preferredHeight = 600; _histGridLe.flexibleHeight = 1;
            _histEmpty = Label(col, "No votes yet", 34, Color.white, TextAnchor.MiddleCenter, 0); _histEmpty.fontStyle = FontStyle.Italic;
            Rule(col, 0.35f);
            var leg = Row(col, 34, 44);
            LegendItem(leg, "Approve", VoteYes, false, false); LegendItem(leg, "Reject", VoteNo, false, false);
            LegendItem(leg, "On the team", VoteYes, true, false); LegendItem(leg, "Leader", VoteYes, false, true);
            var br = Row(col, 20, 62); _histBtnRow = br.gameObject;
            Button(br, "Done (Esc)", () => ShowHistory(false), 260, true, 58);
            _hist.SetActive(false);
        }
        LayoutElement _histGridLe;

        public bool HistoryOpen => _histOn;
        FirstPersonHands HandsRef() { if (_hands == null) _hands = FindAnyObjectByType<FirstPersonHands>(); return _hands; }

        /// During play the history is inked straight onto the map your left hand holds up; on the end screen it is a parchment sheet.
        public void ShowHistory(bool on) {
            _histOn = on; _histKey = -1;
            var hands = HandsRef();
            bool held = hands != null && hands.isActiveAndEnabled && hands.Cam != null && !(_over && _over.activeSelf);
            if (on) { PlaceHistory(held, hands); _hist.SetActive(true); RefreshHistory(); }
            if (hands != null) hands.MapOn = on && _histHeld;
            if (!on && !_histHeld) _hist.SetActive(false);
        }

        void PlaceHistory(bool held, FirstPersonHands hands) {
            var rt = (RectTransform)_hist.transform;
            rt.SetParent(held ? hands.MapCanvas : transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = Vector2.zero; rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity; rt.localPosition = new Vector3(rt.localPosition.x, rt.localPosition.y, 0f);
            rt.sizeDelta = held ? new Vector2(1500, 1000) : new Vector2(1600, 880);
            var img = _hist.GetComponent<Image>(); if (img) img.enabled = !held;   // on the map the paper itself is the page
            foreach (var sh in _hist.GetComponents<Shadow>()) sh.enabled = !held;
            _histTitle.color = InkHead; _histTitle.fontSize = Mathf.RoundToInt((held ? 66 : 54) * 1.12f);
            _histBtnRow.SetActive(!held);
            _histGridLe.preferredHeight = held ? 760 : 560;
            _histHeld = held;
        }

        // a thin inked line across the sheet
        void Rule(Transform parent, float alpha) {
            var go = new GameObject("Rule", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>(); img.color = new Color(InkC.r, InkC.g, InkC.b, alpha); img.raycastTarget = false;
            var le = go.AddComponent<LayoutElement>(); le.preferredHeight = 3; le.flexibleWidth = 1;
        }

        void LegendItem(Transform row, string text, Color c, bool team, bool leader) {
            var r = Row(row, 10, 40); Cell(r, 44, 40, c, team, leader);
            Label(r, text, 26, Color.white, TextAnchor.MiddleLeft, 40).horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// One vote: a wax seal, green for approve, red for reject. A team member's seal sits on the team token;
        /// the leader gets the crown medal beside it.
        GameObject Cell(Transform parent, float w, float h, Color c, bool team, bool leader) {
            var go = new GameObject("Cell", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = w; le.preferredHeight = h;
            float s = Mathf.Min(w, h);
            if (team) {
                var t = new GameObject("Team", typeof(RectTransform), typeof(RawImage)); t.transform.SetParent(go.transform, false);
                ((RectTransform)t.transform).sizeDelta = Vector2.one * s * 0.98f;
                var ri = t.GetComponent<RawImage>(); ri.texture = Resources.Load<Texture2D>("Box/token_team"); ri.raycastTarget = false;
            }
            if (c.a > 0f) {
                var seal = new GameObject("Seal", typeof(RectTransform), typeof(Image)); seal.transform.SetParent(go.transform, false);
                var sr = (RectTransform)seal.transform; float d = s * (team ? 0.46f : 0.56f); sr.sizeDelta = new Vector2(d, d);
                if (team) sr.anchoredPosition = new Vector2(s * 0.27f, -s * 0.27f);
                var img = seal.GetComponent<Image>(); img.sprite = Round; img.type = Image.Type.Simple; img.color = c; img.raycastTarget = false;
                var o = seal.AddComponent<Outline>(); o.effectColor = new Color(0.12f, 0.06f, 0.02f, 0.7f); o.effectDistance = new Vector2(2, -2);
            }
            if (leader) {
                var l = new GameObject("Leader", typeof(RectTransform), typeof(Image)); l.transform.SetParent(go.transform, false);
                var lr = (RectTransform)l.transform; lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f); lr.pivot = new Vector2(0.5f, 0.5f);
                lr.sizeDelta = Vector2.one * s * 0.55f; lr.anchoredPosition = new Vector2(-s * 0.33f, s * 0.3f);
                var li = l.GetComponent<Image>(); li.sprite = Icon("medal_leader"); li.preserveAspect = true; li.raycastTarget = false;
            }
            return go;
        }

        void HistoryTick(GameController gc) {
            if (Input.GetKeyDown(KeyCode.Tab) && !_settings.activeSelf) ShowHistory(!_histOn);
            if (_histHeld && !_histOn && _hist.activeSelf && (_hands == null || _hands.MapAmount < 0.02f)) _hist.SetActive(false);   // map is back down
            if (_hist.activeSelf) RefreshHistory();
        }

        /// The ledger: names across the top; one line per team that was voted on, grouped under its mission
        /// (with the mission's result); each line shows every player's vote and the outcome.
        void RefreshHistory() {
            var g = GameController.I?.Game; if (g == null) return;
            int you = GameController.I.HumanSeats.Count > 0 ? GameController.I.HumanSeats[0] : 0;
            int done = g.Proposals.Count(p => p.Approved != null);
            int key = done * 64 + g.Missions.Count(m => m.Succeeded != null) * 8 + g.PlayerCount + (_histHeld ? 4096 : 0);
            if (key == _histKey) return; _histKey = key;
            for (int i = _histGrid.childCount - 1; i >= 0; i--) Destroy(_histGrid.GetChild(i).gameObject);
            _histEmpty.gameObject.SetActive(done == 0);
            if (done == 0) return;

            // group the voted teams by mission: a team that is approved closes its mission
            var groups = new System.Collections.Generic.List<System.Collections.Generic.List<ProposalRecord>>(); var cur = new System.Collections.Generic.List<ProposalRecord>();
            foreach (var p in g.Proposals) { if (p.Approved == null) continue; cur.Add(p); if (p.Approved == true) { groups.Add(cur); cur = new(); } }
            if (cur.Count > 0) groups.Add(cur);

            int n = g.PlayerCount;
            float W = _histHeld ? 1420 : 1510, avail = _histHeld ? 760 : 560;
            float lw = _histHeld ? 230 : 210, rw = _histHeld ? 250 : 230;
            float cw = Mathf.Clamp((W - lw - rw) / n, 56, 150);
            float units = 1.1f + groups.Count * 0.85f + done;   // header + mission lines + vote lines
            float h = Mathf.Clamp(avail / units - 2, 30, _histHeld ? 104 : 64);
            int fs = _histHeld ? Mathf.RoundToInt(Mathf.Clamp(h * 0.52f, 26, 46)) : Mathf.RoundToInt(Mathf.Clamp(h * 0.5f, 18, 34));

            // names across the top
            var head = Row(_histGrid, 0, h * 1.1f); Gap(head, lw);
            for (int s = 0; s < n; s++) {
                var nm = Label(head, SeatCap(s, you), fs, s == you ? Gold : Color.white, TextAnchor.LowerCenter, h * 1.1f, cw);
                nm.fontStyle = FontStyle.Bold; nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 12; nm.resizeTextMaxSize = nm.fontSize;
                if (nm is LocText lt && s != you && NetSession.IsHumanSeat(s)) { lt.NoTranslate = true; lt.MixedScripts = true; lt.Rebase(); }   // a real player's own name
            }
            Gap(head, rw);

            for (int mi = 0; mi < groups.Count; mi++) {
                var mr = mi < g.Missions.Count ? g.Missions[mi] : null;
                bool? ok = mr?.Succeeded;
                // the mission line: its medal and result in bold ink
                var strip = Row(_histGrid, 12, h * 0.85f, TextAnchor.MiddleLeft);
                var medal = new GameObject("Medal", typeof(RectTransform), typeof(Image)); medal.transform.SetParent(strip, false);
                var mle = medal.AddComponent<LayoutElement>(); mle.preferredWidth = mle.preferredHeight = h * 0.8f;
                var mimg = medal.GetComponent<Image>(); mimg.sprite = Icon(ok == true ? "medal_good" : ok == false ? "medal_evil" : "medal_now"); mimg.preserveAspect = true;
                string txt = ok == true ? string.Format("Mission {0} succeeded", mi + 1)
                           : ok == false ? string.Format(mr.FailCards == 1 ? "Mission {0} failed: {1} fail card" : "Mission {0} failed: {1} fail cards", mi + 1, mr.FailCards)
                           : string.Format("Mission {0}, team {1}", mi + 1, groups[mi].Count);
                var ml = Label(strip, txt, fs + 4, ok == true ? new Color(0.10f, 0.26f, 0.55f) : ok == false ? new Color(0.58f, 0.10f, 0.07f) : Color.white, TextAnchor.MiddleLeft, h * 0.85f);
                ml.fontStyle = FontStyle.Bold; ml.horizontalOverflow = HorizontalWrapMode.Overflow;
                var mlLe = ml.GetComponent<LayoutElement>(); mlLe.flexibleWidth = 1;

                for (int k = 0; k < groups[mi].Count; k++) {
                    var p = groups[mi][k];
                    var row = Row(_histGrid, 0, h);
                    // left: which try this was, and who led it
                    _raw = true; Label(row, $"{k + 1}.", fs - 2, InkC, TextAnchor.MiddleCenter, h, 44); _raw = false;
                    var lead = Label(row, SeatCap(p.Leader, you), fs - 2, Color.white, TextAnchor.MiddleLeft, h, lw - 44);
                    lead.resizeTextForBestFit = true; lead.resizeTextMinSize = 12; lead.resizeTextMaxSize = lead.fontSize;
                    if (lead is LocText llt && p.Leader != you && NetSession.IsHumanSeat(p.Leader)) { llt.NoTranslate = true; llt.MixedScripts = true; llt.Rebase(); }
                    int yes = 0, no = 0;
                    for (int s = 0; s < n; s++) {
                        Color c = new Color(0, 0, 0, 0);
                        if (p.Votes.TryGetValue(s, out var vote)) { c = vote == Vote.Approve ? VoteYes : VoteNo; if (vote == Vote.Approve) yes++; else no++; }
                        Cell(row, cw, h, c, p.Team.Contains(s), p.Leader == s);
                    }
                    // right: the outcome
                    var res = Row(row, 8, h, TextAnchor.MiddleLeft); var rle = res.GetComponent<LayoutElement>(); rle.preferredWidth = rle.minWidth = rw;
                    Gap(res, 14);
                    var a = Label(res, p.Approved == true ? "Approved" : "Rejected", fs, p.Approved == true ? VoteYes * 0.8f + new Color(0, 0, 0, 0.2f) : VoteNo, TextAnchor.MiddleLeft, h);
                    a.fontStyle = FontStyle.Bold; a.horizontalOverflow = HorizontalWrapMode.Overflow;
                    _raw = true; Label(res, $"{yes}-{no}", fs - 4, InkC, TextAnchor.MiddleLeft, h).horizontalOverflow = HorizontalWrapMode.Overflow; _raw = false;
                }
            }
        }

        static void Gap(Transform row, float w) {
            var go = new GameObject("Gap", typeof(RectTransform)); go.transform.SetParent(row, false);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = w;
        }

        /// End screen: every player's character card in a row, name under it, coloured by team.
        void RefreshOverCards(Avalon.Core.Game g, int you) {
            int key = g.PlayerCount * 1000 + g.Roles.Sum(r => (int)r) * 7 + (int)g.Winner;
            if (key == _overKey && _overCards.childCount > 0) return; _overKey = key;
            for (int i = _overCards.childCount - 1; i >= 0; i--) Destroy(_overCards.GetChild(i).gameObject);
            int n = g.PlayerCount; float w = Mathf.Min(132, (1440 - 14 * (n - 1)) / (float)n), ch = w * 1.4f;
            for (int s = 0; s < n; s++) {
                var role = g.Roles[s]; bool evil = RoleInfo.AlignmentOf(role) == Alignment.Evil;
                var c = new GameObject("Seat" + s, typeof(RectTransform)).GetComponent<RectTransform>(); c.SetParent(_overCards, false);
                var v = c.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 4; v.childAlignment = TextAnchor.UpperCenter;
                v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;
                var card = new GameObject("Card", typeof(RectTransform), typeof(RawImage)); card.transform.SetParent(c, false);
                var cl = card.AddComponent<LayoutElement>(); cl.preferredWidth = w; cl.preferredHeight = ch;
                CardFactory.ShowInUi(card.GetComponent<RawImage>(), CardFactory.RoleArt(role, s));
                var o = card.AddComponent<Outline>(); o.effectColor = evil ? Evil : Good; o.effectDistance = new Vector2(4, -4);
                _raw = true;
                var nm = Label(c, SeatCap(s, you), 22, evil ? new Color(0.62f, 0.12f, 0.10f) : new Color(0.12f, 0.24f, 0.55f), TextAnchor.MiddleCenter, 30, w);
                nm.fontStyle = FontStyle.Bold; nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 12; nm.resizeTextMaxSize = 25;
                if (s != you && nm is LocText lt) { lt.NoTranslate = NetSession.IsHumanSeat(s); lt.MixedScripts = true; lt.Rebase(); }   // bot names translate, real names stay as typed
                _raw = false;
            }
        }
    }
}
