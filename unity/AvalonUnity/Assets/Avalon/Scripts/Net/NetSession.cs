using System;
using System.Collections.Generic;
using System.Linq;
using Avalon.Core;
using Avalon.Net;
using UnityEngine;

namespace Avalon.Game
{
    /// Online rooms for real people. One player hosts: their game is the referee (it checks every move, runs the
    /// computer players for empty seats and numbers every move). Everyone joins with a five-letter room code; the
    /// host's moves arrive in order and each player's own copy of the game applies them, so every screen shows the
    /// same table while each player sees only their own secrets. Messages go through a free public MQTT broker
    /// (see Mqtt.cs), so nobody needs an account or port forwarding.
    ///
    /// Topics, under avalon3d/v1/rooms/CODE:  /r  the room list (retained)   /h  host to players   /c  players to host
    public class NetSession : MonoBehaviour
    {
        public enum Kind { Off, Host, Client }
        public static NetSession I;
        public static bool InRoom => I != null && I.Mode != Kind.Off;
        public static bool IsClientGame => I != null && I.Mode == Kind.Client && I.InGame;
        public static bool IsHostGame => I != null && I.Mode == Kind.Host && I.InGame;

        public class Member { public string Cid, Name; public int Seat; public float LastSeen; public bool Online = true; }

        public Kind Mode = Kind.Off;
        public string Code = "", MyName = "", MyCid;
        public int MySeat, Players = 5, Seed;
        public bool InGame, AutoBot;
        public int AutoStartAt;                     // test runs: the host starts once this many people are in
        public string Status = "";
        public readonly List<Member> Members = new();
        public event Action Changed;

        Mqtt _m; string _base; bool _wasConnected, _joinedOk;
        readonly List<(string topic, string msg)> _inbox = new();
        readonly List<string> _acts = new();                      // every move of this game, in order (host keeps all)
        readonly SortedDictionary<int, string> _pending = new();  // moves waiting for the local game (client)
        int _nextSeq; float _lastPing, _lastLobby, _lastHost, _askedSync, _joinAt;
        Bot _bot; float _botAt, _statusAt; int _botSeq = -1;

        const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public static NetSession Ensure() {
            if (I != null) return I;
            var go = new GameObject("NetSession"); DontDestroyOnLoad(go);
            I = go.AddComponent<NetSession>();
            I.MyCid = Guid.NewGuid().ToString("N").Substring(0, 12);
            I.MyName = PlayerPrefs.GetString("avalon.name", "Player " + UnityEngine.Random.Range(10, 99));
            return I;
        }

        public static string NameOf(int seat) {
            if (!InRoom || !I.InGame) return null;
            var m = I.Members.FirstOrDefault(x => x.Seat == seat);
            return m == null ? null : m.Online ? m.Name : m.Name + " (away)";
        }
        public static bool IsHumanSeat(int seat) => InRoom && I.InGame && I.Members.Any(x => x.Seat == seat);

        /// Command-line rooms for test runs: -host [-room CODE] [-players N] [-startat N] | -join CODE, plus -name X, -autobot.
        public static void FromArgs() {
            var a = Environment.GetCommandLineArgs();
            string Arg(string k) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
            bool host = a.Contains("-host"); string join = Arg("-join");
            if (!host && join == null) return;
            var s = Ensure();
            if (Arg("-name") != null) s.MyName = Clean(Arg("-name"));
            s.AutoBot = a.Contains("-autobot"); if (s.AutoBot) Avalon.Game.TableShow.AutoAck = true;
            if (int.TryParse(Arg("-players"), out int p)) s.Players = Mathf.Clamp(p, 5, 10);
            if (int.TryParse(Arg("-startat"), out int st)) s.AutoStartAt = st;
            if (host) s.Host(Arg("-room")); else s.Join(join);
        }

        public static string Clean(string s) {
            s = new string((s ?? "").Where(ch => ch != '|' && ch != ':' && ch != ',' && ch != ';' && !char.IsControl(ch)).ToArray()).Trim();
            if (s.Length > 16) s = s.Substring(0, 16);
            return s.Length == 0 ? "Player" : s;
        }

        // ------------------------------------------------------------------ open / close
        public void Host(string code = null) {
            Leave();
            Mode = Kind.Host;
            Code = string.IsNullOrEmpty(code) ? NewCode() : code.ToUpperInvariant();
            Members.Clear(); Members.Add(new Member { Cid = MyCid, Name = MyName, Seat = 0, LastSeen = Time.time });
            MySeat = 0; InGame = false;
            Open(); _m.Subscribe(_base + "/c");
            Status = "Connecting…"; Changed?.Invoke();
        }

