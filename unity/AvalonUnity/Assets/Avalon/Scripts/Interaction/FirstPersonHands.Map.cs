using UnityEngine;

namespace Avalon.Game
{
    /// The map: an old paper map the left hand lifts up at the side of the view (Tab). The vote history is drawn
    /// on it (GameUI puts its panel on MapCanvas). Thumb on the front, fingers behind the sheet, the far side sags.
    public partial class FirstPersonHands
    {
        public const float MapW = 0.56f, MapH = 0.311f;
        public bool MapOn;
        public bool MapUp => _map > 0.98f;
        public float MapAmount => _map;
        public RectTransform MapCanvas { get { BuildMap(); return _mapCanvas; } }

        float _map; Transform _mapT; RectTransform _mapCanvas; Vector3 _mapGrip; Quaternion _mapRot;

        void BuildMap() {
            if (_mapT != null) return;
            var go = new GameObject("HeldMap", typeof(MeshFilter), typeof(MeshRenderer));
            _mapT = go.transform; _mapT.SetParent(transform, false);
            var scroll = ScrollMesh(); go.GetComponent<MeshFilter>().sharedMesh = scroll != null ? scroll : MapMesh();
            var mr = go.GetComponent<MeshRenderer>();
            var sh = Shader.Find("Avalon/MapPaper");
            var m = new Material(sh != null ? sh : Shader.Find("Standard")) { name = "map" };
            m.SetFloat("_Glow", 0.4f); m.SetColor("_Color", new Color(1f, 0.95f, 0.85f));   // warm old paper, lit like the room
            var tex = scroll != null ? Resources.Load<Texture2D>("Box/scroll_map") : Resources.Load<Texture2D>("Box/map");
            if (tex != null) { m.mainTexture = tex; tex.anisoLevel = 8; tex.wrapMode = TextureWrapMode.Repeat; }
            mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var cgo = new GameObject("MapCanvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
            _mapCanvas = cgo.GetComponent<RectTransform>(); _mapCanvas.SetParent(_mapT, false);
            var cv = cgo.GetComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.worldCamera = Cam;
            _mapCanvas.sizeDelta = new Vector2(1600, 1040);
            _mapCanvas.localScale = Vector3.one * ((scroll != null ? 0.385f : MapW * 0.86f) / 1600f);
            _mapCanvas.localPosition = new Vector3(0f, scroll != null ? 0.0045f : 0.0016f, -0.004f);
            _mapCanvas.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);   // canvas front faces the map front (+Y)
            go.SetActive(false);
        }

