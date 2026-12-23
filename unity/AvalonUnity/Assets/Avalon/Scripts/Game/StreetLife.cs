#nullable disable
using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// Life outside the window: a lit raised highway out in the city with cars driving both ways (bodies, cabins,
    /// white headlights in front, red tail lights behind), and a quiet city sound underneath the game: a low traffic
    /// rumble, cars swishing past now and then, and a far horn once in a while. Its loudness is "Street noise" in settings.
    public class StreetLife : MonoBehaviour
    {
        class Car {
            public Transform T; public float X, Speed, Dir, Z;
            public float Len = 4.3f, Cruise, Wobble, Phase, LaneA, LaneB, LaneT = 1f, NextLane, Blink = -1f, BlinkSide; public bool Hazard, Cross; public float Lo, Hi;   // Cross: drives the street that runs away from the window (X = world z, Z = world x)
            public Renderer[] Ind = new Renderer[4]; public Renderer[] Tails = new Renderer[2];
        }
        readonly List<Car> _cars = new();
        // traffic lights: a stop line per direction, each light cycles green 14 s, amber 3 s, red 11 s
        class Signal { public float X, Offset; public Renderer[] Heads = new Renderer[6]; public int State = -1; }
        readonly List<Signal> _signals = new(); Material _redOn, _redOff, _ambOn, _ambOff, _grnOn, _grnOff;
        const float NoseYaw = 180f;   // the car models are straightened in Blender with the nose on +X; glTFast mirrors X
        float _x0, _x1, _y, _zMid; AudioSource _src; Material _amberOn, _amberOff, _tailOn, _tailOff; System.Random _rr = new(5);

        public void Build(Vector3 eye) {
            _y = RoomEnv.CityGroundY + 0.02f; float z = RoomEnv.CityNearZ + 11.4f; _x0 = -136f; _x1 = 224f;   // on the city's own avenue under the window (measured in the ccity model), not a bridge floating through it
            var concrete = Lit(new Color(0.26f, 0.26f, 0.27f), 0.1f);
            var lamp = Unlit(new Color(1f, 0.72f, 0.38f) * 4f);
            for (float x = _x0; x < _x1; x += 33f) {   // street lamps along the parapet
                Box(transform, concrete, new Vector3(x, _y + 2.4f, z - 9.4f), new Vector3(0.18f, 4.6f, 0.18f));
                Ball(lamp, new Vector3(x, _y + 4.7f, z - 8.8f), 0.28f);
                var pool = new GameObject("Lamp").AddComponent<Light>(); pool.transform.SetParent(transform, false);
                pool.transform.position = new Vector3(x, _y + 4.5f, z - 7.0f); pool.type = LightType.Point; pool.range = 18f; pool.intensity = 2.0f;
                pool.color = new Color(1f, 0.7f, 0.4f); pool.shadows = LightShadows.None; pool.renderMode = LightRenderMode.ForceVertex;
            }
            var head = Unlit(new Color(1f, 0.95f, 0.85f) * 2.2f);
            _tailOff = Unlit(new Color(0.9f, 0.05f, 0.03f) * 1.1f); _tailOn = Unlit(new Color(1f, 0.1f, 0.05f) * 3f);   // brake lights flare
            _amberOff = Unlit(new Color(0.25f, 0.12f, 0.02f)); _amberOn = Unlit(new Color(1f, 0.55f, 0.05f) * 3f); _zMid = z;
            var paints = new[] { new Color(0.55f, 0.06f, 0.05f), new Color(0.08f, 0.10f, 0.14f), new Color(0.75f, 0.75f, 0.78f), new Color(0.05f, 0.05f, 0.05f), new Color(0.10f, 0.22f, 0.45f), new Color(0.85f, 0.62f, 0.10f) };
            var glass = Lit(new Color(0.04f, 0.05f, 0.07f), 0.9f);
            var rnd = new System.Random(11);
            for (int i = 0; i < 36; i++) {
                bool cross = i >= 22;
                float dir = i % 2 == 0 ? 1f : -1f, lz = cross ? (dir > 0 ? 2.6f : -2.6f) : z + (dir > 0 ? 2.6f : -2.6f) + (i % 4 < 2 ? 0 : (dir > 0 ? 2.4f : -2.4f)) * 0.5f;
                var root = new GameObject("Car").transform; root.SetParent(transform, false);
                bool van = rnd.NextDouble() < 0.18;
                // real car models dropped in Resources/Cars (Sketchfab, see CREDITS.md) replace the box bodies
                var models = _models ??= Resources.LoadAll<GameObject>("Cars");
                GameObject model = null;
                if (models.Length > 0) {   // mostly private cars, now and then a bus, taxi, police car or truck
                    model = models[rnd.Next(models.Length)];
                    if (model.name.StartsWith("civil") && rnd.NextDouble() > 0.35) for (int tries = 0; tries < 10 && model.name.StartsWith("civil"); tries++) model = models[rnd.Next(models.Length)];
                    var mn = model.name.ToLowerInvariant(); van = mn.Contains("bus") || mn.Contains("truck") || mn.Contains("van");
                }
                var paint = Lit(paints[rnd.Next(paints.Length)], 0.65f);
                float L = van ? 5.2f : 4.3f, H = van ? 1.9f : 0.75f;
                var car = new Car();
                if (model) {
                    var m = Instantiate(model, root); var bb = Bounds(m);
                    float len = Mathf.Max(bb.size.x, bb.size.z), k = len > 2.5f && len < 16f ? 1f : 4.4f / Mathf.Max(0.1f, len); m.transform.localScale *= k;   // keep the real size (a bus is long)
                    m.transform.localRotation = Quaternion.Euler(0, NoseYaw, 0) * m.transform.localRotation;   // nose along +x (every model has the same nose direction)
                    bb = Bounds(m); m.transform.position += new Vector3(root.position.x - bb.center.x, root.position.y - bb.min.y, root.position.z - bb.center.z);
                    L = bb.size.x; H = bb.size.y * 0.5f;
                } else {
                    Box(root, paint, new Vector3(0, 0.55f, 0), new Vector3(L, H * 0.75f + 0.3f, 1.85f), true);
                    if (!van) Box(root, glass, new Vector3(-0.25f, 1.25f, 0), new Vector3(2.3f, 0.62f, 1.6f), true);
                }
                for (int s = -1; s <= 1; s += 2) {
                    Ball(head, root, new Vector3(L * 0.5f, 0.62f, s * 0.68f), 0.12f);
                    car.Tails[(s + 1) / 2] = Ball(_tailOff, root, new Vector3(-L * 0.5f, 0.68f, s * 0.72f), 0.11f);
                    car.Ind[(s + 1) / 2] = Ball(_amberOff, root, new Vector3(L * 0.48f, 0.66f, s * 0.86f), 0.08f);       // front corner indicators
                    car.Ind[2 + (s + 1) / 2] = Ball(_amberOff, root, new Vector3(-L * 0.48f, 0.74f, s * 0.86f), 0.08f);  // rear
                }
root.rotation = Quaternion.Euler(0, dir > 0 ? 0 : 180, 0);
                // every car its own pace: trucks and vans slow, some drivers fast, a slow drift in speed, and their own lane habits
                float cr = (van ? 7f : 10f) + (float)rnd.NextDouble() * (van ? 5f : 12f);
                car.T = root; car.Len = L; car.Cross = cross; car.Lo = cross ? z - 16f : _x0; car.Hi = cross ? z + 240f : _x1;
                car.X = cross ? car.Lo + (car.Hi - car.Lo) * ((i - 22) + (float)rnd.NextDouble() * 0.5f) / 14f : _x0 + (_x1 - _x0) * (i + (float)rnd.NextDouble() * 0.5f) / 22f; car.Speed = cr; car.Cruise = cr; car.Dir = dir; car.Z = lz;
                car.LaneA = car.LaneB = lz; car.Wobble = 0.08f + (float)rnd.NextDouble() * 0.18f; car.Phase = (float)rnd.NextDouble() * 50f;
                car.NextLane = cross ? 1e9f : 3f + (float)rnd.NextDouble() * 25f; car.Hazard = rnd.NextDouble() < 0.05;
                _cars.Add(car);
            }
            Signals(z, concrete);
            _src = gameObject.AddComponent<AudioSource>(); _src.clip = CityClip(); _src.loop = true; _src.spatialBlend = 0f; _src.playOnAwake = false;
            _src.volume = 0f;   // the road sound is off (by request); the cars stay
            Debug.Log($"[Avalon] street life: highway at y {_y:F1} z {z:F0}, {_cars.Count} cars, city sound {_src.clip.length:F0} s");
        }

        void Update() {
            float dt = Time.deltaTime;
            float t = Time.time;
            foreach (var c in _cars) {
                // Intelligent Driver Model (Treiber; the car-following law in traffic-simulation-de / movsim): bumper gap to the car ahead
                float gap = 999f, aheadV = 0f;
                foreach (var o in _cars) if (o != c && o.Cross == c.Cross && o.Dir == c.Dir && Mathf.Abs(o.Z - c.Z) < 1.0f) {
                    float d = Mathf.Repeat((o.X - c.X) * c.Dir, c.Hi - c.Lo); d -= (o.Len + c.Len) * 0.5f; if (d < gap) { gap = d; aheadV = o.Speed; }
                }
                if (c.Cross) {   // the side street gets green only while the avenue is red
                    float u = Mathf.Repeat(t + _signals[0].Offset, 28f); int cs = u >= 17.5f && u < 25f ? 0 : u >= 25f && u < 27.5f ? 1 : 2;
                    float d = (_zMid - c.Dir * 10.5f - c.X) * c.Dir - c.Len * 0.5f;
                    if (d > -0.5f && d < 60f && (cs == 2 || (cs == 1 && d > c.Speed * c.Speed / 6f)) && d < gap) { gap = Mathf.Max(0.05f, d); aheadV = 0f; }
                } else foreach (var sg in _signals) {   // a red (or amber you can still stop for) light is a standing car at the stop line
                    float stop = sg.X - c.Dir * 11.5f, d = (stop - c.X) * c.Dir - c.Len * 0.5f; int st = Phase(sg, c.Dir);
                    if (d > -0.5f && d < 60f && (st == 2 || (st == 1 && d > c.Speed * c.Speed / 6f)) && d < gap) { gap = Mathf.Max(0.05f, d); aheadV = 0f; }
                }
                float want = c.Cruise * (1f + c.Wobble * Mathf.Sin(t * 0.13f + c.Phase));
                const float A = 1.6f, B = 3.2f, S0 = 2.2f, Th = 1.3f;
                float sStar = S0 + Mathf.Max(0f, c.Speed * Th + c.Speed * (c.Speed - aheadV) / (2f * Mathf.Sqrt(A * B)));
                float acc = A * (1f - Mathf.Pow(c.Speed / Mathf.Max(1f, want), 4f) - (sStar / Mathf.Max(0.1f, gap)) * (sStar / Mathf.Max(0.1f, gap)));
                acc = Mathf.Clamp(acc, -9f, A); bool brake = acc < -0.8f;
                c.Speed = Mathf.Max(0f, c.Speed + acc * dt);
                c.X += c.Dir * c.Speed * dt;
                if (c.X > c.Hi) c.X -= c.Hi - c.Lo; else if (c.X < c.Lo) c.X += c.Hi - c.Lo;
                // now and then a driver signals for a few blinks, then moves over to the other lane
                c.NextLane -= dt;
                if (!c.Cross && c.NextLane <= 0f && c.Blink < 0f && c.LaneT >= 1f) { c.Blink = 0f; c.LaneA = c.Z; c.LaneB = _zMid + c.Dir * ((Mathf.Abs(c.Z - _zMid) > 3.2f) ? 2.6f : 3.8f); c.BlinkSide = Mathf.Sign((c.LaneB - c.LaneA) * c.Dir); }
                if (c.Blink >= 0f) {
                    c.Blink += dt;
                    if (c.Blink > 1.6f && c.LaneT >= 1f) c.LaneT = 0f;
                    if (c.LaneT < 1f) { c.LaneT = Mathf.Min(1f, c.LaneT + dt / 2.2f); c.Z = Mathf.Lerp(c.LaneA, c.LaneB, Mathf.SmoothStep(0f, 1f, c.LaneT)); if (c.LaneT >= 1f) { c.Blink = -1f; c.NextLane = 8f + (float)_rr.NextDouble() * 30f; } }
                }
                bool on = Mathf.Repeat(t * 1.5f + c.Phase, 1f) < 0.5f;
                for (int q = 0; q < 4; q++) {
                    bool lit = on && (c.Hazard || (c.Blink >= 0f && (q % 2 == 1) == (c.BlinkSide > 0f)));
                    var m = lit ? _amberOn : _amberOff; if (c.Ind[q].sharedMaterial != m) c.Ind[q].sharedMaterial = m;
                }
                var tm = brake || c.Speed < 0.5f ? _tailOn : _tailOff; if (c.Tails[0].sharedMaterial != tm) { c.Tails[0].sharedMaterial = tm; c.Tails[1].sharedMaterial = tm; }
                float yaw = (c.LaneT < 1f ? (c.LaneB - c.LaneA) * Mathf.Sin(c.LaneT * Mathf.PI) * -4f : 0f);
                if (c.Cross) c.T.SetPositionAndRotation(new Vector3(c.Z, _y, c.X), Quaternion.Euler(0, c.Dir > 0 ? -90 : 90, 0));
                else c.T.SetPositionAndRotation(new Vector3(c.X, _y, c.Z), Quaternion.Euler(0, (c.Dir > 0 ? 0 : 180) + yaw * c.Dir, 0));
            }
            foreach (var sg in _signals) for (int d = 0; d < 2; d++) {
                int st = Phase(sg, d == 0 ? 1f : -1f);
                var hs = sg.Heads; int o = d * 3;
                Set(hs[o], st == 2 ? _redOn : _redOff); Set(hs[o + 1], st == 1 ? _ambOn : _ambOff); Set(hs[o + 2], st == 0 ? _grnOn : _grnOff);
            }
            if (_src) _src.volume = 0.32f * Vol.Street;
        }

        // ---- a 24 s loop made from noise: rumble, passing cars, a far horn
        static AudioClip CityClip() {
            const int hz = 22050; int n = hz * 24; var d = new float[n]; var rnd = new System.Random(5);
            float b = 0, lp = 0, lp2 = 0;
            for (int i = 0; i < n; i++) {   // brown-ish rumble
                float w = (float)rnd.NextDouble() * 2f - 1f; b = Mathf.Clamp(b + w * 0.02f, -1f, 1f) * 0.998f;
                lp += (w - lp) * 0.08f; d[i] = b * 0.55f + lp * 0.10f;
            }
            for (int k = 0; k < 9; k++) {   // cars passing: a swelling band of noise that pans in loudness and pitch
                int at = rnd.Next(n), len = (int)(hz * (2.2f + (float)rnd.NextDouble() * 2f)); float amp = 0.25f + (float)rnd.NextDouble() * 0.25f;
                for (int j = 0; j < len; j++) {
                    float u = j / (float)len, env = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 3f);
                    float w = (float)rnd.NextDouble() * 2f - 1f; lp2 += (w - lp2) * (0.05f + 0.10f * (1f - u));
                    d[(at + j) % n] += lp2 * env * amp * 2.2f;
                }
            }
            for (int k = 0; k < 2; k++) {   // a far car horn
                int at = rnd.Next(n), len = (int)(hz * 0.45f); float f = 380f + k * 60f;
                for (int j = 0; j < len; j++) {
                    float u = j / (float)len, env = Mathf.Min(1f, u * 20f) * Mathf.Min(1f, (1f - u) * 8f);
                    float s = Mathf.Sin(2 * Mathf.PI * f * j / hz) + 0.6f * Mathf.Sin(2 * Mathf.PI * f * 1.26f * j / hz);
                    d[(at + j) % n] += Mathf.Clamp(s, -1f, 1f) * env * 0.05f;
                }
            }
            int fade = hz / 2;   // seamless loop: cross-fade the end into the start
            for (int j = 0; j < fade; j++) { float u = j / (float)fade; d[j] = d[j] * u + d[n - fade + j] * (1f - u); }
            var clip = AudioClip.Create("City", n - fade, 1, hz, false); var o = new float[n - fade]; System.Array.Copy(d, o, n - fade);
            float peak = 0; foreach (var x in o) peak = Mathf.Max(peak, Mathf.Abs(x)); if (peak > 0) for (int j = 0; j < o.Length; j++) o[j] *= 0.8f / peak;
            clip.SetData(o, 0); return clip;
        }

        static Material Lit(Color c, float gloss) {
            var m = new Material(Shader.Find("Standard")); m.color = c; m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", gloss * 0.5f); return m;
        }
        static Material Unlit(Color c) { var m = new Material(Shader.Find("Unlit/Color")); m.color = c; return m; }
        static Transform Box(Transform parent, Material m, Vector3 p, Vector3 s, bool local = false) {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); if (local) g.transform.localPosition = p; else g.transform.position = p;
            g.transform.localScale = s; var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }
        void Ball(Material m, Vector3 p, float s) => Ball(m, transform, p, s, false);
        GameObject[] _models;
        static Bounds Bounds(GameObject g) { var rs = g.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : new Bounds(g.transform.position, Vector3.one); foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
        static Renderer Ball(Material m, Transform parent, Vector3 p, float s, bool local = true) {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); if (local) g.transform.localPosition = p; else g.transform.position = p;
            g.transform.localScale = Vector3.one * s; var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return r;
        }
        static void Set(Renderer r, Material m) { if (r && r.sharedMaterial != m) r.sharedMaterial = m; }
        /// 0 green, 1 amber, 2 red; the two directions are the same light, so both stop together
        int Phase(Signal sg, float dir) { float p = Mathf.Repeat(Time.time + sg.Offset, 28f); return p < 14f ? 0 : p < 17f ? 1 : 2; }
        void Signals(float z, Material concrete) {
            _redOn = Unlit(new Color(1f, 0.08f, 0.05f) * 2.6f); _redOff = Unlit(new Color(0.18f, 0.03f, 0.02f));
            _ambOn = Unlit(new Color(1f, 0.6f, 0.05f) * 2.6f); _ambOff = Unlit(new Color(0.18f, 0.11f, 0.02f));
            _grnOn = Unlit(new Color(0.1f, 1f, 0.45f) * 2.2f); _grnOff = Unlit(new Color(0.02f, 0.14f, 0.06f));
            var pole = Lit(new Color(0.12f, 0.13f, 0.14f), 0.5f); var housing = Lit(new Color(0.03f, 0.03f, 0.03f), 0.3f); var paint = Unlit(new Color(0.75f, 0.75f, 0.72f));
            foreach (var (x, off) in new[] { (0f, 0f), (-65f, 9f), (130f, 5f) }) {   // the cross streets of the city grid
                var sg = new Signal { X = x, Offset = off };
                for (int k = -6; k <= 6; k++) for (int e = -1; e <= 1; e += 2) Box(transform, paint, new Vector3(x + e * 9.6f, _y + 0.01f, z + k * 1.15f), new Vector3(2.6f, 0.02f, 0.55f));   // zebra crossings on both sides of the junction
                for (int d = 0; d < 2; d++) {   // a pole on each side of the road, arm over the lanes, the head facing the oncoming cars
                    float sd = d == 0 ? 1f : -1f, px = x - sd * 12f, pz = z + sd * 8.9f;   // sd = the traffic direction this head stops
                    Box(transform, pole, new Vector3(px, _y + 2.6f, pz), new Vector3(0.16f, 5.6f, 0.16f));
                    Box(transform, pole, new Vector3(px, _y + 5.3f, pz - sd * 2.4f), new Vector3(0.1f, 0.1f, 4.8f));
                    var hx = px - sd * 0.18f; var hz = pz - sd * 3.6f;
                    Box(transform, housing, new Vector3(hx, _y + 4.7f, hz), new Vector3(0.3f, 1.05f, 0.38f));
                    for (int q = 0; q < 3; q++) sg.Heads[d * 3 + q] = Ball(_redOff, transform, new Vector3(hx - sd * 0.16f, _y + 5.03f - q * 0.33f, hz), 0.24f, false);
                    Box(transform, paint, new Vector3(x - sd * 11.3f, _y + 0.01f, z + sd * 4.2f), new Vector3(0.35f, 0.02f, 7.6f));   // stop line
                }
                _signals.Add(sg);
            }
        }
    }
}