        public void Join(string code) {
            Leave();
            Mode = Kind.Client; Code = (code ?? "").Trim().ToUpperInvariant(); InGame = false; _joinedOk = false;
            Members.Clear();
            Open(); _m.Subscribe(_base + "/r"); _m.Subscribe(_base + "/h");
            _lastHost = Time.time;
            Status = "Connecting…"; Changed?.Invoke();
        }

        public void Leave() {
            if (_m != null) {
                if (Mode == Kind.Host) { _m.Publish(_base + "/r", "", true); _m.Publish(_base + "/h", "end"); }
                else if (Mode == Kind.Client) _m.Publish(_base + "/c", $"leave|{MyCid}");
                _m.Dispose(); _m = null;
            }
            Mode = Kind.Off; InGame = false; Members.Clear(); _acts.Clear(); _pending.Clear(); Status = "";
            Changed?.Invoke();
        }

        void OnApplicationQuit() => Leave();

        void Open() {
            _base = "avalon3d/v1/rooms/" + Code;
            _m = new Mqtt("av3d-" + MyCid + "-" + UnityEngine.Random.Range(1000, 9999));
            _wasConnected = false;
            PlayerPrefs.SetString("avalon.name", MyName);
        }

        static string NewCode() { var r = new System.Random(); return new string(Enumerable.Range(0, 5).Select(_ => Alphabet[r.Next(Alphabet.Length)]).ToArray()); }

        // ------------------------------------------------------------------ every frame
        void Update() {
            if (_m == null) return;
            _inbox.Clear(); _m.Poll(_inbox);
            bool up = _m.Connected;
            if (up != _wasConnected) {
                _wasConnected = up;
                if (up) {
                    Status = Mode == Kind.Host ? "Room open. Share the code with your friends." : "Connected. Joining the room…";
                    if (Mode == Kind.Host) PublishLobby();
                    if (Mode == Kind.Client) { _joinAt = 0; if (InGame) AskSync(); }
                    Log($"online: connected to {_m.Broker}, room {Code}");
                } else { Status = "Connection lost, reconnecting…"; Log("online: connection lost " + _m.LastError); }
                Changed?.Invoke();
            }
            foreach (var (topic, msg) in _inbox) {
                try { if (Mode == Kind.Host) HostReceive(msg); else ClientReceive(topic, msg); }
                catch (Exception e) { Log("online: bad message " + e.Message); }
            }
            if (!up) return;
            if (Mode == Kind.Host) HostTick(); else ClientTick();
            if (InGame && Time.time > _statusAt) {
                _statusAt = Time.time + 10; var g = GameController.I != null ? GameController.I.Game : null;
                Log($"online: status {Mode} phase {g?.Phase} moves {(Mode == Kind.Host ? _acts.Count : _nextSeq)} waiting {_pending.Count} humans [{string.Join(",", GameController.I?.HumanSeats ?? new List<int>())}]");
            }
        }

        static void Log(string s) => Debug.Log("[Avalon] " + s);

        // ------------------------------------------------------------------ host
        void HostReceive(string msg) {
            var p = msg.Split('|');
            var who = p.Length > 1 ? Members.FirstOrDefault(x => x.Cid == p[1]) : null;
            switch (p[0]) {
                case "join":
                    if (BannedFor(p[1], p.Length > 2 ? p[2] : "") is float wait && wait > 0) {
                        _m.Publish(_base + "/h", $"nope|{p[1]}|ban|{Mathf.CeilToInt(wait / 60f)}"); return;
                    }
                    if (who == null) {
                        if (InGame || Members.Count >= Players) { _m.Publish(_base + "/h", $"nope|{p[1]}"); return; }
                        int seat = Enumerable.Range(0, Players).First(s => Members.All(x => x.Seat != s));
                        who = new Member { Cid = p[1], Name = Clean(p[2]), Seat = seat };
                        Members.Add(who); Log($"online: {who.Name} joined seat {seat}");
                    }
                    who.Name = Clean(p[2]); who.LastSeen = Time.time; SetOnline(who, true);
                    PublishLobby(); if (InGame) SendFull();
                    Changed?.Invoke();
                    if (!InGame && AutoStartAt > 0 && Members.Count >= AutoStartAt) Invoke(nameof(HostStartGame), 1.5f);
                    break;
                case "ping": if (who != null && BannedFor(who.Cid, who.Name) == null) { who.LastSeen = Time.time; SetOnline(who, true); } break;
                case "sync": if (who != null) { who.LastSeen = Time.time; SendFull(); } break;
                case "talk": if (who != null && InGame && p.Length > 2 && float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tl)) { Heard(who.Seat, tl); _m.Publish(_base + "/h", $"talk|{who.Seat}|{p[2]}"); } break;
                case "leave":
                    if (who == null) break;
                    if (InGame) SetOnline(who, false); else Members.Remove(who);
                    PublishLobby(); Changed?.Invoke(); break;
                case "req":
                    if (who == null || !InGame || !int.TryParse(p[2], out int rs) || rs != who.Seat) break;
                    who.LastSeen = Time.time;
                    var gc = GameController.I;
                    if (gc != null && gc.Game != null) {
                        var a = ParseAct(p[3]);
                        if (!gc.Exec(a.seat, a.k, a.arg, a.team)) Log($"online: refused move {p[3]} from {who.Name}");
                    }
                    break;
            }
        }

