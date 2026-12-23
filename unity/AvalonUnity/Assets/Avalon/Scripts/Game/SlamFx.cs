using UnityEngine;

namespace Avalon.Game
{
    /// What a fist on the table leaves behind: a puff of dust and a few wood chips where each fist lands,
    /// a heavy crack you hear across the room, and a small dent with hairline cracks that stays until the game ends.
    public static class SlamFx
    {
        static Material _puffMat, _chipMat, _dentMat;
        static AudioClip _slam;
        public static Vector3 LastPos;

        public static void Play(Vector3 at, float power) {
            // keep the hit on the table top, a little inside its edge
            at.x = Mathf.Clamp(at.x, -SeatedBots.TopX + 0.07f, SeatedBots.TopX - 0.07f);
            at.z = Mathf.Clamp(at.z, -0.7f + 0.07f, SeatedBots.TopZ1 - 0.07f);
            at.y = 0f; LastPos = at;
            var dir = new Vector3(at.x, 0f, at.z - 0.05f); if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
            var side = Vector3.Cross(Vector3.up, dir.normalized);   // the two fists land side by side along the edge
            var parent = TableShow.I != null ? TableShow.I.transform.parent : null;   // dents live with the table: a new game starts clean
            for (int f = -1; f <= 1; f += 2) {
                var p = at + side * (0.11f * f) + new Vector3(Random.Range(-0.015f, 0.015f), 0f, Random.Range(-0.015f, 0.015f));
                Dust(p, power, parent);
                Dent(p, parent);
            }
            Sound(at, power);
        }

