using System.Collections.Generic;
using System.Linq;
using Avalon.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// The table's voice and video room, like a video call around the table:
    /// - a camera tile per player, each a live camera on that player's character; mouths move with the voice (yours with your microphone).
    ///   The tile of whoever is talking lights up and grows, with a caption.
    /// - proximity voice: each bot speaks from its place around the table as a 3D sound, so voices come from where the
    ///   player sits and fade with distance. Your mic drives your own talking light (M mutes).
    /// - hand gestures from the webcam: thumbs up / down votes approve / reject.
    /// Bot voices are Windows' Zira and David reading Resources/Voice/lines.txt (made by work/play_scripts/voices.ps1).
    public class VoiceRoom : MonoBehaviour
    {
        public static VoiceRoom I;
        static readonly Color Dark = new(0.06f, 0.06f, 0.08f, 0.88f), Talk = new(0.35f, 0.95f, 0.45f, 1f);

        class Member { public bool Net;
            public int Seat; public string Name;
            public RectTransform Tile; public Image Border; public RawImage Video; public Text Label, Off;
            public Camera Cam; public RenderTexture Rt; public Transform Head; public Quaternion HeadRest;
            public AudioSource Voice; public int VoiceId; public float Pitch;
            public float Talking;   // 0..1, smoothed
            public Jaw Mouth;       // the studio character's jaw
            public Vector2 TilePos; public float ShoutT = -9f; public Image Crown; public float Base = 1f; public CanvasGroup Banner, Cg;
        }

        readonly List<Member> _m = new();
        Canvas _canvas; CanvasGroup _cg; Font _font; Text _caption, _hint; float _captionUntil; Image _capBack; string _capWas = "";
        Dictionary<string, string> _lines = new(); Dictionary<string, AudioClip> _clips = new();
        readonly Queue<(int seat, string key)> _queue = new();
        readonly List<Member> _toRender = new List<Member>();
        public int SpeakingSeat => _speaking != null ? _speaking.Seat : -1;
        Member _speaking; float _nextChat = 12f, _gap;
        Avalon.Core.Game _game; int _seenProposals, _seenVotes, _seenMissions; Phase _phase; int _votedOn = -1;
        string _mic; AudioClip _micClip; float _micLevel; public bool Muted;
        public float MicInput => _micLevel; public string MicName => _mic;
        public RenderTexture MyVideo => _m.FirstOrDefault(x => x.Seat == _humanSeat)?.Rt;
        public void SetMic(string d) {
            if (_mic != null && Microphone.IsRecording(_mic)) Microphone.End(_mic);
            _mic = d; _micClip = null; _micLevel = 0; _micTry = 0;
            if (d == null || Application.isBatchMode) return;
            StartMic();
        }
        float _micT0; int _micTry;
        void StartMic() {
            Microphone.GetDeviceCaps(_mic, out int lo, out int hi);   // some headsets only record at 44.1 or 48 kHz
            int hz = new[] { 16000, 48000, 44100 }[_micTry % 3]; if (lo != 0 || hi != 0) hz = Mathf.Clamp(hz, lo, hi);
            _micClip = Microphone.Start(_mic, true, 1, hz); _micT0 = Time.unscaledTime;
            if (_micClip == null) Debug.LogWarning($"[Avalon] microphone failed to start: {_mic} at {hz} Hz");
        }
        /// a device that never delivers a sample (busy, unplugged, wrong rate) gets restarted at another rate, twice
        void MicWatch() {
            if (_mic == null || Application.isBatchMode || _micTry >= 2 || Time.unscaledTime - _micT0 < 1.5f) return;
            if (_micClip != null && Microphone.GetPosition(_mic) > 0) return;
            _micTry++; if (Microphone.IsRecording(_mic)) Microphone.End(_mic); StartMic();
        }
        void OnApplicationQuit() { if (_mic != null && Microphone.IsRecording(_mic)) Microphone.End(_mic); }
        int _renderNext;

        int _humanSeat;
        void Awake() {
            I = this;
            _font = Resources.Load<Font>("Fonts/EBGaramond"); if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var txt = Resources.Load<TextAsset>("Voice/lines");
            if (txt != null)
                foreach (var l in txt.text.TrimStart('﻿').Split('\n')) { var p = l.Trim().Split('|'); if (p.Length == 2) _lines[p[0]] = p[1]; }
            foreach (var c in Resources.LoadAll<AudioClip>("Voice")) _clips[c.name] = c;
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = Application.isBatchMode ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;   // overlay in play: a camera canvas drifted off its camera (hand-rendered cameras) and every click missed _canvas.sortingOrder = 5;
            var cs = gameObject.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 0.5f;
            // subtitles for what the players say: white on a dark strip, low in the middle like a film
            _capBack = new GameObject("CaptionBack", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); _capBack.transform.SetParent(transform, false);
            var cb = _capBack.rectTransform; cb.anchorMin = cb.anchorMax = cb.pivot = new Vector2(0.5f, 0); cb.anchoredPosition = new Vector2(0, 178);
            _capBack.sprite = GameUI.Ribbon; _capBack.type = Image.Type.Sliced; _capBack.pixelsPerUnitMultiplier = 5f; _capBack.color = new Color(0.08f, 0.06f, 0.06f, 0.82f); _capBack.raycastTarget = false; _capBack.enabled = false;
            _caption = Label(transform, "", 30, TextAnchor.MiddleCenter);
            var ct = _caption.rectTransform; ct.anchorMin = ct.anchorMax = new Vector2(0.5f, 0); ct.pivot = new Vector2(0.5f, 0);
            ct.anchoredPosition = new Vector2(0, 186); ct.sizeDelta = new Vector2(1200, 44); _caption.color = new Color(1f, 0.97f, 0.9f);
            _caption.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);
            _hint = Label(transform, "", 17, TextAnchor.LowerLeft);
            var ht = _hint.rectTransform; ht.anchorMin = ht.anchorMax = ht.pivot = Vector2.zero; ht.anchoredPosition = new Vector2(24, 18); ht.sizeDelta = new Vector2(900, 26);
            _hint.color = new Color(1, 1, 1, 0.75f); _hint.gameObject.SetActive(false);   // controls live in Settings
            var ds = Microphone.devices; var saved = PlayerPrefs.GetString("avalon.mic", "");
            if (ds.Length > 0) SetMic(System.Array.IndexOf(ds, saved) >= 0 ? saved : ds[0]);
        }

        Text Label(Transform parent, string s, int size, TextAnchor a) {
            var go = new GameObject("Text", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var t = go.AddComponent<LocText>(); t.font = _font; t.fontSize = size; t.alignment = a; t.text = s; t.color = Color.white; t.Rebase();
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(1.5f, -1.5f); return t;
        }

        // ---------- room setup, rebuilt when a new game starts
        void Build(Avalon.Core.Game g) {
            foreach (var m in _m) { if (m.Tile) Destroy(m.Tile.gameObject); if (m.Cam) Destroy(m.Cam.transform.root.gameObject); if (m.Rt) m.Rt.Release(); if (m.Voice) Destroy(m.Voice.gameObject); }
            _m.Clear(); _queue.Clear(); _speaking = null;
            int n = g.PlayerCount, human = 0;
            var hc = GameController.I != null && GameController.I.HumanSeats.Count > 0 ? GameController.I.HumanSeats[0] : 0;
            human = hc; _humanSeat = hc;
            for (int s = 0; s < n; s++) {
                var m = new Member { Seat = s, Name = s == human ? "You" : GameController.NameOf(s), Net = s != human && NetSession.IsHumanSeat(s), VoiceId = s % 2, Pitch = 0.94f + 0.05f * (s % 3) };
                int idx = _m.Count, col = idx % 2, row = idx / 2;
                m.Base = n > 6 ? 0.58f : n > 5 ? 0.7f : 0.8f;   // small faces: the room itself shows who sits where
                var tile = new GameObject(m.Name, typeof(RectTransform), typeof(CanvasGroup)); tile.transform.SetParent(transform, false);
                m.Cg = tile.GetComponent<CanvasGroup>(); m.Cg.alpha = 0f; m.Cg.blocksRaycasts = false;   // a face only shows while that player talks
                m.Tile = tile.GetComponent<RectTransform>();
                m.Tile.anchorMin = m.Tile.anchorMax = m.Tile.pivot = new Vector2(1, 1);
                // an oval cameo portrait in a gold ring with the name on a little banner, not a video-call box
                m.Tile.sizeDelta = new Vector2(128, 150);
                m.Tile.anchoredPosition = m.TilePos = new Vector2(-16 - (1 - col) * 140 * m.Base, -14 - row * 140 * m.Base);
                var bg = tile.AddComponent<Image>(); bg.sprite = Oval; bg.color = new Color(0.10f, 0.07f, 0.05f, 0.95f); bg.raycastTarget = false;
                var mk = new GameObject("Mask", typeof(RectTransform), typeof(Image), typeof(Mask)); mk.transform.SetParent(tile.transform, false);
                var mkr = mk.GetComponent<RectTransform>(); mkr.anchorMin = Vector2.zero; mkr.anchorMax = Vector2.one; mkr.offsetMin = new Vector2(7, 7); mkr.offsetMax = new Vector2(-7, -7);
                mk.GetComponent<Image>().sprite = Oval; mk.GetComponent<Image>().raycastTarget = false; mk.GetComponent<Mask>().showMaskGraphic = false;
                var v = new GameObject("Video", typeof(RectTransform)); v.transform.SetParent(mk.transform, false);
                m.Video = v.AddComponent<RawImage>(); m.Video.raycastTarget = false; m.Video.uvRect = new Rect(0.17f, 0f, 0.66f, 1f);
                var vr = v.GetComponent<RectTransform>(); vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;
                var fr = new GameObject("Ring", typeof(RectTransform)); fr.transform.SetParent(tile.transform, false);
                var frt = fr.GetComponent<RectTransform>(); frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
                m.Border = fr.AddComponent<Image>(); m.Border.raycastTarget = false; m.Border.sprite = Ring;
                m.Off = Label(tile.transform, "", 15, TextAnchor.MiddleCenter); m.Off.rectTransform.anchoredPosition = Vector2.zero;
                var nb = new GameObject("Banner", typeof(RectTransform), typeof(Image)); nb.transform.SetParent(tile.transform, false);
                var nbr = nb.GetComponent<RectTransform>(); nbr.anchorMin = nbr.anchorMax = nbr.pivot = new Vector2(0.5f, 0f); nbr.sizeDelta = new Vector2(150, 34); nbr.anchoredPosition = new Vector2(0, -12);
                m.Banner = nb.AddComponent<CanvasGroup>(); m.Banner.alpha = 0f;   // the name only shows while that player talks
                var nbi = nb.GetComponent<Image>(); nbi.raycastTarget = false; nbi.sprite = GameUI.Ribbon; nbi.type = Image.Type.Sliced; nbi.pixelsPerUnitMultiplier = 6f;
                m.Label = Label(nb.transform, m.Name, 15, TextAnchor.MiddleCenter);
                var lr = m.Label.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(18, 1); lr.offsetMax = new Vector2(-18, -1);
                m.Label.color = new Color(0.22f, 0.12f, 0.04f); m.Label.resizeTextMaxSize = 19; m.Label.resizeTextMinSize = 13; m.Label.fontStyle = FontStyle.Bold; m.Label.horizontalOverflow = HorizontalWrapMode.Wrap; m.Label.resizeTextForBestFit = true;
                // seat number, so "3 picked 7" is easy to follow
                var sn = new GameObject("Seat", typeof(RectTransform), typeof(Image)); sn.transform.SetParent(tile.transform, false);
                var snr = sn.GetComponent<RectTransform>(); snr.anchorMin = snr.anchorMax = snr.pivot = new Vector2(0f, 1f); snr.sizeDelta = new Vector2(50, 50); snr.anchoredPosition = new Vector2(-8, 8);
                var sni = sn.GetComponent<Image>(); sni.sprite = Oval; sni.color = new Color(0.12f, 0.08f, 0.05f, 0.96f); sni.raycastTarget = false;
                var snRing = new GameObject("Ring", typeof(RectTransform), typeof(Image)); snRing.transform.SetParent(sn.transform, false);
                var srr = snRing.GetComponent<RectTransform>(); srr.anchorMin = Vector2.zero; srr.anchorMax = Vector2.one; srr.offsetMin = srr.offsetMax = Vector2.zero;
                var sri = snRing.GetComponent<Image>(); sri.sprite = Ring; sri.raycastTarget = false;
                var snt = Label(sn.transform, (s + 1).ToString(), 30, TextAnchor.MiddleCenter); snt.fontStyle = FontStyle.Bold; snt.color = new Color(1f, 0.88f, 0.55f);
                var sntr = snt.rectTransform; sntr.anchorMin = Vector2.zero; sntr.anchorMax = Vector2.one; sntr.offsetMin = sntr.offsetMax = Vector2.zero;
                // the leader's crown sits on top of the cameo
                var cr = new GameObject("Crown", typeof(RectTransform), typeof(Image)); cr.transform.SetParent(tile.transform, false);
                var crr = cr.GetComponent<RectTransform>(); crr.anchorMin = crr.anchorMax = new Vector2(0.5f, 1f); crr.pivot = new Vector2(0.5f, 0.5f); crr.sizeDelta = new Vector2(58, 58); crr.anchoredPosition = new Vector2(0, 4);
                m.Crown = cr.GetComponent<Image>(); m.Crown.sprite = GameUI.Icon("medal_leader"); m.Crown.preserveAspect = true; m.Crown.raycastTarget = false; m.Crown.enabled = false;
                BuildStudio(m, idx); if (s != human && !m.Net) BuildVoice(m, s, n, human);   // you and real people online: no made-up voice
                _m.Add(m);
            }
        }

        static Sprite _oval, _ring;
        /// White filled ellipse (stretched by the rect) for the cameo mask and backing.
        static Sprite Oval => _oval != null ? _oval : _oval = Disc(false);
        /// Bevelled gold ring: bright at the top left, dark at the bottom right, a thin dark inner line.
        static Sprite Ring => _ring != null ? _ring : _ring = Disc(true);
        static Sprite Disc(bool ring) {
            const int S = 128; const float R = 63f, T = 8f;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) {
                float dx = x + 0.5f - S * 0.5f, dy = y + 0.5f - S * 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(R - d + 0.5f);
                if (!ring) { px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255)); continue; }
                a *= Mathf.Clamp01(d - (R - T) + 0.5f);
                float lit = 0.5f + 0.5f * Mathf.Clamp((dy - dx) / Mathf.Max(d, 1f), -1f, 1f);   // light from the top left
                float edge = Mathf.Abs(d - (R - T * 0.5f)) / (T * 0.5f);                          // 0 mid-band, 1 at its edges
                float v = Mathf.Lerp(0.55f, 1.15f, lit) * Mathf.Lerp(1.08f, 0.62f, edge * edge);
                var c = new Color(0.93f * v, 0.74f * v, 0.40f * v);
                px[y * S + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        /// Each bot sits in its own little lit studio far under the room, filmed head and shoulders by its own camera.
        void BuildStudio(Member m, int idx) {
            var id = Avalon.Game.Cast.IdFor(m.Seat);
            var cam = MakeStudio(id, new Vector3(idx * 6f, -200f, 0f), (m.Seat * 0.17f) % 1f, false, out m.Head, out _);
            if (cam == null) { m.Off.text = "No camera"; return; }
            if (m.Head != null) { m.HeadRest = m.Head.localRotation; m.Mouth = Jaw.Rig(m.Head.root.gameObject, m.Head, cam.transform.position - m.Head.position); }
            m.Rt = new RenderTexture(256, 192, 16) { name = $"Cam_{m.Seat}" }; cam.targetTexture = m.Rt; m.Cam = cam; m.Video.texture = m.Rt;
        }

        // bone names come as "mixamorig:Head_06", "Head_3", "l arm_028", "arm1_l_015": strip the rig prefix and glTF index
        static string Norm(string s) => System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant().Replace("mixamorig:", "").Replace("cc_base_", ""), @"_\d+$", "");

        public const int StudioLayer = 31;
        public static Camera MakeStudio(string id, Vector3 origin, float hue, bool flip, out Transform headBone, out string info) {
            headBone = null; info = id;
            var prefab = Resources.Load<GameObject>("SF/" + id);
            if (prefab == null) return null;
            var root = new GameObject($"Studio_{id}").transform; root.position = origin;
            var ch = Object.Instantiate(prefab, root); ch.transform.localPosition = Vector3.zero; Toon.Glow(ch);
            var rs = ch.GetComponentsInChildren<Renderer>();
            Bounds All() { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
            var all = ch.GetComponentsInChildren<Transform>();
            headBone = Avalon.Game.Cast.Head(all);
            if (rs.Length > 0) Avalon.Game.Cast.Upright(ch.transform, headBone, All());   // some exports lie on their back or stand on their head
            if (rs.Length > 0) {
                var b = All(); if (b.size.y > 0.01f) ch.transform.localScale *= 1.75f / b.size.y;
                b = All(); ch.transform.position += new Vector3(origin.x - b.center.x, origin.y - b.min.y, origin.z - b.center.z);
            }
            var la = Avalon.Game.Cast.Arm(all, true); var ra = Avalon.Game.Cast.Arm(all, false);
            var fwd = la != null && ra != null ? Vector3.Cross(ra.position - la.position, Vector3.up).normalized : ch.transform.forward;
            if (flip) fwd = -fwd;
            var bb = rs.Length > 0 ? All() : new Bounds(origin + Vector3.up, Vector3.one);
            var head = headBone != null ? headBone.position + Vector3.up * 0.06f : new Vector3(bb.center.x, bb.max.y - 0.14f, bb.center.z);
            info = $"{id} bounds {bb.min}..{bb.max} head {(headBone ? headBone.name : "-")} {head} arms {(la ? la.name : "-")}/{(ra ? ra.name : "-")} fwd {fwd}";
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.transform.SetParent(root, true);
            var room = Mathf.Clamp((bb.max.y - head.y) / 0.22f, 1f, 2.2f);   // cartoon heads are big: back off so the whole face fits
            if (id.Contains("gator")) { head += fwd * 0.16f; room = Mathf.Max(room, 1.9f); }   // long snout: the head bone sits far behind the face
            cam.transform.position = head + fwd * 0.72f * room + Vector3.up * 0.02f; cam.transform.LookAt(head + Vector3.up * (room - 1f) * 0.12f - Vector3.up * 0.07f);
            cam.fieldOfView = 34f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 4f; cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.HSVToRGB(hue, 0.35f, 0.16f);
            // key light from the front-side, soft fill from the other side: a webcam lit by a desk lamp and a screen
            var key = new GameObject("Key").AddComponent<Light>(); key.transform.SetParent(root, false);
            key.type = LightType.Point; key.range = 3f; key.intensity = 1.6f; key.color = new Color(1f, 0.88f, 0.75f);
            key.transform.position = head + fwd * 0.6f + Vector3.Cross(Vector3.up, fwd) * 0.5f + Vector3.up * 0.3f;
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.transform.SetParent(root, false);
            fill.type = LightType.Point; fill.range = 3f; fill.intensity = 0.7f; fill.color = new Color(0.6f, 0.7f, 1f);
            fill.transform.position = head + fwd * 0.6f - Vector3.Cross(Vector3.up, fwd) * 0.6f;
            // the tile camera sees only its own studio: before, every tile drew the whole room and city with shadows
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = StudioLayer;
            cam.cullingMask = 1 << StudioLayer; cam.useOcclusionCulling = false; key.cullingMask = fill.cullingMask = 1 << StudioLayer;
            return cam;
        }

        /// Bots sit around the far side of the table; their voices come from there as 3D sound.
        void BuildVoice(Member m, int seat, int n, int human) {
            var go = new GameObject($"Voice_{m.Name}"); go.transform.SetParent(transform, false);
            int k = (seat - human + n) % n;                                   // 1..n-1 clockwise from you
            float a = Mathf.Lerp(-120f, 120f, (k - 1) / Mathf.Max(1f, n - 2f)) * Mathf.Deg2Rad;
            var cam = Camera.main;
            var c = cam != null ? cam.transform.position : Vector3.zero;
            var fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            var center = c + fwd * 0.9f;
            go.transform.position = center + Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up) * fwd * 0.9f + Vector3.up * 0.1f;
            if (SeatedBots.I != null) {   // the voice comes from the seated player's mouth
                SeatedBots.I.Build(n, human);
                var h = SeatedBots.I.HeadOf(seat); if (h != null) { go.transform.SetParent(h, false); go.transform.localPosition = Vector3.zero; }
            }
            var src = go.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic; src.minDistance = 0.9f; src.maxDistance = 8f; src.dopplerLevel = 0f;
            src.pitch = m.Pitch; m.Voice = src;
        }

        // ---------- talking
        public void Say(int seat, string key) {
            if (_queue.Count < 3) _queue.Enqueue((seat, key));
        }
        string Pick(string prefix) {
            var keys = _lines.Keys.Where(k => k.StartsWith(prefix + "_")).ToList();
            return keys.Count == 0 ? null : keys[Random.Range(0, keys.Count)];
        }
        Member Bot(int seat) => _m.FirstOrDefault(x => x.Seat == seat && x.Voice != null);
        int RandomBot(System.Func<Member, bool> f = null) { var b = _m.Where(x => x.Voice != null && (f == null || f(x))).ToList(); return b.Count == 0 ? -1 : b[Random.Range(0, b.Count)].Seat; }

        void PumpVoice() {
            if (_speaking != null && _speaking.Voice != null && _speaking.Voice.isPlaying) return;   // the speaker's tile may have been rebuilt
            if (_speaking != null) { _speaking = null; _gap = 0.35f; }
            if ((_gap -= Time.deltaTime) > 0 || _queue.Count == 0) return;
            var (seat, key) = _queue.Dequeue();
            var m = Bot(seat); if (m == null || key == null) return;
            _clips.TryGetValue($"v{m.VoiceId}_{key}", out var clip);
            _lines.TryGetValue(key, out var text);
            if (clip != null) { m.Voice.clip = clip; m.Voice.Play(); _speaking = m; }
            _caption.text = $"{m.Name}: {text}"; _captionUntil = Time.time + (clip != null ? clip.length / m.Pitch : 2f) + 0.8f;
        }

        // ---------- watch the game and react like players at a table
        void Watch(Avalon.Core.Game g) {
            if (g.Proposals.Count > _seenProposals) {
                _seenProposals = g.Proposals.Count;
                var p = g.Proposals[^1];
                if (Bot(p.Leader) != null) Say(p.Leader, Pick("propose"));
            }
            var done = g.Proposals.Where(p => p.Approved.HasValue).ToList();
            if (done.Count > _seenVotes) {
                _seenVotes = done.Count;
                var p = done[^1];
                var talkers = p.Votes.Where(kv => Bot(kv.Key) != null).OrderBy(_ => Random.value).Take(Random.value < 0.5f ? 1 : 2);
                foreach (var kv in talkers) Say(kv.Key, Pick(kv.Value == Vote.Approve ? "approve" : "reject"));
            }
            var finished = g.Missions.Count(mr => mr.Succeeded.HasValue);
            if (finished > _seenMissions) {
                _seenMissions = finished;
                var mr = g.Missions.Last(x => x.Succeeded.HasValue);
                int s = RandomBot(); if (s >= 0) Say(s, Pick(mr.Succeeded == true ? "success" : "fail"));
            }
            if (g.Phase != _phase) {
                _phase = g.Phase;
                if (_phase == Phase.Assassination) { int s = RandomBot(); if (s >= 0) Say(s, "assassin_0"); }
                if (_phase == Phase.GameOver) { int s = RandomBot(); if (s >= 0) Say(s, g.Winner == Winner.Good ? "good_0" : "evil_0"); }
            }
            // the table is never silent for long while people think
            if (_speaking == null && _queue.Count == 0 && (g.Phase == Phase.TeamProposal || g.Phase == Phase.TeamVote) && (_nextChat -= Time.deltaTime) < 0) {
                _nextChat = Random.Range(9f, 16f); int s = RandomBot(); if (s >= 0) Say(s, Pick("chat"));
            }
        }

        void MicLevel() {
            MicWatch();
            if (_micClip == null) { _micLevel = 0; return; }
            int pos = Microphone.GetPosition(_mic) - 512; if (pos < 0) pos += _micClip.samples;
            var buf = new float[512]; _micClip.GetData(buf, pos);
            float sum = 0; foreach (var x in buf) sum += x * x;
            _micLevel = Mathf.Sqrt(sum / buf.Length);
        }

        void Update() {
            var cam = Camera.main;
            if (cam != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera && _canvas.worldCamera != cam) { _canvas.worldCamera = cam; _canvas.planeDistance = cam.nearClipPlane + 0.015f; }
            var gc = GameController.I;
            if (gc == null || gc.Game == null) { foreach (var m in _m) m.Tile.gameObject.SetActive(false); return; }
            if (gc.Game != _game) { _game = gc.Game; _seenProposals = _seenVotes = _seenMissions = 0; _phase = _game.Phase; _votedOn = -1; Build(_game); }
            if (Input.GetKeyDown(KeyCode.M)) Muted = !Muted;
            MicLevel();
            Watch(_game);
            PumpVoice();
            if (Time.time > _captionUntil) _caption.text = "";
            bool show = !GameUI.Covering; if (_caption.enabled != show) _caption.enabled = show;
            if (_caption.text != _capWas) { _capWas = _caption.text; _capBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(1260f, _caption.preferredWidth + 70f), 60f); }
            _capBack.enabled = show && _caption.text.Length > 0;
            if (_cg == null) _cg = gameObject.AddComponent<CanvasGroup>();
            _cg.alpha = Mathf.Clamp01(1f - GameUI.ScrimA * 2.4f); _cg.blocksRaycasts = _cg.alpha > 0.5f;   // out of the way of a big panel

            _hint.text = "M " + (Muted ? "unmute" : "mute");
            // how open each mouth is: bots from the sound they play, you from your microphone, other people from the network
            float mine = Muted || _mic == null ? 0f : Mathf.Clamp01((_micLevel - 0.012f) * 11f);
            if (NetSession.I != null && NetSession.I.InGame && (mine > 0.04f || _sentTalk > 0.04f) && Time.time > _talkSendAt) {
                _talkSendAt = Time.time + 0.1f; _sentTalk = mine; NetSession.I.SendTalk(mine);
            }
            float dt = Time.deltaTime, t = Time.time;
            // a shout: loud for a moment -> your character rears up on the call, the table gets a slam
            _loudFor = mine > 0f && _micLevel > ShoutLevel ? _loudFor + dt : 0f;
            var me = _m.FirstOrDefault(x => x.Seat == _humanSeat);
            if (me != null && _loudFor > 0.1f && t - me.ShoutT > 1.4f && CanShout(me.Seat)) {
                Shout(me, t);
                if (NetSession.I != null && NetSession.I.InGame) NetSession.I.SendTalk(1f + mine);   // above 1 = a shout
            }
            foreach (var m in _m) if (m.Net && NetSession.ShoutAt(m.Seat) > m.ShoutT + 1.2f && CanShout(m.Seat)) Shout(m, t);
            if (MouthTest && _m.Count > 0 && Mathf.Repeat(t, 5f) < Mathf.Repeat(t - dt, 5f)) Shout(_m[(int)(t / 5f) % _m.Count], t);
            int slot = 0;
            foreach (var m in _m) {
                m.Tile.gameObject.SetActive(true);
                bool you = m.Seat == _humanSeat;
                if (m.Net) { var nm = NetSession.NameOf(m.Seat); if (nm != null) m.Name = nm; }
                float open = you ? mine : m.Net ? NetSession.TalkOf(m.Seat) : VoiceOpen(m, t);
                if (MouthTest) open = 0.5f + 0.5f * Mathf.Sin(t * 2f);
                float shoutOpen = Mathf.Clamp01(1f - (t - m.ShoutT) / 1.1f); if (shoutOpen > 0f) open = Mathf.Max(open, 1.5f * Mathf.Sqrt(shoutOpen));   // the mouth flies wide open on a shout
                if (m.Voice != null) m.Voice.volume = m.Net ? Vol.Chat : Vol.Voices;
                if (m.Mouth != null) m.Mouth.Open = open;
                var seated = SeatedBots.I != null ? SeatedBots.I.MouthOf(m.Seat) : null; if (seated != null) seated.Open = open;
                bool talking = you || m.Net ? open > 0.08f : _speaking == m;
                m.Talking = Mathf.MoveTowards(m.Talking, talking ? 1f : 0f, dt * (talking ? 8f : 2.5f));
                float sh = Mathf.Clamp01(1f - (t - m.ShoutT) / 0.9f);   // 1 right at the shout, fading out
                m.Border.color = Color.Lerp(Color.Lerp(Color.white, Talk, m.Talking), new Color(1f, 0.32f, 0.18f), sh);
                // no wall of faces: only the players talking right now show, stacked in the top-right corner
                float vis = Mathf.Max(m.Talking, sh); m.Cg.alpha = Mathf.SmoothStep(0f, 1f, vis);
                var want = new Vector2(-16f, -14f - slot * 176f); if (vis > 0.02f) slot++;
                m.TilePos = vis <= 0.02f ? want : Vector2.Lerp(m.TilePos, want, 1f - Mathf.Exp(-10f * dt));
                m.Tile.localScale = Vector3.one * (0.86f + 0.14f * vis + 0.12f * sh);
                if (m.Banner != null) m.Banner.alpha = Mathf.Max(m.Talking, sh);
                m.Tile.anchoredPosition = m.TilePos + (sh > 0f ? new Vector2(Mathf.PerlinNoise(t * 40f, m.Seat) - 0.5f, Mathf.PerlinNoise(m.Seat, t * 40f) - 0.5f) * 22f * sh : Vector2.zero);
                if (sh > 0f) m.Tile.SetAsLastSibling();
                if (talking) m.Tile.SetAsLastSibling();
                m.Label.text = m.Name + (you && Muted ? "  (muted)" : "");
                if (m.Crown != null) { bool lead = _game.LeaderSeat == m.Seat && _game.Phase != Phase.GameOver; if (m.Crown.enabled != lead) m.Crown.enabled = lead; if (lead) m.Crown.rectTransform.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(t * 3f)); }
                if (m.Head != null) {
                    // talking heads nod and tilt; quiet ones just breathe
                    float rear = sh > 0f ? Mathf.Sin(Mathf.Clamp01((t - m.ShoutT) / 0.5f) * Mathf.PI) : 0f;
                    float nod = Mathf.Sin(t * 8f + m.Seat) * (7f + 8f * open) * m.Talking + Mathf.Sin(t * 0.9f + m.Seat * 2f) * 1.5f - rear * 16f + Mathf.Sin(t * 30f) * 5f * sh;
                    float tilt = Mathf.Sin(t * 3.3f + m.Seat) * 9f * m.Talking + Mathf.Sin(t * 0.5f + m.Seat) * 2f + Mathf.Sin(t * 23f) * 6f * sh;
                    m.Head.localRotation = m.HeadRest * Quaternion.Euler(nod, tilt, Mathf.Sin(t * 2.1f + m.Seat) * 5f * m.Talking);
                }
            }
            // two bot cameras a frame is plenty for a video call
            // at most 2 tile renders a frame, each tile once: talking mouths first, then the quiet ones in turn
            _toRender.Clear();
            if (_speaking != null && _speaking.Cam != null) _toRender.Add(_speaking);
            foreach (var m in _m) if (_toRender.Count < 2 && m.Cam != null && m.Talking > 0.05f && !_toRender.Contains(m)) _toRender.Add(m);
            int n = _m.Count;
            for (int tries = 0; _toRender.Count < 2 && tries < n; tries++) {
                _renderNext = (_renderNext + 1) % n; var m = _m[_renderNext];
                if (m.Cam != null && !_toRender.Contains(m)) _toRender.Add(m);
            }
            foreach (var m in _toRender) m.Cam.Render();
        }

        public static bool MouthTest = System.Environment.GetCommandLineArgs().Contains("-mouthtest");
        public const float ShoutLevel = 0.2f;   // microphone loudness (RMS) that counts as shouting
        float _loudFor;
        /// Someone shouts: their tile shakes and flares, their seated character slams the table (you: the table under you).
        public void Shout(int seat) { var m = _m.FirstOrDefault(x => x.Seat == seat); if (m != null && CanShout(seat)) Shout(m, Time.time); }
        /// one shout per player per game: it is a big moment, not something to spam
        readonly HashSet<int> _shouted = new(); object _shoutGame;
        public bool CanShout(int seat) {
            var g = GameController.I != null ? GameController.I.Game : null;
            if (!ReferenceEquals(g, _shoutGame)) { _shoutGame = g; _shouted.Clear(); }
            return !_shouted.Contains(seat);
        }
        public bool ShoutUsed => _shouted.Contains(_humanSeat);
        System.Collections.IEnumerator BangSoon(Vector3 at, float delay) { yield return new WaitForSeconds(delay); TableBang.Hit(at, 1f); }
        void Shout(Member m, float t) {
            m.ShoutT = t; CanShout(m.Seat); _shouted.Add(m.Seat);
            if (m.Seat == _humanSeat) {   // your own paws rise and bang the table; the bang lands when they hit
                var c = CamView.HasEye ? CamView.EyePos : Camera.main != null ? Camera.main.transform.position : new Vector3(0, 0, -1f);
                var fph = FindObjectOfType<FirstPersonHands>(); if (fph != null) fph.Slam();
                StartCoroutine(BangSoon(new Vector3(c.x * 0.75f, 0f, Mathf.Clamp(c.z * 0.75f, -0.6f, 0.7f)), fph != null ? 0.28f : 0f));
            } else SeatedBots.I?.Shout(m.Seat);
        }
        float _talkSendAt, _sentTalk; readonly float[] _buf = new float[256];
        /// A bot's mouth follows the loudness of the line it is saying, syllable by syllable.
        float VoiceOpen(Member m, float t) {
            if (m != _speaking) return 0f;
            if (m.Voice == null || !m.Voice.isPlaying || Application.isBatchMode) {   // no sound to follow: a natural talking rhythm
                float s = Mathf.PerlinNoise(t * 7f, m.Seat * 3.1f); return Mathf.Clamp01((s - 0.3f) * 2.2f);
            }
            m.Voice.GetOutputData(_buf, 0); float sum = 0; foreach (var x in _buf) sum += x * x;
            return Mathf.Clamp01((Mathf.Sqrt(sum / _buf.Length) - 0.01f) * 9f);
        }

        public void RenderAllCams() { foreach (var m in _m) if (m.Cam != null) m.Cam.Render(); }
    }
}
