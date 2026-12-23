#nullable enable
using UnityEngine;
using UnityEngine.Rendering;

namespace Avalon.Game {
    /// The room around the box table, and the view out of its window.
    /// Models (CC Attribution, via Sketchfab):
    ///   "Modern Dining Room" by dylanheyes  — sketchfab.com/3d-models/modern-dining-room-df3f3c9f6233447eb8b7ee129f3bace5
    ///   "city at night low poly skyscrapers" by dasy444 (Sketchfab Standard licence)
    ///                                       — sketchfab.com/3d-models/city-at-night-low-poly-skyscrapers-dc1294de66194054961c16aa74fda2cb
    /// Textures were shrunk to 1024 to fit this PC's memory; the city's sky dome was made emissive and double-sided.
    /// The game sits on the room's own dining table (its top is 2.6 x 1.5 m, the size of the old slab);
    /// the room's white backdrop plane is dropped and the outdoor scene stands beyond the window,
    /// which faces the player (+z). The sun shines in through that window.
    public static class RoomEnv {
        public static Light? Sun;
        // tuning (night city view and table)
        public static float CityGroundY = -16f, CityNearZ = 6f;
        public static float CityX = 0f, CityY = -19f, CityZ = 58f, CityScale = 8f, CityYaw = 0f;
        public static float TableTint = 0.36f, AmbSky = 0.27f;

