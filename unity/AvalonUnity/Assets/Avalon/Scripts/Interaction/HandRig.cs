using UnityEngine;

namespace Avalon.Game
{
    /// One real skinned forearm + hand (MPFB human with a Mixamo skeleton, sleeve included), placed by code.
    ///
    /// What it does each frame:
    ///  1. Place(wrist, handFrame, elbowHint): the forearm bone is laid from the elbow hint to the wrist,
    ///     rolled so the back of the forearm matches the back of the hand, then the wrist bone turns the
    ///     hand to the asked frame (limited, so the wrist never snaps).
    ///  2. Curl(fingers, thumb): every finger joint bends toward the palm on its own bone, so the hand
    ///     really opens, grips and pinches instead of being a stiff mesh.
    ///
    /// A "hand frame" is a rotation whose forward = the direction the fingers point and whose up = the back
    /// of the hand (so the palm faces frame-down).
    public class HandRig
    {
        public readonly bool Right;
        public readonly Transform Root;
        readonly Transform _fore, _hand;
        readonly Transform[][] _fing = new Transform[5][];          // thumb, index, middle, ring, pinky x 3 joints
        readonly Quaternion[][] _bindLocal = new Quaternion[5][];
        readonly Vector3[][] _axis = new Vector3[5][];              // per joint: local axis that bends toward the palm
        readonly Quaternion _handBindLocal, _foreBindToFrame, _handBindToFrame, _foreRelRot;
        readonly Vector3 _foreRelPos;
        public readonly float ForeLen, PalmLen;
        // max bend per joint in degrees (base, middle, tip); thumb is stiffer
        static readonly float[][] MaxBend = {
            new[] { 25f, 35f, 45f }, new[] { 75f, 95f, 70f }, new[] { 78f, 98f, 70f }, new[] { 80f, 98f, 70f }, new[] { 82f, 95f, 70f } };

        public static HandRig Spawn(bool right, Transform parent) {
            var prefab = Resources.Load<GameObject>(right ? "Hands/hand_R" : "Hands/hand_L");   // the regular hands
            _fox = prefab == null;
            if (_fox) prefab = Resources.Load<GameObject>(right ? "Hands/fox_R" : "Hands/fox_L");   // only if they are missing: the fox's hands
            if (prefab == null) { Debug.LogWarning("[Avalon] hand model missing in Resources/Hands"); return null; }
            var go = Object.Instantiate(prefab, parent);
            go.name = right ? "FP hand R" : "FP hand L";   // must not match a bone name
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            return new HandRig(go.transform, right);
        }

        static Transform Find(Transform t, string name) {
            if (t.name == name || t.name.EndsWith(":" + name)) return t;
            foreach (Transform c in t) { var r = Find(c, name); if (r != null) return r; }
            return null;
        }

