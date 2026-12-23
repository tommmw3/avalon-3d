using System.Collections.Generic;
using System.Linq;
using Avalon.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// The HUD shared by the smaller table games (MiniTable): a ribbon with whose turn it is, the players and their
    /// standing top left, your options as buttons along the bottom, a short log, the banner and the end panel.
    public partial class GameUI
    {
        string _miniTab;
        GameObject _mini, _mOver; MiniTable _mFor;
        Text _mStatus, _mHint, _mLog, _mFlash, _mOverTx, _mOverSub, _mCap;
        Text[] _mPName, _mPScore; Image[] _mPBg;
        RectTransform _mActs; string _mSig = "";
        Button _mSpeed; GameObject _mLogBox;

        void MiniMenuTab(string id)
        {
            IsleMenuTab(false);
            var mi = MiniTable.Find(id); if (mi == null) return;
            _miniTab = id;
            if (_menuTitle == null) return;
            _menuTitle.text = mi.Name; _menuSub.text = mi.Sub;
            _rulesRow.SetActive(false); _rulesTx.gameObject.SetActive(true); _rulesTx.text = mi.Rules;
            if (_trailerBtn) _trailerBtn.SetActive(false);
            foreach (var g in _onlineBits) if (g) g.SetActive(false);
            Skin(_tabA.GetComponent<Image>(), RedBtn, 2.4f); TabInk(_tabA, false);
            MenuPlayers = mi.Def; SetPlayers(mi.Def);
        }

        void MiniBuild(MiniTable mt)
        {
            if (_mini != null) Destroy(_mini);
            _mFor = mt; _mSig = "";
            _mini = new GameObject("Mini", typeof(RectTransform)); var r = _mini.GetComponent<RectTransform>(); r.SetParent(transform, false); Stretch(r);
            r.SetSiblingIndex(_hud.transform.GetSiblingIndex() + 1);

            // whose turn, on the ribbon at the top
            var rb = new GameObject("MiniRibbon", typeof(RectTransform), typeof(Image)); var rbt = rb.GetComponent<RectTransform>(); rbt.SetParent(r, false);
            rbt.anchorMin = rbt.anchorMax = rbt.pivot = new Vector2(0.5f, 1f); rbt.anchoredPosition = new Vector2(0, -10); rbt.sizeDelta = new Vector2(900, 92);
            var ri = rb.GetComponent<Image>(); ri.color = Color.white; ri.sprite = Ribbon; ri.type = Image.Type.Sliced; ri.raycastTarget = false; Depth(rb, 0.5f);
            var st = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>(); st.SetParent(rbt, false); Stretch(st); st.offsetMin = new Vector2(120, 18); st.offsetMax = new Vector2(-120, -10);
            _raw = true;
            _mStatus = Label(st, "", 30, InkC, TextAnchor.MiddleCenter, -1); Stretch(_mStatus.rectTransform); _mStatus.resizeTextForBestFit = true; _mStatus.resizeTextMinSize = 18; _mStatus.resizeTextMaxSize = 32;
            _mHint = Label(r, "", 22, Cream, TextAnchor.MiddleCenter, -1); var ht = _mHint.rectTransform;
            ht.anchorMin = ht.anchorMax = ht.pivot = new Vector2(0.5f, 1f); ht.anchoredPosition = new Vector2(0, -104); ht.sizeDelta = new Vector2(1100, 34); _mHint.raycastTarget = false;
            var hs = _mHint.gameObject.AddComponent<Outline>(); hs.effectColor = new Color(0, 0, 0, 0.8f); hs.effectDistance = new Vector2(1.4f, -1.4f);
            _raw = false;

            // the players, top left
            var lp = Panel(r, "MiniPlayers", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(170, -20), new Vector2(360, 10), PanelC);
            var lt = lp.GetComponent<RectTransform>(); lt.pivot = new Vector2(0.5f, 1f); lt.anchoredPosition = new Vector2(200, -18);
            var lv = lp.AddComponent<VerticalLayoutGroup>(); lv.padding = new RectOffset(14, 14, 10, 12); lv.spacing = 4; lv.childControlHeight = lv.childControlWidth = true; lv.childForceExpandHeight = false;
            lp.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _mCap = Label(lt, mt.Meta.Name, 24, IGold, TextAnchor.MiddleCenter, 32); _mCap.fontStyle = FontStyle.Bold;
            _mPName = new Text[mt.N]; _mPScore = new Text[mt.N]; _mPBg = new Image[mt.N];
            for (int s = 0; s < mt.N; s++) {
                var row = new GameObject("Player", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup)); row.transform.SetParent(lt, false);
                var bg = row.GetComponent<Image>(); bg.color = new Color(1f, 1f, 1f, 0f); Rounded(bg, 2.4f); _mPBg[s] = bg;
                var hl = row.GetComponent<HorizontalLayoutGroup>(); hl.spacing = 8; hl.padding = new RectOffset(6, 8, 2, 2); hl.childAlignment = TextAnchor.MiddleLeft; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false;
                row.AddComponent<LayoutElement>().preferredHeight = 44;
                var bar = new GameObject("Colour", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); bar.transform.SetParent(row.transform, false);
                bar.color = MiniTable.Col(s); Rounded(bar, 3f); var ble = bar.gameObject.AddComponent<LayoutElement>(); ble.preferredWidth = 12; ble.preferredHeight = 36;
                _mPName[s] = Label(row.transform, mt.Name(s), 20, IInk, TextAnchor.MiddleLeft, 40, 150);
                _mPScore[s] = Label(row.transform, "", 19, IGold, TextAnchor.MiddleRight, 40, 160); _mPScore[s].fontStyle = FontStyle.Bold;
            }

            // the log, under the players
            var gp = Panel(r, "MiniLog", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24, 24), new Vector2(440, 170), PanelC);
            gp.GetComponent<RectTransform>().pivot = Vector2.zero; gp.GetComponent<RectTransform>().anchoredPosition = new Vector2(24, 24);
            _mLogBox = gp; _mLog = Label(gp.transform, "", 18, IInk, TextAnchor.LowerLeft, -1); var lgt = _mLog.rectTransform; Stretch(lgt, 14); _mLog.lineSpacing = 1.0f;

            // your options, bottom centre
            _mActs = new GameObject("MiniActs", typeof(RectTransform)).GetComponent<RectTransform>(); _mActs.SetParent(r, false);
            _mActs.anchorMin = _mActs.anchorMax = _mActs.pivot = new Vector2(0.5f, 0f); _mActs.anchoredPosition = new Vector2(60, 22); _mActs.sizeDelta = new Vector2(1000, 10);
            var av = _mActs.gameObject.AddComponent<VerticalLayoutGroup>(); av.spacing = 8; av.childAlignment = TextAnchor.LowerCenter; av.childControlHeight = av.childControlWidth = true; av.childForceExpandWidth = false; av.childForceExpandHeight = false;
            _mActs.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // the bots' speed, beside the Menu button
            var sp = new GameObject("MiniSpeed", typeof(RectTransform)).GetComponent<RectTransform>(); sp.SetParent(r, false);
            sp.anchorMin = sp.anchorMax = sp.pivot = new Vector2(1f, 0f); sp.anchoredPosition = new Vector2(-290, 26); sp.sizeDelta = new Vector2(150, 46);
            _mSpeed = Button(sp, IsleSpeedTx[0], () => MiniSpeedSet((_iSpd + 1) % 3), 150, false, 46);
            { var srt = _mSpeed.GetComponent<RectTransform>(); srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero; }
            _iSpd = Mathf.Clamp(PlayerPrefs.GetInt("avalon.isleSpeed", 0), 0, 2); MiniSpeedSet(_iSpd);

            // the banner
            _mFlash = Label(r, "", 52, Gold, TextAnchor.MiddleCenter, -1); var ft = _mFlash.rectTransform;
            ft.anchorMin = ft.anchorMax = ft.pivot = new Vector2(0.5f, 0.5f); ft.anchoredPosition = new Vector2(0, 150); ft.sizeDelta = new Vector2(1300, 80); _mFlash.raycastTarget = false;
            var fo = _mFlash.gameObject.AddComponent<Outline>(); fo.effectColor = new Color(0, 0, 0, 0.9f); fo.effectDistance = new Vector2(2f, -2f);

            // the end of the game
            _mOver = Panel(r, "MiniOver", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720, 330), PanelC);
            var oc = Column(_mOver.transform, 12, 30);
            _mOverTx = Label(oc, "", 54, Gold, TextAnchor.MiddleCenter, 80); _mOverTx.fontStyle = FontStyle.Bold;
            _mOverSub = Label(oc, "", 22, Color.white, TextAnchor.MiddleCenter, 80);
            var orw = Row(oc, 16, 66);
            Button(orw, "Play again", () => { var m = MiniTable.I; if (m != null && Bootstrap.I != null) Bootstrap.I.BeginMini(m.Meta.Id, m.N); }, 260, true, 60);
            Button(orw, "Main menu", () => { var m = MiniTable.I; if (m != null) MiniMenuTab(m.Meta.Id); _menu.SetActive(true); }, 240, false, 60);
            _mOver.SetActive(false);
            MiniSkinBuild(mt);
        }

        void MiniSpeedSet(int k)
        {
            _iSpd = k; PlayerPrefs.SetInt("avalon.isleSpeed", k);
            if (MiniTable.I != null) MiniTable.I.Speed = IsleSpeeds[k];
            if (_mSpeed) _mSpeed.GetComponentInChildren<Text>().text = IsleSpeedTx[k];
        }

        void MiniTick()
        {
            var mt = MiniTable.I;
            if (mt == null) { if (_mini != null && _mini.activeSelf) _mini.SetActive(false); return; }
            if (_mini == null || _mFor != mt) { MiniBuild(mt); mt.Speed = Mathf.Max(mt.Speed, IsleSpeeds[_iSpd]); }
            bool show = !_menu.activeSelf; if (_mini.activeSelf != show) _mini.SetActive(show);
            if (!show) return;

            _mStatus.text = MiniTable.You(mt.Status); _mHint.text = mt.Hint;
            int cur = mt.Winner >= 0 ? mt.Winner : mt.Current;
            for (int s = 0; s < mt.N; s++) {
                _mPScore[s].text = mt.Score(s);
                bool on = s == cur;
                _mPBg[s].color = on ? new Color(0.86f, 0.69f, 0.32f, 0.35f) : new Color(1f, 1f, 1f, 0f);
                var c = mt.Out(s) ? new Color(IInk.r, IInk.g, IInk.b, 0.4f) : IInk; _mPName[s].color = c;
                _mPName[s].fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
            }
            _mLog.text = string.Join("\n", mt.Log); if (_mLogBox) _mLogBox.SetActive(mt.Log.Count > 0);
            float fa = Mathf.Clamp01(2.6f - (Time.time - mt.FlashT));
            _mFlash.text = mt.FlashText; var fc = mt.FlashGood ? Gold : new Color(1f, 0.45f, 0.35f); fc.a = fa; _mFlash.color = fc;
            _mFlash.rectTransform.localScale = Vector3.one * (1f + 0.25f * Mathf.Clamp01(1f - (Time.time - mt.FlashT) * 4f));

            // your buttons: rebuilt only when the options change
            mt.RefreshActs();
            var sig = string.Join("|", mt.Acts.Select(a => a.Label + (a.On ? "" : "#") + (a.Primary ? "*" : "")));
            if (sig != _mSig) {
                _mSig = sig;
                foreach (Transform c in _mActs) Destroy(c.gameObject);
                const int per = 7;
                for (int i = 0; i < mt.Acts.Count; i += per) {
                    var bar = new GameObject("Bar", typeof(RectTransform)).GetComponent<RectTransform>(); bar.SetParent(_mActs, false); Bar(bar, 10);
                    foreach (var a in mt.Acts.Skip(i).Take(per)) {
                        var act = a; float w = Mathf.Clamp(a.Label.Length * 12f + 56f, 120f, 330f);
                        var b = Button(bar, a.Label, () => act.Do(), w, a.Primary, 54);
                        b.interactable = a.On; MiniSkinBtn(b, a.Primary);
                    }
                }
            }

            MiniSkinTick(mt);

            // clicking pieces on the board
            if (mt.MyTurn && Input.GetMouseButtonDown(0) && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) {
                var cam = Camera.main;
                if (cam != null && Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit, 6f)) mt.Pick(hit.collider.gameObject);
            }

            bool over = mt.Winner >= 0 && Time.time - mt.FlashT > 2.2f;
            if (_mOver.activeSelf != over) {
                _mOver.SetActive(over);
                if (over) { _mOverTx.text = mt.WinText; _mOverSub.text = string.Join("   ", Enumerable.Range(0, mt.N).Select(s => mt.Name(s) + ": " + mt.Score(s))); }
            }
        }
    }
}
