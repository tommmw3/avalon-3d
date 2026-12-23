using System.IO;
using System.Linq;
using Avalon.Core;
using Avalon.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Avalon.Editor
{
    /// Plays the real game in batch play mode like a person would: presses Start, picks up the role card, flips,
    /// peeks, drops it (physics), then answers every decision through the on-screen buttons until the game ends.
    /// Writes PNGs (camera + UI) and results.txt into -shotDir.
    ///   Unity.exe -batchmode -force-d3d11 -projectPath ... -executeMethod Avalon.Editor.PlayTest.Run -shotDir DIR -logFile ...
    [InitializeOnLoad]
    public static class PlayTest
    {
        const string Key = "avalon.playtest";
        static double _t0, _next; static int _step; static string _dir; static RenderTexture _rt;
        static System.Text.StringBuilder _res = new();

        static PlayTest() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }

        public static void Run() {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-shotDir");
            SessionState.SetString(Key + ".dir", i >= 0 ? args[i + 1] : "playshots");
            SessionState.SetBool(Key, true);
            PlayerPrefs.DeleteKey("avalon.name");
            EditorSceneManager.OpenScene("Assets/Avalon/Scenes/Main.unity");
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Shot(string name) {
            var cam = Camera.main; if (cam == null) return;
            var ov = new System.Collections.Generic.List<Canvas>();   // overlay UI is not in camera renders: hang it on the camera for the shot
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { ov.Add(c); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.02f + 0.001f * (100 - Mathf.Clamp(c.sortingOrder, 0, 99)); }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            foreach (var c in ov) c.renderMode = RenderMode.ScreenSpaceOverlay;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Note($"shot {name}: {GameUI.I?.Labels()}");
        }
        /// the view out of the window: looking up from your seat, straight and to both sides
        static void WindowShots() {
            var cam = Camera.main; if (cam == null) return;
            var keep = cam.transform.rotation;
            VoiceRoom.I?.RenderAllCams(); Tiles();
            var ui = GameUI.I != null ? GameUI.I.GetComponent<Canvas>() : null; if (ui) ui.enabled = false;
            var vr = VoiceRoom.I != null ? VoiceRoom.I.GetComponent<Canvas>() : null; if (vr) vr.enabled = false;
            cam.transform.rotation = Quaternion.Euler(-6f, 0f, 0f); Shot("12_window"); cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f); Shot("12f_street"); { var sl = Object.FindAnyObjectByType<Avalon.Game.StreetLife>(); if (sl) { var car = sl.transform.Find("Car"); var kp = cam.transform.position; var kr = cam.transform.rotation;
                var c0 = car ? car.position : sl.transform.position; cam.transform.position = c0 + new Vector3(-9f, 4f, -9f); cam.transform.LookAt(c0 + Vector3.up); Shot("12g_cars");
                cam.transform.position = c0 + new Vector3(0f, 9f, -22f); cam.transform.LookAt(c0); Shot("12h_road"); cam.transform.SetPositionAndRotation(kp, kr); } }
            cam.transform.rotation = Quaternion.Euler(-4f, -30f, 0f); Shot("12b_window_left");
            cam.transform.rotation = Quaternion.Euler(-4f, 30f, 0f); Shot("12c_window_right");
            var kp0 = cam.transform.position; cam.transform.position = new Vector3(0f, 0.75f, 0.9f); cam.transform.rotation = Quaternion.Euler(4f, 180f, 0f); Shot("12d_behind");
            { var ray = new Ray(cam.transform.position, cam.transform.forward); var hits = new System.Collections.Generic.List<string>();
              foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.bounds.IntersectRay(ray, out float dd)) hits.Add($"{dd:F2} {r.name} [{(r.sharedMaterial ? r.sharedMaterial.name : "-")}] {r.bounds.size:F1}");
              hits.Sort(); Note("behind ray: " + string.Join(" | ", hits.GetRange(0, Mathf.Min(8, hits.Count)))); }
            cam.transform.position = kp0;
            cam.transform.rotation = Quaternion.Euler(0f, 110f, 0f); Shot("12e_side");
            cam.transform.rotation = keep; if (ui) ui.enabled = true; if (vr) vr.enabled = true;
            if (GameUI.I != null) { GameUI.I.ShowSettings(true); Canvas.ForceUpdateCanvases(); Shot("14_settings");
                for (int t = 1; t < 5; t++) { GameUI.I.SettingsTab(t); Canvas.ForceUpdateCanvases(); Shot("14_settings_" + t); }
                GameUI.I.SettingsTab(0); GameUI.I.ShowSettings(false); GfxPrefs.ShowFps = 1; }
        }
        /// each seated character's face, mouth shut then open (13_mouth_<seat>_0/1)
        static void MouthShots(int k) {
            var cam = Camera.main; if (cam == null || SeatedBots.I == null) return;
            var ui = GameUI.I != null ? GameUI.I.GetComponent<Canvas>() : null; if (ui) ui.enabled = false;
            var vr = VoiceRoom.I != null ? VoiceRoom.I.GetComponent<Canvas>() : null; if (vr) vr.enabled = false;
            var kp = cam.transform.position; var kr = cam.transform.rotation; float fov = cam.fieldOfView; cam.fieldOfView = 22f;
            int i = 0;
            foreach (var (mouth, head, root) in SeatedBots.I.Mouths()) {
                i++; var f = root.forward; f.y = 0; f.Normalize();
                var aim = head.position + Vector3.up * 0.02f;
                cam.transform.position = aim + f * 1.1f + Vector3.up * 0.04f; cam.transform.LookAt(aim);
                Shot($"13_mouth_{i}_{k}");
                if (k == 0) Note($"mouth {i}: {(mouth != null ? mouth.Info : "none")}");
            }
            cam.transform.position = kp; cam.transform.rotation = kr; cam.fieldOfView = fov;
            if (ui) ui.enabled = true; if (vr) vr.enabled = true;
        }
        /// each bot's video tile at full size, to check the head framing
        static void Tiles() {
            int i = 0;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include)) {
                if (cam.targetTexture == null || !cam.name.Equals("Cam")) continue;
                cam.Render(); var rt = cam.targetTexture; RenderTexture.active = rt;
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(_dir, $"13_tile_{i++}.png"), t.EncodeToPNG());
            }
        }
        static void Note(string s) { _res.AppendLine($"[{EditorApplication.timeSinceStartup - _t0:F1}s] {s}"); Debug.Log("PLAYTEST " + s); }

        static void Finish(int code) {
            File.WriteAllText(Path.Combine(_dir, "results.txt"), _res.ToString());
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }

        static void Tick() {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (_dir == null) {
                _dir = SessionState.GetString(Key + ".dir", "playshots"); Directory.CreateDirectory(_dir);
                _t0 = now; _next = now + 3; _step = 0;
            }
            var cam = Camera.main;
            if (cam != null && cam.targetTexture == null) { _rt ??= new RenderTexture(1600, 900, 24); cam.targetTexture = _rt; }
            if (now - _t0 > 560) { Note("timeout"); Finish(2); return; }
            if (!_shotBoot && cam != null && LoadingScreen.I != null) { _shotBoot = true; Shot("00_boot"); Note("boot shot at " + (now - _t0).ToString("F2") + "s"); }
            if (now < _next) return;
            var ui = GameUI.I; var gc = GameController.I;
            if (HasArg("-words")) { WordsTest(ui, now); return; }
            if (HasArg("-mini")) { MiniTest(ui, now); return; }
            if (HasArg("-isle")) { IsleTest(ui, now); return; }
            var hands = Object.FindAnyObjectByType<FirstPersonHands>();
            var pres = Object.FindAnyObjectByType<TablePresenter>();
            if (Pre(ui, now)) return;
            switch (_step) {
                case 0: Wait(0.5); break;
                case 1:
                    if (gc == null) gc = Object.FindAnyObjectByType<GameController>();
                    if (gc != null) gc.BotActionDelay = 0.4f;
                    var rc = MyCard().transform.position;
                    foreach (var h in Physics.RaycastAll(rc + Vector3.up, Vector3.down, 3f)) Note($"under role card {rc}: {h.collider.name} y {h.point.y:F3} convex {(h.collider as MeshCollider)?.convex}");
                    Note($"game: {gc?.Game?.PlayerCount} players, phase {gc?.Game?.Phase}, you are {gc?.Game?.Roles[0]}");
                    Shot("02_start");
                    Note("pick up: " + Hands().IsIdle); Hands().Grab(MyCard()); Wait(0.5); break;
                case 2: Shot("02b_slide"); Wait(0.22); break;
                case 3: Shot("02c_tilt"); Wait(0.3); break;
                case 4: Shot("02d_lift"); Wait(1.6); break;
                case 5: Shot("03_holding"); Hands().PeekOn = true; Wait(1.5); break;
                case 6: Shot("04_peek"); Hands().PeekOn = false; Hands().Release(); Wait(0.35); break;
                case 7: Shot("04b_putting_back"); Wait(1.5); break;
                case 8: { var c = MyCard(); Note($"card after put back: pos {c.transform.position} up {c.transform.up} kinematic {c.GetComponent<Rigidbody>().isKinematic}");
                          Shot("04c_put_back"); Note("pick up again: " + Hands().IsIdle); Hands().Grab(MyCard()); Wait(2.3); break; }
                case 9: Hands().Flip(); Wait(1.5); break;
                case 10: Shot("05_flipped"); Note("drop: " + Hands().IsHolding); Hands().DropCard(); Wait(0.25); break;
                case 11: Shot("06_falling"); Wait(2.5); break;
                case 12: {
                    var card = MyCard();
                    var rb = card.GetComponent<Rigidbody>();
                    Note($"card after drop: pos {card.transform.position} up {card.transform.up} sleeping {rb.IsSleeping()} kinematic {rb.isKinematic}");
                    Shot("07_dropped"); Wait(0.5); break;
                }
                default: Play(gc, ui); break;
            }
            if (_step < 13) _step++;
        }

        static FirstPersonHands Hands() => Object.FindAnyObjectByType<FirstPersonHands>();
        static CardBehaviour MyCard() {
            var pres = Object.FindAnyObjectByType<TablePresenter>();
            return pres != null ? pres.RoleCards[0] : Bootstrap.I.MyRoleCard;
        }
        static void Wait(double s) => _next = EditorApplication.timeSinceStartup + s;
        static int _mouthStage; static double _shoutT, _dentT = -1;
        static bool HasArg(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;
        static int _cs, _cMoves, _cShots; static double _cMid; static readonly System.Collections.Generic.HashSet<string> _cSeen = new();
        /// Harbor Isle: menu tab, board, then the test plays your seat (board spots, the on-screen buttons) until someone wins
        static double _wNext, _wPhT; static int _wRound = -1, _wSent; static Avalon.Game.WordTable.Phase _wPh;
        static string ArgStr(string name, string def) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : def; }
        static double _mStart; static int _mPress;
        /// one of the table games: lobby card, a few of my own moves by hand, then the bot plays my seat fast to the end
        static void MiniTest(GameUI ui, double now) {
            if (ui == null || LoadingScreen.I != null) { Wait(0.25); return; }
            var info = Avalon.Game.MiniTable.Find(ArgStr("-mini", "landlords")); var mt = Avalon.Game.MiniTable.I;
            switch (_cs) {
                case 0: ui.TypeName("Maya"); Note("continue: " + ui.Press("Continue")); Wait(2.5); _cs++; return;
                case 1: Note("skip: " + ui.Press("Skip")); Wait(2); _cs++; return;
                case 2: Note("card: " + ui.Press(info.Name)); Wait(0.6); _cs++; return;
                case 3: {
                    for (int i = 0; i < 8; i++) ui.Press("−");
                    for (int i = info.Min; i < ArgInt("-players", info.Def); i++) ui.Press("+");
                    Shot("01_menu"); Note("start: " + ui.Press("Play with computer players")); Wait(3); _cs++; return; }
                case 4: if (mt == null) { Wait(0.5); return; } _mStart = now; Wait(2.5); _cs++; return;
                case 5: Shot("02_start"); Note($"{info.Id} players {mt.N}: {mt.Status}"); _cs++; Wait(0.3); return;
            }
            if (mt == null) { Note("mini table gone"); Finish(3); return; }
            if (mt.Winner >= 0) {
                if (_cs < 20) { Wait(2.5); _cs = 20; return; }
                if (_cs == 20) { Shot("99_over"); Note($"PLAYTEST winner {mt.Winner} {mt.WinText} round {mt.Round}"); for (int s = 0; s < mt.N; s++) Note($"  {mt.Name(s)}: {mt.Score(s)}"); Wait(1); _cs = 21; return; }
                Finish(0); return;
            }
            if (_cs == 6) {   /* a few of my own turns, pressing the primary button like a player would */
                if (mt.MyTurn) {
                    if (_mPress == 0 && _cSeen.Add("myturn")) { Shot("03_my_turn"); Wait(0.3); return; }
                    var a = mt.Acts.FirstOrDefault(x => x.Primary && x.On) ?? mt.Acts.FirstOrDefault(x => x.On);
                    if (a != null) { Note($"press '{a.Label}': " + ui.Press(a.Label.Split('·')[0].Trim())); _mPress++; }
                    else if (now - _mStart > 25) { mt.AutoMe = true; }
                    Wait(1.4);
                    if (_mPress >= 6 || now - _mStart > 70) { Shot("04_after_mine"); mt.AutoMe = true; mt.Speed = 6f; _cs = 7; }
                    return;
                }
                if (now - _mStart > 70) { mt.AutoMe = true; mt.Speed = 6f; _cs = 7; }
                Wait(0.4); return;
            }
            double el = now - _mStart;
            if (el > 100 && _cSeen.Add("mid1")) Shot("05_mid");
            if (el > 170 && _cSeen.Add("mid2")) Shot("06_late");
            if (el > 330) { Shot("98_timeout"); Note($"PLAYTEST winner none (timeout) round {mt.Round}: {mt.Status}"); for (int s = 0; s < mt.N; s++) Note($"  {mt.Name(s)}: {mt.Score(s)}"); Finish(0); return; }
            Wait(0.5);
        }
        static void WordsTest(GameUI ui, double now) {
            if (ui == null || LoadingScreen.I != null) { Wait(0.25); return; }
            var wt = Avalon.Game.WordTable.I;
            switch (_cs) {
                case 0: Shot("00_name"); ui.TypeName("Maya"); Note("continue: " + ui.Press("Continue")); Wait(2.5); _cs++; return;
                case 1: Note("skip: " + ui.Press("Skip")); Wait(2); _cs++; return;
                case 2: Note("tab: " + ui.Press("Word Trail")); if (HasArg("-party")) Note("party: " + ui.Press("Party in the room")); Wait(0.6); _cs++; return;
                case 3: {
                    for (int i = 0; i < 5; i++) ui.Press("−");
                    for (int i = 4; i < ArgInt("-players", 6); i += 2) ui.Press("+");
                    Shot("01_menu"); Note("labels: " + ui.Labels()); Note("start: " + ui.Press("Play with computer players")); Wait(3); _cs++; return; }
                case 4: if (wt == null || wt.Pos == null) { Wait(0.5); return; } wt.RoundLen = 25f; Wait(1.2); _cs++; return;
                case 5: Shot("02_board"); Note($"players {wt.N} teams {wt.T} party {wt.Party}"); _cs++; Wait(0.5); return;
            }
            if (wt == null) { Note("word table gone"); Finish(3); return; }
            var ph = wt.Ph; var role = wt.MyRole;
            if (ph != _wPh) { _wPh = ph; _wPhT = now; }
            double inPh = now - _wPhT;
            if (ph == Avalon.Game.WordTable.Phase.Over) {
                if (_cs == 6) { Wait(2.6); _cs = 7; return; }
                if (_cs == 7) { Shot("99_over"); Note($"winner {wt.Winner} rounds {wt.Rounds} pos {string.Join(",", wt.Pos)}"); Note("menu: " + ui.Press("Main menu")); Wait(2); _cs = 8; return; }
                Shot("99b_menu_after"); Finish(0); return;
            }
            if (ph == Avalon.Game.WordTable.Phase.Ready) {
                if (wt.Rounds >= 5 && wt.Pos.Max() < 26) { for (int t = 0; t < wt.T; t++) wt.Pos[t] = 26 + t; Note("moved pawns near the finish"); }
                if (role == Avalon.Game.WordTable.Role.Watch) { if (inPh > 0.6 && _cSeen.Add("watchready")) Shot("03_watch_ready"); Wait(0.3); return; }
                if (inPh < 1.0) { Wait(0.3); return; }
                if (_cSeen.Add("ready_" + role)) { Shot("03_ready_" + role); Wait(0.3); return; }
                Note($"round {wt.Rounds + 1}: role {role}, start: " + ui.Press("Start the round")); _wSent = 0; Wait(0.5); return;
            }
            if (ph == Avalon.Game.WordTable.Phase.Play) {
                if (role == Avalon.Game.WordTable.Role.Watch) {
                    if (inPh > 5.5 && _cSeen.Add("watch" + wt.Rounds)) { Shot("05_watch_" + wt.Rounds); Note($"watch: {wt.Got}/{wt.Done.Count}, skip ahead: " + ui.Press("Skip ahead")); }
                    Wait(0.4); return;
                }
                if (now < _wNext) { Wait(0.2); return; }
                if (role == Avalon.Game.WordTable.Role.Guess) {
                    if (wt.Heard.Count < 2) { Wait(0.3); return; }
                    if (_cSeen.Add("guess")) { Shot("04_guess"); }
                    string g = (_wSent % 4 == 1) ? "banana" : wt.Cur.W;
                    Note($"guess '{g}' for '{wt.Cur.W}'"); ui.WSubmit(true, g); _wSent++; _wNext = now + 1.6;
                    if (_wSent == 2) Shot("04b_guess_wrong");
                } else if (role == Avalon.Game.WordTable.Role.Explain) {
                    if (_cSeen.Add("explain0")) { Shot("04_explain"); _wNext = now + 0.5; return; }
                    string c = _wSent == 0 ? "it is a " + wt.Cur.W : wt.Cur.Clues[_wSent % wt.Cur.Clues.Length];
                    Note($"clue '{c}' for '{wt.Cur.W}'"); ui.WSubmit(false, c); _wSent++; _wNext = now + 2.4;
                    if (_wSent == 3) { Wait(1.9); _cSeen.Add("explainShotDue"); return; }
                    if (_cSeen.Contains("explainShotDue") && _cSeen.Add("explain1")) Shot("04b_explain_answer");
                } else if (role == Avalon.Game.WordTable.Role.Party) {
                    if (_cSeen.Add("party")) Shot("04_party");
                    if (_wSent++ % 3 == 2) ui.Press("Skip"); else ui.Press("Got it"); _wNext = now + 1.2;
                }
                Wait(0.2); return;
            }
            if (ph == Avalon.Game.WordTable.Phase.Summary) {
                if (role == Avalon.Game.WordTable.Role.Watch) { Wait(0.3); return; }
                if (inPh > 1.0 && _cSeen.Add("sum" + wt.Rounds)) { Shot("06_summary_" + wt.Rounds); Note($"summary: net {wt.Net}, continue: " + ui.Press("Continue")); }
                Wait(0.3); return;
            }
            if (ph == Avalon.Game.WordTable.Phase.Move && inPh > 0.5 && _cSeen.Add("move")) Shot("07_move");
            Wait(0.25);
        }
        static void IsleTest(GameUI ui, double now) {
            if (ui == null || LoadingScreen.I != null) { Wait(0.25); return; }
            var it = IsleTable.I;
            switch (_cs) {
                case 0: Shot("00_name"); ui.TypeName("Maya"); Note("continue: " + ui.Press("Continue")); Wait(2.5); _cs++; return;
                case 1: Note("skip: " + ui.Press("Skip")); Wait(2); _cs++; return;
                case 2: Note("tab: " + ui.Press("Harbor Isle")); if (HasArg("-random")) Note("random: " + ui.Press("Random island")); Wait(0.6); _cs++; return;
                case 3: {
                    for (int i = 0; i < 10; i++) ui.Press("−");
                    for (int i = 3; i < Mathf.Clamp(ArgInt("-players", 4), 3, 4); i++) ui.Press("+");
                    Shot("01_menu"); Note("start: " + ui.Press("Play with computer players")); Wait(3); _cs++; return; }
                case 4: if (it == null || it.G == null) { Wait(0.5); return; } Wait(3); _cs++; return;
                case 5: Shot("02_board"); Note($"players {it.G.N}, beginner {it.Beginner}, spots {it.SpotCount}"); _cMid = now + 30; Wait(0.5); _cs++; return;
            }
            if (it == null || it.G == null) { Note("isle table gone"); Finish(3); return; }
            var g = it.G; int me = it.Me;
            if (g.Wait == Avalon.Core.IsleWait.Over) {
                if (_cs == 6) { Wait(2.5); _cs = 7; return; }
                if (_cs == 7) { Shot("99_over"); Note($"winner {g.Winner} turn {g.Turn} points {string.Join(",", Enumerable.Range(0, g.N).Select(x => g.Points(x, true)))} my moves {_cMoves}"); Note("menu: " + ui.Press("Main menu")); Wait(2); _cs = 8; return; }
                Shot("99b_menu_after"); Finish(0); return;
            }
            if (g.Turn > 3 && it.Speed < 3f) it.Speed = 3f;
            if (now > _cMid && _cShots < 5) { _cShots++; _cMid = now + 40; Shot("04_mid_" + _cShots); Note($"mid {_cShots}: turn {g.Turn} wait {g.Wait} pts {string.Join(",", Enumerable.Range(0, g.N).Select(x => g.Points(x, true)))}"); }
            if (_cSeen.Contains("rolled") && !_cSeen.Contains("dice") && Time.time > it.LastRollT + 1.6f) { _cSeen.Add("dice"); Shot("05_dice"); Note($"dice shot: {g.D1}+{g.D2} = {it.LastSum}"); }
            bool mine = g.WaitingOn == me && it.MyTurn;
            if (!mine) { Wait(0.3); return; }
            if (g.Wait == Avalon.Core.IsleWait.SetupSettlement && _cSeen.Add("setup")) { Shot("03_setup_spots"); Note($"setup spots {it.SpotCount}"); Wait(0.5); return; }
            if (g.Wait == Avalon.Core.IsleWait.Discard && _cSeen.Add("discard")) { Shot("06_discard"); Wait(0.5); return; }
            if (g.Wait == Avalon.Core.IsleWait.Steal && _cSeen.Add("steal")) { Shot("07_steal"); Wait(0.5); return; }
            if (g.Wait == Avalon.Core.IsleWait.Main && !_cSeen.Contains("trade") && g.Hands[me].Sum() >= 3) {
                if (!_cSeen.Contains("tradeOpen")) { _cSeen.Add("tradeOpen"); Note("trade: " + ui.Press("Trade")); Wait(0.6); return; }
                _cSeen.Add("trade"); Shot("08_trade"); Note("close: " + ui.Press("Close")); Wait(0.4); return;
            }
            if (g.Wait == Avalon.Core.IsleWait.Main && _cSeen.Add("main")) { Shot("09_main"); Wait(0.3); return; }
            var m = Avalon.Core.IsleBot.Decide(g, me, new System.Random(_cMoves + 7));
            bool ok = m.A switch {
                Avalon.Core.IsleBot.Act.Setup => it.HSpot(1, m.Index),
                Avalon.Core.IsleBot.Act.SetupRoad => it.HSpot(0, m.Index),
                Avalon.Core.IsleBot.Act.Roll => ui.Press("Roll dice"),
                Avalon.Core.IsleBot.Act.Discard => it.HDiscard(m.Cards),
                Avalon.Core.IsleBot.Act.Robber => it.HSpot(3, m.Index),
                Avalon.Core.IsleBot.Act.Steal => it.HSteal(m.Target),
                Avalon.Core.IsleBot.Act.Build => it.HSpot(m.Kind, m.Index),
                Avalon.Core.IsleBot.Act.BuyDev => ui.Press("Buy a card"),
                Avalon.Core.IsleBot.Act.Knight => it.HKnight(),
                Avalon.Core.IsleBot.Act.Roads => it.HRoads(),
                Avalon.Core.IsleBot.Act.Plenty => it.HPlenty(m.R1, m.R2),
                Avalon.Core.IsleBot.Act.Monopoly => it.HMonopoly(m.R1),
                Avalon.Core.IsleBot.Act.Bank => it.HBank(m.R1, m.R2),
                _ => ui.Press("End turn"),
            };
            if (m.A == Avalon.Core.IsleBot.Act.Roll && ok) _cSeen.Add("rolled");
            _cMoves++;
            if (!ok) { Note($"press failed: {m.A} wait {g.Wait} | {ui.Labels()}"); if (g.Wait == Avalon.Core.IsleWait.Main) it.HEnd(); }
            Wait(0.35);
        }
        static int ArgInt(string name, int def) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out var v) ? v : def; }
        /// the whole table from behind your chair, then a close look at the newest dent
        static void TableShots() {
            var cam = Camera.main; if (cam == null) return;
            var kp = cam.transform.position; var kr = cam.transform.rotation; float kf = cam.fieldOfView;
            cam.transform.position = new Vector3(0f, 1.25f, -2.55f); cam.transform.LookAt(new Vector3(0f, -0.25f, 0.45f)); cam.fieldOfView = 62f; Shot("15_wide");
            var p = SlamFx.LastPos;
            cam.transform.position = p + new Vector3(0.05f, 0.32f, -0.26f); cam.transform.LookAt(p); cam.fieldOfView = 45f; Shot("15_dent");
            cam.transform.SetPositionAndRotation(kp, kr); cam.fieldOfView = kf;
            Note($"table x {SeatedBots.TopX:F2} z1 {SeatedBots.TopZ1:F2} dents {GameObject.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.name == "SlamDent")} tags {(GameUI.I != null ? GameUI.I.KnowTagsShown + " " + GameUI.I.KnowTagsDebug : "-")}");
        }
        static int _votesSeen; static bool _shotMap; static bool _shotProposal, _shotVote, _shotMission, _shotFlip, _shotCards, _shotPick, _overSeen;
        static int _pre; static double _preT;
        static double _revSeen = -1;
        /// name entry -> rules trailer (skipped) -> menu -> shuffle, deal and the "this is your card" reveal
        static bool _shotLoad, _shotBoot;
        static bool Pre(GameUI ui, double now) {
            if (ui == null || LoadingScreen.I != null) { Wait(0.25); return true; }
            if (!_shotLoad) { _shotLoad = true; var ls = LoadingScreen.Show(); ls.Freeze(0.62f, 1); Shot("00a_loading"); Object.DestroyImmediate(ls.gameObject); GfxPrefs.ShowFps = 1; }
            switch (_pre) {
                case 0: Shot("00_name"); ui.TypeName("Maya"); Note("continue: " + ui.Press("Continue")); _preT = now; Wait(2.5); break;
                case 1: Shot("00b_trailer_shuffle"); Wait(4); break;
                case 2: Shot("00c_trailer_deal"); Wait(6); break;
                case 3: Shot("00d_trailer_reveal"); Wait(10); break;
                case 4: Shot("00e_trailer_table"); Wait(12); break;
                case 5: Shot("00f_trailer_later"); Note("skip: " + ui.Press("Skip")); Wait(2); break;
                case 6: Shot("01_menu"); for (int pp = 0, np = Mathf.Clamp(ArgInt("-players", 6), 5, 10) - 5; pp < np; pp++) ui.Press("+"); Note("start: " + ui.Press("Play with computer players")); _preT = now; Wait(1.5); break;
                case 7: Shot("02a_shuffle"); Wait(3); break;
                case 8: Shot("02b_deal"); Wait(0.5); break;
                case 9:
                    if (TableShow.I == null || TableShow.I.Now != TableShow.Stage.Reveal) { Wait(0.3); if (now - _preT > 60) { Note("no reveal"); _pre++; } return true; }
                    if (_revSeen < 0) { _revSeen = now; Wait(1.2); return true; }
                    Shot("02r_reveal"); Note("got it: " + ui.Press("Got it")); Wait(0.75); break;
                case 10: Note("leader at play " + (GameController.I ? GameController.I.Game.LeaderSeat : -9) + " stage " + (TableShow.I ? TableShow.I.Now.ToString() : "-")); Wait(0.1); break;
                default: return false;
            }
            _pre++; return true;
        }

        static int _shufShots; static int _probe, _viewStage; static bool _shotRow;
        static int _ribbonShots;
        static void Play(GameController gc, GameUI ui) {
            var rb = GameObject.Find("TurnRibbon");
            if (rb && _ribbonShots < 2) { var tx = rb.GetComponentInChildren<UnityEngine.UI.Text>(); Note("ribbon: " + (tx ? tx.text : "?") + " leader " + gc.Game.LeaderSeat); Shot("02t_ribbon_" + _ribbonShots++); }
            var g = gc.Game; Wait(0.3);
            if (_shoutT > 0 && ((TableBang.LastAt > 0 && Time.time - TableBang.LastAt > 0.14f) || EditorApplication.timeSinceStartup - _shoutT > 4)) { _shoutT = -1; Shot("13s_shout"); Note($"bang at {TableBang.LastAt}"); _dentT = EditorApplication.timeSinceStartup; }
            if (_dentT > 0 && EditorApplication.timeSinceStartup - _dentT > 2.2) { _dentT = -1; TableShots(); }
            var bn = TableShow.I != null ? TableShow.I.Banner ?? "" : "";
            if (!_shotPick && bn.Contains("picks the team")) { _shotPick = true; Shot("08b_team_tokens"); }
            if (_probe == 1) { _probe = 2; Shot("09a_my_vote"); }   // TEMP probe: hands laying votes
            if (_probe >= 2 && _probe < 6 && g.Phase == Phase.TeamVote) { var c = Camera.main; var k = c.transform.rotation; c.transform.rotation = Quaternion.Euler(14f, 0f, 0f); GameUI.I?.TagsNow(); Note("tags: " + GameUI.I?.KnowTagsShown + " " + GameUI.I?.KnowTagsDebug); Note("crown: " + GameUI.I?.CrownDebug); Note("plates: " + GameUI.I?.PlatesShown); Shot("09c_bots_" + _probe); c.transform.rotation = k; _probe++; }
            if (_probe < 9 && bn.StartsWith("Everyone flips")) { _probe = 9; var c = Camera.main; var k = c.transform.rotation; c.transform.rotation = Quaternion.Euler(14f, 0f, 0f); Shot("09d_tokens"); c.transform.rotation = k; }
            if (_shufShots < 6 && TableShow.Mixer >= 0 && SeatedBots.I != null && SeatedBots.I.HandOf(TableShow.Mixer) != null) {   // the paws shuffling, close up
                float e = Time.time - TableShow.MixerT;
                if (e > 0.9f + (_shufShots % 2) * 1.1f && e < 3.2f && (_shufShots % 2 == 1 || e < 1.8f)) {
                    var c = Camera.main; var k = c.transform.rotation; var kp = c.transform.position; var hp = SeatedBots.I.HandOf(TableShow.Mixer).position;
                    var dir = new Vector3(-hp.x, 0f, -hp.z).normalized; c.transform.position = hp + dir * 1.0f + Vector3.up * 0.65f; c.transform.LookAt(hp - Vector3.up * 0.03f);   // across the table from the paws
                    Shot("18_shuffle_" + _shufShots++); c.transform.position = kp; c.transform.rotation = k; }
            }
            if (_probe == 9 && bn.Contains("shuffle")) { _probe = 10; var c = Camera.main; var k = c.transform.rotation; c.transform.rotation = Quaternion.Euler(14f, 0f, 0f); Shot("10a_mixer"); c.transform.rotation = k; }
            if (!_shotRow && bn.Contains(" approve, ") && !bn.StartsWith("0 approve, 0")) { _shotRow = true; var c = Camera.main; var k = c.transform.rotation; c.transform.rotation = Quaternion.Euler(16f, 0f, 0f); Shot("09e_reveal_row"); c.transform.rotation = k; }
            if (_shotPick && _viewStage < 19 && g.Phase != Phase.GameOver) {   // camera views, paws, the slam, the Esc menu
                var c = Camera.main; var fph = Object.FindObjectOfType<FirstPersonHands>();
                switch (_viewStage++) {
                    case 0: CamView.View = 1; Wait(0.4); return;
                    case 1: Shot("15a_view_behind"); CamView.View = 2; Wait(0.4); return;
                    case 2: Shot("15b_view_table"); CamView.View = 0; Wait(0.4); return;
                    case 3: { var k = c.transform.rotation; c.transform.rotation = Quaternion.Euler(38f, 0f, 0f); Shot("15c_paws"); var kp = c.transform.position; var sh = SeatedBots.SelfShoulder; c.transform.position = sh + new Vector3(1.3f, 0.25f, 0.45f); c.transform.LookAt(sh + new Vector3(0f, -0.35f, 0.3f)); Shot("15e_self_side"); c.transform.position = kp; { float fv = c.fieldOfView; c.transform.rotation = Quaternion.LookRotation(new Vector3(-4f, -6.8f, 30f)); Shot("15f_street"); var ep = c.transform.position; c.transform.position = ep + new Vector3(2f, -2.5f, 17f); c.fieldOfView = 55f; c.transform.rotation = Quaternion.LookRotation(new Vector3(-6f, -4f, 13f)); Shot("15g_street_zoom"); c.transform.rotation = Quaternion.LookRotation(new Vector3(14f, -4f, 13f)); Shot("15h_street_right"); c.transform.position = ep; c.fieldOfView = fv; } c.transform.rotation = k; Note("self " + SeatedBots.SelfInfo + " cam " + c.transform.position.ToString("F2")); fph?.Slam(); Wait(0.32); return; }
                    case 4: { var k = c.transform.rotation; c.transform.rotation = Quaternion.Euler(36f, 0f, 0f); Shot("15d_slam"); Note("slam " + SeatedBots.SelfInfo); c.transform.rotation = k; Wait(1.2); return; }
                    case 5:
                        if (GameUI.I != null) {
                            GameUI.I.ShowPause(true); Canvas.ForceUpdateCanvases(); Shot("16a_pause");
                            GameUI.I.ShowConfirm(true); Canvas.ForceUpdateCanvases(); Shot("16b_confirm");
                            GameUI.I.ShowCredits(); Canvas.ForceUpdateCanvases(); Shot("16c_credits");
                            GameUI.I.ShowPause(false); GameUI.I.ShowSettings(true); Canvas.ForceUpdateCanvases(); Shot("16d_settings"); GameUI.I.ShowSettings(false);
                        }
                        Wait(0.3); return;
                    case 6: case 8: case 10: case 12: case 14: case 16: {   // the same seat as each of the six opening animals: each one's own paws
                        Avalon.Game.Cast.MineOverride = Avalon.Game.Cast.Openers[(_viewStage - 7) / 2]; SeatedBots.I.Rebuild(); Wait(0.6); return; }
                    case 7: case 9: case 11: case 13: case 15: case 17: {
                        var id = Avalon.Game.Cast.Mine; var k = c.transform.rotation; var kp = c.transform.position;
                        c.transform.rotation = Quaternion.Euler(38f, 0f, 0f); Shot("17_paws_" + id);
                        var sh = SeatedBots.SelfShoulder; c.transform.position = sh + new Vector3(1.3f, 0.25f, 0.45f); c.transform.LookAt(sh + new Vector3(0f, -0.35f, 0.3f)); Shot("17s_side_" + id);
                        c.transform.position = kp; c.transform.rotation = k; Note("paws " + id + " " + SeatedBots.SelfInfo); Wait(0.2); return; }
                    case 18: Avalon.Game.Cast.MineOverride = null; SeatedBots.I.Rebuild(); Wait(0.6); return;
                }
            }
            if (!_shotFlip && bn.StartsWith("Team ")) { _shotFlip = true; Shot("09b_vote_flip"); }
            if (!_shotCards && bn.StartsWith("Card ")) { _shotCards = true; Shot("10b_mission_cards"); }
            var names = Enumerable.Range(0, g.PlayerCount).Select(x => x == 0 ? "You" : GameController.NameOf(x)).ToList();
            if (g.Phase == Phase.GameOver && !_overSeen) { _overSeen = true; Wait(6); return; }
            if (g.Phase == Phase.GameOver && _mouthStage == 0) { Shot("99_game_over"); if (GameUI.I != null) { GameUI.I.ShowHistory(true); Canvas.ForceUpdateCanvases(); Shot("98_history"); GameUI.I.ShowHistory(false); } Jaw.Hold = 1f; _mouthStage = 1; Wait(0.6); return; }
            if (g.Phase == Phase.GameOver && _mouthStage == 1) { MouthShots(1); Jaw.Hold = 0f; _mouthStage = 2; Wait(0.6); return; }
            if (g.Phase == Phase.GameOver) { MouthShots(0); Jaw.Hold = -1f; WindowShots(); Note($"winner {g.Winner}, missions {string.Join(",", g.Missions.Select(m => m.Succeeded))}"); Finish(0); return; }
            if (g.Phase == Phase.TeamProposal && g.LeaderSeat == 0) {
                int need = g.CurrentMissionTeamSize();
                var labels = ui.Labels().Split('|').Select(l => l.Trim()).ToList();
                int on = labels.Count(l => l.StartsWith("✔"));
                if (on < need) { var next = labels.FirstOrDefault(l => names.Contains(l)); if (next != null) ui.Press(next); }
                else { if (!_shotProposal) { _shotProposal = true; Shot("08_you_lead"); } Note("propose: " + ui.Press("Propose team")); }
            } else if (g.Phase == Phase.TeamVote && ui.Labels().Contains("Approve")) {
                if (!_shotVote) { _shotVote = true; Shot("09_vote"); }
                if (_votesSeen == 1 && _shoutT == 0 && VoiceRoom.I != null) { _shoutT = EditorApplication.timeSinceStartup; VoiceRoom.I.Shout(0); VoiceRoom.I.Shout(2); }
                if (++_votesSeen == 3 && !_shotMap && GameUI.I != null) {
                    _shotMap = true; GameUI.I.ShowHistory(true); Hands().Settle(30); Canvas.ForceUpdateCanvases(); Shot("12m_map_rising");
                    Hands().Settle(150); Canvas.ForceUpdateCanvases(); Shot("12m_map"); Note(Hands().MapInfo());
                    GameUI.I.ShowHistory(false); Hands().Settle(150);
                }
                ui.Press("Approve"); if (_probe == 0) _probe = 1;
            } else if (g.Phase == Phase.Mission && ui.Labels().Contains("Success")) {
                if (!_shotMission) { _shotMission = true; Shot("10_mission"); }
                ui.Press(ui.Labels().Contains("Fail") ? "Fail" : "Success");
            } else if ((g.Phase == Phase.Assassination || g.Phase == Phase.LadyOfTheLake) && names.Skip(1).Any(n => ui.Labels().Contains(n))) {
                var lb = ui.Labels().Split('|').Select(l => l.Trim()).ToList();
                Shot("11_" + g.Phase); Note("target: " + ui.Press(lb.First(l => names.Skip(1).Contains(l))));
            }
        }
    }
}
