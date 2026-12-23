using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Avalon.Net
{
    /// A tiny MQTT 3.1.1 client (QoS 0, retained messages) over plain TCP, written for this game so online play needs
    /// no package, no account and no port forwarding: every player connects out to a free public broker and the room's
    /// messages travel through it. Reads on a background thread; messages are handed to Unity's main thread by Poll().
    public class Mqtt : IDisposable
    {
        public static readonly string[] Brokers = { "broker.hivemq.com", "broker.emqx.io" };

        readonly string _cid;
        readonly List<string> _subs = new();
        readonly ConcurrentQueue<(string topic, string msg)> _in = new();
        readonly object _wlock = new();
        TcpClient _tcp; NetworkStream _s; Thread _reader; volatile bool _closed;
        int _broker, _fails; DateTime _lastSend = DateTime.UtcNow, _lastTry = DateTime.MinValue;
        public bool Connected { get; private set; }
        public string Broker => Brokers[_broker % Brokers.Length];
        public string LastError { get; private set; } = "";

        public Mqtt(string clientId) { _cid = clientId; }

        public void Subscribe(string topic) {
            if (!_subs.Contains(topic)) _subs.Add(topic);
            if (Connected) SendSubscribe(topic);
        }

        /// Call every frame: (re)connects when needed, keeps the link alive and returns what arrived.
        public void Poll(List<(string topic, string msg)> into) {
            if (_closed) return;
            if (!Connected && (DateTime.UtcNow - _lastTry).TotalSeconds > 3) { _lastTry = DateTime.UtcNow; new Thread(Connect) { IsBackground = true }.Start(); }
            if (Connected && (DateTime.UtcNow - _lastSend).TotalSeconds > 20) Write(new byte[] { 0xC0, 0x00 });   // PINGREQ
            while (_in.TryDequeue(out var m)) into.Add(m);
        }

        public bool Publish(string topic, string msg, bool retain = false) {
            if (!Connected) return false;
            var body = new List<byte>(); Str(body, topic); body.AddRange(Encoding.UTF8.GetBytes(msg));
            return Write(Packet((byte)(0x30 | (retain ? 1 : 0)), body));
        }

        int _connecting;
        void Connect() {
            if (Interlocked.Exchange(ref _connecting, 1) == 1) return;
            try {
                var tcp = new TcpClient { NoDelay = true };
                var ar = tcp.BeginConnect(Broker, 1883, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(6000)) { tcp.Close(); throw new IOException("timeout"); }
                tcp.EndConnect(ar);
                var s = tcp.GetStream();
                var body = new List<byte>(); Str(body, "MQTT"); body.Add(4); body.Add(2); body.Add(0); body.Add(60); Str(body, _cid);
                var p = Packet(0x10, body); s.Write(p, 0, p.Length);
                s.ReadTimeout = 8000;
                var ack = new byte[4]; int got = 0; while (got < 4) { int r = s.Read(ack, got, 4 - got); if (r <= 0) throw new IOException("closed"); got += r; }
                if (ack[0] != 0x20 || ack[3] != 0) throw new IOException("refused " + ack[3]);
                s.ReadTimeout = Timeout.Infinite;
                _tcp = tcp; _s = s; Connected = true; LastError = "";
                foreach (var t in _subs.ToArray()) SendSubscribe(t);
                _reader = new Thread(ReadLoop) { IsBackground = true }; _reader.Start();
            } catch (Exception e) { LastError = e.Message; if (++_fails % 2 == 0) _broker++; Connected = false; /* stick to one broker so a room does not split */ }
            finally { _connecting = 0; }
        }

        ushort _pid = 1;
        void SendSubscribe(string topic) {
            var body = new List<byte> { (byte)(_pid >> 8), (byte)(_pid & 0xFF) }; _pid++;
            Str(body, topic); body.Add(0);
            Write(Packet(0x82, body));
        }

        void ReadLoop() {
            var s = _s;
            try {
                while (!_closed) {
                    int h = s.ReadByte(); if (h < 0) break;
                    int len = 0, mul = 1, b;
                    do { b = s.ReadByte(); if (b < 0) throw new IOException("closed"); len += (b & 127) * mul; mul *= 128; } while ((b & 128) != 0);
                    var buf = new byte[len]; int got = 0;
                    while (got < len) { int r = s.Read(buf, got, len - got); if (r <= 0) throw new IOException("closed"); got += r; }
                    if ((h & 0xF0) == 0x30) {
                        int tl = (buf[0] << 8) | buf[1];
                        string topic = Encoding.UTF8.GetString(buf, 2, tl);
                        int off = 2 + tl + (((h >> 1) & 3) > 0 ? 2 : 0);
                        _in.Enqueue((topic, Encoding.UTF8.GetString(buf, off, len - off)));
                    }
                }
            } catch (Exception e) { LastError = e.Message; }
            Connected = false;
            try { _tcp?.Close(); } catch { }
        }

        bool Write(byte[] p) {
            lock (_wlock) {
                try { _s.Write(p, 0, p.Length); _lastSend = DateTime.UtcNow; return true; }
                catch (Exception e) { LastError = e.Message; Connected = false; try { _tcp?.Close(); } catch { } return false; }
            }
        }

        static void Str(List<byte> b, string s) { var d = Encoding.UTF8.GetBytes(s); b.Add((byte)(d.Length >> 8)); b.Add((byte)(d.Length & 0xFF)); b.AddRange(d); }
        static byte[] Packet(byte head, List<byte> body) {
            var o = new List<byte> { head }; int n = body.Count;
            do { int d = n % 128; n /= 128; if (n > 0) d |= 128; o.Add((byte)d); } while (n > 0);
            o.AddRange(body); return o.ToArray();
        }

        public void Dispose() {
            _closed = true;
            if (Connected) Write(new byte[] { 0xE0, 0x00 });   // DISCONNECT
            Connected = false;
            try { _tcp?.Close(); } catch { }
        }
    }
}