        /// The model is a three-walled set, open on the side behind the player (looking back showed black space).
        /// Close it with a fourth wall in the room's own wall material, from floor to ceiling.
        /// The back wall made from the room's own left wall: its triangles turned to face the room from behind and
        /// stretched to the room's width, so it carries exactly the same paint, panels and baked light as the side walls.
        static bool CopySideWall(Transform room, Renderer walls, Bounds b) {
            var mf = walls.GetComponent<MeshFilter>(); var src = mf != null ? mf.sharedMesh : null;
            if (src == null || !src.isReadable) return false;
            var tf = walls.transform; var V = src.vertices; var U = src.uv; var U2 = src.uv2; var C = src.colors; var nu2 = new System.Collections.Generic.List<Vector2>(); var nc = new System.Collections.Generic.List<Color>(); int sub = -1; int[] T = null;
            var W = new Vector3[V.Length]; for (int i = 0; i < V.Length; i++) W[i] = tf.TransformPoint(V[i]);
            var keep = new System.Collections.Generic.List<int>();
            float lo = float.MaxValue, hi = float.MinValue, ylo = float.MaxValue, yhi = float.MinValue, xs = 0; int nx = 0;
            for (int sm = 0; sm < src.subMeshCount && sub < 0; sm++) { T = src.GetTriangles(sm);
            for (int t = 0; t < T.Length; t += 3) {
                Vector3 a = W[T[t]], c = W[T[t + 1]], d = W[T[t + 2]];
                var n = Vector3.Cross(c - a, d - a); if (n.sqrMagnitude < 1e-10f) continue; n.Normalize();
                if (Mathf.Abs(n.x) < 0.9f || (a.x + c.x + d.x) / 3f > b.center.x - b.size.x * 0.3f) continue;   // the left wall only
                keep.Add(T[t]); keep.Add(T[t + 1]); keep.Add(T[t + 2]);
                foreach (var p in new[] { a, c, d }) { lo = Mathf.Min(lo, p.z); hi = Mathf.Max(hi, p.z); ylo = Mathf.Min(ylo, p.y); yhi = Mathf.Max(yhi, p.y); xs += p.x; nx++; }
            }
            if (keep.Count > 0) sub = sm; }
            if (keep.Count < 6 || hi - lo < 1f) return false;
            float zc = (lo + hi) * 0.5f, xc = xs / nx, sx = (b.size.x + 0.2f) / (hi - lo);
            var map = new System.Collections.Generic.Dictionary<int, int>(); var nv = new System.Collections.Generic.List<Vector3>(); var nu = new System.Collections.Generic.List<Vector2>(); var nt = new int[keep.Count];
            for (int k = 0; k < keep.Count; k++) {
                int i = keep[k];
                if (!map.TryGetValue(i, out int j)) {
                    j = nv.Count; map[i] = j; var p = W[i];
                    // left wall: along z, facing +x  ->  back wall: along x, facing +z
                    nv.Add(new Vector3(b.center.x - (p.z - zc) * sx, p.y, lo + 0.012f + (p.x - xc)));   // on the room's own back plane (where the side wall ends), so it covers the dark opening there
                    nu.Add(U.Length > i ? U[i] : Vector2.zero); if (U2.Length > i) nu2.Add(U2[i]); if (C.Length > i) nc.Add(C[i]);
                }
                nt[k] = j;
            }
            var mesh = new Mesh { name = "BackWall" }; if (nv.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            // one face only, wound to face into the room (+z), so the double-sided wall shader has no twin to z-fight with
            var both = new int[nt.Length];
            for (int k = 0; k < nt.Length; k += 3) {
                var fn = Vector3.Cross(nv[nt[k + 1]] - nv[nt[k]], nv[nt[k + 2]] - nv[nt[k]]);
                both[k] = nt[k]; if (fn.z >= 0f) { both[k + 1] = nt[k + 1]; both[k + 2] = nt[k + 2]; } else { both[k + 1] = nt[k + 2]; both[k + 2] = nt[k + 1]; }
            }
            mesh.SetVertices(nv); mesh.SetUVs(0, nu); if (nu2.Count == nv.Count) mesh.SetUVs(1, nu2); if (nc.Count == nv.Count) mesh.SetColors(nc); mesh.triangles = both;
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var w = new GameObject("BackWall", typeof(MeshFilter), typeof(MeshRenderer));
            w.GetComponent<MeshFilter>().sharedMesh = mesh; w.transform.SetParent(room, true);
            var mr = w.GetComponent<MeshRenderer>(); var mats = walls.sharedMaterials; mr.sharedMaterial = sub >= 0 && sub < mats.Length ? mats[sub] : walls.sharedMaterial;
            mr.shadowCastingMode = ShadowCastingMode.TwoSided; mr.receiveShadows = true;
            // same baked light as the wall it was copied from: reuse its lightmap texels
            if (walls.lightmapIndex >= 0 && nu2.Count == nv.Count) { mr.lightmapIndex = walls.lightmapIndex; mr.lightmapScaleOffset = walls.lightmapScaleOffset; }
            // the corner behind you gets almost no direct light: lift it to the side walls' level so it never reads as a black hole
            var src0 = mr.sharedMaterial; Texture tex = null; Vector2 ts = Vector2.one, to = Vector2.zero;
            foreach (var pn in new[] { "baseColorTexture", "_BaseMap", "_MainTex" }) if (src0 != null && src0.HasProperty(pn) && src0.GetTexture(pn) != null) { tex = src0.GetTexture(pn); ts = src0.GetTextureScale(pn); to = src0.GetTextureOffset(pn); break; }
            Color tint = src0 != null && src0.HasProperty("baseColorFactor") ? src0.GetColor("baseColorFactor") : Color.white; if (tint.maxColorComponent < 0.2f) tint = Color.white;
            // a plain one-sided Standard copy: the glTF shader draws both faces, and the twin face z-fights black
            // the side walls' own material, so it reads exactly like them; a faint glow of its own texture lifts the unlit corner behind you
            var lm = new Material(src0) { name = "BackWallLit" };
            if (lm.HasProperty("emissiveFactor")) { lm.SetColor("emissiveFactor", new Color(0.35f, 0.35f, 0.35f)); if (lm.HasProperty("emissiveTexture")) lm.SetTexture("emissiveTexture", tex); lm.EnableKeyword("_EMISSION"); }
            mr.sharedMaterial = lm;
            Debug.Log($"[Avalon] back wall tex {(tex ? tex.name + " " + tex.width : "none")} tint {tint} st {ts} {to} src {src0?.shader.name}"); Debug.Log($"[Avalon] back wall light: lightmap {walls.lightmapIndex} uv2 {nu2.Count} colors {nc.Count} shader {lm.shader.name}");
            // the left wall's painting hangs over a black patch in the wall texture: hang a copy on the back wall too, mapped the same way
            var rot = Quaternion.Euler(0f, -90f, 0f); int pics = 0;
            foreach (var pr in room.GetComponentsInChildren<Renderer>(true)) {
                if (pr == walls || pr.gameObject.name.StartsWith("Walls") || pr.gameObject.name == "BackWall") continue;
                var pb = pr.bounds;
                if (pb.center.x > b.min.x + 0.4f || pb.size.x > 0.3f || pb.size.z < 0.8f || pb.size.y < 0.5f) continue;
                var cp = Object.Instantiate(pr.gameObject, pr.transform.parent, true); cp.name = pr.gameObject.name + "_back";
                foreach (Transform ch in cp.transform) Object.Destroy(ch.gameObject);
                var q = pr.transform.position;
                cp.transform.position = new Vector3(b.center.x - (q.z - zc) * sx, q.y, lo + 0.012f + (q.x - xc) + 0.01f);
                cp.transform.rotation = rot * pr.transform.rotation; pics++;
                { var t = cp.transform; var ls = t.localScale; float wx = 1.33f;   // the black patch on the copied wall is wider than the picture: widen it along the wall
                  float ax = Mathf.Abs(Vector3.Dot(t.right, Vector3.right)), ay = Mathf.Abs(Vector3.Dot(t.up, Vector3.right)), az = Mathf.Abs(Vector3.Dot(t.forward, Vector3.right));
                  if (ax >= ay && ax >= az) ls.x *= wx; else if (ay >= az) ls.y *= wx; else ls.z *= wx; t.localScale = ls; }
                Debug.Log($"[Avalon] back wall picture copy: {pr.gameObject.name} size {pb.size:F2} at {cp.transform.position:F2}");
            }
            Debug.Log($"[Avalon] back wall copied from the left wall: {keep.Count / 3} triangles, z {lo:F2}..{hi:F2}, x {xc:F2}, stretch {sx:F2}, submesh {sub} {mr.sharedMaterial?.name}");
            return true;
        }

        static void CloseBackWall(Transform room) {
            Renderer? walls = null;
            foreach (var r in room.GetComponentsInChildren<Renderer>(true)) if (r.gameObject.name.StartsWith("Walls")) walls = r;
            if (walls == null) return;
            Physics.SyncTransforms();
            var b = walls.bounds;
            if (CopySideWall(room, walls, b)) return;
            // a quad in the room's own wall material, its UVs on a clean plaster strip of the baked atlas
            // (a flat colour read as a grey-blue hole next to the shaded walls)
            var w = new GameObject("BackWall", typeof(MeshFilter), typeof(MeshRenderer));
            w.transform.SetParent(room, true);
            w.transform.SetPositionAndRotation(new Vector3(b.center.x, b.center.y, b.min.z + 0.002f), Quaternion.identity);
            float hx = b.size.x * 0.5f + 0.1f, hy = b.size.y * 0.5f + 0.1f;
            var mesh = new Mesh { name = "BackWall" };
            mesh.vertices = new[] { new Vector3(-hx, -hy, 0), new Vector3(hx, -hy, 0), new Vector3(-hx, hy, 0), new Vector3(hx, hy, 0) };
            const float u0 = 0.53f, u1 = 0.97f, v0 = 0.50f, v1 = 0.64f;
            mesh.uv = new[] { new Vector2(u1, v0), new Vector2(u0, v0), new Vector2(u1, v1), new Vector2(u0, v1) };
            mesh.triangles = new[] { 0, 1, 2, 1, 3, 2 };   // faces into the room (+z); shadows stay two-sided
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            w.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = w.GetComponent<MeshRenderer>();
            mr.sharedMaterial = walls.sharedMaterial;
            mr.shadowCastingMode = ShadowCastingMode.TwoSided; mr.receiveShadows = true;
            Debug.Log($"[Avalon] back wall closed at z {b.min.z:F2}, room {b.size}");
        }

        static readonly System.Collections.Generic.List<GameObject> _made = new();
        public static void Build(Transform table) {
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);   // a new game builds the room again: drop the old one, or everything is drawn twice
            _made.Clear();
            var room = Spawn("Room/dining_room", "DiningRoom");
            if (room != null) {
                // turn it so the window is ahead of the player, table centre (0, -0.74, -0.18) onto ours (0, 0, 0.05)
                room.transform.SetPositionAndRotation(new Vector3(0, 0.74f, -0.13f), Quaternion.Euler(0, 180, 0));
                float sx = SeatedBots.ScaleX, sz = SeatedBots.ScaleZ;
                if (sx > 1.001f || sz > 1.001f) {   // a big game: a longer table in a wider room; the near edge (z -0.7, where you sit) stays where it is
                    room.transform.localScale = new Vector3(sx, 1f, sz);
                    room.transform.position = new Vector3(0, 0.74f, -0.13f + 0.57f * (sz - 1f));
                    var slab0 = table.Find("Table");
                    if (slab0 != null) { slab0.localScale = new Vector3(sx, 1f, sz); slab0.localPosition = new Vector3(0, slab0.localPosition.y, -0.8f + 0.85f * sz); }
                }
                foreach (var r in room.GetComponentsInChildren<Renderer>(true)) {
                    var n = r.gameObject.name;
                    if (n.StartsWith("Backdrop") || n.StartsWith("Pot") || n.StartsWith("Plant")) { r.gameObject.SetActive(false); continue; }
                    if (n.StartsWith("LightChrome") || n.StartsWith("LightGlass")) { r.enabled = false; continue; }   // the pendant hung in the close view as a black disc over the board
                    r.shadowCastingMode = ShadowCastingMode.TwoSided;   // single-sided walls must still block the sun
                    r.receiveShadows = true;
                    if (n.StartsWith("Window") || n.StartsWith("LightGlass") || n.StartsWith("LightChrome")) r.shadowCastingMode = ShadowCastingMode.Off;   // the pendant hangs right under our lamp: its shadow was a black oval under the board
                    if (n.StartsWith("Curtains")) r.shadowCastingMode = ShadowCastingMode.Off;
                }
                // sit the room's table top exactly under the cards
                var top = Find(room.transform, "DiningTable");
                if (top != null && top.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null) {
                    var mc = top.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
                    var keep = table.Find("Table"); Collider? slab = keep != null ? keep.GetComponent<Collider>() : null;
                    if (slab != null) slab.enabled = false;
                    Physics.SyncTransforms();
                    if (Physics.Raycast(new Vector3(0.35f, 2f, 0.45f), Vector3.down, out var hit, 4f) && hit.collider == mc) {
                        room.transform.position -= new Vector3(0, hit.point.y, 0);
                        Debug.Log($"[Avalon] room table top was at {hit.point.y:F4}, aligned to 0");
                    }
                    if (slab != null) slab.enabled = true;
                    Object.Destroy(mc);
                }
                CloseBackWall(room.transform);
                var slabGo = table.Find("Table");   // our wooden slab stays as the physics surface only
                if (slabGo != null && slabGo.TryGetComponent(out MeshRenderer smr)) smr.enabled = false;
            }

            // "CCity Building Set 1" (Neberkenezer, Sketchfab CC-BY): a cartoon street grid seen from a 6th-floor window
            var city = Spawn("Room/ccity", "City");
            if (city != null) {
                city.transform.localScale = Vector3.one * 0.012f;
                var rs = city.GetComponentsInChildren<Renderer>(true);
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                city.transform.position += new Vector3(-b.center.x, CityGroundY - b.min.y, CityNearZ + 6.7f * (SeatedBots.ScaleZ - 1f) - b.min.z);
                foreach (var r in rs) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; }
                var sl = new GameObject("StreetLife"); _made.Add(sl); sl.AddComponent<StreetLife>().Build(new Vector3(0f, 0.4f, CityNearZ + 6.7f * (SeatedBots.ScaleZ - 1f)));
            }
            if (false) {
                // a high-floor flat: the lit towers stand across the street, their feet far below the window
                city.transform.position = new Vector3(CityX, CityY, CityZ); city.transform.localScale = Vector3.one * CityScale;
                city.transform.rotation = Quaternion.Euler(0, CityYaw, 0);
                foreach (var r in city.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; }
                var cl = new GameObject("CityLife"); _made.Add(cl); cl.AddComponent<CityLife>().Init(city);
            }
            // darken the white marble top: cards read on a dark, matte table, and the lamp no longer glares off it
            var tableTop = room != null ? Find(room.transform, "DiningTable") : null;
            if (tableTop != null && tableTop.TryGetComponent(out Renderer tr))
                foreach (var m in tr.materials) {
                    foreach (var p in new[] { "baseColorFactor", "_Color", "_BaseColor" })
                        if (m.HasProperty(p)) m.SetColor(p, m.GetColor(p) * TableTint);
                    foreach (var p in new[] { "roughnessFactor" }) if (m.HasProperty(p)) m.SetFloat(p, 0.75f);
                    foreach (var p in new[] { "_Glossiness", "_Smoothness" }) if (m.HasProperty(p)) m.SetFloat(p, 0.25f);
                }