        // ---------- the host (party leader) can remove a player, or time them out for 15 minutes.
        // A timeout is kept by connection id and by name (a new launch gets a new id), and refuses every join until it ends.
        readonly Dictionary<string, float> _bans = new();
        public const float TimeoutSeconds = 15 * 60;
        float? BannedFor(string cid, string name) {
            float now = Time.realtimeSinceStartup, best = 0;
            foreach (var key in new[] { "id:" + cid, "name:" + (name ?? "").Trim().ToLowerInvariant() })
                if (_bans.TryGetValue(key, out var until) && until > now) best = Mathf.Max(best, until - now);
            return best > 0 ? best : null;
        }
        public void Kick(string cid, bool timeout) {
            if (Mode != Kind.Host || cid == MyCid) return;
            var who = Members.FirstOrDefault(x => x.Cid == cid); if (who == null) return;
            if (timeout) {
                float until = Time.realtimeSinceStartup + TimeoutSeconds;
                _bans["id:" + cid] = until; _bans["name:" + who.Name.Trim().ToLowerInvariant()] = until;
            }
            _m?.Publish(_base + "/h", $"kick|{cid}|{(timeout ? 15 : 0)}");
            Log($"online: host {(timeout ? "timed out" : "removed")} {who.Name}");
            if (InGame) SetOnline(who, false); else Members.Remove(who);
            PublishLobby(); Changed?.Invoke();
        }

        void SetOnline(Member m, bool on) {
            if (m.Online == on) return;
            m.Online = on; Log($"online: {m.Name} is now {(on ? "online" : "away")}");
            var gc = GameController.I;
            if (InGame && gc != null && m.Seat != MySeat) {
                if (on) { if (!gc.HumanSeats.Contains(m.Seat)) gc.HumanSeats.Add(m.Seat); }
                else gc.HumanSeats.Remove(m.Seat);
                gc.Say(on ? $"{m.Name} is back." : $"{m.Name} left; a computer player takes the seat until they return.");
            }
            PublishLobby(); Changed?.Invoke();
        }

        void HostTick() {
            if (Time.time - _lastLobby > 10) PublishLobby();
            foreach (var m in Members) if (m.Cid != MyCid && m.Online && Time.time - m.LastSeen > 30) SetOnline(m, false);
        }

        string Roster() => string.Join(",", Members.Select(m => $"{m.Cid}:{m.Name}:{m.Seat}:{(m.Online ? 1 : 0)}"));
        void PublishLobby() { _lastLobby = Time.time; _m?.Publish(_base + "/r", $"lobby|{Players}|{(InGame ? 1 : 0)}|{Seed}|{Roster()}", true); }
        void SendFull() => _m.Publish(_base + "/h", $"full|{Seed}|{Players}|{Roster()}|{string.Join(";", _acts)}");

        public void SetPlayers(int n) {
            if (Mode != Kind.Host || InGame) return;
            Players = Mathf.Clamp(Mathf.Max(n, Members.Count), 5, 10); PublishLobby(); Changed?.Invoke();
        }

        public void HostStartGame() {
            if (Mode != Kind.Host || _m == null) return;
            Seed = UnityEngine.Random.Range(1, 1_000_000);
            _acts.Clear(); InGame = true;
            foreach (var m in Members) m.LastSeen = Time.time;
            _m.Publish(_base + "/h", $"start|{Seed}|{Players}|{Roster()}");
            PublishLobby();
            StartLocal();
            Changed?.Invoke();
        }