        // ---------- dust and chips
        static void Dust(Vector3 at, float power, Transform parent) {
            var go = new GameObject("SlamDust"); go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at + Vector3.up * 0.01f, Quaternion.identity);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.duration = 1f; m.loop = false; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.75f * power);
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.64f, 0.58f, 0.49f, 0.42f), new Color(0.50f, 0.45f, 0.38f, 0.34f));
            m.gravityModifier = -0.02f; m.maxParticles = 64;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)20, (short)26) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.035f; sh.rotation = new Vector3(90f, 0f, 0f);
            var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 0.04f; lv.dampen = 0.09f;   // the puff spreads fast, then hangs
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.35f, 1.25f), new Keyframe(1f, 2.1f)));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = PuffMat(); r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.sortingFudge = -2f;

            // splinters and grit: a few dark specks jump up and patter back onto the table
            var cg = new GameObject("SlamChips"); cg.transform.SetParent(go.transform, false);
            var cp = cg.AddComponent<ParticleSystem>(); cp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var cm = cp.main;
            cm.duration = 1f; cm.loop = false; cm.playOnAwake = false; cm.simulationSpace = ParticleSystemSimulationSpace.World;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.25f * power);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.011f);
            cm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.20f, 0.14f, 0.09f, 1f), new Color(0.55f, 0.45f, 0.33f, 1f));
            cm.gravityModifier = 1f; cm.maxParticles = 24;
            var ce = cp.emission; ce.rateOverTime = 0f; ce.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)9, (short)15) });
            var cs = cp.shape; cs.shapeType = ParticleSystemShapeType.Cone; cs.angle = 38f; cs.radius = 0.02f; cs.rotation = new Vector3(-90f, 0f, 0f);
            var cc = cp.collision; cc.enabled = true; cc.type = ParticleSystemCollisionType.World; cc.mode = ParticleSystemCollisionMode.Collision3D;
            cc.bounce = 0.25f; cc.dampen = 0.6f; cc.radiusScale = 0.5f; cc.quality = ParticleSystemCollisionQuality.Medium;
            var cco = cp.colorOverLifetime; cco.enabled = true;
            var g2 = new Gradient();
            g2.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            cco.color = g2;
            var cr = cg.GetComponent<ParticleSystemRenderer>(); cr.sharedMaterial = ChipMat();
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; cr.receiveShadows = false;

            ps.Play(true);
            Object.Destroy(go, 2.5f);
        }

        // ---------- the dent
        static void Dent(Vector3 at, Transform parent) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "SlamDent";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, true);
            float s = Random.Range(0.095f, 0.115f);
            var face = new Vector3(-at.x, 0f, 0.05f - at.z);   // knuckles point to the middle of the table
            float yaw = face.sqrMagnitude > 1e-4f ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : 0f;
            go.transform.SetPositionAndRotation(at + Vector3.up * 0.0016f, Quaternion.Euler(90f, yaw + Random.Range(-12f, 12f), 0f));
            go.transform.localScale = new Vector3(s, s * 0.85f, 1f);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = DentMat();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        static Material PuffMat() {
            if (_puffMat != null) return _puffMat;
            int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "puff" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(u * u + v * v);
                float noise = Mathf.PerlinNoise(x * 0.11f + 3.1f, y * 0.11f + 7.7f) * 0.55f + Mathf.PerlinNoise(x * 0.27f, y * 0.27f + 1.3f) * 0.45f;
                float a = Mathf.Clamp01(1f - d) ; a = a * a * (0.55f + 0.75f * noise);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
            }
            t.SetPixels32(px); t.Apply();
            _puffMat = new Material(Shader.Find("Sprites/Default")) { name = "SlamPuff", mainTexture = t, renderQueue = 3100 };
            return _puffMat;
        }
        static Material ChipMat() {
            if (_chipMat != null) return _chipMat;
            int n = 16; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "chip" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u) * 1.6f, Mathf.Abs(v))) * 4f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px); t.Apply();
            _chipMat = new Material(Shader.Find("Sprites/Default")) { name = "SlamChip", mainTexture = t, renderQueue = 3090 };
            return _chipMat;
        }
        /// A fist-shaped press in the wood: a soft dark smudge with four knuckle hollows, and a few short splits that run along the grain.
        static Material DentMat() {
            if (_dentMat != null) return _dentMat;
            int n = 256; var col = new Color[n * n];
            var rnd = new System.Random(11);
            var knuckles = new[] { new Vector2(-0.33f, 0.12f), new Vector2(-0.11f, 0.18f), new Vector2(0.11f, 0.17f), new Vector2(0.32f, 0.10f) };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float wob = 0.10f * (Mathf.PerlinNoise(x * 0.035f + 2f, y * 0.035f + 9f) - 0.5f);
                float palm = Mathf.Sqrt(u * u / 0.36f + (v + 0.05f) * (v + 0.05f) / 0.13f) + wob;   // the flat of the fist, wider than deep
                float press = Mathf.Clamp01(1f - palm); press = press * press * 0.55f;
                foreach (var k in knuckles) {
                    float d = Vector2.Distance(new Vector2(u, v), k) + wob * 0.5f;
                    press = Mathf.Max(press, Mathf.Clamp01(1f - d / 0.13f) * 0.9f);
                }
                float lit = 0f;   // the far wall of each knuckle hollow catches the light: a thin bright crescent gives it depth
                foreach (var k in knuckles) {
                    float d0 = Vector2.Distance(new Vector2(u, v), k), d1 = Vector2.Distance(new Vector2(u, v), k + new Vector2(0f, 0.045f));
                    lit = Mathf.Max(lit, Mathf.Clamp01(1f - d1 / 0.15f) - Mathf.Clamp01(1f - d0 / 0.13f) * 1.4f);
                }
                lit = Mathf.Clamp01(lit) * 0.9f;
                float grain = Mathf.PerlinNoise(x * 0.5f, y * 0.04f);   // the press shows more in the soft grain lines
                float a = press * (0.34f + 0.22f * grain);
                var c = new Color(0.06f, 0.035f, 0.02f, a);
                if (lit > a) c = new Color(1f, 0.92f, 0.78f, lit * 0.5f);
                col[y * n + x] = c;
            }
            // short splits along the grain, starting from the knuckles
            for (int k = 0; k < 4; k++) {
                if (rnd.NextDouble() < 0.35) continue;
                var st = knuckles[k];
                float dir = rnd.NextDouble() < 0.5 ? 0f : Mathf.PI, a = dir + ((float)rnd.NextDouble() - 0.5f) * 0.25f;
                float px0 = st.x, py0 = st.y + ((float)rnd.NextDouble() - 0.5f) * 0.1f, len = 0.18f + (float)rnd.NextDouble() * 0.3f;
                int steps = 60;
                for (int s2 = 0; s2 < steps; s2++) {
                    float f = s2 / (float)steps;
                    a = dir + Mathf.Clamp(a - dir + ((float)rnd.NextDouble() - 0.5f) * 0.12f, -0.2f, 0.2f);
                    px0 += Mathf.Cos(a) * len / steps; py0 += Mathf.Sin(a) * len / steps;
                    if (Mathf.Abs(px0) > 0.95f || Mathf.Abs(py0) > 0.95f) break;
                    Stamp(col, n, px0, py0, Mathf.Lerp(1.1f, 0.35f, f), new Color(0.03f, 0.02f, 0.015f), Mathf.Lerp(0.55f, 0f, f));
                }
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "dent", anisoLevel = 4 };
            t.SetPixels(col); t.Apply(true);
            _dentMat = new Material(Shader.Find("Sprites/Default")) { name = "SlamDent", mainTexture = t, renderQueue = 2992 };
            return _dentMat;
        }
        static void Stamp(Color[] col, int n, float u, float v, float w, Color c, float a) {
            float cx = (u + 1f) * 0.5f * n, cy = (v + 1f) * 0.5f * n; int r = Mathf.CeilToInt(w + 1);
            for (int y = (int)cy - r; y <= (int)cy + r; y++) for (int x = (int)cx - r; x <= (int)cx + r; x++) {
                if (x < 0 || y < 0 || x >= n || y >= n) continue;
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float k = Mathf.Clamp01(w - d + 0.5f) * a; if (k <= 0f) continue;
                var o = col[y * n + x]; float na = k + o.a * (1f - k);
                col[y * n + x] = new Color((c.r * k + o.r * o.a * (1f - k)) / Mathf.Max(na, 1e-4f), (c.g * k + o.g * o.a * (1f - k)) / Mathf.Max(na, 1e-4f), (c.b * k + o.b * o.a * (1f - k)) / Mathf.Max(na, 1e-4f), na);
            }
        }

        // ---------- the sound: a sharp crack on top of a deep wooden boom, loud enough to make everyone look up
        static void Sound(Vector3 at, float power) {
            if (_slam == null) _slam = MakeSlam();
            var go = new GameObject("SlamSound"); go.transform.position = at + Vector3.up * 0.1f;
            var src = go.AddComponent<AudioSource>();
            src.clip = _slam; src.spatialBlend = 0.65f; src.rolloffMode = AudioRolloffMode.Logarithmic; src.minDistance = 2.5f; src.maxDistance = 20f;
            src.dopplerLevel = 0f; src.volume = Mathf.Clamp01(power) * Vol.Fx; src.pitch = Random.Range(0.94f, 1.05f);
            src.Play(); Object.Destroy(go, _slam.length + 0.2f);
        }
        static AudioClip MakeSlam() {
            int sr = 44100, n = (int)(sr * 0.9f); var d = new float[n]; var r = new System.Random(3);
            float hp = 0f, prev = 0f, peak = 1e-4f;
            for (int i = 0; i < n; i++) {
                float t = i / (float)sr;
                float body = Mathf.Sin(2 * Mathf.PI * 58f * t) * Mathf.Exp(-t * 9f) + 0.7f * Mathf.Sin(2 * Mathf.PI * 92f * t) * Mathf.Exp(-t * 13f);
                float wood = 0.55f * Mathf.Sin(2 * Mathf.PI * 186f * t) * Mathf.Exp(-t * 20f) + 0.38f * Mathf.Sin(2 * Mathf.PI * 347f * t) * Mathf.Exp(-t * 30f)
                           + 0.22f * Mathf.Sin(2 * Mathf.PI * 612f * t) * Mathf.Exp(-t * 46f) + 0.12f * Mathf.Sin(2 * Mathf.PI * 1130f * t) * Mathf.Exp(-t * 70f);
                float w = (float)r.NextDouble() * 2f - 1f;
                hp = 0.86f * (hp + w - prev); prev = w;   // high-passed noise: the crack of the fist hitting
                float crack = hp * (Mathf.Exp(-t * 140f) * 1.1f + Mathf.Exp(-t * 25f) * 0.12f);
                float att = Mathf.Clamp01(t / 0.0015f);
                float s = att * (body * 1.0f + wood + crack);
                d[i] = s; peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            float k = 0.97f / peak;
            for (int i = 0; i < n; i++) d[i] = (float)System.Math.Tanh(d[i] * k * 1.3f) * 0.97f;   // gently saturated: loud and full, never clipping
            var c = AudioClip.Create("table slam", n, 1, sr, false); c.SetData(d, 0); return c;
        }
    }
}
