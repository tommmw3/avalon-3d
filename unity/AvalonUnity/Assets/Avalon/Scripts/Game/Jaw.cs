using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// A talking mouth for any character. Set Open (0..1) every frame from a voice level; the jaw follows it with a
    /// quick attack and a softer release, the way a real jaw moves with syllables.
    /// Rigs that have a jaw bone (Character Creator "CC_Base_JawRoot") use it. Rigs without one get a jaw made on load:
    /// the lower front of the head's skin is handed, with soft falloff, to a new hinge bone under the head.
    public class Jaw : MonoBehaviour
    {
        public Transform Bone; public Vector3 Axis = Vector3.right; public float MaxDeg = 16f;
        public float Open;          // target, 0 = closed, 1 = wide
        public string Info = "";
        public static float Hold = -1f;   // tests: every mouth held at this opening (-1 = off)
        Quaternion _rest; float _cur;

        public static Jaw Rig(GameObject ch, Transform head, Vector3 fwd) {
            if (ch == null || head == null) return null;
            if (ch.TryGetComponent<Jaw>(out var old)) return old;
            fwd = Vector3.ProjectOnPlane(fwd, Vector3.up).normalized; if (fwd.sqrMagnitude < 0.5f) fwd = ch.transform.forward;
            var right = Vector3.Cross(Vector3.up, fwd);
            var bone = ch.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.ToLowerInvariant().Contains("jawroot"));
            string info;
            if (bone != null) info = "jaw bone " + bone.name;
            else { bone = MakeJaw(ch, head, fwd, out info); if (bone == null) { Debug.Log($"[Avalon] jaw: {ch.name} none ({info})"); return null; } }
            var j = ch.AddComponent<Jaw>(); j.Bone = bone; j._rest = bone.localRotation; j.Info = info;
            j.Axis = Quaternion.Inverse(bone.rotation) * right;   // world "right" in the bone's own frame: + opens (chin down)
            // a low-poly painted face moves only a few vertices, so it needs a wider swing to read as talking
            var mv = System.Text.RegularExpressions.Regex.Match(info, @"auto jaw, (\d+) vertices");
            j.MaxDeg = info.StartsWith("jaw bone") ? 24f : mv.Success && int.Parse(mv.Groups[1].Value) < 400 ? 48f : 30f;   // wide enough to read from across the table
            Debug.Log($"[Avalon] jaw: {ch.name} {info}");
            return j;
        }

        /// Jump straight to an opening (tests): no easing.
        public void Set(float k) { Open = k; _cur = k; if (Bone != null) Bone.localRotation = _rest * Quaternion.AngleAxis(k * MaxDeg, Axis); }

        void LateUpdate() {
            if (Bone == null) return;
            float o = Hold >= 0f ? Hold : Open;
            float target = o <= 0f ? 0f : o >= 1f ? Mathf.Min(o, 1.55f) : Mathf.Sqrt(o);   // quiet speech still moves the jaw; a shout opens it past the talking range
            _cur = Mathf.Lerp(_cur, target, 1f - Mathf.Exp(-(target > _cur ? 32f : 15f) * Time.deltaTime));
            Bone.localRotation = _rest * Quaternion.AngleAxis(_cur * MaxDeg, Axis);
        }

        static Transform MakeJaw(GameObject ch, Transform head, Vector3 fwd, out string info) {
            info = "";
            var parts = new List<(SkinnedMeshRenderer smr, int hi, Vector3[] world, float[] wHead)>();
            foreach (var smr in ch.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                var mesh = smr.sharedMesh; if (mesh == null) continue;
                int hi = System.Array.IndexOf(smr.bones, head); if (hi < 0) continue;
                if (!mesh.isReadable) { info += $"{smr.name} not readable; "; continue; }
                var v = mesh.vertices; var bw = mesh.boneWeights; var bp = mesh.bindposes; var bones = smr.bones;
                var m = new Matrix4x4[bones.Length];
                for (int b = 0; b < bones.Length; b++) m[b] = bones[b] != null ? bones[b].localToWorldMatrix * bp[b] : Matrix4x4.zero;
                var world = new Vector3[v.Length]; var wh = new float[v.Length];
                for (int i = 0; i < v.Length; i++) {
                    var w = bw[i];
                    float h = (w.boneIndex0 == hi ? w.weight0 : 0) + (w.boneIndex1 == hi ? w.weight1 : 0) + (w.boneIndex2 == hi ? w.weight2 : 0) + (w.boneIndex3 == hi ? w.weight3 : 0);
                    wh[i] = h; if (h < 0.3f) continue;
                    world[i] = m[w.boneIndex0].MultiplyPoint3x4(v[i]) * w.weight0 + m[w.boneIndex1].MultiplyPoint3x4(v[i]) * w.weight1
                             + m[w.boneIndex2].MultiplyPoint3x4(v[i]) * w.weight2 + m[w.boneIndex3].MultiplyPoint3x4(v[i]) * w.weight3;
                }
                parts.Add((smr, hi, world, wh));
            }
            var pts = parts.SelectMany(p => p.world.Where((_, i) => p.wHead[i] >= 0.3f)).ToList();
            if (pts.Count < 50) { info += $"only {pts.Count} head points"; return null; }
            var hp = head.position;
            float F(Vector3 p) => Vector3.Dot(p - hp, fwd);
            float Y(Vector3 p) => p.y - hp.y;
            float back = pts.Min(F), tip = pts.Max(F), L = tip - back;
            float f0 = back + 0.55f * L;
            var front = pts.Where(p => F(p) > f0).ToList();
            float yMin = front.Min(Y), yMax = front.Max(Y), H = yMax - yMin;
            float yLine = yMin + 0.30f * H;   // the mouth sits about a third up the face from the chin

            var jaw = new GameObject("AutoJaw").transform; jaw.SetParent(head, false);
            jaw.position = hp + fwd * (back + 0.42f * L) + Vector3.up * yLine; jaw.rotation = head.rotation;
            int moved = 0;
            foreach (var (smr, hi, world, wh) in parts) {
                var mesh = Object.Instantiate(smr.sharedMesh); mesh.name = smr.sharedMesh.name + "_jaw";
                var bones = smr.bones.ToList(); bones.Add(jaw); int ji = bones.Count - 1;
                var bind = mesh.bindposes.ToList(); bind.Add(jaw.worldToLocalMatrix * head.localToWorldMatrix * bind[hi]);   // same pose as the head at rest
                var bw = mesh.boneWeights;
                for (int i = 0; i < bw.Length; i++) {
                    if (wh[i] < 0.3f) continue;
                    var p = world[i];
                    float wf = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(f0 - 0.06f * L, f0 + 0.10f * L, F(p)));
                    float wy = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(yLine - 0.035f * H, yLine + 0.015f * H, Y(p)));
                    float k = wf * wy; if (k < 0.01f) continue;
                    bw[i] = Shift(bw[i], hi, ji, k); moved++;
                }
                mesh.boneWeights = bw; mesh.bindposes = bind.ToArray();
                smr.bones = bones.ToArray(); smr.sharedMesh = mesh;
            }
            info += $"auto jaw, {moved} vertices, face {L:F2} x {H:F2}";
            return moved > 20 ? jaw : null;
        }

        // move share k of the head's weight on this vertex to the jaw
        static BoneWeight Shift(BoneWeight w, int head, int jaw, float k) {
            var idx = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
            var wt = new[] { w.weight0, w.weight1, w.weight2, w.weight3 };
            int hs = System.Array.IndexOf(idx, head); if (hs < 0) return w;
            float give = wt[hs] * k; wt[hs] -= give;
            if (wt[hs] <= 0.0001f) { idx[hs] = jaw; wt[hs] = give; }
            else {
                int slot = -1; for (int s = 0; s < 4; s++) if (s != hs && wt[s] <= 0f) { slot = s; break; }
                if (slot < 0) { for (int s = 0; s < 4; s++) if (s != hs && (slot < 0 || wt[s] < wt[slot])) slot = s; wt[hs] += wt[slot]; }
                idx[slot] = jaw; wt[slot] = give;
            }
            // keep them sorted, heaviest first, as Unity expects
            var o = Enumerable.Range(0, 4).OrderByDescending(s => wt[s]).ToArray();
            return new BoneWeight {
                boneIndex0 = idx[o[0]], weight0 = wt[o[0]], boneIndex1 = idx[o[1]], weight1 = wt[o[1]],
                boneIndex2 = idx[o[2]], weight2 = wt[o[2]], boneIndex3 = idx[o[3]], weight3 = wt[o[3]]
            };
        }
    }
}