        /// Called by the GameController after every move it makes, so all players apply it too.
        public void BroadcastAct(int seat, char k, int arg, int[] team) {
            var a = $"{seat},{k},{arg},{string.Join("-", team ?? Array.Empty<int>())}";
            _acts.Add(a);
            _m?.Publish(_base + "/h", $"act|{_acts.Count - 1}|{a}");
        }
        // how loud each real player is talking right now, so their character's mouth moves for everyone
        static readonly float[] _talk = new float[16], _talkAt = new float[16];
        static readonly float[] _shoutAt = Enumerable.Repeat(-9f, 16).ToArray();
        // a level above 1 means "shouting": the rest is the mouth opening
        static void Heard(int seat, float lvl) { if (seat < 0 || seat >= _talk.Length) return; if (lvl > 1.001f) { _shoutAt[seat] = Time.time; lvl -= 1f; } _talk[seat] = Mathf.Clamp01(lvl); _talkAt[seat] = Time.time; }
        public static float ShoutAt(int seat) => seat >= 0 && seat < _shoutAt.Length ? _shoutAt[seat] : -9f;
        public static float TalkOf(int seat) => seat >= 0 && seat < _talk.Length && Time.time - _talkAt[seat] < 0.45f ? _talk[seat] : 0f;
        public void SendTalk(float lvl) {
            if (_m == null || !InGame) return;
            var v = lvl.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            if (Mode == Kind.Host) _m.Publish(_base + "/h", $"talk|{MySeat}|{v}");
            else if (Mode == Kind.Client) _m.Publish(_base + "/c", $"talk|{MyCid}|{v}");
        }
        public void BroadcastSay(string text) => _m?.Publish(_base + "/h", "say|" + text.Replace("|", "/"));