        HandRig(Transform root, bool right) {
            Right = right; Root = root;
            string s = right ? "Right" : "Left";
            _fore = Find(root, s + "ForeArm"); _hand = Find(root, s + "Hand");
            string[] names = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            for (int f = 0; f < 5; f++) {
                _fing[f] = new Transform[3]; _bindLocal[f] = new Quaternion[3]; _axis[f] = new Vector3[3];
                for (int j = 0; j < 3; j++) _fing[f][j] = Find(root, s + "Hand" + names[f] + (j + 1));
            }
            // ---- bind-pose measurements (world space, root at its spawn pose)
            Vector3 H = _hand.position, idx = _fing[1][0].position, mid = _fing[2][0].position, pky = _fing[4][0].position;
            Vector3 fwd = (mid - H).normalized;                                   // fingers
            Vector3 lat = (idx - pky).normalized;                                 // toward the thumb side
            Vector3 palm = (right ? Vector3.Cross(fwd, lat) : Vector3.Cross(lat, fwd)).normalized;   // palm normal (Unity is left-handed)
            Vector3 back = -palm;
            var handFrame = Quaternion.LookRotation(fwd, back);
            _handBindToFrame = Quaternion.Inverse(handFrame) * _hand.rotation;
            _handBindLocal = _hand.localRotation;
            Vector3 foreDir = (H - _fore.position).normalized;
            var foreFrame = Quaternion.LookRotation(foreDir, Vector3.ProjectOnPlane(back, foreDir));
            _foreBindToFrame = Quaternion.Inverse(foreFrame) * _fore.rotation;
            _foreRelRot = Quaternion.Inverse(root.rotation) * _fore.rotation;
            _foreRelPos = Quaternion.Inverse(root.rotation) * (_fore.position - root.position);
            ForeLen = Vector3.Distance(H, _fore.position);
            PalmLen = Vector3.Distance(H, mid);
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++) {
                    var b = _fing[f][j];
                    _bindLocal[f][j] = b.localRotation;
                    Vector3 dir = j < 2 ? (_fing[f][j + 1].position - b.position) : (b.position - _fing[f][j - 1].position);
                    dir.Normalize();
                    Vector3 ax = Vector3.Cross(dir, palm).normalized;
                    if (Vector3.Dot(Quaternion.AngleAxis(20f, ax) * dir - dir, palm) < 0) ax = -ax;   // + angle must bend toward the palm
                    _axis[f][j] = Quaternion.Inverse(b.rotation) * ax;
                }
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                smr.updateWhenOffscreen = true; smr.forceMatrixRecalculationPerRender = true;
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Restyle(mats[i]);
                smr.sharedMaterials = mats;
            }
        }

        /// glTFast's own shaders are not in a Built-in RP player build; copy the textures onto Standard.
        static bool _fox;
        static Material Restyle(Material src) {
            if (src == null) return src;
            var m = new Material(Shader.Find("Standard")) { name = src.name + "_std" };
            Texture tex = null, nrm = null;
            foreach (var n in new[] { "baseColorTexture", "_BaseMap", "_MainTex" }) if (src.HasProperty(n) && src.GetTexture(n)) { tex = src.GetTexture(n); break; }
            foreach (var n in new[] { "normalTexture", "_BumpMap" }) if (src.HasProperty(n) && src.GetTexture(n)) { nrm = src.GetTexture(n); break; }
            m.mainTexture = tex;
            bool skin = src.name.ToLower().Contains("body");
            // you are a cartoon character too: these are the fox's own hands, lit like the bots
            m.color = Color.white;
            m.SetFloat("_Glossiness", skin ? 0.2f : 0.12f);
            if (skin && _fox) { m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", new Color(0.45f, 0.45f, 0.45f)); }
            m.SetFloat("_Metallic", 0f);
            if (nrm) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.8f); }
            return m;
        }

        /// Lay the forearm from elbowHint to wrist and turn the hand to handFrame (wrist bend limited to maxBend).
        public void Place(Vector3 wrist, Quaternion handFrame, Vector3 elbowHint, float maxBend = 65f) {
            Vector3 dir = wrist - elbowHint;
            if (dir.sqrMagnitude < 1e-6f) dir = handFrame * Vector3.forward;
            dir.Normalize();
            Vector3 up = Vector3.ProjectOnPlane(handFrame * Vector3.up, dir);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Vector3.up, dir);
            var foreRot = Quaternion.LookRotation(dir, up) * _foreBindToFrame;
            Root.rotation = foreRot * Quaternion.Inverse(_foreRelRot);
            Root.position = (wrist - dir * ForeLen) - Root.rotation * _foreRelPos;
            _hand.localRotation = _handBindLocal;
            var want = handFrame * _handBindToFrame;
            _hand.rotation = Quaternion.RotateTowards(_hand.rotation, want, maxBend);
        }

        /// Bend each finger joint by its own angle in degrees (15 values: thumb 1-3, index 1-3, middle, ring, pinky 1-3),
        /// toward the palm. The angles come from Valve's recorded hand poses (HandPoses).
        public void Bend(float[] deg) {
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++) {
                    var b = _fing[f][j]; if (b == null) continue;
                    b.localRotation = _bindLocal[f][j] * Quaternion.AngleAxis(deg[f * 3 + j], _axis[f][j]);
                }
        }

        /// Bend fingers toward the palm. curl[f] 0 = flat, 1 = fist (f: 0 thumb .. 4 pinky).
        public void Curl(float thumb, float index, float middle, float ring, float pinky) {
            float[] c = { thumb, index, middle, ring, pinky };
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++) {
                    var b = _fing[f][j]; if (b == null) continue;
                    b.localRotation = _bindLocal[f][j] * Quaternion.AngleAxis(Mathf.Clamp(c[f], -0.15f, 1.1f) * MaxBend[f][j], _axis[f][j]);
                }
        }

        Vector3 Tip(int f) { var a = _fing[f][1].position; var b = _fing[f][2].position; return b + (b - a) * 0.85f; }
        /// CCD: bend finger f's three joints so its tip reaches target (small per-step limits keep the pose natural).
        public void ReachTip(int f, Vector3 target, int iters = 6, float maxStep = 12f) {
            for (int it = 0; it < iters; it++)
                for (int j = 2; j >= 0; j--) {
                    var b = _fing[f][j];
                    Vector3 a = Tip(f) - b.position, c = target - b.position;
                    if (a.sqrMagnitude < 1e-8f || c.sqrMagnitude < 1e-8f) continue;
                    Quaternion.FromToRotation(a, c).ToAngleAxis(out float ang, out var ax);
                    if (ang > 180f) ang -= 360f;
                    b.rotation = Quaternion.AngleAxis(Mathf.Clamp(ang, -maxStep, maxStep), ax) * b.rotation;
                }
        }
        public Vector3 ThumbTip => Tip(0);
        public Vector3 IndexTip => Tip(1);
        public Vector3 MiddleTip => Tip(2);
        /// The hand frame (forward = fingers, up = back of hand) the wrist actually reached.
        public Quaternion HandRotationFrame => _hand.rotation * Quaternion.Inverse(_handBindToFrame);
        public Vector3 Wrist => _hand.position;
        public string Describe() {
            var smr = Root.GetComponentInChildren<SkinnedMeshRenderer>();
            return $"{Root.name}: foreLen={ForeLen:F3} palmLen={PalmLen:F3} root={Root.position:F3} rootScale={Root.lossyScale:F3} fore={_fore.position:F3} wrist={_hand.position:F3} mid={_fing[2][0].position:F3} smrRoot={(smr ? smr.rootBone?.name : "none")} bounds={(smr ? smr.bounds.center.ToString("F3") : "")} bones={(smr ? smr.bones.Length : 0)} mat0={(smr ? smr.sharedMaterials[0].mainTexture?.name : "")}";
        }
    }
}
