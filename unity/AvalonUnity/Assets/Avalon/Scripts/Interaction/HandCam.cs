using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Avalon.Game
{
    /// Webcam hand tracking. Starts StreamingAssets/handcam/handcam.py (MediaPipe Hands, after
    /// ganeshsar/UnityPythonMediaPipeHands, MIT) and reads what it streams over UDP: where the hand is, how bent each finger is,
    /// pinch and thumbs up/down, plus a small JPEG of the camera for your video tile. H turns it on and off.
    public class HandCam : MonoBehaviour
    {
        public static HandCam I;
        public static bool AutoStart = true;           // the play test turns this off (no webcam in screenshots)

        public bool On { get; private set; }
        public static int CamIndex = -1;   // -1: first real camera
        public void Restart() { if (On) Stop(); _restartAt = Time.unscaledTime + 0.4f; }   // start again a moment later, on the camera picked
        float _restartAt = -1;
        public bool CameraOk => _gotFrame;
        public bool Tracking => On && Time.unscaledTime - _lastHand < 0.4f;
        public float X = 0.5f, Y = 0.6f, Size = 0.15f, Pinch = 1f;   // smoothed; X/Y are 0..1 on the mirrored image
        public readonly float[] Curl = new float[5];
        public int Thumb;                                // +1 thumbs up, -1 thumbs down (held), 0 none
        public Texture2D Frame;
        public string Status = "Hand camera off";

        Process _proc; UdpClient _data, _video; Thread _thread; volatile bool _run;
        readonly object _lock = new();
        string _latest; byte[] _latestJpg; float _lastHand = -9f, _lastBeat; bool _gotFrame;
        int _thumbVotes; float _thumbSince;

        void Awake() { I = this; Frame = new Texture2D(256, 192, TextureFormat.RGB24, false); }

        void Start() { if (AutoStart && !Application.isBatchMode) Toggle(); }

        public void Toggle() { if (On) Stop(); else Begin(); }

        static string FindPython() {
            // the game ships with a small Python venv next to the project (handcam_venv); fall back to python on PATH
            foreach (var p in new[] {
                Path.Combine(Application.streamingAssetsPath, "handcam", "venv", "Scripts", "python.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Avalon3D", "handcam_venv", "Scripts", "python.exe") })
                if (File.Exists(p)) return p;
            return "python";
        }

        void Begin() {
            try {
                _data = new UdpClient(new IPEndPoint(IPAddress.Loopback, 5065));
                _video = new UdpClient(new IPEndPoint(IPAddress.Loopback, 5066));
                _run = true;
                _thread = new Thread(Receive) { IsBackground = true }; _thread.Start();
                var script = Path.Combine(Application.streamingAssetsPath, "handcam", "handcam.py");
                _proc = Process.Start(new ProcessStartInfo(FindPython(), $"-I \"{script}\" --cam {CamIndex}") {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = false, RedirectStandardError = false });
                On = true; Status = "Starting camera…"; _lastBeat = 0;
            } catch (Exception e) { Debug.LogWarning("HandCam: " + e.Message); Status = "Hand camera unavailable"; Stop(); }
        }

        void Stop() {
            _run = false; On = false; Status = "Hand camera off";
            try { _data?.Close(); _video?.Close(); } catch { }
            _data = _video = null;
            try { if (_proc != null && !_proc.HasExited) { _proc.Kill(); _proc.WaitForExit(1500); } } catch { }   // wait, so the camera is free for the next one
            _proc = null;
        }

        void Receive() {
            var any = new IPEndPoint(IPAddress.Any, 0);
            while (_run) {
                try {
                    if (_data != null && _data.Available > 0) { var b = _data.Receive(ref any); lock (_lock) _latest = System.Text.Encoding.ASCII.GetString(b); }
                    else if (_video != null && _video.Available > 0) { var b = _video.Receive(ref any); lock (_lock) _latestJpg = b; }
                    else Thread.Sleep(3);
                } catch { Thread.Sleep(20); }
            }
        }

        void Update() {
            if (_restartAt > 0 && Time.unscaledTime >= _restartAt) { _restartAt = -1; if (!On) Begin(); }
            if (Input.GetKeyDown(KeyCode.H)) Toggle();
            if (!On) return;
            if (Time.unscaledTime - _lastBeat > 1f) {
                _lastBeat = Time.unscaledTime;
                try { _data?.Send(new byte[] { 104, 98 }, 2, new IPEndPoint(IPAddress.Loopback, 5067)); } catch { }
            }
            string msg; byte[] jpg;
            lock (_lock) { msg = _latest; _latest = null; jpg = _latestJpg; _latestJpg = null; }
            if (jpg != null && Frame.LoadImage(jpg)) _gotFrame = true;
            if (_proc != null && _proc.HasExited) { Status = "Hand camera stopped"; Stop(); return; }
            Status = !_gotFrame ? "Starting camera…" : Tracking ? "Hand tracked" : "Show your hand to the camera";
            if (msg == null || !msg.StartsWith("H ")) return;
            var p = msg.Split(' ');
            if (p.Length < 11) return;
            float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
            float k = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);       // light smoothing, the tracker is already steady
            bool fresh = !Tracking;
            X = fresh ? F(1) : Mathf.Lerp(X, F(1), k); Y = fresh ? F(2) : Mathf.Lerp(Y, F(2), k); Size = Mathf.Lerp(Size, F(3), k);
            for (int i = 0; i < 5; i++) Curl[i] = Mathf.Lerp(Curl[i], F(4 + i), k);
            Pinch = Mathf.Lerp(Pinch, F(9), k);
            int t = int.Parse(p[10]);
            // a thumb gesture counts once it is held for 0.35 s, so a passing hand does not vote
            if (t != _thumbVotes) { _thumbVotes = t; _thumbSince = Time.unscaledTime; }
            Thumb = (t != 0 && Time.unscaledTime - _thumbSince > 0.35f) ? t : 0;
            _lastHand = Time.unscaledTime;
        }

        void OnDestroy() => Stop();
        void OnApplicationQuit() => Stop();
    }
}