            // night: faint cool moon/city light through the window; the warm lamp over the table does the real work
            Sun = new GameObject("Moon").AddComponent<Light>(); Sun.type = LightType.Directional;
            Sun.transform.rotation = Quaternion.Euler(30f, 190f, 0); Sun.intensity = 0.14f; Sun.color = new Color(0.62f, 0.72f, 1f);
            _made.Add(Sun.gameObject); Sun.shadows = LightShadows.None; Sun.shadowStrength = 0.4f; Sun.shadowBias = 0.0004f; Sun.shadowNormalBias = 0.03f;
            /* the faint moon cast four shadow cascades every frame, about a third of the frame time */
            // the city's blue glow coming in at the window
            var bounce = new GameObject("CityGlow").AddComponent<Light>(); bounce.type = LightType.Point; _made.Add(bounce.gameObject);
            bounce.transform.position = new Vector3(0, 0.6f, 2.7f); bounce.range = 6.5f; bounce.intensity = 0.22f; bounce.color = new Color(0.50f, 0.60f, 1f);
            bounce.shadows = LightShadows.None;

            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0f); sky.SetFloat("_AtmosphereThickness", 0.6f); sky.SetFloat("_Exposure", 0.12f);   // behind the city's own sky dome
            sky.SetColor("_SkyTint", new Color(0.25f, 0.32f, 0.55f)); sky.SetColor("_GroundColor", new Color(0.03f, 0.03f, 0.05f));
            RenderSettings.skybox = sky; RenderSettings.sun = Sun;
            var pano = Shader.Find("Skybox/Panoramic"); if (pano != null) { var ns = new Material(pano); ns.SetTexture("_MainTex", NightSky()); ns.SetFloat("_Exposure", 1f); RenderSettings.skybox = ns; }   // a real night sky: stars, a moon, city glow on the horizon
            /* the scene's stored reflection cubemap holds NaN texels: every glossy Standard surface facing that way drew black.
               Use a small clean room cubemap instead (cool window light above, warm walls around, dark floor). */
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = RoomCube(); RenderSettings.reflectionIntensity = 0.9f;
            // night air over the city: distant rows fade into a warm violet glow (the room itself is far inside fogStart)
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 340f;
            RenderSettings.fogColor = new Color(0.17f, 0.11f, 0.15f);
            RenderSettings.ambientMode = AmbientMode.Trilight;   // a dim evening room: cool from the window above, warm lamp bounce below
            RenderSettings.ambientSkyColor = new Color(AmbSky * 0.80f, AmbSky * 0.86f, AmbSky);
            RenderSettings.ambientEquatorColor = new Color(AmbSky * 0.95f, AmbSky * 0.80f, AmbSky * 0.65f);
            RenderSettings.ambientGroundColor = new Color(0.07f, 0.06f, 0.05f);
            RenderSettings.reflectionIntensity = 0.25f;
            QualitySettings.shadowDistance = 7f; QualitySettings.shadowCascades = 4;
            QualitySettings.shadowCascade4Split = new Vector3(0.05f, 0.14f, 0.4f);
            GfxPrefs.ApplyQuality();
            DynamicGI.UpdateEnvironment();
            var probe = new GameObject("RoomProbe").AddComponent<ReflectionProbe>(); _made.Add(probe.gameObject);   // so marble and glass reflect the room, not a grey void
            probe.transform.position = new Vector3(0, 0.5f, 0.1f); probe.size = new Vector3(5.8f, 3f, 7f); probe.boxProjection = true;
            probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting; probe.resolution = 256;
            probe.RenderProbe();
        }

        static Cubemap _roomCube;
        public static Cubemap RoomCube() {
            if (_roomCube != null) return _roomCube;
            const int N = 16; var c = new Cubemap(N, TextureFormat.RGBA32, true) { name = "RoomReflection" };
            var px = new Color[N * N];
            for (int f = 0; f < 6; f++) {
                var face = (CubemapFace)f;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f; Vector3 d;
                    switch (face) {
                        case CubemapFace.PositiveX: d = new Vector3(1f, -v, -u); break;
                        case CubemapFace.NegativeX: d = new Vector3(-1f, -v, u); break;
                        case CubemapFace.PositiveY: d = new Vector3(u, 1f, v); break;
                        case CubemapFace.NegativeY: d = new Vector3(u, -1f, -v); break;
                        case CubemapFace.PositiveZ: d = new Vector3(u, -v, 1f); break;
                        default: d = new Vector3(-u, -v, -1f); break;
                    }
                    float h = d.normalized.y;
                    var col = h > 0f ? Color.Lerp(new Color(0.30f, 0.24f, 0.19f), new Color(0.36f, 0.38f, 0.46f), h) : Color.Lerp(new Color(0.30f, 0.24f, 0.19f), new Color(0.06f, 0.05f, 0.04f), -h);
                    col.a = 1f; px[y * N + x] = col;
                }
                c.SetPixels(px, face);
            }
            c.Apply(true, false); return _roomCube = c;
        }
        static Texture2D NightSky() {
            const int W = 2048, H = 1024; var px = new Color32[W * H]; var r = new System.Random(5);
            for (int y = 0; y < H; y++) {
                float e = (y - H * 0.5f) / (H * 0.5f);   // -1 straight down .. 1 straight up
                float g = Mathf.Clamp01(1f - Mathf.Abs(e) * 5f), up = Mathf.Clamp01(e);
                var c = Color.Lerp(new Color(0.05f, 0.07f, 0.16f), new Color(0.012f, 0.018f, 0.06f), Mathf.Pow(up, 0.6f)) + new Color(0.32f, 0.17f, 0.20f) * g * g;
                var c32 = (Color32)c; for (int x = 0; x < W; x++) px[y * W + x] = c32;
            }
            for (int i = 0; i < 2600; i++) {   // stars, more and brighter higher up
                int x = r.Next(W), y = H / 2 + 20 + r.Next(H / 2 - 22); float b = (float)r.NextDouble(); b = b * b * b;
                var s = (Color32)new Color(0.55f + b * 0.45f, 0.6f + b * 0.4f, 0.75f + b * 0.25f); px[y * W + x] = s;
                if (b > 0.5f) { px[y * W + (x + 1) % W] = s; px[(y + 1) * W + x] = s; }
            }
            int mx = W / 2 + 90, my = (int)(H * 0.72f);   // the moon, ahead and to the right of the window
            for (int dy = -16; dy <= 16; dy++) for (int dx = -16; dx <= 16; dx++) {
                float d = Mathf.Sqrt(dx * dx + dy * dy); if (d > 16f) continue; int k = (my + dy) * W + mx + dx;
                px[k] = (Color32)Color.Lerp(new Color(0.95f, 0.93f, 0.85f), (Color)px[k], Mathf.Clamp01(d - 14.5f));
            }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t.SetPixels32(px); t.Apply(false, true); return t;
        }
        static GameObject? Spawn(string path, string name) {
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[Avalon] missing model Resources/" + path); return null; }
            var holder = new GameObject(name); _made.Add(holder);
            var go = Object.Instantiate(prefab, holder.transform, false);   // keep glTFast's own root transform (it flips X)
            go.name = name + "_model";
            return holder;
        }

        static Transform? Find(Transform t, string prefix) {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name.StartsWith(prefix) && c.GetComponent<MeshFilter>() != null) return c;
            return null;
        }
    }
}
