using System.Collections.Generic;
using System.Linq;
using Avalon.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// The screen for Harbor Isle: a status ribbon, the player list, your resource cards, the build costs,
    /// a few big buttons, the discard / steal / trade / card popups, tags over the other players and the result.
    public partial class GameUI
    {
        GameObject _isle, _iPop, _iOver;
        RectTransform _iBtns, _iPlates, _iBar, _iList;
        Text _iStatus, _iHint, _iLast, _iOverTitle, _iOverText, _iDevs;
        readonly Text[] _iResN = new Text[5];
        readonly List<(Text name, Text info, Image dot)> _iRows = new();
        readonly List<(Image hl, Text pts, RectTransform fill, Text ini)> _iRowX = new();
        readonly List<(Image bg, Text name, RawImage[] chips, int[] cost)> _iCost = new();
        readonly RectTransform[] _iSlot = new RectTransform[5]; readonly RawImage[,] _iStack = new RawImage[5, 3];
        readonly Text[] _iPlus = new Text[5]; readonly float[] _iPlusT = { -9f, -9f, -9f, -9f, -9f }; readonly float[] _iHov = new float[5];
        static readonly string[] IUse = { "roads and settlements", "roads and settlements", "settlements and cards", "settlements, cities and cards", "cities and cards" };
        RectTransform _iRoll; Image _iRollBg; Text _iRollN, _iRollSub, _iTip;
        string _iBtnKey, _iPopKey, _iMode = "", _iNote = "";
        int _iGive = -1, _iGet = -1, _iPick = -1;
        readonly int[] _iDisc = new int[5];
        readonly Dictionary<int, (RectTransform rt, Text name, Text count, Image bg, RectTransform bub, Text bubTx)> _iTags = new();
        IsleTable _iBound;
        readonly RawImage[] _iArt = new RawImage[5];
        readonly int[] _iPrevN = new int[5];
        readonly float[] _iBumpT = new float[5];
        RectTransform _iDevRow, _iDevShow, _iDevCardRt; RawImage _iDevImg, _iDevGlow, _iVig; Text _iDevTip, _iDevCap; string _iDevKey, _iPopMode = ""; float _iPopT; CanvasGroup _iPopCg;
        readonly List<RectTransform> _iDevCards = new(); readonly List<(int kind, bool fresh)> _iDevList = new();
        readonly int[] _iPtsSeen = { -1, -1, -1, -1, -1, -1, -1, -1 }; readonly float[] _iPtsT = { -9f, -9f, -9f, -9f, -9f, -9f, -9f, -9f }; readonly Text[] _iPtsFx = new Text[8];
        RectTransform _iBanner; Text _iBannerTx; Image _iBannerL, _iBannerR; float _iBannerT = -9f; int _iTurnSeen = -1;
        float _iLastT;

        static readonly Color PanelC = new(0.05f, 0.05f, 0.07f, 0.86f);
        static readonly Color IInk = new(0.22f, 0.13f, 0.05f), ISub = new(0.38f, 0.28f, 0.17f), IGold = new(0.55f, 0.30f, 0.04f);   /* panels are parchment: dark ink on them */

        void IsleBuild() {
            _isle = new GameObject("Isle", typeof(RectTransform)); var r = _isle.GetComponent<RectTransform>(); r.SetParent(transform, false); Stretch(r);
            r.SetSiblingIndex(_hud.transform.GetSiblingIndex() + 1);
            _iPlates = new GameObject("IsleTags", typeof(RectTransform)).GetComponent<RectTransform>(); _iPlates.SetParent(r, false); Stretch(_iPlates);

            var rb = new GameObject("IsleRibbon", typeof(RectTransform), typeof(Image)); var rbt = rb.GetComponent<RectTransform>(); rbt.SetParent(r, false);
            rbt.anchorMin = rbt.anchorMax = rbt.pivot = new Vector2(0.5f, 1f); rbt.anchoredPosition = new Vector2(0, -10); rbt.sizeDelta = new Vector2(900, 92);
            var ri = rb.GetComponent<Image>(); ri.color = Color.white; ri.sprite = Ribbon; ri.type = Image.Type.Sliced; ri.raycastTarget = false; Depth(rb, 0.5f);
            var st = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>(); st.SetParent(rbt, false); Stretch(st); st.offsetMin = new Vector2(120, 18); st.offsetMax = new Vector2(-120, -10);
            _iStatus = Label(st, "", 30, InkC, TextAnchor.MiddleCenter, -1); Stretch(_iStatus.rectTransform); _iStatus.resizeTextForBestFit = true; _iStatus.resizeTextMinSize = 18; _iStatus.resizeTextMaxSize = 32;
            _iHint = Label(r, "", 21, Cream, TextAnchor.MiddleCenter, -1); var ht = _iHint.rectTransform;
            ht.anchorMin = ht.anchorMax = ht.pivot = new Vector2(0.5f, 1f); ht.anchoredPosition = new Vector2(0, -104); ht.sizeDelta = new Vector2(1000, 34); _iHint.raycastTarget = false;
            var hs = _iHint.gameObject.AddComponent<Outline>(); hs.effectColor = new Color(0, 0, 0, 0.8f); hs.effectDistance = new Vector2(1.4f, -1.4f);

            // players, top left
            var lp = Panel(r, "IslePlayers", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(170, -20), new Vector2(310, 10), PanelC);
            _iList = lp.GetComponent<RectTransform>(); _iList.pivot = new Vector2(0.5f, 1f); _iList.anchoredPosition = new Vector2(175, -18);
            var lv = _iList.gameObject.AddComponent<VerticalLayoutGroup>(); lv.padding = new RectOffset(14, 14, 10, 10); lv.spacing = 6; lv.childControlHeight = lv.childControlWidth = true; lv.childForceExpandHeight = false;
            _iList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // log, bottom left above the costs
            _iLast = Label(r, "", 19, new Color(1f, 0.95f, 0.85f), TextAnchor.LowerLeft, -1); var lt = _iLast.rectTransform;
            lt.anchorMin = lt.anchorMax = lt.pivot = new Vector2(0f, 0f); lt.anchoredPosition = new Vector2(28, 300); lt.sizeDelta = new Vector2(520, 110); _iLast.raycastTarget = false;
            _iLast.verticalOverflow = VerticalWrapMode.Overflow; ((LocText)_iLast).Rebase();
            var ls = _iLast.gameObject.AddComponent<Outline>(); ls.effectColor = new Color(0, 0, 0, 0.85f); ls.effectDistance = new Vector2(1.3f, -1.3f);

            var cp = Panel(r, "IsleCosts", Vector2.zero, Vector2.zero, new Vector2(170, 100), new Vector2(300, 206), PanelC);
            var cc = Column(cp.transform, 4, 12);
            Label(cc, "Building costs", 20, IGold, TextAnchor.MiddleLeft, 26).fontStyle = FontStyle.Bold;
            string[] cn = { "Road", "Settlement", "City", "Card" };
            int[][] cost = { new[] { 1, 1, 0, 0, 0 }, new[] { 1, 1, 1, 1, 0 }, new[] { 0, 0, 0, 2, 3 }, new[] { 0, 0, 1, 1, 1 } };
            for (int q = 0; q < 4; q++) {
                var row = new GameObject(cn[q], typeof(RectTransform), typeof(Image), typeof(LayoutElement)); row.transform.SetParent(cc, false);
                row.GetComponent<LayoutElement>().preferredHeight = 34; var bg = row.GetComponent<Image>(); Rounded(bg, 2.5f); bg.color = new Color(0.86f, 0.64f, 0.24f, 0f); bg.raycastTarget = false;
                _raw = true; var tl = Label(row.transform, cn[q], 18, IInk, TextAnchor.MiddleLeft, -1); var trt = tl.rectTransform; Stretch(trt); trt.offsetMin = new Vector2(8, 0); tl.fontStyle = FontStyle.Bold; tl.raycastTarget = false; _raw = false;
                var chips = new List<RawImage>(); float cx = 112f;
                for (int rr = 0; rr < 5; rr++) for (int m = 0; m < cost[q][rr]; m++) {
                    var ch = new GameObject("Chip", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); var crt = ch.rectTransform; crt.SetParent(row.transform, false);
                    crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0f, 0.5f); crt.anchoredPosition = new Vector2(cx, 0f); crt.sizeDelta = new Vector2(22, 30); cx += 25f;
                    ch.raycastTarget = false; ch.color = Color.white; var csh = ch.gameObject.AddComponent<Shadow>(); csh.effectColor = new Color(0, 0, 0, 0.4f); csh.effectDistance = new Vector2(1, -2); chips.Add(ch);
                }
                _iCost.Add((bg, tl, chips.ToArray(), cost[q]));
            }

            // your resource cards, bottom centre
            _iBar = new GameObject("IsleHand", typeof(RectTransform)).GetComponent<RectTransform>(); _iBar.SetParent(r, false);
            _iBar.anchorMin = _iBar.anchorMax = _iBar.pivot = new Vector2(0.5f, 0f); _iBar.anchoredPosition = new Vector2(-20, 34); _iBar.sizeDelta = new Vector2(680, 190);
            for (int i = 0; i < 5; i++) {
                var slot = new GameObject("Slot" + i, typeof(RectTransform)).GetComponent<RectTransform>(); slot.SetParent(_iBar, false);
                slot.anchorMin = slot.anchorMax = slot.pivot = new Vector2(0.5f, 0f); slot.sizeDelta = new Vector2(114, 160); _iSlot[i] = slot;
                for (int k = 2; k >= 0; k--) {
                    var stk = new GameObject("Stack" + k, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); var srt = stk.rectTransform; srt.SetParent(slot, false); Stretch(srt);
                    srt.anchoredPosition = new Vector2(4f * (k + 1), 4f * (k + 1)); stk.color = new Color(0.80f - 0.06f * k, 0.76f - 0.06f * k, 0.70f - 0.06f * k); stk.raycastTarget = false; stk.enabled = false; _iStack[i, k] = stk;
                }
                var card = new GameObject(IsleTable.ResName[i], typeof(RectTransform), typeof(RawImage)); card.transform.SetParent(slot, false); Stretch((RectTransform)card.transform);
                var art = card.GetComponent<RawImage>(); art.color = Color.white; art.raycastTarget = false; _iArt[i] = art;
                var sh = card.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.55f); sh.effectDistance = new Vector2(3, -6);
                _raw = true;
                var nm = Label(card.transform, char.ToUpper(IsleTable.ResName[i][0]) + IsleTable.ResName[i].Substring(1), 24, Color.white, TextAnchor.MiddleCenter, -1); var nrt = nm.rectTransform;
                nrt.anchorMin = new Vector2(0.06f, 0.05f); nrt.anchorMax = new Vector2(0.94f, 0.20f); nrt.offsetMin = nrt.offsetMax = Vector2.zero; nm.fontStyle = FontStyle.Bold; nm.raycastTarget = false;
                var badge = new GameObject("Count", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); badge.SetParent(card.transform, false);
                badge.anchorMin = badge.anchorMax = new Vector2(0f, 1f); badge.anchoredPosition = new Vector2(8, -8); badge.sizeDelta = new Vector2(44, 44);
                var bi = badge.GetComponent<Image>(); bi.sprite = Circle(); bi.color = new Color(0.22f, 0.13f, 0.05f, 0.97f); bi.raycastTarget = false; Depth(badge.gameObject, 0.5f);
                var bo = badge.gameObject.AddComponent<Outline>(); bo.effectColor = new Color(0.90f, 0.70f, 0.30f); bo.effectDistance = new Vector2(2f, -2f);
                _iResN[i] = Label(badge, "0", 26, new Color(1f, 0.93f, 0.74f), TextAnchor.MiddleCenter, -1); Stretch(_iResN[i].rectTransform); _iResN[i].fontStyle = FontStyle.Bold; _iResN[i].raycastTarget = false;
                var plus = Label(slot, "", 32, Color.white, TextAnchor.MiddleCenter, -1); var prt = plus.rectTransform; prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f); prt.sizeDelta = new Vector2(120, 44);
                plus.fontStyle = FontStyle.Bold; plus.raycastTarget = false; plus.enabled = false; _iPlus[i] = plus;
                _raw = false;
                var o = nm.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.6f); o.effectDistance = new Vector2(1.2f, -1.2f);
                var po = plus.gameObject.AddComponent<Outline>(); po.effectColor = new Color(0, 0, 0, 0.8f); po.effectDistance = new Vector2(1.6f, -1.6f);
            }
            _raw = true; _iTip = Label(_iBar, "", 19, new Color(1f, 0.95f, 0.85f), TextAnchor.MiddleCenter, -1); _raw = false;
            var tip = _iTip.rectTransform; tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 0f); tip.sizeDelta = new Vector2(420, 30); _iTip.raycastTarget = false;
            var tio = _iTip.gameObject.AddComponent<Outline>(); tio.effectColor = new Color(0, 0, 0, 0.85f); tio.effectDistance = new Vector2(1.4f, -1.4f);

            // the dice result, popping up over the dice when they land
            _iRoll = new GameObject("RollPop", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); _iRoll.SetParent(r, false); _iRoll.sizeDelta = new Vector2(100, 100);
            _iRollBg = _iRoll.GetComponent<Image>(); _iRollBg.sprite = Circle(); _iRollBg.raycastTarget = false; Depth(_iRoll.gameObject, 0.55f);
            var ro = _iRoll.gameObject.AddComponent<Outline>(); ro.effectColor = new Color(0.55f, 0.36f, 0.10f); ro.effectDistance = new Vector2(3f, -3f);
            _raw = true;
            _iRollN = Label(_iRoll, "", 50, new Color(0.30f, 0.16f, 0.04f), TextAnchor.MiddleCenter, -1); Stretch(_iRollN.rectTransform); _iRollN.rectTransform.offsetMin = new Vector2(0, 16); _iRollN.fontStyle = FontStyle.Bold; _iRollN.raycastTarget = false;
            _iRollSub = Label(_iRoll, "", 17, new Color(0.40f, 0.26f, 0.10f), TextAnchor.LowerCenter, -1); Stretch(_iRollSub.rectTransform); _iRollSub.rectTransform.offsetMin = new Vector2(0, 14); _iRollSub.raycastTarget = false;
            _raw = false;
            _iRoll.gameObject.SetActive(false);
            // turn ribbon: slides across the top when a new turn starts
            _iBanner = new GameObject("TurnBanner", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); _iBanner.SetParent(r, false);
            _iBanner.anchorMin = _iBanner.anchorMax = new Vector2(0.5f, 0.74f); _iBanner.sizeDelta = new Vector2(560, 92);
            { var bg = _iBanner.GetComponent<Image>(); bg.color = new Color(0.95f, 0.88f, 0.70f, 0.98f); Rounded(bg, 2.4f); bg.raycastTarget = false; Depth(_iBanner.gameObject, 0.55f);
              var trim = new GameObject("Trim", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); trim.rectTransform.SetParent(_iBanner, false); Stretch(trim.rectTransform, 7);
              trim.color = new Color(0.62f, 0.42f, 0.16f, 0.55f); Rounded(trim, 3f); trim.raycastTarget = false; trim.fillCenter = false;
              var inner = new GameObject("Inner", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); inner.rectTransform.SetParent(_iBanner, false); Stretch(inner.rectTransform, 10);
              inner.color = new Color(0.97f, 0.92f, 0.78f, 1f); Rounded(inner, 3f); inner.raycastTarget = false;
              for (int k = 0; k < 2; k++) {
                  var end = new GameObject(k == 0 ? "L" : "R", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); var ert = end.rectTransform; ert.SetParent(_iBanner, false);
                  ert.anchorMin = ert.anchorMax = new Vector2(k, 0.5f); ert.sizeDelta = new Vector2(46, 72); ert.anchoredPosition = new Vector2(k == 0 ? 6 : -6, 0);
                  Rounded(end, 2f); end.raycastTarget = false; Depth(end.gameObject, 0.4f); if (k == 0) _iBannerL = end; else _iBannerR = end;
              }
              _raw = true;
              _iBannerTx = Label(_iBanner, "", 40, IInk, TextAnchor.MiddleCenter, -1); Stretch(_iBannerTx.rectTransform); _iBannerTx.fontStyle = FontStyle.Bold; _iBannerTx.raycastTarget = false;
              _raw = false; }
            _iBanner.gameObject.SetActive(false);
            _iDevs = Label(r, "", 19, Cream, TextAnchor.MiddleCenter, -1); var dt = _iDevs.rectTransform;
            dt.anchorMin = dt.anchorMax = dt.pivot = new Vector2(0.5f, 0f); dt.anchoredPosition = new Vector2(-20, 156); dt.sizeDelta = new Vector2(700, 30); _iDevs.raycastTarget = false;
            var dso = _iDevs.gameObject.AddComponent<Outline>(); dso.effectColor = new Color(0, 0, 0, 0.85f); dso.effectDistance = new Vector2(1.3f, -1.3f);
            _iDevs.gameObject.SetActive(false);
            // development cards in hand: small fanned cards right of the resource hand, hover for what they do
            _iDevRow = new GameObject("DevRow", typeof(RectTransform)).GetComponent<RectTransform>(); _iDevRow.SetParent(r, false);
            _iDevRow.anchorMin = _iDevRow.anchorMax = new Vector2(0.5f, 0f); _iDevRow.pivot = Vector2.zero; _iDevRow.anchoredPosition = new Vector2(330, 40); _iDevRow.sizeDelta = new Vector2(300, 110);
            _raw = true; _iDevTip = Label(_iDevRow, "", 17, Cream, TextAnchor.LowerLeft, -1); _raw = false;
            { var tt = _iDevTip.rectTransform; tt.anchorMin = tt.anchorMax = tt.pivot = Vector2.zero; tt.anchoredPosition = new Vector2(0, 120); tt.sizeDelta = new Vector2(300, 64); _iDevTip.raycastTarget = false;
              var to = _iDevTip.gameObject.AddComponent<Outline>(); to.effectColor = new Color(0, 0, 0, 0.85f); to.effectDistance = new Vector2(1.3f, -1.3f); }
            // big card reveal when you buy a card (flips over) or anyone plays one
            _iDevShow = new GameObject("DevShow", typeof(RectTransform)).GetComponent<RectTransform>(); _iDevShow.SetParent(r, false);
            _iDevShow.anchorMin = _iDevShow.anchorMax = new Vector2(0.5f, 0.56f); _iDevShow.sizeDelta = new Vector2(260, 364);
            _iDevGlow = new GameObject("Glow", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); _iDevGlow.rectTransform.SetParent(_iDevShow, false);
            _iDevGlow.rectTransform.sizeDelta = new Vector2(560, 560); _iDevGlow.texture = IsleTable.SoftTex(); _iDevGlow.raycastTarget = false;
            _iDevImg = new GameObject("Card", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); _iDevCardRt = _iDevImg.rectTransform; _iDevCardRt.SetParent(_iDevShow, false);
            _iDevCardRt.sizeDelta = new Vector2(260, 364); _iDevImg.raycastTarget = false;
            { var sh = _iDevImg.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.55f); sh.effectDistance = new Vector2(5f, -10f); }
            _raw = true; _iDevCap = Label(_iDevShow, "", 30, Cream, TextAnchor.UpperCenter, -1); _raw = false;
            { var ct = _iDevCap.rectTransform; ct.anchorMin = ct.anchorMax = new Vector2(0.5f, 0.5f); ct.pivot = new Vector2(0.5f, 1f); ct.sizeDelta = new Vector2(640, 100); _iDevCap.fontStyle = FontStyle.Bold; _iDevCap.raycastTarget = false;
              var co = _iDevCap.gameObject.AddComponent<Outline>(); co.effectColor = new Color(0, 0, 0, 0.9f); co.effectDistance = new Vector2(1.6f, -1.6f); }
            _iDevShow.gameObject.SetActive(false);
            // red edge pulse when a 7 lands
            _iVig = new GameObject("SevenPulse", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); _iVig.rectTransform.SetParent(r, false); Stretch(_iVig.rectTransform);
            _iVig.texture = VigTex(); _iVig.raycastTarget = false; _iVig.transform.SetAsFirstSibling(); _iVig.gameObject.SetActive(false);

            _iBtns = new GameObject("IsleButtons", typeof(RectTransform)).GetComponent<RectTransform>(); _iBtns.SetParent(r, false);
            _iBtns.anchorMin = _iBtns.anchorMax = _iBtns.pivot = new Vector2(1f, 0f); _iBtns.anchoredPosition = new Vector2(-30, 96); _iBtns.sizeDelta = new Vector2(280, 300);
            _iSpeed = Button(r, IsleSpeedTx[0], () => IsleSpeedSet((_iSpd + 1) % 3), 150, false, 46);
            { var sr = _iSpeed.GetComponent<RectTransform>(); sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(1f, 0f); sr.anchoredPosition = new Vector2(-290, 26); sr.sizeDelta = new Vector2(150, 46); }
            _iSpd = Mathf.Clamp(PlayerPrefs.GetInt("avalon.isleSpeed", 0), 0, 2); _iSpeed.GetComponentInChildren<Text>().text = IsleSpeedTx[_iSpd];
            var v = _iBtns.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 12; v.childAlignment = TextAnchor.LowerRight; v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = v.childForceExpandWidth = false;

            _iPop = Panel(r, "IsleChoice", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(760, 320), new Color(0.05f, 0.05f, 0.07f, 0.93f));
            _iPop.SetActive(false); _iPopCg = _iPop.AddComponent<CanvasGroup>();

            _iOver = Panel(r, "IsleOver", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(900, 420), new Color(0.05f, 0.05f, 0.07f, 0.92f));
            var oc = Column(_iOver.transform, 16, 40);
            _iOverTitle = Label(oc, "", 60, IGold, TextAnchor.MiddleCenter, 84);
            _iOverText = Label(oc, "", 26, InkC, TextAnchor.MiddleCenter, 80);
            var orow = Row(oc, 22, 70);
            Button(orow, "Play again", () => { var c = IsleTable.I; if (c != null && Bootstrap.I != null) Bootstrap.I.BeginIsle(c.G.N, c.Beginner); }, 300, true, 66);
            Button(orow, "Main menu", () => { IsleMenuTab(true); _menu.SetActive(true); }, 300, false, 66);
            _iOver.SetActive(false);
        }

        // ---------------- menu: Avalon or Harbor Isle
        bool _isleTab, _isleBeginner = true;
        Text _menuTitle, _menuSub, _rulesTx;
        GameObject _rulesRow, _trailerBtn;
        Button _tabA, _tabC, _tabW, _ruleA, _ruleB, _iSpeed;
        static readonly float[] IsleSpeeds = { 1f, 2f, 3.5f }; static readonly string[] IsleSpeedTx = { "Bots 1x", "Bots 2x", "Bots 3x" };
        int _iSpd; IsleTable _iSpdFor;
        void IsleSpeedSet(int k) {
            _iSpd = k; PlayerPrefs.SetInt("avalon.isleSpeed", k);
            if (IsleTable.I != null) IsleTable.I.Speed = IsleSpeeds[k];
            if (_iSpeed) _iSpeed.GetComponentInChildren<Text>().text = IsleSpeedTx[k];
        }
        readonly List<GameObject> _onlineBits = new();

        void IsleMenuTab(bool isle) {
            _isleTab = isle; _wordTab = false; _miniTab = null;
            if (_menuTitle == null) return;
            if (_wRulesRow) _wRulesRow.SetActive(false);
            if (_tabW) { Skin(_tabW.GetComponent<Image>(), RedBtn, 2.4f); TabInk(_tabW, false); }
            _menuTitle.text = isle ? "Harbor Isle" : "Avalon";
            _menuSub.text = isle ? "Settle the island, trade the harvest. First to 10 points wins." : "Good completes missions. Evil sabotages them.";
            _rulesRow.SetActive(isle); _rulesTx.gameObject.SetActive(isle);
            if (_trailerBtn) _trailerBtn.SetActive(!isle);
            foreach (var g in _onlineBits) if (g) g.SetActive(!isle);
            Skin(_tabA.GetComponent<Image>(), isle ? RedBtn : GoldBtn, 2.4f); Skin(_tabC.GetComponent<Image>(), isle ? GoldBtn : RedBtn, 2.4f);
            TabInk(_tabA, !isle); TabInk(_tabC, isle);
            IsleRules(_isleBeginner);
            SetPlayers(MenuPlayers);
        }
        void IsleRules(bool beginner) {
            _isleBeginner = beginner;
            if (_ruleA == null) return;
            Skin(_ruleA.GetComponent<Image>(), beginner ? GoldBtn : RedBtn, 2.4f); Skin(_ruleB.GetComponent<Image>(), beginner ? RedBtn : GoldBtn, 2.4f);
            TabInk(_ruleA, beginner); TabInk(_ruleB, !beginner);
            _rulesTx.text = beginner
                ? "A fixed starter island with fair numbers. Good for a first game: 3 or 4 players."
                : "Tiles and numbers are shuffled into a new island every game: 3 or 4 players.";
        }
        static void TabInk(Button b, bool on) { var t = b.GetComponentInChildren<Text>(); t.color = on ? new Color(.22f, .12f, .03f) : Cream; t.fontStyle = on ? FontStyle.Bold : FontStyle.Normal; }

        // ---------------- every frame while a Harbor Isle game exists
        void IsleTick() {
            var it = IsleTable.I;
            if (_isle == null) IsleBuild();
            if (it != null && it != _iSpdFor) { _iSpdFor = it; it.Speed = Mathf.Max(it.Speed, IsleSpeeds[_iSpd]); }
            if (_menuName) { var nm = NetSession.I != null ? NetSession.I.MyName : PlayerPrefs.GetString("avalon.name", ""); var mt = string.IsNullOrEmpty(nm) ? "" : "Playing as " + nm; if (_menuName.text != mt) _menuName.text = mt; }
            if (it != _iBound) {
                if (it != null) it.Log += s => { _logLines.Add(s); if (_logLines.Count > 4) _logLines.RemoveAt(0); _iLastT = Time.time; };
                _iBound = it; _logLines.Clear(); _iBtnKey = _iPopKey = null; _iMode = ""; IsleClearTags();
                foreach (Transform t in _iList) Destroy(t.gameObject); _iRows.Clear(); _iRowX.Clear(); System.Array.Fill(_iPtsSeen, -1); _iDevKey = null;
            }
            bool playing = it != null && it.G != null && !_menu.activeSelf && !PauseOpen && !(_settings && _settings.activeSelf);
            _isle.SetActive(playing);
            if (!playing) return;
            var g = it.G; int me = it.Me;
            bool over = g.Wait == IsleWait.Over, mine = it.MyTurn;
            if (!mine && _iMode != "" ) { _iMode = ""; _iNote = ""; }

            string who = g.WaitingOn >= 0 ? it.Who(g.WaitingOn) : "";
            string status, hint = "";
            switch (g.Wait) {
                case IsleWait.SetupSettlement: status = mine ? "Place a settlement on a glowing corner" : $"{who} is placing a settlement"; if (mine) hint = "Corners touching good numbers (6 and 8 are best) give the most."; break;
                case IsleWait.SetupRoad: status = mine ? "Now place a road next to it" : $"{who} is placing a road"; break;
                case IsleWait.Roll: status = mine ? "Your turn: roll the dice" : $"{who}'s turn"; break;
                case IsleWait.Discard: status = g.WaitingOn == me ? $"Seven! Give up {g.HandCount(me) / 2} cards" : $"{who} is giving up cards"; break;
                case IsleWait.MoveRobber: status = mine ? "Move the robber to another tile" : $"{who} is moving the robber"; if (mine) hint = "The tile under the robber produces nothing."; break;
                case IsleWait.Steal: status = mine ? "Take a card from a player there" : $"{who} is choosing who to rob"; break;
                case IsleWait.FreeRoads: status = mine ? $"Place {g.FreeRoadsLeft} free road{(g.FreeRoadsLeft == 1 ? "" : "s")}" : $"{who} is building roads"; break;
                case IsleWait.Main: status = mine ? $"You rolled {g.D1 + g.D2}: build, trade or end your turn" : $"{who} rolled {g.D1 + g.D2}";
                    if (mine) hint = it.SpotCount > 0 ? "Click a glowing spot on the board to build there." : "";   /* the banner already says build, trade or end */ break;
                default: status = g.Winner == me ? "You win!" : $"{it.Who(g.Winner)} wins"; break;
            }
            if (_iStatus.text != status) _iStatus.text = status;
            if (_iHint.text != hint) _iHint.text = hint;
            string last = string.Join("\n", _logLines);
            if (_iLast.text != last) _iLast.text = last;
            _iLast.color = new Color(1f, 0.95f, 0.85f, Mathf.Clamp01(1.4f - (Time.time - _iLastT) / 8f) * 0.85f + 0.15f);

            int hov = -1;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_iBar, Input.mousePosition, _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera, out var mp))
                for (int i = 0; i < 5; i++) if (Mathf.Abs(mp.x - _iSlot[i].anchoredPosition.x) < 60f && mp.y > -6f && mp.y < 196f) { hov = i; break; }
            float dtu = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            for (int i = 0; i < 5; i++) {
                int c = g.Hands[me][i]; string n = c.ToString(); if (_iResN[i].text != n) _iResN[i].text = n;
                if (_iArt[i].texture == null && IsleTable.ResCard != null && IsleTable.ResCard[i] != null) { _iArt[i].texture = IsleTable.ResCard[i]; for (int k2 = 0; k2 < 3; k2++) _iStack[i, k2].texture = IsleTable.ResCard[i]; }
                if (c != _iPrevN[i]) {
                    int d = c - _iPrevN[i];
                    if (d > 0) _iBumpT[i] = Time.time + 1.1f / Mathf.Max(0.5f, it.Speed);
                    _iPlus[i].text = d > 0 ? "+" + d : d.ToString(); _iPlus[i].color = d > 0 ? new Color(0.62f, 1f, 0.48f) : new Color(1f, 0.48f, 0.38f); _iPlusT[i] = d > 0 ? _iBumpT[i] : Time.time;
                }
                _iPrevN[i] = c;
                float bt = Time.time - _iBumpT[i], k = bt >= 0f && bt < 0.4f ? Mathf.Sin(bt / 0.4f * Mathf.PI) : 0f;
                _iHov[i] = Mathf.MoveTowards(_iHov[i], hov == i ? 1f : 0f, dtu * 7f);
                float hv = _iHov[i] * _iHov[i] * (3f - 2f * _iHov[i]), off = i - 2f;
                var sl = _iSlot[i];
                sl.anchoredPosition = new Vector2(off * 128f, -off * off * 5f + (c == 0 ? -12f : 0f) + hv * 30f);
                sl.localRotation = Quaternion.Euler(0f, 0f, -off * 3.2f * (1f - hv)); sl.localScale = Vector3.one * (1f + 0.10f * hv);
                var cr = (RectTransform)_iArt[i].transform; cr.localScale = Vector3.one * (1f + 0.20f * k); cr.localRotation = Quaternion.Euler(0, 0, 5f * k * (i % 2 == 0 ? 1 : -1));
                _iArt[i].color = c == 0 ? new Color(0.58f, 0.56f, 0.53f, 1f) : Color.white;
                for (int k2 = 0; k2 < 3; k2++) { bool st = c > k2 + 1; if (_iStack[i, k2].enabled != st) _iStack[i, k2].enabled = st; }
                float pt = Time.time - _iPlusT[i]; bool pon = pt >= 0f && pt < 1.2f; if (_iPlus[i].enabled != pon) _iPlus[i].enabled = pon;
                if (pon) { float x = pt / 1.2f; _iPlus[i].rectTransform.anchoredPosition = new Vector2(0f, 20f + 48f * (1f - (1f - x) * (1f - x))); var pc = _iPlus[i].color; pc.a = Mathf.Clamp01((1f - x) * 2.2f); _iPlus[i].color = pc; }
            }
            if (hov >= 0) _iSlot[hov].SetAsLastSibling();
            string tipS = hov >= 0 ? char.ToUpper(IsleTable.ResName[hov][0]) + IsleTable.ResName[hov].Substring(1) + ": " + IUse[hov] : "";
            if (_iTip.text != tipS) _iTip.text = tipS;
            if (hov >= 0) { _iTip.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(_iSlot[hov].anchoredPosition.x, -160f, 160f), 214f); _iTip.transform.SetAsLastSibling(); }
            foreach (var (bg, tl, chips, cost) in _iCost) {
                bool ok = true; for (int q = 0; q < 5; q++) if (g.Hands[me][q] < cost[q]) ok = false;
                bg.color = new Color(0.86f, 0.64f, 0.24f, ok ? 0.40f : 0f); tl.color = ok ? IInk : ISub;
                int ci = 0;
                for (int q = 0; q < 5; q++) for (int m = 0; m < cost[q]; m++, ci++) {
                    var ch = chips[ci]; if (ch.texture == null && IsleTable.ResCard != null) ch.texture = IsleTable.ResCard[q];
                    ch.color = g.Hands[me][q] > m ? Color.white : new Color(0.50f, 0.47f, 0.43f, 0.6f);
                }
            }
            float ra = Time.time - it.RollLandT; bool rshow = ra >= 0f && ra < 2.3f && g.Wait != IsleWait.Over;
            if (_iRoll.gameObject.activeSelf != rshow) _iRoll.gameObject.SetActive(rshow);
            if (rshow) {
                string rn = it.LastSum.ToString(); if (_iRollN.text != rn || ra < 0.1f) { _iRollN.text = rn; _iRollSub.text = $"{it.RollA} + {it.RollB}"; }
                bool seven = it.LastSum == 7;
                _iRollBg.color = seven ? new Color(0.78f, 0.20f, 0.13f) : new Color(0.98f, 0.91f, 0.72f);
                _iRollN.color = seven ? Color.white : new Color(0.30f, 0.16f, 0.04f); _iRollSub.color = seven ? new Color(1f, 0.86f, 0.80f) : new Color(0.40f, 0.26f, 0.10f);
                var rcam = Camera.main; Vector3 vp = rcam ? rcam.WorldToViewportPoint(it.DicePos) : new Vector3(0.75f, 0.3f, 1f);
                if (vp.z <= 0f) vp = new Vector3(0.75f, 0.3f, 1f);
                _iRoll.anchorMin = _iRoll.anchorMax = new Vector2(Mathf.Clamp(vp.x, 0.08f, 0.92f), Mathf.Clamp(vp.y + 0.14f, 0.16f, 0.80f));
                float xr = Mathf.Clamp01(ra / 0.35f) - 1f, sc = ra < 0.35f ? 1f + 2.7f * xr * xr * xr + 1.7f * xr * xr : ra > 2.0f ? 1f - (ra - 2.0f) / 0.3f : 1f;
                _iRoll.localScale = Vector3.one * Mathf.Max(0.01f, sc);
            }
            bool setup = g.Wait == IsleWait.SetupSettlement || g.Wait == IsleWait.SetupRoad;
            if (g.Turn != _iTurnSeen) {
                if (_iTurnSeen >= 0 && !setup && !over) {
                    _iBannerT = Time.time; _iBannerTx.text = g.Current == me ? "Your turn" : $"{it.Who(g.Current)}'s turn";
                    _iBannerL.color = _iBannerR.color = IsleTable.PColor[g.Current]; Sfx.Ui("fan", 0.45f);
                }
                _iTurnSeen = g.Turn;
            }
            { float bt = Time.time - _iBannerT; bool on = bt < 2.0f; _iBanner.gameObject.SetActive(on);
              if (on) { float x = bt < 0.38f ? -1300f * Mathf.Pow(1f - bt / 0.38f, 3f) : bt > 1.6f ? 1300f * Mathf.Pow((bt - 1.6f) / 0.4f, 2f) : 0f;
                        float sq = bt < 0.5f ? 1f + 0.08f * Mathf.Sin(Mathf.Clamp01((bt - 0.3f) / 0.2f) * Mathf.PI) : 1f;
                        _iBanner.anchoredPosition = new Vector2(x, 0); _iBanner.localScale = new Vector3(sq, 1f / sq, 1f); } }
            var devs = g.Devs[me].Concat(g.NewDevs[me]).GroupBy(d => d).Select(x => x.Count() > 1 ? $"{IsleTable.DevName[(int)x.Key]} ×{x.Count()}" : IsleTable.DevName[(int)x.Key]).ToList();
            string ds = devs.Count == 0 ? "" : "Your cards: " + string.Join(", ", devs);
            if (_iDevs.text != ds) _iDevs.text = ds;

            IslePlayers(it, g, me);
            IsleButtons(it, g, me, mine, over);
            IslePopup(it, g, me, mine);
            IsleTags(it, g, me);
            IsleDevRow(g, me); IsleDevShow(it); IsleFx(it);
            _iOver.SetActive(over);
            if (over) {
                string t = g.Winner == me ? "You win!" : $"{it.Who(g.Winner)} wins";
                if (_iOverTitle.text != t) {
                    _iOverTitle.text = t;
                    _iOverText.text = string.Join("   ", Enumerable.Range(0, g.N).OrderByDescending(s => g.Points(s, true)).Select(s => $"{it.Who(s)} {g.Points(s, true)}")) + "\npoints";
                }
            }
            if (!over && _iMode == "" && !_iPop.activeSelf) {
                if (Input.GetKeyDown(KeyCode.R)) it.HRoll();
                if (Input.GetKeyDown(KeyCode.E)) it.HEnd();
                if (Input.GetKeyDown(KeyCode.T) && mine && g.Wait == IsleWait.Main) { _iMode = "trade"; _iGive = _iGet = -1; _iNote = ""; }
            }
        }

        void IslePlayers(IsleTable it, Isle g, int me) {
            while (_iRows.Count < g.N) {
                int s = _iRows.Count;
                var row = new GameObject("P" + s, typeof(RectTransform), typeof(LayoutElement)); row.transform.SetParent(_iList, false);
                row.GetComponent<LayoutElement>().preferredHeight = 58;
                var hl = new GameObject("Turn", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); var hrt = hl.rectTransform; hrt.SetParent(row.transform, false); Stretch(hrt);
                hrt.offsetMin = new Vector2(-8, -3); hrt.offsetMax = new Vector2(8, 3); Rounded(hl, 2f); hl.color = new Color(0.92f, 0.68f, 0.22f, 0f); hl.raycastTarget = false;
                var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); var drt = dot.rectTransform; drt.SetParent(row.transform, false);
                drt.anchorMin = drt.anchorMax = new Vector2(0f, 0.5f); drt.anchoredPosition = new Vector2(18, 2); drt.sizeDelta = new Vector2(34, 34);
                dot.sprite = Circle(); dot.color = IsleTable.PColor[s]; dot.raycastTarget = false; Depth(dot.gameObject, 0.35f);
                _raw = true;
                string who = it.Who(s);
                var ini = Label(drt, who.Length > 0 ? who.Substring(0, 1).ToUpper() : "?", 19, Color.white, TextAnchor.MiddleCenter, -1); Stretch(ini.rectTransform); ini.fontStyle = FontStyle.Bold; ini.raycastTarget = false;
                var nm = Label(row.transform, who, 21, IInk, TextAnchor.UpperLeft, -1); var nt = nm.rectTransform; nt.anchorMin = new Vector2(0, 0.45f); nt.anchorMax = Vector2.one; nt.offsetMin = new Vector2(44, 0); nt.offsetMax = new Vector2(-72, -2); nm.fontStyle = FontStyle.Bold; nm.raycastTarget = false;
                var inf = Label(row.transform, "", 16, new Color(0.32f, 0.23f, 0.14f), TextAnchor.LowerLeft, -1); var ift = inf.rectTransform; ift.anchorMin = Vector2.zero; ift.anchorMax = new Vector2(1, 0.5f); ift.offsetMin = new Vector2(44, 7); ift.offsetMax = new Vector2(-2, 0); inf.raycastTarget = false;
                var pts = Label(row.transform, "", 30, new Color(0.55f, 0.30f, 0.03f), TextAnchor.MiddleRight, -1); var ptr = pts.rectTransform; ptr.anchorMin = new Vector2(1f, 0.40f); ptr.anchorMax = Vector2.one; ptr.offsetMin = new Vector2(-76, 0); ptr.offsetMax = new Vector2(-2, 0); pts.fontStyle = FontStyle.Bold; pts.raycastTarget = false;
                _raw = false;
                var io = ini.gameObject.AddComponent<Outline>(); io.effectColor = new Color(0, 0, 0, 0.45f); io.effectDistance = new Vector2(1f, -1f);
                var bar = new GameObject("Bar", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); var brt = bar.rectTransform; brt.SetParent(row.transform, false);
                brt.anchorMin = Vector2.zero; brt.anchorMax = new Vector2(1f, 0f); brt.offsetMin = new Vector2(44, 0); brt.offsetMax = new Vector2(-4, 5); bar.color = new Color(0.25f, 0.16f, 0.08f, 0.16f); bar.raycastTarget = false;
                var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); var frt = fill.rectTransform; frt.SetParent(brt, false);
                frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(0f, 1f); frt.offsetMin = frt.offsetMax = Vector2.zero; fill.color = IsleTable.PColor[s]; fill.raycastTarget = false;
                _iRows.Add((nm, inf, dot)); _iRowX.Add((hl, pts, frt, ini));
            }
            for (int s = 0; s < g.N; s++) {
                var (nm, inf, _) = _iRows[s];
                int pts = g.Points(s, s == me || g.Wait == IsleWait.Over);
                var (hl, ptx, fill, _) = _iRowX[s];
                string n = it.Who(s); if (nm.text != n) nm.text = n;
                string ps = $"{pts}<size=16>/10</size>"; if (ptx.text != ps) ptx.text = ps;
                bool turn = g.WaitingOn == s;
                nm.color = turn ? new Color(0.62f, 0.16f, 0.06f) : IInk;
                hl.color = new Color(0.92f, 0.68f, 0.22f, turn ? 0.30f + 0.10f * Mathf.Sin(Time.time * 4f) : 0f);
                float fx = Mathf.Lerp(fill.anchorMax.x, Mathf.Clamp01(pts / 10f), 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime)); fill.anchorMax = new Vector2(fx, 1f);
                if (s < 8) {
                    if (_iPtsSeen[s] >= 0 && pts > _iPtsSeen[s]) {
                        _iPtsT[s] = Time.unscaledTime; var pf = _iPtsFx[s];
                        if (!pf) {
                            _raw = true; pf = Label(ptx.rectTransform.parent, "", 24, new Color(0.13f, 0.52f, 0.10f), TextAnchor.MiddleRight, -1); _raw = false;
                            var pr = pf.rectTransform; pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(1f, 0.5f); pr.sizeDelta = new Vector2(80, 30); pf.fontStyle = FontStyle.Bold; pf.raycastTarget = false;
                            var po = pf.gameObject.AddComponent<Outline>(); po.effectColor = new Color(1f, 0.97f, 0.85f, 0.9f); _iPtsFx[s] = pf;
                        }
                        pf.text = "+" + (pts - _iPtsSeen[s]);
                    }
                    _iPtsSeen[s] = pts;
                    float pk = Time.unscaledTime - _iPtsT[s];
                    float pp = pk < 0.7f ? Mathf.Sin(pk / 0.7f * Mathf.PI) * (1f - pk / 0.7f) : 0f; ptx.rectTransform.localScale = Vector3.one * (1f + 0.9f * pp);
                    if (pk < 1f) hl.color = new Color(1f, 0.85f, 0.30f, 0.65f * (1f - pk));
                    var pfx = _iPtsFx[s];
                    if (pfx) { bool pon = pk < 1.3f; if (pfx.gameObject.activeSelf != pon) pfx.gameObject.SetActive(pon);
                        if (pon) { float u = pk / 1.3f; pfx.rectTransform.anchoredPosition = new Vector2(-64f, 8f + 26f * (1f - (1f - u) * (1f - u))); var pc = pfx.color; pc.a = 1f - u * u; pfx.color = pc; } }
                }
                var bits = new List<string> { $"Cards {g.HandCount(s)}", $"road {g.LongestRoad(s)}", $"rangers {g.Knights[s]}" };
                if (g.LongestHolder == s) bits.Add("<color=#8a5200>longest road</color>");
                if (g.ArmyHolder == s) bits.Add("<color=#8a5200>most rangers</color>");
                string info = string.Join(" · ", bits);
                if (inf.text != info) inf.text = info;
            }
        }

        class Halo : MonoBehaviour {
            Outline _o;
            void Start() { _o = gameObject.AddComponent<Outline>(); }
            void Update() { if (!_o) return; float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f); _o.effectColor = new Color(1f, 0.80f, 0.28f, 0.25f + 0.5f * k); float d = 2f + 3f * k; _o.effectDistance = new Vector2(d, -d); }
        }
        static Texture2D _vigTex;
        static Texture2D VigTex() {
            if (_vigTex) return _vigTex;
            const int N = 128; _vigTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, a = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) / 1.414f - 0.38f) / 0.62f);
                a = a * a * (3f - 2f * a); px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            _vigTex.SetPixels32(px); _vigTex.Apply(); return _vigTex;
        }
        void IsleFx(IsleTable it) {
            float k = Time.time - it.SevenT, a = 0f;
            if (k >= 0f && k < 1.6f) a = Mathf.Clamp01(k / 0.12f) * Mathf.Pow(1f - k / 1.6f, 1.5f) * (0.8f + 0.2f * Mathf.Sin(k * 18f));
            bool von = a > 0.004f; if (_iVig.gameObject.activeSelf != von) _iVig.gameObject.SetActive(von);
            if (von) _iVig.color = new Color(0.80f, 0.06f, 0.03f, 0.9f * a);
            if (_iPop.activeSelf && _iPopCg) {
                float u = Mathf.Clamp01((Time.unscaledTime - _iPopT) / 0.24f), e = 1f - (1f - u) * (1f - u) * (1f - u);
                _iPopCg.alpha = e; float sc = 0.86f + 0.14f * e + 0.05f * Mathf.Sin(u * Mathf.PI); _iPop.transform.localScale = new Vector3(sc, sc, 1f);
            }
        }
        void IsleDevRow(Isle g, int me) {
            _iDevList.Clear();
            foreach (var d in g.Devs[me]) _iDevList.Add(((int)d, false));
            foreach (var d in g.NewDevs[me]) _iDevList.Add(((int)d, true));
            _iDevList.Sort((p, q) => p.kind != q.kind ? p.kind.CompareTo(q.kind) : p.fresh.CompareTo(q.fresh));
            string key = string.Join(",", _iDevList.Select(p => p.kind + (p.fresh ? "n" : ""))) + (IsleTable.DevCard != null ? "a" : "");
            if (key != _iDevKey) {
                _iDevKey = key;
                foreach (var c in _iDevCards) if (c) Destroy(c.gameObject);
                _iDevCards.Clear();
                foreach (var p in _iDevList) {
                    var ri = new GameObject("Dev", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); var rt = ri.rectTransform; rt.SetParent(_iDevRow, false);
                    rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0f); rt.sizeDelta = new Vector2(66, 92); rt.anchoredPosition = new Vector2(33, -120);
                    ri.texture = IsleTable.DevCard != null ? IsleTable.DevCard[p.kind] : IsleTable.CardBack; ri.color = p.fresh ? new Color(0.70f, 0.70f, 0.72f, 1f) : Color.white; ri.raycastTarget = false;
                    var sh = ri.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.5f); sh.effectDistance = new Vector2(2f, -4f);
                    _iDevCards.Add(rt);
                }
            }
            int n = _iDevCards.Count, hov = -1; float step = n > 1 ? Mathf.Min(46f, 230f / (n - 1)) : 0f;
            if (n > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(_iDevRow, Input.mousePosition, _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera, out var mp))
                for (int i = n - 1; i >= 0; i--) { float x0 = i * step; if (mp.x >= x0 && mp.x <= x0 + 66f && mp.y >= -4f && mp.y <= 112f) { hov = i; break; } }
            float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            for (int i = 0; i < n; i++) {
                var rt = _iDevCards[i]; float off = i - (n - 1) * 0.5f;
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(i * step + 33f, (hov == i ? 22f : 0f) - Mathf.Abs(off) * 2f), k);
                rt.localRotation = Quaternion.Slerp(rt.localRotation, Quaternion.Euler(0f, 0f, hov == i ? 0f : -off * 4f), k);
                float sc = Mathf.Lerp(rt.localScale.x, hov == i ? 1.18f : 1f, k); rt.localScale = new Vector3(sc, sc, 1f);
            }
            if (hov >= 0) _iDevCards[hov].SetAsLastSibling();
            string tip = hov >= 0 ? $"<b>{IsleTable.DevName[_iDevList[hov].kind]}</b>{(_iDevList[hov].fresh ? " (usable next turn)" : "")}\n{IsleTable.DevText[_iDevList[hov].kind]}" : n > 0 ? "Your development cards" : "";
            if (_iDevTip.text != tip) _iDevTip.text = tip;
        }
        void IsleDevShow(IsleTable it) {
            float k = Time.time - it.DevShowT; bool buy = it.DevShowBuy; float total = buy ? 2.7f : 2.3f;
            bool on = k >= 0f && k < total && IsleTable.DevCard != null && it.DevShowKind >= 0 && it.DevShowKind < IsleTable.DevCard.Length;
            if (_iDevShow.gameObject.activeSelf != on) _iDevShow.gameObject.SetActive(on);
            if (!on) return;
            int kind = it.DevShowKind; Texture tex = IsleTable.DevCard[kind];
            float x = 0f, y, s, sx = 1f, a = 1f;
            { float u = Mathf.Clamp01(k / 0.32f), e = 1f - (1f - u) * (1f - u) * (1f - u); y = -560f * (1f - e); s = 0.5f + 0.5f * e; }
            if (buy) { float u = Mathf.Clamp01((k - 0.40f) / 0.42f); sx = Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(u * Mathf.PI))); if (u < 0.5f) tex = IsleTable.CardBack; s *= 1f + 0.12f * Mathf.Sin(u * Mathf.PI); }
            else s *= 1f + 0.10f * Mathf.Sin(Mathf.Clamp01((k - 0.2f) / 0.35f) * Mathf.PI);
            float outT = total - 0.45f;
            if (k > outT) { float u = (k - outT) / 0.45f, e = u * u; if (buy) { x = 360f * e; y = -430f * e; s *= 1f - 0.72f * e; } else { a = 1f - u; s *= 1f + 0.08f * u; } }
            _iDevShow.anchoredPosition = new Vector2(x, y);
            _iDevCardRt.localScale = new Vector3(s * sx, s, 1f); _iDevImg.texture = tex; _iDevImg.color = new Color(1f, 1f, 1f, a);
            float ca = a * Mathf.Clamp01((k - (buy ? 0.85f : 0.35f)) / 0.25f) * (k > outT ? 1f - Mathf.Clamp01((k - outT) / 0.2f) : 1f);
            string cap = (buy ? $"You bought {IsleTable.DevName[kind]}" : $"{it.Who(it.DevShowSeat)} played {IsleTable.DevName[kind]}") + $"\n<size=20>{IsleTable.DevText[kind]}</size>";
            if (_iDevCap.text != cap) _iDevCap.text = cap;
            _iDevCap.color = new Color(Cream.r, Cream.g, Cream.b, ca); _iDevCap.rectTransform.anchoredPosition = new Vector2(0f, -196f * s);
            float ga = a * Mathf.Clamp01(k / 0.3f) * (buy ? Mathf.Clamp01((k - 0.6f) / 0.3f) : 1f);
            _iDevGlow.color = new Color(1f, 0.82f, 0.38f, 0.6f * ga); _iDevGlow.rectTransform.localScale = Vector3.one * s * (1f + 0.06f * Mathf.Sin(k * 5f));
        }

        bool CanPlay(IsleTable it, Isle g, Dev d) =>
            it.MyTurn && !g.DevPlayedThisTurn && g.Devs[it.Me].Contains(d) && (g.Wait == IsleWait.Main || (d == Dev.Knight && g.Wait == IsleWait.Roll));

        void IsleButtons(IsleTable it, Isle g, int me, bool mine, bool over) {
            bool roll = !over && mine && g.Wait == IsleWait.Roll, main = !over && mine && g.Wait == IsleWait.Main;
            bool knight = CanPlay(it, g, Dev.Knight);
            bool anyCard = main && new[] { Dev.Knight, Dev.Roads, Dev.Plenty, Dev.Monopoly }.Any(d => CanPlay(it, g, d));
            bool buy = main && g.CanAfford(me, 3) && g.DevDeck.Count > 0;
            string key = $"{roll}{main}{knight}{anyCard}{buy}{_iMode}";
            if (key == _iBtnKey) return;
            _iBtnKey = key;
            foreach (Transform t in _iBtns) Destroy(t.gameObject);
            if (_iMode != "") return;
            if (roll && knight) Button(_iBtns, "Play a ranger", () => it.HKnight(), 270, false, 56);
            if (roll) Button(_iBtns, "Roll dice (R)", () => it.HRoll(), 270, true, 64).gameObject.AddComponent<Halo>();
            if (main) {
                if (anyCard) Button(_iBtns, "Play a card", () => { _iMode = "play"; }, 270, false, 56);
                if (buy) Button(_iBtns, "Buy a card", () => it.HBuy(), 270, false, 56);
                Button(_iBtns, "Trade (T)", () => { _iMode = "trade"; _iGive = _iGet = -1; _iNote = ""; }, 270, false, 56);
                Button(_iBtns, "End turn (E)", () => it.HEnd(), 270, true, 64);
            }
        }

        Button ResButton(Transform row, int r, string label, System.Action act, bool on, bool picked, float w = 118, float h = 84) {
            var b = Button(row, label, act, w, false, h);
            var img = b.GetComponent<Image>(); img.sprite = Round; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.5f;
            img.color = picked ? Color.Lerp(IsleTable.ResColor[r], Color.white, 0.35f) : IsleTable.ResColor[r] * (on ? 1f : 0.45f);
            var t = b.GetComponentInChildren<Text>(); t.color = Color.white; t.fontStyle = FontStyle.Bold;
            if (picked) { var o = b.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1f, 0.85f, 0.3f); o.effectDistance = new Vector2(4, -4); }
            b.interactable = on;
            return b;
        }

        void IslePopup(IsleTable it, Isle g, int me, bool mine) {
            string mode = _iMode;
            bool discard = g.Wait == IsleWait.Discard && g.WaitingOn == me && !IsleTable.AutoHuman;
            if (discard) mode = "discard";
            else if (mine && g.Wait == IsleWait.Steal && !IsleTable.AutoHuman) mode = "steal";
            else if (!mine) mode = "";
            string key = mode == "" ? "" : mode + string.Join(",", g.Hands[me]) + _iGive + _iGet + _iPick + string.Join(",", _iDisc) + _iNote + g.DevPlayedThisTurn;
            if (key == _iPopKey) return;
            _iPopKey = key;
            if (mode != _iPopMode) { _iPopMode = mode; _iPopT = Time.unscaledTime; }
            foreach (Transform t in _iPop.transform) Destroy(t.gameObject);
            _iPop.SetActive(mode != "");
            if (mode == "") { System.Array.Clear(_iDisc, 0, 5); return; }
            var col = Column(_iPop.transform, 14, 26);
            var rt = _iPop.GetComponent<RectTransform>();
            if (mode == "discard") {
                int need = g.HandCount(me) / 2, have = _iDisc.Sum();
                rt.sizeDelta = new Vector2(780, 360);
                Label(col, $"Seven! Give up {need} cards", 34, IGold, TextAnchor.MiddleCenter, 50);
                Label(col, $"Chosen {have} of {need}. Click a card to add it, again to take it back.", 20, IInk, TextAnchor.MiddleCenter, 30);
                var row = Row(col, 12, 100);
                for (int r = 0; r < 5; r++) {
                    int rr = r; int left = g.Hands[me][r] - _iDisc[r];
                    ResButton(row, r, $"{IsleTable.ResName[r]}\n{_iDisc[r]} / {g.Hands[me][r]}", () => {
                        if (_iDisc[rr] < g.Hands[me][rr] && _iDisc.Sum() < need) _iDisc[rr]++; else if (_iDisc[rr] > 0) _iDisc[rr]--;
                    }, g.Hands[me][r] > 0, _iDisc[r] > 0, 128, 96);
                }
                var br = Row(col, 16, 64);
                Button(br, "Clear", () => System.Array.Clear(_iDisc, 0, 5), 200, false, 58);
                var ok = Button(br, "Give up", () => { if (it.HDiscard(_iDisc.ToArray())) System.Array.Clear(_iDisc, 0, 5); }, 240, true, 58);
                ok.interactable = have == need;
            } else if (mode == "steal") {
                rt.sizeDelta = new Vector2(720, 260);
                Label(col, "Take a card from", 34, IGold, TextAnchor.MiddleCenter, 54);
                var row = Row(col, 18, 76);
                foreach (int s in g.RobberTargets(me)) { int ss = s; var b = Button(row, $"{it.Who(s)} ({g.HandCount(s)})", () => it.HSteal(ss), 220, true, 70); b.GetComponent<Image>().color = Color.Lerp(Color.white, IsleTable.PColor[s], 0.35f); }
            } else if (mode == "trade") {
                rt.sizeDelta = new Vector2(820, 460);
                Label(col, "Trade", 34, IGold, TextAnchor.MiddleCenter, 46);
                Label(col, "You give", 20, IInk, TextAnchor.MiddleLeft, 26);
                var gr = Row(col, 10, 84);
                for (int r = 0; r < 5; r++) { int rr = r; ResButton(gr, r, $"{IsleTable.ResName[r]}\n{g.Hands[me][r]}", () => { _iGive = rr; _iNote = ""; }, g.Hands[me][r] > 0, _iGive == r, 134, 80); }
                Label(col, "You get", 20, IInk, TextAnchor.MiddleLeft, 26);
                var tr = Row(col, 10, 84);
                for (int r = 0; r < 5; r++) { int rr = r; ResButton(tr, r, IsleTable.ResName[r], () => { _iGet = rr; _iNote = ""; }, true, _iGet == r, 134, 80); }
                var br = Row(col, 14, 64);
                bool pair = _iGive >= 0 && _iGet >= 0 && _iGive != _iGet;
                int rate = _iGive >= 0 ? g.Rate(me, (Res)_iGive) : 4;
                var bank = Button(br, $"Bank {rate} for 1", () => { if (it.HBank((Res)_iGive, (Res)_iGet)) _iNote = "Traded with the bank"; else _iNote = "The bank can't do that"; }, 230, true, 58);
                bank.interactable = pair && g.Hands[me][_iGive] >= rate && g.Bank[_iGet] > 0;
                var ask = Button(br, "Ask players 1 for 1", () => { int s = it.HOffer((Res)_iGive, (Res)_iGet); _iNote = s >= 0 ? $"{it.Who(s)} took the deal" : "Nobody wanted that deal"; }, 270, false, 58);
                ask.interactable = pair && g.Hands[me][_iGive] >= 1;
                Button(br, "Close", () => { _iMode = ""; _iNote = ""; }, 160, false, 58);
                if (_iNote != "") Label(col, _iNote, 20, IGold, TextAnchor.MiddleCenter, 26);
            } else if (mode == "play") {
                var playable = new[] { Dev.Knight, Dev.Roads, Dev.Plenty, Dev.Monopoly }.Where(d => CanPlay(it, g, d)).ToList();
                rt.sizeDelta = new Vector2(760, 150 + 76 * Mathf.Max(1, playable.Count));
                Label(col, "Play a card", 34, IGold, TextAnchor.MiddleCenter, 46);
                foreach (var d in playable) {
                    var dd = d;
                    var b = Button(col, $"{IsleTable.DevName[(int)d]}: {IsleTable.DevText[(int)d]}", () => {
                        if (dd == Dev.Knight) { it.HKnight(); _iMode = ""; }
                        else if (dd == Dev.Roads) { it.HRoads(); _iMode = ""; }
                        else { _iMode = dd == Dev.Plenty ? "plenty" : "monopoly"; _iPick = -1; }
                    }, 700, false, 64);
                    b.GetComponentInChildren<Text>().fontSize = 22;
                }
                Button(col, "Close", () => _iMode = "", 200, false, 52);
            } else if (mode == "plenty" || mode == "monopoly") {
                rt.sizeDelta = new Vector2(760, 280);
                Label(col, mode == "plenty" ? (_iPick < 0 ? "Good harvest: pick the first resource" : "Now pick the second") : "Market day: which resource?", 30, IGold, TextAnchor.MiddleCenter, 50);
                var row = Row(col, 10, 90);
                for (int r = 0; r < 5; r++) {
                    int rr = r;
                    ResButton(row, r, IsleTable.ResName[r], () => {
                        if (_iMode == "monopoly") { it.HMonopoly((Res)rr); _iMode = ""; }
                        else if (_iPick < 0) _iPick = rr;
                        else { it.HPlenty((Res)_iPick, (Res)rr); _iMode = ""; _iPick = -1; }
                    }, mode == "monopoly" || g.Bank[r] > (_iPick == r ? 1 : 0), _iPick == r, 132, 84);
                }
                Button(col, "Cancel", () => { _iMode = ""; _iPick = -1; }, 200, false, 50);
            }
        }

        void IsleClearTags() { foreach (var t in _iTags.Values) if (t.rt) Destroy(t.rt.gameObject); _iTags.Clear(); }

        /// a small tag over each other player: name, points and cards, a gold edge on whoever must act, and what they just did
        void IsleTags(IsleTable it, Isle g, int me) {
            var cam = Camera.main; if (cam == null || SeatedBots.I == null) return;
            for (int s = 0; s < g.N; s++) {
                if (s == me) continue;
                var head = SeatedBots.I.HeadOf(s);
                if (!_iTags.TryGetValue(s, out var tag)) {
                    var go = new GameObject("Tag " + s, typeof(RectTransform), typeof(Image)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(_iPlates, false);
                    rt.pivot = new Vector2(0.5f, 0f); rt.sizeDelta = new Vector2(176, 62);
                    var bg = go.GetComponent<Image>(); bg.color = new Color(0.06f, 0.05f, 0.07f, 0.74f); Rounded(bg, 3f); bg.raycastTarget = false;
                    var bar = new GameObject("Colour", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); var brt = bar.rectTransform; brt.SetParent(rt, false);
                    brt.anchorMin = new Vector2(0.08f, 0f); brt.anchorMax = new Vector2(0.92f, 0f); brt.pivot = new Vector2(0.5f, 0f); brt.sizeDelta = new Vector2(0, 5); bar.color = IsleTable.PColor[s]; bar.raycastTarget = false;
                    _raw = true;
                    var nm = Label(rt, it.Who(s), 21, Cream, TextAnchor.MiddleCenter, -1); var nt = nm.rectTransform; nt.anchorMin = new Vector2(0, 0.45f); nt.anchorMax = Vector2.one; nt.offsetMin = nt.offsetMax = Vector2.zero; nm.fontStyle = FontStyle.Bold; nm.raycastTarget = false;
                    var cn = Label(rt, "", 18, Gold, TextAnchor.MiddleCenter, -1); var cnt = cn.rectTransform; cnt.anchorMin = Vector2.zero; cnt.anchorMax = new Vector2(1, 0.5f); cnt.offsetMin = new Vector2(0, 4); cnt.offsetMax = Vector2.zero; cn.raycastTarget = false;
                    var bub = new GameObject("Shout", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); bub.SetParent(rt, false);
                    bub.anchorMin = bub.anchorMax = new Vector2(0.5f, 1f); bub.pivot = new Vector2(0.5f, 0f); bub.anchoredPosition = new Vector2(0, 8); bub.sizeDelta = new Vector2(200, 44);
                    var bi = bub.GetComponent<Image>(); bi.color = new Color(1f, 0.96f, 0.86f, 0.97f); Rounded(bi, 3f); bi.raycastTarget = false; Depth(bub.gameObject, 0.5f);
                    var bt = Label(bub, "", 21, InkC, TextAnchor.MiddleCenter, -1); Stretch(bt.rectTransform); bt.fontStyle = FontStyle.Bold; bt.raycastTarget = false;
                    _raw = false;
                    tag = (rt, nm, cn, bg, bub, bt); _iTags[s] = tag;
                }
                bool vis = head != null;
                Vector3 vp = vis ? cam.WorldToViewportPoint(head.position + Vector3.up * 0.26f) : Vector3.zero;
                vis &= vp.z > 0.1f;
                tag.rt.gameObject.SetActive(vis);
                if (!vis) continue;
                vp.y = Mathf.Min(vp.y, Mathf.Abs(vp.x - 0.5f) < 0.32f ? 0.72f : 0.80f); /* keep the shout bubble clear of the status ribbon */ vp.x = Mathf.Clamp(vp.x, 0.06f, 0.94f);
                tag.rt.anchorMin = tag.rt.anchorMax = new Vector2(vp.x, vp.y); tag.rt.anchoredPosition = Vector2.zero;
                float sc = Mathf.Clamp(2.6f / Mathf.Max(0.3f, vp.z), 0.88f, 1.05f); tag.rt.localScale = new Vector3(sc, sc, 1f);
                int pts = g.Points(s, g.Wait == IsleWait.Over), n = g.HandCount(s);
                string cs = $"{pts} pt{(pts == 1 ? "" : "s")} · {n} card{(n == 1 ? "" : "s")}";
                if (tag.count.text != cs) tag.count.text = cs;
                bool act = g.WaitingOn == s;
                tag.bg.color = act ? new Color(0.55f, 0.38f, 0.10f, 0.92f) : new Color(0.06f, 0.05f, 0.07f, 0.74f);
                bool sh = it.Shouts.TryGetValue(s, out var sv) && Time.time < sv.until;
                tag.bub.gameObject.SetActive(sh);
                if (sh && tag.bubTx.text != sv.text) tag.bubTx.text = sv.text;
            }
        }
    }
}
