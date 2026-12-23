using System.Collections.Generic;
using System.Linq;
using Avalon.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// Word Trail's screen: the round status ribbon, the timer, the race list, and a card at the bottom that changes with
    /// your job this round (guess, explain, watch, or the party card everyone in the room shares).
    public partial class GameUI
    {
        GameObject _words, _wReady, _wSum, _wOver, _wCardGuess, _wCardExplain, _wCardParty, _wCardWatch;
        WordTable _wFor;
        Text _wStatus, _wHint, _wTimer, _wTimerCap, _wFlash, _wReadyTitle, _wReadySub, _wReadyHow, _wSumTitle, _wSumList, _wSumNet, _wOverTitle, _wOverSub;
        Text _wGuessHeard, _wGuessScore, _wExWord, _wExLog, _wExScore, _wPartyWord, _wPartyScore, _wWatchTx;
        Text[] _wTeamTx, _wTeamPos;
        Image[] _wTeamBg;
        InputField _wGuessIn, _wClueIn;
        Button _wReadyBtn;
        RectTransform _wPlates;
        readonly Dictionary<int, (RectTransform rt, Text name, Text role, Image bg, RectTransform bub, Text bubTx)> _wTags = new();
        GameObject _wRulesRow; Button _ruleW1, _ruleW2; bool _wordTab, _wordParty;

        // ---------------------------------------------------------------- the menu tab
        void WordMenuBuild(Transform col)
        {
            var rr = Row(col, 14, 52); _wRulesRow = rr.gameObject;
            _ruleW1 = Button(rr, "With computer players", () => WordRules(false), 300, true, 48);
            _ruleW2 = Button(rr, "Party in the room", () => WordRules(true), 300, false, 48);
            _wRulesRow.SetActive(false);
        }
        void WordMenuTab()
        {
            IsleMenuTab(false);
            _wordTab = true;
            if (_menuTitle == null) return;
            _menuTitle.text = "Word Trail";
            _menuSub.text = "Explain words to your partner without saying them. Every word guessed moves your animal one step.";
            _rulesRow.SetActive(false); _rulesTx.gameObject.SetActive(true); _wRulesRow.SetActive(true);
            if (_trailerBtn) _trailerBtn.SetActive(false);
            foreach (var g in _onlineBits) if (g) g.SetActive(false);
            Skin(_tabA.GetComponent<Image>(), RedBtn, 2.4f); Skin(_tabC.GetComponent<Image>(), RedBtn, 2.4f); Skin(_tabW.GetComponent<Image>(), GoldBtn, 2.4f);
            TabInk(_tabA, false); TabInk(_tabC, false); TabInk(_tabW, true);
            WordRules(_wordParty);
            SetPlayers(MenuPlayers);
        }
        void WordRules(bool party)
        {
            _wordParty = party;
            if (_ruleW1 == null) return;
            Skin(_ruleW1.GetComponent<Image>(), party ? RedBtn : GoldBtn, 2.4f); Skin(_ruleW2.GetComponent<Image>(), party ? GoldBtn : RedBtn, 2.4f);
            TabInk(_ruleW1, !party); TabInk(_ruleW2, party);
            _rulesTx.text = party
                ? "For friends on one screen: the explainer reads the word, talks, and taps Got it or Skip. 4, 6 or 8 players in teams of two."
                : "You and a computer partner against computer teams. You type your guesses and your clues. 4, 6 or 8 players.";
        }

        // ---------------------------------------------------------------- building the screen
        void WordsBuild(WordTable wt)
        {
            if (_words != null) Destroy(_words);
            _wTags.Clear(); _wFor = wt;
            _words = new GameObject("Words", typeof(RectTransform)); var r = _words.GetComponent<RectTransform>(); r.SetParent(transform, false); Stretch(r);
            r.SetSiblingIndex(_hud.transform.GetSiblingIndex() + 1);
            _wPlates = new GameObject("WordTags", typeof(RectTransform)).GetComponent<RectTransform>(); _wPlates.SetParent(r, false); Stretch(_wPlates);

            var rb = new GameObject("WordRibbon", typeof(RectTransform), typeof(Image)); var rbt = rb.GetComponent<RectTransform>(); rbt.SetParent(r, false);
            rbt.anchorMin = rbt.anchorMax = rbt.pivot = new Vector2(0.5f, 1f); rbt.anchoredPosition = new Vector2(0, -10); rbt.sizeDelta = new Vector2(900, 92);
            var ri = rb.GetComponent<Image>(); ri.color = Color.white; ri.sprite = Ribbon; ri.type = Image.Type.Sliced; ri.raycastTarget = false; Depth(rb, 0.5f);
            var st = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>(); st.SetParent(rbt, false); Stretch(st); st.offsetMin = new Vector2(120, 18); st.offsetMax = new Vector2(-120, -10);
            _raw = true;
            _wStatus = Label(st, "", 30, InkC, TextAnchor.MiddleCenter, -1); Stretch(_wStatus.rectTransform); _wStatus.resizeTextForBestFit = true; _wStatus.resizeTextMinSize = 18; _wStatus.resizeTextMaxSize = 32;
            _wHint = Label(r, "", 22, Cream, TextAnchor.MiddleCenter, -1); var ht = _wHint.rectTransform;
            ht.anchorMin = ht.anchorMax = ht.pivot = new Vector2(0.5f, 1f); ht.anchoredPosition = new Vector2(0, -104); ht.sizeDelta = new Vector2(1100, 34); _wHint.raycastTarget = false;
            var hs = _wHint.gameObject.AddComponent<Outline>(); hs.effectColor = new Color(0, 0, 0, 0.8f); hs.effectDistance = new Vector2(1.4f, -1.4f);

            // the race, top left
            var lp = Panel(r, "WordTeams", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(170, -20), new Vector2(330, 10), PanelC);
            var lt = lp.GetComponent<RectTransform>(); lt.pivot = new Vector2(0.5f, 1f); lt.anchoredPosition = new Vector2(185, -18);
            var lv = lp.AddComponent<VerticalLayoutGroup>(); lv.padding = new RectOffset(14, 14, 10, 12); lv.spacing = 6; lv.childControlHeight = lv.childControlWidth = true; lv.childForceExpandHeight = false;
            lp.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var cap = Label(lt, "The race to tile 35", 19, ISub, TextAnchor.MiddleCenter, 26); cap.fontStyle = FontStyle.Italic;
            _wTeamTx = new Text[wt.T]; _wTeamPos = new Text[wt.T]; _wTeamBg = new Image[wt.T];
            for (int t = 0; t < wt.T; t++) {
                var row = new GameObject("Team", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup)); row.transform.SetParent(lt, false);
                var bg = row.GetComponent<Image>(); bg.color = new Color(1f, 1f, 1f, 0f); Rounded(bg, 2.4f); _wTeamBg[t] = bg;
                var hl = row.GetComponent<HorizontalLayoutGroup>(); hl.spacing = 8; hl.padding = new RectOffset(6, 8, 2, 2); hl.childAlignment = TextAnchor.MiddleLeft; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false;
                row.AddComponent<LayoutElement>().preferredHeight = 50;
                var bar = new GameObject("Colour", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); bar.transform.SetParent(row.transform, false);
                bar.color = IsleTable.PColor[t]; Rounded(bar, 3f); var ble = bar.gameObject.AddComponent<LayoutElement>(); ble.preferredWidth = 12; ble.preferredHeight = 40;
                _wTeamTx[t] = Label(row.transform, "", 19, IInk, TextAnchor.MiddleLeft, 48, 212); _wTeamTx[t].lineSpacing = 0.9f;
                _wTeamPos[t] = Label(row.transform, "", 26, IGold, TextAnchor.MiddleRight, 48, 58); _wTeamPos[t].fontStyle = FontStyle.Bold;
            }

            // the timer, top right
            var tp = Panel(r, "WordTimer", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24, -20), new Vector2(180, 116), PanelC);
            _wTimer = Label(tp.transform, "60", 58, IInk, TextAnchor.MiddleCenter, -1); var tt = _wTimer.rectTransform; Stretch(tt); tt.offsetMin = new Vector2(0, 26); _wTimer.fontStyle = FontStyle.Bold;
            _wTimerCap = Label(tp.transform, "seconds", 18, ISub, TextAnchor.LowerCenter, -1); var tc = _wTimerCap.rectTransform; Stretch(tc); tc.offsetMin = new Vector2(0, 10);

            // the flash: "Lemon: +1"
            _wFlash = Label(r, "", 46, Gold, TextAnchor.MiddleCenter, -1); var ft = _wFlash.rectTransform;
            ft.anchorMin = ft.anchorMax = ft.pivot = new Vector2(0.5f, 0.5f); ft.anchoredPosition = new Vector2(0, 150); ft.sizeDelta = new Vector2(1100, 70); _wFlash.fontStyle = FontStyle.Bold; _wFlash.raycastTarget = false;
            var fo = _wFlash.gameObject.AddComponent<Outline>(); fo.effectColor = new Color(0, 0, 0, 0.85f); fo.effectDistance = new Vector2(2f, -2f);
            _raw = false;

            // the cards at the bottom
            _wCardGuess = WCard(r, "WordGuess", 300, out var gc);
            WTitle(gc, "Guess the word", 28);
            _raw = true; _wGuessHeard = Label(gc, "", 23, IInk, TextAnchor.UpperCenter, 124); _wGuessHeard.lineSpacing = 1.05f; _raw = false;
            var gr = Row(gc, 12, 60);
            _wGuessIn = TextBox(gr, "Type your guess and press Enter", 470, 56);
            Button(gr, "Guess", () => WSubmit(true), 130, true, 56);
            Button(gr, "Pass", () => WordTable.I?.Skip(), 120, false, 56);
            _raw = true; _wGuessScore = Label(gc, "", 19, ISub, TextAnchor.MiddleCenter, 26); _raw = false;

            _wCardExplain = WCard(r, "WordExplain", 330, out var ec);
            var et = WTitle(ec, "Explain this word. Don't say it!", 22); et.color = ISub;
            _raw = true; _wExWord = Label(ec, "", 52, new Color(0.55f, 0.13f, 0.07f), TextAnchor.MiddleCenter, 64); _wExWord.fontStyle = FontStyle.Bold;
            _wExLog = Label(ec, "", 21, IInk, TextAnchor.UpperCenter, 90); _raw = false;
            var er = Row(ec, 12, 60);
            _wClueIn = TextBox(er, "Type a clue and press Enter", 470, 56);
            Button(er, "Send", () => WSubmit(false), 130, true, 56);
            Button(er, "Skip", () => WordTable.I?.Skip(), 120, false, 56);
            _raw = true; _wExScore = Label(ec, "", 19, ISub, TextAnchor.MiddleCenter, 26); _raw = false;

            _wCardParty = WCard(r, "WordParty", 290, out var pc);
            var pt = WTitle(pc, "Explainer only: read it, then explain out loud", 22); pt.color = ISub;
            _raw = true; _wPartyWord = Label(pc, "", 64, new Color(0.55f, 0.13f, 0.07f), TextAnchor.MiddleCenter, 90); _wPartyWord.fontStyle = FontStyle.Bold; _raw = false;
            var pr = Row(pc, 16, 62);
            Button(pr, "Got it (Space)", () => WordTable.I?.GotIt(), 260, true, 60);
            Button(pr, "Skip (S)", () => WordTable.I?.Skip(), 200, false, 60);
            _raw = true; _wPartyScore = Label(pc, "", 19, ISub, TextAnchor.MiddleCenter, 26); _raw = false;

            _wCardWatch = WCard(r, "WordWatch", 150, out var wc, 640);
            _raw = true; _wWatchTx = Label(wc, "", 24, IInk, TextAnchor.MiddleCenter, 52); _raw = false;
            var wr = Row(wc, 12, 56);
            Button(wr, "Skip ahead", () => WordTable.I?.SkipAhead(), 240, false, 52);

            // the round start, the summary, the end
            _wReady = Panel(r, "WordReady", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(720, 330), PanelC);
            var rc = Column(_wReady.transform, 12, 26);
            _raw = true;
            _wReadyTitle = Label(rc, "", 40, IInk, TextAnchor.MiddleCenter, 56); _wReadyTitle.fontStyle = FontStyle.Bold;
            _wReadySub = Label(rc, "", 26, IGold, TextAnchor.MiddleCenter, 40);
            _wReadyHow = Label(rc, "", 21, ISub, TextAnchor.MiddleCenter, 64);
            _raw = false;
            var rbr = Row(rc, 12, 66); _wReadyBtn = Button(rbr, "Start the round", () => WordTable.I?.StartRound(), 360, true, 62);

            _wSum = Panel(r, "WordSummary", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(720, 470), PanelC);
            var sc = Column(_wSum.transform, 10, 24);
            _raw = true;
            _wSumTitle = Label(sc, "Time's up!", 40, IInk, TextAnchor.MiddleCenter, 54); _wSumTitle.fontStyle = FontStyle.Bold;
            _wSumList = Label(sc, "", 23, IInk, TextAnchor.UpperCenter, 230);
            _wSumNet = Label(sc, "", 30, IGold, TextAnchor.MiddleCenter, 44); _wSumNet.fontStyle = FontStyle.Bold;
            _raw = false;
            var sr = Row(sc, 12, 62); Button(sr, "Continue", () => WordTable.I?.Continue(), 280, true, 58);

            _wOver = Panel(r, "WordOver", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(720, 330), PanelC);
            var oc = Column(_wOver.transform, 14, 28);
            _raw = true;
            _wOverTitle = Label(oc, "", 46, IInk, TextAnchor.MiddleCenter, 64); _wOverTitle.fontStyle = FontStyle.Bold;
            _wOverSub = Label(oc, "", 24, ISub, TextAnchor.MiddleCenter, 70);
            _raw = false;
            var orw = Row(oc, 16, 66);
            Button(orw, "Play again", () => { var n = WordTable.I != null ? WordTable.I.N : MenuPlayers; bool p = WordTable.I != null && WordTable.I.Party; Bootstrap.I?.BeginWords(n, p); }, 260, true, 60);
            Button(orw, "Main menu", () => { WordMenuTab(); _menu.SetActive(true); }, 240, false, 60);

            foreach (var g in new[] { _wReady, _wSum, _wOver, _wCardGuess, _wCardExplain, _wCardParty, _wCardWatch }) g.SetActive(false);
            _wGuessIn.onEndEdit.AddListener(_ => { if (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)) WSubmit(true); });
            _wClueIn.onEndEdit.AddListener(_ => { if (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)) WSubmit(false); });
        }
        GameObject WCard(Transform r, string name, float h, out Transform col, float w = 820)
        {
            var go = Panel(r, name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(w, h), PanelC);
            col = Column(go.transform, 8, 18);
            return go;
        }
        Text WTitle(Transform col, string s, int size)
        {
            var t = Label(col, s, size, IInk, TextAnchor.MiddleCenter, size + 12); t.fontStyle = FontStyle.Bold; return t;
        }
        /// the test drives these
        public void WSubmit(bool guess, string text = null)
        {
            var wt = WordTable.I; if (wt == null) return;
            var box = guess ? _wGuessIn : _wClueIn; if (box == null) return;
            var s = text ?? box.text;
            if (!string.IsNullOrWhiteSpace(s)) { if (guess) wt.SubmitGuess(s); else wt.SubmitClue(s); }
            box.text = "";
            if (!Application.isBatchMode) { box.Select(); box.ActivateInputField(); }
        }

        // ---------------------------------------------------------------- every frame while a Word Trail game exists
        WordTable.Phase _wLastPh = (WordTable.Phase)(-1); WordTable.Role _wLastRole;
        void WordsTick()
        {
            var wt = WordTable.I;
            if (_words == null || _wFor != wt) WordsBuild(wt);
            bool menu = _menu != null && _menu.activeSelf;
            wt.enabled = !menu;
            if (_words.activeSelf == menu) _words.SetActive(!menu);
            if (menu) return;
            var ph = wt.Ph; var role = wt.MyRole;
            bool play = ph == WordTable.Phase.Play;
            int ex = wt.Explainer, gu = wt.Guesser;
            string team = wt.TeamLabel(wt.Team);

            // the ribbon and hint
            string status = ph switch {
                WordTable.Phase.Intro => "Word Trail: explain, guess, race",
                WordTable.Phase.Over => wt.Winner >= 0 ? $"{wt.TeamLabel(wt.Winner)} reaches the finish!" : "Game over",
                _ => role switch {
                    WordTable.Role.Guess => play ? $"Guess! {wt.Who(ex)} is explaining to you" : $"Your turn: {wt.Who(ex)} explains, you guess",
                    WordTable.Role.Explain => play ? $"Explain! {wt.Who(gu)} is guessing" : $"Your turn: you explain, {wt.Who(gu)} guesses",
                    WordTable.Role.Party => $"{team}: one explains, one guesses",
                    _ => $"{team}: {wt.Who(ex)} explains to {wt.Who(gu)}",
                }
            };
            if (_wStatus.text != status) _wStatus.text = status;
            string hint = ph switch {
                WordTable.Phase.Intro => "Teams of two race their animals along the trail. First to the crown wins.",
                WordTable.Phase.Move => string.IsNullOrEmpty(wt.Special) ? (wt.LastSteps > 0 ? $"{team} moves {wt.LastSteps} step{(wt.LastSteps == 1 ? "" : "s")}" : wt.LastSteps < 0 ? $"{team} slips back {-wt.LastSteps}" : $"{team} stays put") : wt.Special,
                WordTable.Phase.Play => role == WordTable.Role.Explain ? "Saying the word, or part of it, counts as a skip" : role == WordTable.Role.Guess ? "Spelling can be one letter off. Pass costs a step" : "",
                _ => ""
            };
            if (_wHint.text != hint) _wHint.text = hint;

            // the race list
            for (int t = 0; t < wt.T; t++) {
                string who = wt.Party ? wt.TeamLabel(t) : $"{wt.TeamLabel(t)}\n<size=16>{wt.Pair(t)}</size>";
                if (_wTeamTx[t].text != who) _wTeamTx[t].text = who;
                string p = wt.Pos[t].ToString(); if (_wTeamPos[t].text != p) _wTeamPos[t].text = p;
                _wTeamBg[t].color = t == wt.Team && ph != WordTable.Phase.Over ? new Color(1f, 0.84f, 0.45f, 0.55f) : new Color(1f, 1f, 1f, 0f);
            }

            // the timer
            float left = play ? wt.Left : (ph == WordTable.Phase.Ready ? (role == WordTable.Role.Watch ? wt.BotRound : wt.RoundLen) : 0f);
            string ts = Mathf.CeilToInt(left).ToString(); if (_wTimer.text != ts) _wTimer.text = ts;
            _wTimer.color = play && left <= 10f ? new Color(0.70f, 0.10f, 0.06f) : IInk;
            float pulse = play && left <= 5f ? 1f + 0.10f * Mathf.Abs(Mathf.Sin(Time.time * Mathf.PI)) : 1f;
            _wTimer.rectTransform.localScale = new Vector3(pulse, pulse, 1f);

            // the cards
            _wCardGuess.SetActive(play && role == WordTable.Role.Guess);
            _wCardExplain.SetActive(play && role == WordTable.Role.Explain);
            _wCardParty.SetActive(play && role == WordTable.Role.Party);
            _wCardWatch.SetActive((play || ph == WordTable.Phase.Ready) && role == WordTable.Role.Watch);
            string score = $"<color=#2f6b2a>{wt.Got} guessed</color>   <color=#8a2015>{wt.Done.Count - wt.Got} skipped</color>   this round";
            if (play && wt.Cur != null) {
                if (role == WordTable.Role.Guess) {
                    var lines = wt.Heard.Skip(Mathf.Max(0, wt.Heard.Count - 4)).Select((h, i) => i == Mathf.Min(3, wt.Heard.Count - 1) ? $"<b>“{h}”</b>" : $"<color=#6b5a44>“{h}”</color>");
                    string hs = wt.Heard.Count == 0 ? "<i>Listen for the first clue...</i>" : string.Join("\n", lines);
                    if (_wGuessHeard.text != hs) _wGuessHeard.text = hs;
                    if (_wGuessScore.text != score) _wGuessScore.text = score;
                }
                if (role == WordTable.Role.Explain) {
                    string w = char.ToUpper(wt.Cur.W[0]) + wt.Cur.W.Substring(1);
                    if (_wExWord.text != w) _wExWord.text = w;
                    var log = wt.Heard.Skip(Mathf.Max(0, wt.Heard.Count - 3)).Select(h => h.StartsWith("→") ? $"<color=#8a2015>{h}</color>" : $"You: “{h}”");
                    string ls = wt.Heard.Count == 0 ? $"<i>Example clue: “{wt.Cur.Clues[0]}”</i>" : string.Join("\n", log);
                    if (_wExLog.text != ls) _wExLog.text = ls;
                    if (_wExScore.text != score) _wExScore.text = score;
                }
                if (role == WordTable.Role.Party) {
                    string w = char.ToUpper(wt.Cur.W[0]) + wt.Cur.W.Substring(1);
                    if (_wPartyWord.text != w) _wPartyWord.text = w;
                    if (_wPartyScore.text != score) _wPartyScore.text = score;
                    if (!AnyInputFocused()) {
                        if (Input.GetKeyDown(KeyCode.Space)) wt.GotIt();
                        else if (Input.GetKeyDown(KeyCode.S)) wt.Skip();
                    }
                }
            }
            if (role == WordTable.Role.Watch && (play || ph == WordTable.Phase.Ready)) {
                string wtx = play ? $"{team} is playing.  <color=#2f6b2a>{wt.Got} guessed</color>  ·  <color=#8a2015>{wt.Done.Count - wt.Got} skipped</color>" : $"{team} is getting ready...";
                if (_wWatchTx.text != wtx) _wWatchTx.text = wtx;
            }
            if (play && role == WordTable.Role.Guess && (ph != _wLastPh || role != _wLastRole)) FocusBox(_wGuessIn);
            if (play && role == WordTable.Role.Explain && (ph != _wLastPh || role != _wLastRole)) FocusBox(_wClueIn);

            // the round start
            bool ready = ph == WordTable.Phase.Ready && role != WordTable.Role.Watch;
            _wReady.SetActive(ready);
            if (ready) {
                _wReadyTitle.text = $"Round {wt.Rounds + 1}: {team}";
                _wReadySub.text = role switch {
                    WordTable.Role.Guess => $"{wt.Who(ex)} explains, you guess",
                    WordTable.Role.Explain => $"You explain, {wt.Who(gu)} guesses",
                    _ => "Hand the screen to the explainer",
                };
                _wReadyHow.text = role switch {
                    WordTable.Role.Guess => "Clues appear over your partner's head. Type the word and press Enter. 60 seconds.",
                    WordTable.Role.Explain => "Type clues without the word itself. Your partner guesses aloud. Skip a hard one for −1.",
                    _ => "Explain out loud without saying the word. Got it is +1, Skip is −1. 60 seconds.",
                };
                if (!AnyInputFocused() && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) wt.StartRound();
            }

            // the summary
            bool sum = ph == WordTable.Phase.Summary;
            _wSum.SetActive(sum && !(role == WordTable.Role.Watch && wt.Fast));
            if (sum) {
                _wSumTitle.text = role == WordTable.Role.Watch ? $"{team}'s round" : "Time's up!";
                var list = wt.Done.Count == 0 ? "<i>No words this round</i>" :
                    string.Join("   ", wt.Done.Take(18).Select(d => d.ok ? $"<color=#2f6b2a>{d.w}</color>" : $"<color=#8a2015><i>{d.w}</i></color>"));
                if (wt.Done.Count > 18) list += $"   +{wt.Done.Count - 18} more";
                if (_wSumList.text != list) _wSumList.text = list;
                int n = wt.Net;
                _wSumNet.text = n > 0 ? $"{wt.Got} guessed, {wt.Done.Count - wt.Got} skipped: forward {n}" : n < 0 ? $"Skips win this time: back {-n}" : "Even round: no move";
                if (role != WordTable.Role.Watch && !AnyInputFocused() && Time.time - wt.PhT > 0.8f && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) wt.Continue();
            }

            // the end
            bool over = ph == WordTable.Phase.Over && Time.time - wt.PhT > 1.6f;
            _wOver.SetActive(over);
            if (over) {
                bool mine = !wt.Party && wt.Winner == wt.TeamOf(wt.Me);
                _wOverTitle.text = wt.Party ? $"{wt.TeamLabel(wt.Winner)} wins!" : mine ? "You win!" : $"{wt.TeamLabel(wt.Winner)} wins";
                _wOverSub.text = $"{wt.Pair(wt.Winner)} reached the crown after {wt.Rounds} rounds.";
            }

            // the flash
            float fa = 1f - Mathf.Clamp01((Time.time - wt.FlashT - 1.0f) / 0.5f);
            bool showF = fa > 0f && role != WordTable.Role.Watch && play;
            _wFlash.gameObject.SetActive(showF);
            if (showF) {
                if (_wFlash.text != wt.Flash) _wFlash.text = wt.Flash;
                var fc = wt.FlashGood ? new Color(0.55f, 1f, 0.45f) : new Color(1f, 0.55f, 0.42f); fc.a = fa; _wFlash.color = fc;
                float u = Mathf.Clamp01((Time.time - wt.FlashT) / 0.18f); float s = Mathf.Lerp(1.25f, 1f, u);
                _wFlash.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            _wLastPh = ph; _wLastRole = role;
            WordsTags(wt);
        }
        bool AnyInputFocused() => (_wGuessIn != null && _wGuessIn.isFocused) || (_wClueIn != null && _wClueIn.isFocused);
        void FocusBox(InputField f) { if (f == null || Application.isBatchMode) return; f.text = ""; f.Select(); f.ActivateInputField(); }

        void WordsTags(WordTable wt)
        {
            var cam = Camera.main; if (cam == null || SeatedBots.I == null) return;
            for (int s = 0; s < wt.N; s++) {
                if (s == wt.Me && !wt.Party) continue;
                var head = SeatedBots.I.HeadOf(s);
                if (!_wTags.TryGetValue(s, out var tag)) {
                    var go = new GameObject("Tag " + s, typeof(RectTransform), typeof(Image)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(_wPlates, false);
                    rt.pivot = new Vector2(0.5f, 0f); rt.sizeDelta = new Vector2(176, 62);
                    var bg = go.GetComponent<Image>(); bg.color = new Color(0.06f, 0.05f, 0.07f, 0.74f); Rounded(bg, 3f); bg.raycastTarget = false;
                    var bar = new GameObject("Colour", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); var brt = bar.rectTransform; brt.SetParent(rt, false);
                    brt.anchorMin = new Vector2(0.08f, 0f); brt.anchorMax = new Vector2(0.92f, 0f); brt.pivot = new Vector2(0.5f, 0f); brt.sizeDelta = new Vector2(0, 5); bar.color = IsleTable.PColor[wt.TeamOf(s)]; bar.raycastTarget = false;
                    _raw = true;
                    var nm = Label(rt, wt.Party ? wt.TeamLabel(wt.TeamOf(s)) : wt.Who(s), 21, Cream, TextAnchor.MiddleCenter, -1); var nt = nm.rectTransform; nt.anchorMin = new Vector2(0, 0.45f); nt.anchorMax = Vector2.one; nt.offsetMin = nt.offsetMax = Vector2.zero; nm.fontStyle = FontStyle.Bold; nm.raycastTarget = false;
                    var cn = Label(rt, "", 18, Gold, TextAnchor.MiddleCenter, -1); var cnt = cn.rectTransform; cnt.anchorMin = Vector2.zero; cnt.anchorMax = new Vector2(1, 0.5f); cnt.offsetMin = new Vector2(0, 4); cnt.offsetMax = Vector2.zero; cn.raycastTarget = false;
                    var bub = new GameObject("Shout", typeof(RectTransform), typeof(Image), typeof(ContentSizeFitter), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>(); bub.SetParent(rt, false);
                    bub.anchorMin = bub.anchorMax = new Vector2(0.5f, 1f); bub.pivot = new Vector2(0.5f, 0f); bub.anchoredPosition = new Vector2(0, 8);
                    var hl = bub.GetComponent<HorizontalLayoutGroup>(); hl.padding = new RectOffset(16, 16, 8, 8); hl.childControlWidth = hl.childControlHeight = true;
                    var fit = bub.GetComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                    var bi = bub.GetComponent<Image>(); bi.color = new Color(1f, 0.96f, 0.86f, 0.97f); Rounded(bi, 3f); bi.raycastTarget = false; Depth(bub.gameObject, 0.5f);
                    var bt = Label(bub, "", 21, InkC, TextAnchor.MiddleCenter, -1); bt.fontStyle = FontStyle.Bold; bt.raycastTarget = false;
                    bt.GetComponent<LayoutElement>().preferredWidth = -1;
                    _raw = false;
                    tag = (rt, nm, cn, bg, bub, bt); _wTags[s] = tag;
                }
                bool vis = head != null;
                Vector3 vp = vis ? cam.WorldToViewportPoint(head.position + Vector3.up * 0.26f) : Vector3.zero;
                vis &= vp.z > 0.1f;
                tag.rt.gameObject.SetActive(vis);
                if (!vis) continue;
                vp.y = Mathf.Min(vp.y, Mathf.Abs(vp.x - 0.5f) < 0.32f ? 0.72f : 0.80f); vp.x = Mathf.Clamp(vp.x, 0.08f, 0.92f);
                tag.rt.anchorMin = tag.rt.anchorMax = new Vector2(vp.x, vp.y); tag.rt.anchoredPosition = Vector2.zero;
                float sc = Mathf.Clamp(2.6f / Mathf.Max(0.3f, vp.z), 0.88f, 1.05f); tag.rt.localScale = new Vector3(sc, sc, 1f);
                bool mineT = wt.TeamOf(s) == wt.Team && wt.Ph != WordTable.Phase.Over;
                string role = mineT ? (s == wt.Explainer ? "explaining" : "guessing") : (wt.TeamOf(s) == wt.TeamOf(wt.Me) && !wt.Party ? "your partner" : WordTable.TeamName[wt.TeamOf(s)] + " team");
                if (wt.Party) role = mineT ? (s == wt.Explainer ? "explains" : "guesses") : "waiting";
                if (tag.role.text != role) tag.role.text = role;
                tag.bg.color = mineT ? new Color(0.55f, 0.38f, 0.10f, 0.92f) : new Color(0.06f, 0.05f, 0.07f, 0.74f);
                var sv = default((string text, float until)); bool sh = !wt.Party && wt.Shouts.TryGetValue(s, out sv) && Time.time < sv.until;
                tag.bub.gameObject.SetActive(sh);
                if (sh && tag.bubTx.text != sv.text) {
                    tag.bubTx.text = sv.text;
                    var le = tag.bubTx.GetComponent<LayoutElement>(); le.preferredWidth = Mathf.Min(360f, tag.bubTx.preferredWidth + 2f);
                }
            }
        }
    }
}