        /// The sheet: flat where the history is drawn, the margins curl - the held edge toward you, the far edge away.
        /// The rolled paper map (Sketchfab "Old Map 3D Model" by Johana-PS, CC-BY 4.0), baked by work/dl_oldmap into
        /// Box/scroll.bytes in this sheet's frame: x across, z up, +y the printed side, rolls curling toward you.
        static Mesh ScrollMesh() {
            var ta = Resources.Load<TextAsset>("Box/scroll"); if (ta == null) return null;
            var d = ta.bytes; int nv = System.BitConverter.ToInt32(d, 0), ni = System.BitConverter.ToInt32(d, 4), o = 8;
            var v = new Vector3[nv]; var uv = new Vector2[nv]; var t = new int[ni];
            for (int i = 0; i < nv; i++, o += 12) v[i] = new Vector3(System.BitConverter.ToSingle(d, o), System.BitConverter.ToSingle(d, o + 4), System.BitConverter.ToSingle(d, o + 8));
            for (int i = 0; i < nv; i++, o += 8) uv[i] = new Vector2(System.BitConverter.ToSingle(d, o), System.BitConverter.ToSingle(d, o + 4));
            for (int i = 0; i < ni; i++, o += 4) t[i] = System.BitConverter.ToInt32(d, o);
            var m = new Mesh { name = "map_scroll", vertices = v, uv = uv, triangles = t };
            m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        static Mesh MapMesh() {
            const int nx = 32, nz = 22;
            var v = new Vector3[(nx + 1) * (nz + 1)]; var uv = new Vector2[v.Length];
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) {
                float u = i / (float)nx, w = j / (float)nz;
                float x = (u - 0.5f) * MapW, z = (w - 0.5f) * MapH, y = 0f;
                float sr = Mathf.Max(0f, (u - 0.93f) / 0.07f), sl = Mathf.Max(0f, (0.07f - u) / 0.07f);
                float st = Mathf.Max(0f, (w - 0.9f) / 0.1f), sb = Mathf.Max(0f, (0.1f - w) / 0.1f);
                y += -0.010f * sr * sr + 0.004f * sl * sl - 0.004f * st * st * (0.4f + u) - 0.003f * sb * sb * u;
                y += 0.0012f * Mathf.Sin(u * 19f + w * 3f) * (sr + st + sb);                    // paper never curls evenly
                v[j * (nx + 1) + i] = new Vector3(x, y, z); uv[j * (nx + 1) + i] = new Vector2(u, w);
            }
            var t = new int[nx * nz * 6]; int k = 0;
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                t[k++] = a; t[k++] = c; t[k++] = b; t[k++] = b; t[k++] = c; t[k++] = d;
            }
            var m = new Mesh { name = "map_sheet", vertices = v, uv = uv, triangles = t };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// Where the map is held: left part of the view, big enough to read, top leaning back, turned toward your eyes.
        UnityEngine.Pose MapPose(float u) {
            Vector3 tf = _swayRot * Vector3.forward, tu = _swayRot * Vector3.up, tr = _swayRot * Vector3.right;
            float tv = Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad), th = tv * Cam.aspect;
            float dist = Mathf.Clamp(MapW / (0.60f * 2f * th), 0.24f, 0.64f);
            var pos = C + tf * dist - tu * (0.05f * 2f * tv * dist);
            pos += (tu * (Mathf.PerlinNoise(_clock * 0.35f, 4.1f) - 0.5f) + tr * (Mathf.PerlinNoise(7.3f, _clock * 0.35f) - 0.5f)) * 0.006f;
            pos += (1f - u) * (-tu * 0.30f + tf * 0.06f);                                  // comes up from your lap
            pos += tu * Mathf.Sin(_clock * 1.5f) * 0.0025f;                                // breathing
            float lean = Mathf.Lerp(70f, 10f, u), roll = (Mathf.PerlinNoise(_clock * 0.3f, 9f) - 0.5f) * 2.2f + (1f - u) * 9f;
            var up = Quaternion.AngleAxis(-lean, tr) * tu;
            var rot = Quaternion.AngleAxis(roll, tf) * Quaternion.LookRotation(up, -tf);
            return new UnityEngine.Pose(pos, rot);
        }

        /// Left hand on the left edge, a little below the middle: thumb on the front of the sheet, fingers behind.
        Pose MapGrip(UnityEngine.Pose map) {
            var q = map.rotation; Vector3 X = q * Vector3.right, Y = q * Vector3.up, Z = q * Vector3.forward;
            _mapGrip = map.position - X * (MapW * 0.5f - 0.016f) - Z * (MapH * 0.10f);
            var fingers = (X * 0.50f + Z * 0.72f - Y * 0.34f).normalized;   // fingers curl up and in behind the sheet
            var back = Vector3.ProjectOnPlane(-X + Y * 0.45f, fingers).normalized;   // back of the hand faces out and toward the eye, thumb lands on the front
            var frame = Quaternion.LookRotation(fingers, back);
            var pose = new Pose { Wrist = _mapGrip, Frame = frame, Elbow = C - Rh * 0.30f - Vector3.up * 0.40f + Fh * 0.26f, Curl = HandPoses.Hold };
            Apply(_l, pose);
            var pinch = (_l.ThumbTip + (_l.IndexTip + _l.MiddleTip) * 0.5f) * 0.5f;
            pose.Wrist = _mapGrip - frame * (Quaternion.Inverse(_l.HandRotationFrame) * (pinch - _l.Wrist));
            return pose;
        }

        /// Right hand on the right edge, mirrored: the map is held up with both hands like a real sheet.
        Vector3 _mapGripR; UnityEngine.Pose _mapPose; float _mapRW;
        Pose MapGripR(UnityEngine.Pose map) {
            var q = map.rotation; Vector3 X = q * Vector3.right, Y = q * Vector3.up, Z = q * Vector3.forward;
            _mapGripR = map.position + X * (MapW * 0.5f - 0.016f) - Z * (MapH * 0.04f);
            var fingers = (-X * 0.50f + Z * 0.72f - Y * 0.34f).normalized;
            var back = Vector3.ProjectOnPlane(X + Y * 0.45f, fingers).normalized;
            var frame = Quaternion.LookRotation(fingers, back);
            var pose = new Pose { Wrist = _mapGripR, Frame = frame, Elbow = C + Rh * 0.30f - Vector3.up * 0.40f + Fh * 0.26f, Curl = HandPoses.Hold };
            Apply(_r, pose);
            var pinch = (_r.ThumbTip + (_r.IndexTip + _r.MiddleTip) * 0.5f) * 0.5f;
            pose.Wrist = _mapGripR - frame * (Quaternion.Inverse(_r.HandRotationFrame) * (pinch - _r.Wrist));
            return pose;
        }

