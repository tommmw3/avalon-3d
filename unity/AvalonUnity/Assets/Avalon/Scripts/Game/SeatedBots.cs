#nullable disable
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// The other players, seated in dining chairs around the table (left end, far side, right end), alive:
    /// they breathe, look at whoever is talking (or at you, or down at the cards) and nod while they speak.
    /// Chair: Poly Haven "dining_chair_02" (CC0). Characters: Resources/SF (see SceneBuilder for credits).
    public class SeatedBots : MonoBehaviour
    {
        public static SeatedBots I;
        const float FloorY = -0.75f, TopZ0 = -0.7f;
        public static float NearZ => TopZ0;
        /// half the table's length and its far edge: they grow with the player count (the near edge, where you sit, stays put)
        public static float TopX = 1.3f, TopZ1 = 0.8f, ScaleX = 1f, ScaleZ = 1f;
        static int Ends(int others) => others >= 6 ? 2 : others >= 2 ? 1 : 0;
        /// Size the table for n players: every seat gets at least 0.8 m along the far side, so big games no longer sit shoulder in shoulder.
        public static void Fit(int n) {
            int others = n - 1, far = others - 2 * Ends(others);
            float half = Mathf.Max(1.3f, (far - 1) * 0.8f * 0.5f + 0.45f);
            ScaleX = half / 1.3f; ScaleZ = 1f + (ScaleX - 1f) * 0.4f;
            TopX = half; TopZ1 = TopZ0 + 1.5f * ScaleZ;
        }

        class Bot { public int Seat; public Transform Root, Head, Spine, Chest; public Quaternion HeadRest, SpineRest, ChestRest; public float Look, Phase, Wave, Voice, SlamT = -9f, ReachT = -9f; public bool Banged; public Transform Hand, Card; public Jaw Mouth; public Transform[] Arm = new Transform[4]; public Quaternion[] ArmRest = new Quaternion[4];
            public bool You; public Transform Body, HandL; public Vector3 HeadScale = Vector3.one, Shift; public float Lean = -1f; public Quaternion[] ArmLoc = new Quaternion[4]; public float ShufT0 = -9f, ShufT1 = -9f; public Vector3 ReachAt; public bool ReachAim; }
        readonly List<Bot> _bots = new();
        int _n, _human = -1;

        void Awake() => I = this;

        public Transform CardOf(int seat) => _bots.FirstOrDefault(b => b.Seat == seat)?.Card;
        public Transform HandOf(int seat) => _bots.FirstOrDefault(b => b.Seat == seat)?.Hand;
        /// the bot stretches its right hand out over the table (to lay a token or card down, or to shuffle)
        public void Reach(int seat) { var b = _bots.FirstOrDefault(x => x.Seat == seat); if (b != null) { b.ReachT = Time.time; b.ReachAim = false; } }
        /// reach towards a point on the table (the spot being built on, the dice, the bank)
        public void Reach(int seat, Vector3 world) { var b = _bots.FirstOrDefault(x => x.Seat == seat); if (b != null) { b.ReachT = Time.time; b.ReachAt = world; b.ReachAim = true; } }
        public Transform HeadOf(int seat) => _bots.FirstOrDefault(b => b.Seat == seat)?.Head;
        public Jaw MouthOf(int seat) => _bots.FirstOrDefault(b => b.Seat == seat)?.Mouth;
        public System.Collections.Generic.IEnumerable<(Jaw mouth, Transform head, Transform root)> Mouths() => _bots.Where(b => b.Head != null).Select(b => (b.Mouth, b.Head, b.Root));

        /// Seat k (1..n-1 clockwise from you): left end, along the far side, right end.
        internal static (Vector3 pos, Vector3 fwd) Slot(int k, int n) {
            int others = n - 1, ends = Ends(others), far = others - 2 * ends;
            float zc = (TopZ0 + TopZ1) * 0.5f - 0.2f;   // end seats a little toward you, beside you
            float z0 = TopZ0 + 0.42f, z1 = TopZ1 - 0.28f;   // two at an end: spread along it, not elbow to elbow
            if (k <= ends) {   // left end, from near to far
                float z = ends == 1 ? zc : Mathf.Lerp(z0, z1, k - 1);
                return (new Vector3(-TopX - 0.5f, FloorY, z), Vector3.right);
            }
            k -= ends;
            if (k <= far) {
                float sp = far > 1 ? Mathf.Min(1.3f, (TopX - 0.45f) * 2f / (far - 1)) : 0f;
                float x = (k - 1 - (far - 1) * 0.5f) * sp;
                return (new Vector3(x, FloorY, TopZ1 + 0.5f), Vector3.back);
            }
            k -= far;          // right end, from far to near
            float zr = ends == 1 ? zc : Mathf.Lerp(z1, z0, k - 1);
            return (new Vector3(TopX + 0.5f, FloorY, zr), Vector3.left);
        }

        public void Build(int n, int human) {
            if (n == _n && human == _human && _bots.Count > 0) return;
            Fit(n);
            foreach (Transform c in transform) Destroy(c.gameObject);
            _bots.Clear(); _n = n; _human = human; _restLo = null; _restHandS = null; _selfVis = false; _selfR = null;
            for (int seat = 0; seat < n; seat++) {
                if (seat == human) {   // you, as your own animal, in the chair at the near side
                    var mine = new GameObject($"Seat_{seat}").transform; mine.SetParent(transform, false);
                    mine.SetPositionAndRotation(new Vector3(0f, FloorY, TopZ0 - 0.42f), Quaternion.identity);
                    Chair(mine);
                    var y = Sit(seat, mine);
                    if (y != null) {
                        y.You = true; y.HandL = SitPose.Arms[4] != null ? SitPose.Arms[4] : SitPose.Arms[1];
                        if (y.Card) { Destroy(y.Card.gameObject); y.Card = null; }
                        y.Body = mine.Find("Player"); if (y.Head) y.HeadScale = y.Head.localScale;
                        for (int i = 0; i < 4; i++) if (y.Arm[i]) y.ArmLoc[i] = y.Arm[i].localRotation;
                        _bots.Add(y);
                    }
                    continue;
                }
                int k = (seat - human + n) % n;
                var (pos, fwd) = Slot(k, n);
                var root = new GameObject($"Seat_{seat}").transform; root.SetParent(transform, false);
                var me = new Vector3(0, FloorY, -1.0f) - pos; me.y = 0;   // every player turns to face you, like players at a real table
                root.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.Slerp(fwd, me.normalized, 0.75f)));
                Chair(root);
                var b = Sit(seat, root);
                if (b != null) _bots.Add(b);
            }
        }

        static void Chair(Transform seat) {
            var p = Resources.Load<GameObject>("Room/chair"); if (p == null) return;
            var ch = Instantiate(p, seat); ch.name = "Chair";
            var rs = ch.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            Bounds B() { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
            ch.transform.localRotation = Quaternion.identity;   // backrest away from the table (the model's backrest is on its -z side)
            var bb = B(); ch.transform.localScale *= 0.95f / Mathf.Max(0.01f, bb.size.y);
            bb = B(); ch.transform.position += new Vector3(seat.position.x - bb.center.x, FloorY - bb.min.y, seat.position.z - bb.center.z) - seat.forward * 0.1f;
            foreach (var mf in ch.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        static string Norm(string s) => System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant().Replace("mixamorig:", "").Replace("cc_base_", ""), @"_\d+$", "");

        /// Tests: seat one character on a chair at root; returns its head and what was found on the rig.
        public static Transform TestSeat(string id, Transform root, out string info, out Jaw mouth) {
            Chair(root); var b = Sit(0, root, id); mouth = b?.Mouth;
            info = b == null ? "no model" : $"head {(b.Head ? b.Head.name : "-")} spine {(b.Spine ? b.Spine.name : "-")} chest {(b.Chest ? b.Chest.name : "-")} hand {(b.Hand ? b.Hand.name : "-")} arms {b.Arm.Count(a => a != null)} jaw {(b.Mouth ? b.Mouth.Info : "-")}";
            return b?.Head;
        }

        static Bot Sit(int seat, Transform root, string id = null) {
            var p = Resources.Load<GameObject>("SF/" + (id ?? Cast.IdFor(seat))); if (p == null) return null;
            var ch = Instantiate(p, root); ch.name = "Player"; ch.transform.localPosition = Vector3.zero; Toon.Glow(ch);
            foreach (var a in ch.GetComponentsInChildren<Animation>()) a.enabled = false;
            foreach (var a in ch.GetComponentsInChildren<Animator>()) a.enabled = false;
            var rs = ch.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return null;
            Bounds B() { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
            var all = ch.GetComponentsInChildren<Transform>();
            Transform Bone(params string[] n) => Cast.Bone(all, n);
            var head = Cast.Head(all);
            Cast.Upright(ch.transform, head, B());   // some exports lie on their back or stand on their head
            var bb = B(); ch.transform.localScale *= 1.75f / Mathf.Max(0.01f, bb.size.y);
            var la = Cast.Arm(all, true); var ra = Cast.Arm(all, false);
            if (la != null && ra != null) {   // turn the body to face the table
                var f = Vector3.Cross(ra.position - la.position, Vector3.up); f.y = 0;
                if (f.sqrMagnitude > 1e-6f) ch.transform.rotation = Quaternion.FromToRotation(f.normalized, root.forward) * ch.transform.rotation;
            }
            bb = B(); ch.transform.position += new Vector3(root.position.x - bb.center.x, FloorY - bb.min.y, root.position.z - bb.center.z);
            Physics.SyncTransforms();
            SitPose.Apply(ch, root, 0.75f);
            foreach (var r in rs) if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
            var bot = new Bot { Seat = seat, Root = root, Head = head, Spine = Bone("spine", "spine1", "spine_01", "spine01", "spine.001", "spine_001"), Chest = Bone("spine2", "spine1", "chest", "spine_02", "spine02", "spine.003", "spine_003"), Phase = seat * 1.7f };
            if (bot.Chest == bot.Spine) bot.Chest = null;
            for (int i = 0; i < 4; i++) { bot.Arm[i] = SitPose.Arms[i]; if (bot.Arm[i]) bot.ArmRest[i] = bot.Arm[i].rotation; }
            var hand = SitPose.Arms[5] != null ? SitPose.Arms[5] : SitPose.Arms[3];
            if (hand != null) { bot.Hand = hand; bot.Card = HoldCard(hand, root); }
            bot.HandL = SitPose.Arms[4] != null ? SitPose.Arms[4] : SitPose.Arms[1];
            bot.Mouth = Jaw.Rig(ch, head, root.forward);
            if (bot.Head) bot.HeadRest = bot.Head.rotation; if (bot.Spine) bot.SpineRest = bot.Spine.rotation; if (bot.Chest) bot.ChestRest = bot.Chest.rotation;
            return bot;
        }

        FirstPersonHands _fph; Renderer[] _humanR, _selfR; public static string SelfInfo = "none"; public static Vector3 SelfShoulder;
        static string Chain(Transform h, Transform u) { var s = ""; for (var t = h; t != null && t != u.parent; t = t.parent) s = t.name + "<" + s; return s; } Vector3[] _restLo, _restHand, _restUpS, _restHandS; bool _selfVis;
        /// Seat everyone again (used when you pick another animal).
        public void Rebuild() { int n = _n, h = _human; _n = -1; _restLo = null; _restHandS = null; _selfVis = false; _humanR = null; _selfR = null; Build(n, h); }
        /// Your own body: the head is hidden while you look through its eyes, the body leans so its neck sits under your eyes,
        /// and its arms reach to wherever your hands are (the human hand rig only works out where they go; it is never drawn).
        static Vector3[] _restUpP;
        void SelfPose(Bot b, float dt) {
            if (!CamView.HasEye || b.Body == null) return;
            if (IsleTable.I != null || WordTable.I != null || MiniTable.I != null) {   /* Harbor Isle and Word Trail: the board fills the view, so your own animal stays out of it */
                _selfR ??= b.Body.GetComponentsInChildren<Renderer>(true); foreach (var r in _selfR) if (r != null && r.enabled) r.enabled = false;
                if (_fph == null) _fph = FindObjectOfType<FirstPersonHands>();
                if (_fph != null && _fph.RightRig != null) foreach (var root in new[] { _fph.RightRig.Root, _fph.LeftRig.Root }) foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.enabled) r.enabled = false;
                return;
            }
            if (_fph == null) _fph = FindObjectOfType<FirstPersonHands>();
            if (_fph != null && _fph.RightRig != null && (_humanR == null || _humanR.Length == 0 || _humanR[0] == null)) {
                var l = new System.Collections.Generic.List<Renderer>();
                l.AddRange(_fph.RightRig.Root.GetComponentsInChildren<Renderer>(true)); l.AddRange(_fph.LeftRig.Root.GetComponentsInChildren<Renderer>(true));
                _humanR = l.ToArray();
            }
            // first person: clean hands of your own, not your animal's arms stretched like rubber from the chair; other views show the animal
            bool fp1 = b.Arm == null || b.Arm[2] == null || b.Arm[3] == null;   // your animal's own arms in every view; plain hands only if it has no arm bones
            if (_humanR != null) foreach (var r in _humanR) if (r != null && r.enabled != fp1) r.enabled = fp1;
            if (b.Body) { if (_selfR == null) _selfR = b.Body.GetComponentsInChildren<Renderer>(true); foreach (var r in _selfR) if (r != null && r.enabled == fp1) r.enabled = !fp1; }
            var fwd = b.Root.forward; var right = b.Root.right;
            // the animal is smaller than the eye height: its neck sits a little under and behind your eyes, so the torso stays out of the way
            var eye = CamView.EyePos; var target = CamView.View == 0 ? eye - Vector3.up * 0.44f - fwd * 0.10f : eye - Vector3.up * 0.34f - fwd * 0.16f;   // first person: the head is hidden, so the body leans in closer to the table
            if (b.Head && b.Hand && b.Hand.IsChildOf(b.Head)) {   // the head bone found is above the arms (some rigs): hide only its branches that hold no paw
                foreach (Transform c in b.Head) if (!b.Hand.IsChildOf(c) && !(b.HandL && b.HandL.IsChildOf(c))) c.localScale = CamView.View == 0 ? Vector3.one * 0.001f : Vector3.one;
            } else if (b.Head) b.Head.localScale = CamView.View == 0 ? b.HeadScale * 0.001f : b.HeadScale;
            if (b.Spine) {
                if (b.Lean < 0f) {
                    var hz = Vector3.Dot(target - b.Head.position, fwd); float h = Mathf.Max(0.25f, b.Head.position.y - b.Spine.position.y);
                    b.Lean = Mathf.Clamp(Mathf.Atan2(hz, h) * Mathf.Rad2Deg, 0f, 38f);
                }
                float br = Mathf.Sin(Time.time * 1.5f) * 1.5f;
                b.Spine.rotation = Quaternion.AngleAxis(b.Lean + br, right) * b.SpineRest;
            }
            if (b.Head) {   // slide the body (not the chair) so the neck is right under your eyes
                var d = target - b.Head.position;
                b.Shift = Vector3.ClampMagnitude(b.Shift + d, 0.7f);
                b.Body.position += d; 
            }
            if (b.Head && CamView.View != 0) b.Head.rotation = CamView.EyeRot * Quaternion.Inverse(Quaternion.LookRotation(fwd)) * b.HeadRest;
            if (_fph == null || _fph.RightRig == null) return;
            if (!_selfVis) {   // the body sits under the camera, so its bounds are off screen: keep skinning it, or the paws in front of you vanish with it
                _selfVis = true; foreach (var sk in b.Body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) sk.updateWhenOffscreen = true;
                // a bow or sword held in the paw would cover the table: your own animal puts it away
                string[] keep = { "finger", "thumb", "index", "middle", "ring", "pinky", "pinkie", "nub", "palm", "f_", "compensation", "claw", "digit", "_end" };
                foreach (var hd in new[] { b.Hand, b.HandL }) if (hd && !hd.name.StartsWith("CC_")) foreach (Transform t in hd) {   // anything in the paw that is not a finger (a bow, an arrow slot)
                    var nm = t.name.ToLowerInvariant(); bool finger = false; foreach (var k in keep) if (nm.Contains(k)) finger = true;
                    if (!finger) t.localScale = Vector3.one * 0.0001f;
                }
                foreach (var t in b.Body.GetComponentsInChildren<Transform>(true)) { var nm = t.name.ToLowerInvariant(); if (nm.Contains("weapon") || nm.Contains("sword") || nm.Contains("shield")) t.localScale = Vector3.one * 0.0001f; }
                // props baked in as their own skinned mesh (the bear's feather duster) fill the whole view from your own eyes: put them away too
                string[] props = { "duster", "feather", "weapon", "sword", "shield", "staff", "spear", "wand" };
                foreach (var r in b.Body.GetComponentsInChildren<Renderer>(true)) {
                    var mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);
                    var mn = (mesh != null ? mesh.name : r.name).ToLowerInvariant();
                    foreach (var k in props) if (mn.Contains(k)) { r.gameObject.SetActive(false); break; }
                }
            }
            for (int s = 0; s < 2; s++) {
                Transform up = b.Arm[s * 2], lo = b.Arm[s * 2 + 1], hand = s == 0 ? b.HandL : b.Hand;
                if (up == null || lo == null) continue;
                up.localRotation = b.ArmLoc[s * 2]; lo.localRotation = b.ArmLoc[s * 2 + 1];
                if (_restUpP == null) { _restUpP = new Vector3[2]; _restUpP[0] = b.Arm[0] ? b.Arm[0].localPosition : Vector3.zero; _restUpP[1] = b.Arm[2] ? b.Arm[2].localPosition : Vector3.zero; }
                up.localPosition = _restUpP[s];
                if (CamView.View == 0) up.position += (s == 0 ? -right : right) * 0.16f - Vector3.up * 0.10f;   // from your eyes: the arms come in from the lower corners, not up the middle of the screen
                if (_restLo == null) { _restLo = new Vector3[2]; _restHand = new Vector3[2]; _restUpS = new Vector3[2]; for (int q = 0; q < 2; q++) { _restUpS[q] = b.Arm[q * 2] ? b.Arm[q * 2].localScale : Vector3.one; _restLo[q] = b.Arm[q * 2 + 1] ? Seg(b.Arm[q * 2 + 1], b.Arm[q * 2]).localPosition : Vector3.zero; var hq = q == 0 ? b.HandL : b.Hand; _restHand[q] = hq && b.Arm[q * 2 + 1] ? Seg(hq, b.Arm[q * 2 + 1]).localPosition : Vector3.zero; } }
                var side = s == 0 ? -right : right;
                var wrist = (s == 0 ? _fph.LeftRig : _fph.RightRig).Wrist;
                // short cartoon arms stretch like rubber to reach your hand; the paw keeps its own size
                var loS = Seg(lo, up); var hS = hand ? Seg(hand, lo) : null;   /* CC rigs put a scale-compensation bone between the arm bones: move that one */
                up.localScale = _restUpS[s]; loS.localPosition = _restLo[s]; if (hand && hand != lo) hS.localPosition = _restHand[s];
                float la0 = Vector3.Distance(up.position, lo.position), lb0 = hand && hand != lo ? Vector3.Distance(lo.position, hand.position) : 0f;
                float k = Mathf.Clamp(Vector3.Distance(up.position, wrist) / Mathf.Max(0.05f, (la0 + lb0) * 0.97f), 1f, 6f);
                // part of the reach is a bigger arm and paw (cartoon gloves), the rest a longer arm, so it never turns into a thin noodle
                float sc = Mathf.Clamp(Mathf.Pow(k, 0.3f), 1f, 1.12f); up.localScale = _restUpS[s] * sc * (CamView.View == 0 ? 0.62f : 0.9f);   // from your own eyes the arms read huge: much smaller there
                // the forearm (what you see) keeps close to its own length; the upper arm under the camera takes the rest of the reach
                float kf = Mathf.Min(k, 1.6f), tot = k * (la0 + lb0);
                float kpU = lb0 > 0f ? Mathf.Max(1f, (tot - kf * lb0) / Mathf.Max(0.01f, la0)) / sc : k / sc, kpF = kf / sc;
                loS.localPosition = _restLo[s] * kpU; if (hand && hand != lo) hS.localPosition = _restHand[s] * kpF;
                if (hand && hand != lo) {   // big cartoon paws, so they read as the animal's own hands from your seat
                    if (_restHandS == null) _restHandS = new Vector3[2];
                    if (_restHandS[s] == Vector3.zero) _restHandS[s] = hand.localScale;
                    hand.localScale = _restHandS[s] * (CamView.View == 0 ? 1.0f : 1.1f);
                }
                Ik(up, lo, hand, wrist, up.position + side * 0.30f - Vector3.up * 0.28f - fwd * 0.10f);
                if (s == 1) { SelfShoulder = up.position; int sk = 0, skb = 0; foreach (var r in b.Body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { sk++; if (System.Array.IndexOf(r.bones, up) >= 0) skb++; } SelfInfo = $"chain {Chain(hand ? hand : lo, up)} skins {sk} with arm {skb} root {b.Body.name}/{b.Root.name} eye {eye:F2} up {up.name} {up.position:F2} hand {(hand ? hand.name : "-")} {(hand ? hand.position : Vector3.zero):F2} wrist {wrist:F2} lens {Vector3.Distance(up.position, lo.position):F2}/{(hand ? Vector3.Distance(lo.position, hand.position) : 0f):F2} body {b.Body.name} head {(b.Head ? b.Head.name : "-")} under {(b.Head && hand && hand.IsChildOf(b.Head))}"; }
            }
        }

        /// two-bone reach: the upper arm and forearm bend in the plane of the pole so the hand lands on the target
        /// the child of parent on the way down to t (t itself when it hangs straight under parent)
        static Transform Seg(Transform t, Transform parent) { var x = t; while (x != null && x.parent != parent) x = x.parent; return x != null ? x : t; }

        static void Ik(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole) {
            if (c == null || c == b) { a.rotation = Quaternion.FromToRotation(b.position - a.position, target - a.position) * a.rotation; return; }
            float la = Vector3.Distance(a.position, b.position), lb = Vector3.Distance(b.position, c.position);
            if (la < 1e-4f || lb < 1e-4f) return;
            var at = target - a.position; var dir = at.normalized;
            float d = Mathf.Clamp(at.magnitude, Mathf.Abs(la - lb) + 1e-3f, (la + lb) * 0.999f);
            var n = Vector3.Cross(dir, pole - a.position); if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(dir, Vector3.up); n.Normalize();
            float ang = Mathf.Acos(Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f)) * Mathf.Rad2Deg;
            var elbow = a.position + Quaternion.AngleAxis(ang, n) * dir * la;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + dir * d - b.position) * b.rotation;
        }

        static Texture2D _back;
        /// A real card held in the bot's hand, back toward the table, face toward the bot; it follows every hand gesture.
        static Transform HoldCard(Transform hand, Transform root) {
            if (_back == null) _back = Resources.Load<Texture2D>("Box/back_character");
            var card = new GameObject("Held card").transform;
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(face.GetComponent<Collider>());
            face.transform.SetParent(card, false); face.transform.localScale = new Vector3(0.1f, 0.14f, 1f);
            var back = Instantiate(face, card); back.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            var m = new Material(Shader.Find("Standard")) { mainTexture = _back }; m.SetFloat("_Glossiness", 0.3f);
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", _back); m.SetColor("_EmissionColor", Color.white * 0.6f);
            face.GetComponent<Renderer>().sharedMaterial = m; back.GetComponent<Renderer>().sharedMaterial = m;
            card.position = hand.position + root.forward * 0.04f + Vector3.up * 0.05f;
            card.rotation = Quaternion.LookRotation(-root.forward, Vector3.up) * Quaternion.Euler(-35f, 0, 12f);
            card.SetParent(root, true); return card;
        }

        /// This player takes the cards in both paws and shuffles them in the air for a while.
        public void Shuffle(int seat, float secs) {
            foreach (var b in _bots) if (b.Seat == seat && !b.You) { b.ShufT0 = Time.time; b.ShufT1 = Time.time + secs; }
        }
        static float ShufW(Bot b, float t) {
            if (t < b.ShufT0 || t > b.ShufT1 + 0.4f) return 0f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Min((t - b.ShufT0) / 0.35f, (b.ShufT1 + 0.4f - t) / 0.4f));
        }
        /// overhand shuffle: the left paw holds the pile, the right paw lifts a chunk off the top, swings it up and drops it back
        static void ShufTargets(Bot b, float t, out Vector3 l, out Vector3 r, out float u, out float w) {
            var fwd = b.Root.forward; var right = b.Root.right;
            var c = b.Root.position + fwd * 0.40f; c.y = FloorY + 0.75f + 0.15f;
            float k = t - b.ShufT0 - 0.45f;
            u = k < 0f ? 0f : Mathf.Repeat(k * 1.7f, 1f); w = Mathf.Sin(u * Mathf.PI);
            l = c - right * 0.06f + Vector3.up * (0.012f * Mathf.Sin(u * Mathf.PI * 2f));
            r = c - right * 0.05f + right * (0.15f * w) + Vector3.up * (0.09f * w) + fwd * (0.02f * w);
        }
        /// where this player's paws are while they shuffle (false when they are not shuffling)
        /// the middle of the palm: the hand bone sits at the wrist, so anything held there vanishes inside the paw
        static Vector3 Palm(Transform h) {
            var p = h.parent; while (p != null && (p.position - h.position).sqrMagnitude < 0.0025f) p = p.parent;
            var d = p != null ? h.position - p.position : Vector3.forward * 0.25f;
            var c = new Vector3(-h.position.x, 0f, -h.position.z).normalized;   // a little toward the table, so the pile rides on top of the paw, not under it
            return h.position + d * 0.38f + Vector3.up * 0.06f + c * 0.03f;
        }
        public bool PawsOf(int seat, out Vector3 l, out Vector3 r, out float u, out float w) {
            l = r = Vector3.zero; u = w = 0f; float t = Time.time;
            foreach (var b in _bots) {
                if (b.Seat != seat || b.You || !b.Hand || !b.HandL || ShufW(b, t) <= 0f) continue;
                ShufTargets(b, t, out _, out _, out u, out w);
                l = Palm(b.HandL); r = Palm(b.Hand); return true;
            }
            return false;
        }

        /// A loud shout: the character rears up and slams both hands on the table.
        public void Shout(int seat) {
            foreach (var b in _bots) if (b.Seat == seat && Time.time - b.SlamT > 1.4f) { b.SlamT = Time.time; b.Banged = false; }
        }

        void Update() {
            var gc = GameController.I;
            if (gc?.Game != null) Build(gc.Game.PlayerCount, gc.HumanSeats.Count > 0 ? gc.HumanSeats[0] : 0); else if (IsleTable.I != null && IsleTable.I.G != null) Build(IsleTable.I.G.N, 0); else if (WordTable.I != null && WordTable.I.Pos != null) Build(WordTable.I.N, 0); else if (MiniTable.I != null) Build(MiniTable.I.N, 0);
        }

        void LateUpdate() {
            float t = Time.time, dt = Time.deltaTime;
            var cam = Camera.main; int speaker = VoiceRoom.I != null ? VoiceRoom.I.SpeakingSeat : -1;
            foreach (var b in _bots) {
                if (b.You) { SelfPose(b, dt); continue; }
                var fwd = b.Root.forward; var right = b.Root.right;
                // breathing and a slow sway
                float br = Mathf.Sin(t * 1.5f + b.Phase), sway = Mathf.PerlinNoise(t * 0.17f, b.Phase) - 0.5f;
                float lean = Mathf.Clamp01((Mathf.PerlinNoise(t * 0.11f, b.Phase * 5f) - 0.68f) * 6f) * 7f;   // lean in when pointing at the table
                var sd = Quaternion.AngleAxis(br * 2.4f + lean, right) * Quaternion.AngleAxis(sway * 9f, Vector3.up) * Quaternion.AngleAxis(Mathf.Sin(t * 0.9f + b.Phase) * 2.5f, fwd);
                if (b.Spine) b.Spine.rotation = sd * b.SpineRest;
                if (b.Chest) b.Chest.rotation = Quaternion.AngleAxis(br * 1.6f, right) * sd * b.ChestRest;
                // arms: talk with the hands while speaking, otherwise small fidgets and now and then a point at the table
                float open = b.Mouth != null ? Mathf.Clamp01(b.Mouth.Open) : 0f;
                b.Voice = open > b.Voice ? Mathf.Lerp(b.Voice, open, 1f - Mathf.Exp(-25f * dt)) : Mathf.Lerp(b.Voice, open, 1f - Mathf.Exp(-5f * dt));
                bool speaking = speaker == b.Seat || b.Voice > 0.08f;
                b.Wave = Mathf.Lerp(b.Wave, speaking ? 1f : 0f, 1f - Mathf.Exp(-(speaking ? 6f : 2.5f) * dt));
                // a shout: rear up (0..0.3 s), slam down (0.3..0.42 s), hold, settle back by 1.1 s
                float sp = (t - b.SlamT) / 1.1f, rear = 0f, slam = 0f;
                if (sp >= 0f && sp < 1f) {
                    rear = sp < 0.27f ? Mathf.SmoothStep(0f, 1f, sp / 0.27f) : sp < 0.38f ? 1f - Mathf.SmoothStep(0f, 1f, (sp - 0.27f) / 0.11f) : 0f;
                    slam = sp < 0.27f ? 0f : sp < 0.38f ? Mathf.SmoothStep(0f, 1f, (sp - 0.27f) / 0.11f) : 1f - Mathf.SmoothStep(0f, 1f, (sp - 0.6f) / 0.4f);
                    if (!b.Banged && sp >= 0.37f) { b.Banged = true; TableBang.Hit(b.Root.position + fwd * 0.55f, 1f); }
                }
                // talking: lean in toward the table, bob with every syllable, turn the shoulders as you make a point
                float tl = b.Wave;
                var talkQ = Quaternion.AngleAxis(tl * (5f + 6f * b.Voice) + slam * 16f - rear * 10f, right) * Quaternion.AngleAxis(tl * Mathf.Sin(t * 1.9f + b.Phase) * 7f, Vector3.up);
                if (b.Spine) b.Spine.rotation = talkQ * b.Spine.rotation;
                float point = Mathf.Clamp01((Mathf.PerlinNoise(t * 0.11f, b.Phase * 5f) - 0.68f) * 6f);
                float ru = (t - b.ReachT) / 0.9f, reach = ru < 0f || ru >= 1f ? 0f : ru < 0.35f ? Mathf.SmoothStep(0f, 1f, ru / 0.35f) : ru < 0.6f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (ru - 0.6f) / 0.4f);
                if (reach > 0f) point = 0f;
                float aim = 0f, far = 0f;
                if (reach > 0f && b.ReachAim && b.Root) {
                    var fw = b.Root.forward; fw.y = 0f; var rd = b.ReachAt - b.Root.position; rd.y = 0f;
                    aim = Mathf.Clamp(Vector3.SignedAngle(fw, rd, Vector3.up), -55f, 55f) * reach; far = Mathf.Clamp01((rd.magnitude - 0.45f) / 0.6f) * reach;
                    if (b.Spine) b.Spine.rotation = Quaternion.AngleAxis(14f * far, right) * Quaternion.AngleAxis(aim * 0.25f, Vector3.up) * b.Spine.rotation;
                }
                for (int s = 0; s < 2; s++) {
                    var up = b.Arm[s * 2]; var lo = b.Arm[s * 2 + 1]; if (!up) continue;
                    float side = s == 0 ? -1f : 1f, ph = t * (2.2f + s * 0.7f) + b.Phase + s * 2f;
                    float lift = (s == 1 ? 6f : 0f) + b.Wave * (30f + 24f * Mathf.Sin(ph) + 18f * b.Voice) + rear * 85f - slam * 8f   /* the card hand stays up, above the table */ + (s == 1 ? point * 32f + reach * 58f + far * 14f : 0f) + (Mathf.PerlinNoise(t * 0.5f, b.Phase + s) - 0.5f) * 8f;
                    float swing = b.Wave * 20f * Mathf.Sin(ph * 0.8f) * side - (rear + slam) * 14f * side + (s == 1 ? aim * 0.75f : 0f);
                    up.rotation = Quaternion.AngleAxis(-lift, right) * Quaternion.AngleAxis(swing, Vector3.up) * b.ArmRest[s * 2];
                    if (lo) lo.rotation = Quaternion.AngleAxis(-lift * 0.6f - (s == 1 ? 10f : 0f) - b.Wave * 20f * Mathf.Sin(ph * 1.3f) - (s == 1 ? point * 15f - reach * 30f : 0f), right) * up.rotation * Quaternion.Inverse(b.ArmRest[s * 2]) * b.ArmRest[s * 2 + 1];
                }
                float shw = ShufW(b, t);
                if (shw > 0f && b.Hand && b.HandL) {   // shuffling: both paws come together over the table edge
                    ShufTargets(b, t, out var lt, out var rt, out _, out _);
                    for (int s = 0; s < 2; s++) {
                        var up = b.Arm[s * 2]; var lo = b.Arm[s * 2 + 1]; var hd = s == 0 ? b.HandL : b.Hand; if (!up || !lo) continue;
                        float side = s == 0 ? -1f : 1f;
                        Ik(up, lo, hd, Vector3.Lerp(hd.position, s == 0 ? lt : rt, shw), up.position + right * (side * 0.35f) - Vector3.up * 0.30f - fwd * 0.10f);
                    }
                }
                if (b.Card) {   // the card sits in the hand, held up over the table edge so you can see it
                    bool inHand = shw <= 0f && (TableShow.I == null || (TableShow.I.Dealt && !TableShow.I.CardsDown));
                    if (b.Card.gameObject.activeSelf != inHand) b.Card.gameObject.SetActive(inHand);
                    var hp = b.Hand.position + fwd * 0.08f; hp.y = Mathf.Max(hp.y + 0.06f, FloorY + 0.75f + 0.1f);   // table top is FloorY + 0.75
                    b.Card.SetPositionAndRotation(hp, Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(-25f + b.Wave * 10f * Mathf.Sin(t * 3f), 0, 10f));
                }
                if (!b.Head) continue;
                // look target: the speaker, else mostly you, sometimes the cards
                Vector3 target;
                var sh = speaker >= 0 && speaker != b.Seat ? HeadOf(speaker) : null;
                if (speaker == b.Seat) target = cam ? cam.transform.position : Vector3.zero;
                else if (sh != null) target = sh.position;
                else target = Mathf.PerlinNoise(t * 0.08f, b.Phase * 3f) > 0.55f ? new Vector3(0, 0, 0.05f) : (cam ? cam.transform.position : Vector3.zero);
                var d = target - b.Head.position;
                float yaw = Mathf.Clamp(Vector3.SignedAngle(fwd, Vector3.ProjectOnPlane(d, Vector3.up), Vector3.up), -70f, 70f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -25f, 35f);
                b.Look = Mathf.Lerp(b.Look, yaw, 1f - Mathf.Exp(-3f * dt));
                float nod = b.Wave * (Mathf.Sin(t * 7.5f + b.Phase) * 6f + b.Voice * 9f) - rear * 14f + slam * 12f;
                float tilt = b.Wave * Mathf.Sin(t * 3.1f + b.Phase) * 8f + (1f - b.Wave) * Mathf.Sin(t * 0.4f + b.Phase) * 2f;
                b.Head.rotation = Quaternion.AngleAxis(b.Look, Vector3.up) * Quaternion.AngleAxis(pitch * 0.7f + nod, Quaternion.AngleAxis(b.Look, Vector3.up) * right)
                                  * Quaternion.AngleAxis(tilt, fwd) * b.HeadRest;
            }
        }
    }
}