        // ------------------------------------------------------------------ client
        void ClientReceive(string topic, string msg) {
            if (msg.Length == 0) { if (topic.EndsWith("/r")) Status = "No room with this code is open."; Changed?.Invoke(); return; }
            var p = msg.Split('|');
            _lastHost = Time.time;
            switch (p[0]) {
                case "lobby":
                    Players = int.Parse(p[1]);
                    ReadRoster(p[4]);
                    var me = Members.FirstOrDefault(x => x.Cid == MyCid);
                    if (me != null) { _joinedOk = true; MySeat = me.Seat; if (!InGame) Status = "You are in. Waiting for the host to start."; }
                    if (p[2] == "1" && me != null && (!InGame || Seed != int.Parse(p[3]))) AskSync();
                    Changed?.Invoke(); break;
                case "nope": if (p[1] == MyCid) {
                        Status = p.Length > 3 && p[2] == "ban" ? $"You are timed out from this room for {p[3]} more minutes." : "That room is full or already playing.";
                        Changed?.Invoke(); } break;
                case "kick": if (p[1] == MyCid) {
                        string why = p.Length > 2 && p[2] != "0" ? "The host timed you out for 15 minutes." : "The host removed you from the room.";
                        Leave(); Status = why; _statusAt = Time.time; Changed?.Invoke(); } break;
                case "full":
                    ReadRoster(p[3]);
                    if (Members.All(x => x.Cid != MyCid)) break;
                    int seed = int.Parse(p[1]);
                    if (!InGame || seed != Seed) { Seed = seed; Players = int.Parse(p[2]); StartLocal(); }
                    var acts = p[4].Length == 0 ? new string[0] : p[4].Split(';');
                    for (int i = _nextSeq; i < acts.Length; i++) _pending[i] = acts[i];
                    break;
                case "start":
                    Seed = int.Parse(p[1]); Players = int.Parse(p[2]); ReadRoster(p[3]);
                    if (Members.Any(x => x.Cid == MyCid)) StartLocal();
                    break;
                case "act":
                    if (!InGame) break;
                    int seq = int.Parse(p[1]);
                    if (seq >= _nextSeq) _pending[seq] = p[2];
                    break;
                case "say": if (InGame) GameController.I?.Say(p[1]); break;
                case "talk": if (InGame && p.Length > 2 && int.TryParse(p[1], out var ts) && ts != MySeat && float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tv)) Heard(ts, tv); break;
                case "end": Status = "The host closed the room."; InGame = false; Changed?.Invoke(); break;
            }
        }

        void ReadRoster(string r) {
            Members.Clear();
            if (string.IsNullOrEmpty(r)) return;
            foreach (var e in r.Split(',')) {
                var f = e.Split(':'); if (f.Length < 3) continue;
                Members.Add(new Member { Cid = f[0], Name = f[1], Seat = int.Parse(f[2]), Online = f.Length < 4 || f[3] == "1" });
            }
            var me = Members.FirstOrDefault(x => x.Cid == MyCid); if (me != null) MySeat = me.Seat;
        }

        void AskSync() { if (Time.time - _askedSync < 3) return; _askedSync = Time.time; _m.Publish(_base + "/c", $"sync|{MyCid}"); }

        void ClientTick() {
            if (!_joinedOk && Time.time > _joinAt) { _joinAt = Time.time + 3; _m.Publish(_base + "/c", $"join|{MyCid}|{MyName}"); }
            if (Time.time - _lastPing > 8) { _lastPing = Time.time; _m.Publish(_base + "/c", $"ping|{MyCid}"); }
            if (Time.time - _lastHost > 35 && Status != "The host seems to be offline.") { Status = "The host seems to be offline."; Changed?.Invoke(); }
            var gc = GameController.I;
            if (!InGame || gc == null || gc.Game == null || gc.Seed != Seed) return;
            // apply the host's moves in order; a gap means we missed one, so ask for the whole list again
            while (_pending.Count > 0) {
                var first = _pending.First();
                if (first.Key < _nextSeq) { _pending.Remove(first.Key); continue; }
                if (first.Key > _nextSeq) { AskSync(); break; }
                _pending.Remove(first.Key);
                var a = ParseAct(first.Value);
                gc.ApplyNet(a.seat, a.k, a.arg, a.team);
                _nextSeq++;
            }
            if (AutoBot) AutoPlay(gc);
        }

        /// Sends one of my moves to the host (the host checks it and sends it back to everyone).
        public void Request(int seat, char k, int arg, int[] team) =>
            _m?.Publish(_base + "/c", $"req|{MyCid}|{seat}|{seat},{k},{arg},{string.Join("-", team ?? Array.Empty<int>())}");

        void StartLocal() {
            InGame = true; _nextSeq = 0; _pending.Clear(); _bot = null; _botSeq = -1;
            Status = "Playing";
            GameUI.I?.HideLobby();
            if (Bootstrap.I != null) Bootstrap.I.BeginNet(Players, Seed, MySeat);
            Log($"online: game {Seed} started, {Players} seats, I am seat {MySeat} ({Mode})");
            Changed?.Invoke();
        }

        /// Called by Bootstrap right after it makes a GameController for an online game.
        public void Configure(GameController gc) {
            if (!InGame) return;
            gc.Remote = Mode == Kind.Client;
            gc.HumanSeats = new List<int> { MySeat };
            gc.AutoSeats.Clear();
            if (Mode == Kind.Host) {
                foreach (var m in Members) if (m.Seat != MySeat && m.Online) gc.HumanSeats.Add(m.Seat);
                if (AutoBot) gc.AutoSeats.Add(MySeat);
            }
        }

        // test runs: a computer decides for my seat, but the move still travels through the host like a person's
        void AutoPlay(GameController gc) {
            var g = gc.Game;
            if (g.Phase == Phase.GameOver || Time.time < _botAt) return;
            if (_botSeq == _nextSeq && Time.time < _botAt + 6) return;
            _bot ??= new Bot(MySeat, g, Seed);
            int me = MySeat; char k = ' '; int arg = 0; int[] team = null;
            if (g.Phase == Phase.TeamProposal && g.LeaderSeat == me) { k = 'P'; team = _bot.ProposeTeam(); }
            else if (g.Phase == Phase.TeamVote && !g.CurrentProposal.Votes.ContainsKey(me)) { k = 'V'; arg = (int)_bot.VoteOnTeam(g.CurrentProposal.Team); }
            else if (g.Phase == Phase.Mission && g.CurrentMission.Team.Contains(me) && g.ViewFor(me).MyMissionCard == MissionCard.None) { k = 'M'; arg = (int)_bot.PlayCard(); }
            else if (g.Phase == Phase.LadyOfTheLake && g.LadySeat == me) { k = 'L'; arg = _bot.LadyTarget(); }
            else if (g.Phase == Phase.Assassination && g.AssassinSeat() == me) { k = 'A'; arg = _bot.AssassinateTarget(); }
            if (k == ' ') return;
            Request(me, k, arg, team); Log($"online: I ask to play {k} {arg}");
            _botSeq = _nextSeq; _botAt = Time.time + 1.2f;
        }

        static (int seat, char k, int arg, int[] team) ParseAct(string s) {
            var f = s.Split(',');
            var team = f.Length > 3 && f[3].Length > 0 ? f[3].Split('-').Select(int.Parse).ToArray() : null;
            return (int.Parse(f[0]), f[1][0], int.Parse(f[2]), team);
        }
    }
}