        /// The free right hand joins the left on the map; it lets go the moment it reaches for a card.
        void MapRight(float dt, bool free, ref Pose rTarget) {
            _mapRW = Mathf.MoveTowards(_mapRW, free && MapOn && _map > 0.15f ? 1f : 0f, dt * (free ? 2.6f : 5f));
            if (_mapRW <= 0f || _mapT == null || !_mapT.gameObject.activeSelf) return;
            rTarget = Pose.Lerp(rTarget, MapGripR(_mapPose), Smooth(_mapRW) * Smooth(_map * 1.6f));
        }

        /// Called from Tick before the left hand is placed.
        void MapTick(float dt, ref Pose lRest) {
            _map = Mathf.MoveTowards(Mathf.Lerp(_map, MapOn ? 1f : 0f, 1f - Mathf.Exp(-7f * dt)), MapOn ? 1f : 0f, dt * 0.05f);
            if (_map < 0.005f && !MapOn) { if (_mapT != null && _mapT.gameObject.activeSelf) _mapT.gameObject.SetActive(false); return; }
            BuildMap();
            if (!_mapT.gameObject.activeSelf) _mapT.gameObject.SetActive(true);
            float u = Smooth(_map);
            var mp = MapPose(u); _mapRot = mp.rotation; _mapPose = mp;
            _mapT.SetPositionAndRotation(mp.position, mp.rotation);
            lRest = Pose.Lerp(lRest, MapGrip(mp), Smooth(_map * 1.6f));
        }

        /// Called after the left hand is placed: close thumb and fingers onto the paper.
        void MapAfter() {
            if (_mapT == null || !_mapT.gameObject.activeSelf) return;
            float w = Smooth((_map - 0.35f) / 0.5f); if (w <= 0f) return;
            Vector3 Y = _mapRot * Vector3.up, Z = _mapRot * Vector3.forward, X = _mapRot * Vector3.right;
            _l.ReachTip(0, Vector3.Lerp(_l.ThumbTip, _mapGrip + Y * 0.006f + X * 0.012f + Z * 0.004f, w));
            _l.ReachTip(1, Vector3.Lerp(_l.IndexTip, _mapGrip - Y * 0.006f + X * 0.016f + Z * 0.020f, w));
            _l.ReachTip(2, Vector3.Lerp(_l.MiddleTip, _mapGrip - Y * 0.007f + X * 0.020f - Z * 0.002f, w));
            float wr = w * Smooth(_mapRW); if (wr <= 0f) return;
            _r.ReachTip(0, Vector3.Lerp(_r.ThumbTip, _mapGripR + Y * 0.006f - X * 0.012f + Z * 0.004f, wr));
            _r.ReachTip(1, Vector3.Lerp(_r.IndexTip, _mapGripR - Y * 0.006f - X * 0.016f + Z * 0.020f, wr));
            _r.ReachTip(2, Vector3.Lerp(_r.MiddleTip, _mapGripR - Y * 0.007f - X * 0.020f - Z * 0.002f, wr));
        }

        public string MapInfo() {
            if (_mapT == null) return "map: none";
            var Y = _mapRot * Vector3.up; var p = _mapGrip;
            var vp = Cam.WorldToViewportPoint(_mapT.position);
            return $"map {_map:F2} thumbFront={Vector3.Dot(_l.ThumbTip - p, Y):F4} indexBack={Vector3.Dot(_l.IndexTip - p, Y):F4} middleBack={Vector3.Dot(_l.MiddleTip - p, Y):F4} gripGap={Vector3.Distance(_l.ThumbTip, p):F3} view=({vp.x:F2},{vp.y:F2},{vp.z:F2}) gripV={(Vector2)Cam.WorldToViewportPoint(p)} wristV={(Vector2)Cam.WorldToViewportPoint(_l.Wrist)} thumbV={(Vector2)Cam.WorldToViewportPoint(_l.ThumbTip)} wristToGrip={Vector3.Distance(_l.Wrist, p):F3} wristBehind={Vector3.Dot(_l.Wrist - p, Y):F3}";
        }
    }
}
