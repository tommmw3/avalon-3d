using UnityEngine;

namespace Avalon.Game
{
    /// Someone slams the table: a deep thud, the cards and tokens hop for a moment, the view jolts.
    public static class TableBang
    {
        static float _last = -9f; static AudioClip _thud;
        public static float LastAt => _last;

        /// The next slam flips the table: set when something big and surprising happens in a "flip game".
        public static bool FlipNext;
        /// About one game in five may flip the table, and at most once; the game's seed decides, so every player online sees the same.
        public static bool IsFlipGame(int seed) => ForceFlip || ((seed * 2654435761u) >> 7) % 5u == 0u;
        public static bool ForceFlip => System.Environment.CommandLine.Contains("-flip");

        public static void Hit(Vector3 at, float power = 1f) {
            if (Time.time - _last < 0.9f) return;
            _last = Time.time;
            SlamFx.Play(at, power);   // dust, chips, the loud crack and a dent that stays
            if (FlipNext) { FlipNext = false; Flip(at); return; }
            HopPieces(at, power);
            foreach (var rb in Object.FindObjectsByType<Rigidbody>()) {
                if (rb.isKinematic) continue;
                var p = rb.position;
                if (Mathf.Abs(p.x) > SeatedBots.TopX + 0.15f || p.z < -0.85f || p.z > SeatedBots.TopZ1 + 0.15f || p.y < -0.08f || p.y > 0.35f) continue;   // only what lies on the table
                float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(at.x, 0, at.z));
                float k = power * Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(d / 1.6f));
                rb.WakeUp();
                rb.AddForce(new Vector3(Random.Range(-0.06f, 0.06f), 0.75f * k + Random.Range(0f, 0.25f), Random.Range(-0.06f, 0.06f)), ForceMode.VelocityChange);
                rb.AddTorque(Random.insideUnitSphere * 3f * k, ForceMode.VelocityChange);
            }
            var cam = Camera.main;
            if (cam != null) { if (!cam.TryGetComponent<Shake>(out var s)) s = cam.gameObject.AddComponent<Shake>(); s.Kick(0.85f * power); }
        }

        /// The big one: a fist comes down so hard that every card, token and the box fly up, tumble through the air
        /// and land again a few centimetres from where they were, the near ones highest and first.
        public static void Flip(Vector3 at) {
            Debug.Log("[Avalon] the table flips");
            foreach (var t in Pieces(0.95f)) {
                float d = Vector3.Distance(new Vector3(t.position.x, 0, t.position.z), new Vector3(at.x, 0, at.z));
                float big = Size(t);
                float k = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(d / 1.6f)) * Random.Range(0.8f, 1.2f) * (big > 0.45f ? 0.35f : 1f);
                Fly.Add(t, k, d * 0.045f);
            }
            if (_thud == null) _thud = MakeThud();
            AudioSource.PlayClipAtPoint(_thud, at, Vol.Fx);
            AudioSource.PlayClipAtPoint(_thud, at + Vector3.up * 0.2f, 0.6f * Vol.Fx);
            var cam = Camera.main;
            if (cam != null) { if (!cam.TryGetComponent<Shake>(out var s)) s = cam.gameObject.AddComponent<Shake>(); s.Kick(1.25f); }
        }

        static System.Collections.Generic.List<Transform> Pieces(float maxSize) {
            var picked = new System.Collections.Generic.HashSet<Transform>();
            foreach (var r in Object.FindObjectsByType<Renderer>()) {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is SkinnedMeshRenderer || r is ParticleSystemRenderer || r.gameObject.name == "SlamDent") continue;
                var b = r.bounds; var c = b.center;
                if (b.size.magnitude > maxSize || Mathf.Abs(c.x) > 1.45f || c.z < -0.85f || c.z > 0.95f || c.y < -0.05f || c.y > 0.28f) continue;
                if (r.GetComponentInParent<Camera>() != null || r.GetComponentInParent<Canvas>() != null || r.GetComponentInParent<Animator>() != null) continue;
                if (r.name == "ContactShadow") continue;
                var t = r.transform;
                while (t.parent != null && Size(t.parent) < maxSize) t = t.parent;
                picked.Add(t);
            }
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var t in picked) {
                bool inner = false; for (var p = t.parent; p != null && !inner; p = p.parent) inner = picked.Contains(p);
                if (!inner) list.Add(t);
            }
            return list;
        }

        /// One piece's flight in a table flip: thrown up 15-45 cm, a full turn or two through the air (so it lands the same side up),
        /// a hard landing with one small bounce, and it stays where it came down, a few cm off and turned a little.
        public class Fly : MonoBehaviour
        {
            float _t0, _T, _H, _spin; Vector3 _ax, _drift, _off, _lastPos; Quaternion _rot = Quaternion.identity, _lastRot, _yaw; bool _on; Rigidbody _rb; bool _wasKin;
            public static void Add(Transform t, float k, float delay) {
                if (t.TryGetComponent<Hop>(out var hop)) Destroy(hop);
                if (!t.TryGetComponent<Fly>(out var f)) f = t.gameObject.AddComponent<Fly>();
                f._t0 = Time.time + delay; f._H = 0.15f + 0.30f * k; f._T = 2f * Mathf.Sqrt(2f * f._H / 9.81f);
                var h = Random.insideUnitCircle; f._ax = new Vector3(h.x, Random.Range(-0.3f, 0.3f), h.y).normalized;
                f._spin = 360f * (k > 0.8f && Random.value < 0.5f ? 2f : 1f) * (Random.value < 0.5f ? -1f : 1f);
                var dr = Random.insideUnitCircle * Random.Range(0.02f, 0.07f); f._drift = new Vector3(dr.x, 0f, dr.y);
                f._yaw = Quaternion.AngleAxis(Random.Range(-18f, 18f), Vector3.up);
                if (t.TryGetComponent(out f._rb)) { f._wasKin = f._rb.isKinematic; f._rb.isKinematic = true; }
            }
            void Undo() {
                if (_on && transform.localPosition == _lastPos && transform.localRotation == _lastRot) {
                    transform.localPosition -= _off; transform.localRotation *= Quaternion.Inverse(_rot);
                }
                _on = false;
            }
            void LateUpdate() {
                Undo();
                float t = Time.time - _t0; const float B = 0.16f;
                if (t < 0f) return;
                if (t > _T + B) { Land(); return; }
                float s = Mathf.Clamp01(t / _T);
                float y = t < _T ? 4f * _H * s * (1f - s) : 0.012f * 4f * (t - _T) / B * (1f - (t - _T) / B);
                // spin eases out right before touchdown so the card meets the table flat
                float turn = Mathf.SmoothStep(0f, 1f, s);
                var world = Vector3.up * y + _drift * Mathf.SmoothStep(0f, 1f, s);
                _off = transform.parent != null ? transform.parent.InverseTransformVector(world) : world;
                var wr = Quaternion.Slerp(Quaternion.identity, _yaw, turn) * Quaternion.AngleAxis(_spin * turn, _ax);
                var pr = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
                var cur = pr * transform.localRotation;
                _rot = Quaternion.Inverse(cur) * wr * cur;
                transform.localPosition += _off; transform.localRotation *= _rot;
                _lastPos = transform.localPosition; _lastRot = transform.localRotation; _on = true;
            }
            void Land() {
                // stays where it came down
                var world = _drift; var pr = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
                var cur = pr * transform.localRotation;
                transform.localPosition += transform.parent != null ? transform.parent.InverseTransformVector(world) : world;
                transform.localRotation *= Quaternion.Inverse(cur) * _yaw * cur;
                if (_rb != null) { _rb.isKinematic = _wasKin; if (!_wasKin) { _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; _rb.Sleep(); } }
                _on = false; enabled = false; Destroy(this);
            }
            void OnDestroy() { if (_on) Undo(); }
        }

        /// Everything small lying on the table (cards, tokens, coins, the box) jumps up for a moment and lands again,
        /// a little later the further it lies from the fist.
        static void HopPieces(Vector3 at, float power) {
            var picked = new System.Collections.Generic.HashSet<Transform>();
            foreach (var r in Object.FindObjectsByType<Renderer>()) {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is SkinnedMeshRenderer || r is ParticleSystemRenderer || r.gameObject.name == "SlamDent") continue;
                var b = r.bounds; var c = b.center;
                if (b.size.magnitude > 0.6f || Mathf.Abs(c.x) > SeatedBots.TopX + 0.15f || c.z < -0.85f || c.z > SeatedBots.TopZ1 + 0.15f || c.y < -0.05f || c.y > 0.28f) continue;
                if (r.GetComponentInParent<Camera>() != null || r.GetComponentInParent<Canvas>() != null || r.GetComponentInParent<Animator>() != null) continue;
                var t = r.transform;
                while (t.parent != null && Size(t.parent) < 0.6f) t = t.parent;
                picked.Add(t);
            }
            foreach (var t in picked) {
                bool inner = false; for (var p = t.parent; p != null && !inner; p = p.parent) inner = picked.Contains(p);
                if (inner) continue;
                float d = Vector3.Distance(new Vector3(t.position.x, 0, t.position.z), new Vector3(at.x, 0, at.z));
                Hop.Add(t, power * Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(d / 1.8f)) * Random.Range(0.8f, 1.15f), d * 0.06f);
            }
        }
        static float Size(Transform t) {
            var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return 0f;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b.size.magnitude;
        }

        /// One piece's jump: up and a little turned, down, one small bounce. Laid on top of wherever its own code puts it,
        /// and taken off again before that code runs next, so nothing drifts.
        public class Hop : MonoBehaviour
        {
            float _t0, _k; Vector3 _ax, _off, _lastPos; Quaternion _rot = Quaternion.identity, _lastRot; bool _on;
            public static void Add(Transform t, float k, float delay) {
                if (!t.TryGetComponent<Hop>(out var h)) h = t.gameObject.AddComponent<Hop>();
                h._t0 = Time.time + delay; h._k = k; h._ax = Random.onUnitSphere;
            }
            void Undo() {
                if (_on && transform.localPosition == _lastPos && transform.localRotation == _lastRot) {
                    transform.localPosition -= _off; transform.localRotation *= Quaternion.Inverse(_rot);
                }
                _on = false;
            }
            void LateUpdate() {
                Undo();
                float t = Time.time - _t0; const float T = 0.40f, T2 = 0.18f;
                if (t < 0f) return;
                if (t > T + T2) { Destroy(this); return; }
                float y = t < T ? 4f * t / T * (1f - t / T) : 0.22f * 4f * (t - T) / T2 * (1f - (t - T) / T2);
                var up = Vector3.up * 0.075f * _k * y;
                _off = transform.parent != null ? transform.parent.InverseTransformVector(up) : up;
                _rot = Quaternion.AngleAxis(22f * _k * y, _ax);
                transform.localPosition += _off; transform.localRotation *= _rot;
                _lastPos = transform.localPosition; _lastRot = transform.localRotation; _on = true;
            }
            void OnDestroy() { Undo(); }
        }

        // a wooden table thud: two low tones that die fast, and a short knock of noise on top
        static AudioClip MakeThud() {
            int sr = 44100, n = (int)(sr * 0.5f); var d = new float[n]; var r = new System.Random(7);
            for (int i = 0; i < n; i++) {
                float t = i / (float)sr;
                float body = Mathf.Sin(2 * Mathf.PI * 62f * t) * Mathf.Exp(-t * 11f) + 0.6f * Mathf.Sin(2 * Mathf.PI * 97f * t) * Mathf.Exp(-t * 16f);
                float knock = ((float)r.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 70f) * 0.55f;
                d[i] = Mathf.Clamp((body + knock) * 0.8f, -1f, 1f);
            }
            var c = AudioClip.Create("table thud", n, 1, sr, false); c.SetData(d, 0); return c;
        }

        /// A short jolt of the camera, added just before it draws and taken off right after, so it never fights the camera's own code.
        public class Shake : MonoBehaviour
        {
            float _amp; Vector3 _off; Quaternion _rot = Quaternion.identity;
            public void Kick(float a) { _amp = Mathf.Max(_amp, a); }
            void OnPreCull() {
                _amp = Mathf.MoveTowards(_amp, 0f, Time.deltaTime * 2.2f);
                if (_amp <= 0f) { _off = Vector3.zero; _rot = Quaternion.identity; return; }
                float t = Time.time * 38f, a = _amp * _amp;
                _off = new Vector3(Mathf.PerlinNoise(t, 1.3f) - 0.5f, Mathf.PerlinNoise(t, 7.1f) - 0.5f, 0f) * 0.05f * a;
                _rot = Quaternion.Euler((Mathf.PerlinNoise(t, 3.3f) - 0.5f) * 3f * a, 0f, (Mathf.PerlinNoise(t, 5.7f) - 0.5f) * 2.5f * a);
                transform.position += transform.rotation * _off; transform.rotation *= _rot;
            }
            void OnPostRender() {
                if (_off == Vector3.zero && _rot == Quaternion.identity) return;
                transform.rotation *= Quaternion.Inverse(_rot); transform.position -= transform.rotation * _off;
                _off = Vector3.zero; _rot = Quaternion.identity;
            }
        }
    }
}
