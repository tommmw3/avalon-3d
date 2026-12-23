using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Avalon.Game
{
    /// Poses any humanoid-ish rig (Mixamo, Blender, Maya naming) as seated at the table with forearms
    /// resting on the rim. Bones are found by name; each limb is aimed by world-space from-to rotations,
    /// so it does not depend on the rig's bind pose or bone axes.
    public static class SitPose
    {
        /// Arm bones found by the last Apply: left upper, left fore, right upper, right fore (any may be null).
        public static readonly Transform[] Arms = new Transform[6];   // [4], [5] = left / right hand
        static readonly Regex LeftRx = new(@"(left|(^|[_.\s:])l([_.\s]|$)|_l$|\.l$)", RegexOptions.IgnoreCase);
        static readonly Regex RightRx = new(@"(right|(^|[_.\s:])r([_.\s]|$)|_r$|\.r$)", RegexOptions.IgnoreCase);

        public static bool Apply(GameObject ch, Transform seat, float tableHeight) {
            System.Array.Clear(Arms, 0, 6);
            bool collapsed = IsCollapsed(ch); Vector3 pivSum = Vector3.zero; int pivs = 0;
            var collapsedArms = new System.Collections.Generic.List<(Transform? u, Transform? f, Transform? h, Vector3 o)>();
            // deforming bones first (rigify exports carry hundreds of control bones that move nothing), then everything
            var all = ch.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(r => r.bones).Where(b => b != null).Distinct()
                .Concat(ch.GetComponentsInChildren<Transform>()).Distinct().ToArray();
            var hips = Find(all, n => (n.Contains("hips") || n.Contains("pelvis")) && !LeftRx.IsMatch(n) && !RightRx.IsMatch(n))
                       ?? Find(all, n => n == "spine" || n == "spine.000");   // metarig: the first spine bone is the hips
            if (hips == null) { Debug.Log($"[Avalon] {ch.name}: no rig found, left standing"); return false; }

            Vector3 fwd = seat.forward, up = Vector3.up, right = seat.right;
            Vector3 thighSum = Vector3.zero; int thighs = 0;
            foreach (var side in new[] { -1, 1 }) {
                var rx = side < 0 ? LeftRx : RightRx;
                // "Left leg" + "Left knee" (the fox), "thigh_stretch" + "leg_stretch" (the toad), Thigh/Shin, UpLeg/Leg, Bip001 L Thigh/Calf
                var knee = Find(all, n => n.Contains("knee") && !n.Contains("share") && rx.IsMatch(n));
                var thigh = Find(all, n => (n.Contains("upleg") || n.Contains("thigh")) && rx.IsMatch(n))
                            ?? (knee != null ? Find(all, n => n.EndsWith("leg") && rx.IsMatch(n)) : null);
                var shin = Find(all, n => (n.Contains("calf") || n.Contains("shin") || n.Contains("lowerleg") ||
                                          (n.EndsWith("leg") && !n.Contains("upleg"))) && rx.IsMatch(n), thigh)
                           ?? (knee != null && knee.IsChildOf(thigh ?? knee) ? knee : null) ?? Child(thigh);
                var foot = Find(all, n => n.Contains("foot") && rx.IsMatch(n)) ?? Child(shin);
                var upper = Find(all, n => (n.Contains("upperarm") || n.Contains("uparm") || n.StartsWith("arm_stretch") || n.StartsWith("arm1") || (n.EndsWith("arm") && !n.Contains("forearm") && !n.Contains("lowerarm") && !n.Contains("lowarm"))) && rx.IsMatch(n));
                var fore = Find(all, n => (n.Contains("forearm") || n.Contains("lowerarm") || n.Contains("lowarm") || n.StartsWith("arm2") || n.Contains("elbow")) && rx.IsMatch(n));   // the fox: "Left elbow"
                if (thigh != null) { thighSum += thigh.position; thighs++; }
                Debug.Log($"[Avalon] sit {ch.name} legs {side}: {thigh?.name ?? "-"} > {shin?.name ?? "-"} > {foot?.name ?? "-"}, arm {upper?.name ?? "-"} > {fore?.name ?? "-"}");
                var hand = Find(all, n => (n.EndsWith("hand") || n.StartsWith("hand1") || n.StartsWith("hand.") || n.StartsWith("hand_") || n.StartsWith("hand ") || n.Contains("wrist")) && rx.IsMatch(n));

                Arms[side < 0 ? 0 : 2] = upper; Arms[side < 0 ? 1 : 3] = fore != null ? fore : hand; Arms[side < 0 ? 4 : 5] = hand;
                Vector3 outward = right * side;
                // Which way is this rig's "left"? Use the actual bone position to be sure.
                if (thigh != null) outward = Vector3.Dot(thigh.position - hips.position, right) >= 0 ? right : -right;

                if (collapsed) {   // bend at the joints read from the mesh; leave the arms hanging
                    var hp = SitCollapsedLeg(ch, thigh, shin, foot, fwd, outward, right);
                    if (hp != null) { pivSum += hp.Value; pivs++; }
                    collapsedArms.Add((upper, fore, hand, outward));
                    continue;
                }
                Aim(thigh, shin, (fwd + outward * 0.12f).normalized);
                Aim(shin, foot, (-up + fwd * 0.12f).normalized);
                var tipU = fore != null ? fore : hand != null ? hand : upper != null && upper.childCount > 0 ? upper.GetChild(0) : null;   // simple rigs: one-bone arms
                Aim(upper, tipU, (fwd * 0.55f - up * 0.8f + outward * 0.12f).normalized);
                Aim(fore, hand, (fwd * 0.95f - up * 0.1f - outward * 0.3f).normalized);
                if (upper != null && fore != null) Debug.Log($"[Avalon] sit {ch.name}/{upper.name}->{fore.name} dir {(fore.position - upper.position).normalized} fwd {fwd}");
                else Debug.Log($"[Avalon] sit {ch.name}: arm bones not found (side {side})");
            }

            if (pivs > 0) {   // arms after both legs, the chest found halfway between the hips and the head
                var body = Bake(ch); var b = new Bounds(body[0], Vector3.zero); foreach (var v in body) b.Encapsulate(v);
                var chest = new Vector3(b.center.x, Mathf.Lerp(pivSum.y / pivs, b.max.y, 0.45f), b.center.z);
                foreach (var a in collapsedArms)
                    SitCollapsedArm(ch, a.u, a.f, a.h, (fwd * 0.55f - up * 0.8f + a.o * 0.12f).normalized, (fwd * 0.95f - up * 0.1f - a.o * 0.3f).normalized, right, chest);
            }

            // Drop the hips onto the chair cushion.
            float seatY = seat.position.y + 0.5f;
            var probe = seat.position + Vector3.up * 1.0f - seat.forward * 0.05f;
            if (Physics.Raycast(probe, Vector3.down, out var hit, 1.0f) && hit.point.y - seat.position.y is > 0.3f and < 0.75f)
                seatY = hit.point.y;
            var target = new Vector3(seat.position.x, seatY + 0.08f, seat.position.z) - seat.forward * 0.05f;
            // some rigs (the toad) keep their "pelvis" bone down at the feet: then the hip joints are the real seat point
            var hipAt = hips.position;
            if (pivs > 0) hipAt = pivSum / pivs;   // a collapsed rig: the hip joints read from the mesh
            else if (thighs == 2 && thighSum.y / 2f - hipAt.y > 0.25f) hipAt = thighSum / 2f + Vector3.up * 0.05f;
            ch.transform.position += target - hipAt;

            // Big round bodies (the bear) carry their seat well below the hip bone: find the lowest bit of the actual
            // body right around and behind the hips, and lift the character until that rests on the cushion, not inside it.
            // a tail (the fox) hangs behind the hips: drape it off the side of the seat and leave it out of the seat test
            var tailBase = Find(all, n => n.Contains("tail") && !n.Contains("tip"));
            if (tailBase != null && tailBase.childCount > 0) Aim(tailBase, tailBase.GetChild(0), (-fwd * 0.35f + right * 0.75f - up * 0.55f).normalized);
            float low = float.MaxValue; var bm = new Mesh();
            foreach (var smr in ch.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                smr.BakeMesh(bm, false);
                var bones = smr.bones; var skip = new bool[bones.Length];
                for (int k = 0; k < bones.Length; k++) for (var t = bones[k]; t != null && t != ch.transform; t = t.parent) if (t.name.ToLowerInvariant().Contains("tail")) { skip[k] = true; break; }
                var bw = smr.sharedMesh.boneWeights; var verts = bm.vertices;
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                for (int vi = 0; vi < verts.Length; vi++) {
                    if (vi < bw.Length && bw[vi].boneIndex0 < skip.Length && skip[bw[vi].boneIndex0] && bw[vi].weight0 > 0.4f) continue;
                    var v = m.MultiplyPoint3x4(verts[vi]); var d = v - target;   // the hip point, now on the seat
                    float along = Vector3.Dot(d, seat.forward), side = Vector3.Dot(d, seat.right);
                    if (along < 0.06f && along > -0.30f && Mathf.Abs(side) < 0.20f && v.y < low) low = v.y;
                }
            }
            Object.Destroy(bm);
            if (low < seatY + 0.01f && low > seatY - 0.35f) {
                float lift = seatY + 0.015f - low;
                ch.transform.position += Vector3.up * lift;
                Debug.Log($"[Avalon] sit {ch.name}: lifted {lift:0.000} so the body rests on the seat");
            }

            foreach (var smr in ch.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
            return true;
        }

        /// Some exports (the toad) leave the leg bones stacked on one point down at the feet, so turning a bone turns
        /// the leg around the foot. Collapsed = a thigh bone whose next leg bone sits on the very same point.
        static bool IsCollapsed(GameObject ch) {
            foreach (var t in ch.GetComponentsInChildren<Transform>()) {
                var n = Clean(t.name); if (!(n.Contains("thigh") || n.Contains("upleg")) || n.Contains("twist") || n.Contains("scalecompensation")) continue;
                foreach (Transform c in t) {
                    var cn = Clean(c.name);
                    if (!cn.Contains("twist") && !cn.Contains("scalecompensation") && c.childCount > 0 && (c.position - t.position).sqrMagnitude < 1e-4f) return true;
                }
            }
            return false;
        }

        /// The body mesh as it is drawn right now, all parts in one list (world space).
        static System.Collections.Generic.List<Vector3> Bake(GameObject ch) {
            var pts = new System.Collections.Generic.List<Vector3>(); var bm = new Mesh();
            foreach (var smr in ch.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                smr.BakeMesh(bm, false);   // skinned vertices follow the bones, so the renderer's own scale (0.01 on the toad) must stay out
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                foreach (var v in bm.vertices) pts.Add(m.MultiplyPoint3x4(v));
            }
            Object.Destroy(bm); return pts;
        }

        /// The top of the part of the mesh this bone moves: in a standing rest pose that is its joint (hip, knee).
        static Vector3? JointOf(GameObject ch, Transform? bone, System.Collections.Generic.List<Vector3> rest, Vector3 axis, Vector3? toward = null) {
            if (bone == null) return null;
            var keep = bone.localRotation; bone.rotation = Quaternion.AngleAxis(12f, axis) * bone.rotation;
            var moved = Bake(ch); bone.localRotation = keep;
            // legs: the joint is the top of the moved part; arms: the end nearest the body (toward)
            System.Func<Vector3, float> score = toward == null ? (v => v.y) : (v => -Vector3.Distance(v, toward.Value));
            float top = float.MinValue; var set = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < rest.Count && i < moved.Count; i++) if ((moved[i] - rest[i]).sqrMagnitude > 1e-5f) { set.Add(rest[i]); top = Mathf.Max(top, score(rest[i])); }
            if (set.Count < 10) return null;
            Vector3 sum = Vector3.zero; int k = 0;
            foreach (var v in set) if (score(v) > top - 0.03f) { sum += v; k++; }
            return sum / k;
        }

        /// Turn a bone so the limb from pivot to tip points along dir, keeping the pivot where it is.
        static void AimAround(Transform bone, Vector3 pivot, Vector3 tip, Vector3 dir) {
            var q = Quaternion.FromToRotation((tip - pivot).normalized, dir);
            bone.SetPositionAndRotation(pivot + q * (bone.position - pivot), q * bone.rotation);
        }

        /// Lower a collapsed arm: shoulder, elbow and wrist read from the mesh, upper arm down, forearm onto the lap.
        static void SitCollapsedArm(GameObject ch, Transform? upper, Transform? fore, Transform? hand, Vector3 dirU, Vector3 dirF, Vector3 right, Vector3 chest) {
            if (upper == null || fore == null) return;
            var rest = Bake(ch);
            var sh = JointOf(ch, upper, rest, right, chest); if (sh == null) return;
            var el = JointOf(ch, fore, rest, right, sh.Value); if (el == null) return;
            var wr = JointOf(ch, hand, rest, right, el.Value) ?? (el.Value + (el.Value - sh.Value));
            var q = Quaternion.FromToRotation((el.Value - sh.Value).normalized, dirU);
            AimAround(upper, sh.Value, el.Value, dirU);
            Vector3 el2 = sh.Value + q * (el.Value - sh.Value), wr2 = sh.Value + q * (wr - sh.Value);
            AimAround(fore, el2, wr2, dirF);
            Debug.Log($"[Avalon] sit {ch.name}: collapsed arm, shoulder {sh} elbow {el}");
        }

        /// Seat a collapsed leg: find hip, knee and ankle from the mesh, then bend at those points.
        static Vector3? SitCollapsedLeg(GameObject ch, Transform? thigh, Transform? shin, Transform? foot, Vector3 fwd, Vector3 outward, Vector3 right) {
            if (thigh == null || shin == null) return null;
            var rest = Bake(ch);
            var hip = JointOf(ch, thigh, rest, right); var knee = JointOf(ch, shin, rest, right); var ankle = JointOf(ch, foot, rest, right);
            if (hip == null || knee == null) {
                var b = new Bounds(rest.Count > 0 ? rest[0] : Vector3.zero, Vector3.zero); foreach (var v in rest) b.Encapsulate(v);
                Debug.Log($"[Avalon] sit {ch.name}: collapsed leg not read ({rest.Count} points, {b.min}..{b.max}, hip {hip} knee {knee})"); return null;
            }
            Vector3 h = hip.Value, kn = knee.Value, an = ankle ?? (kn - Vector3.up * (h.y - kn.y));
            var q = Quaternion.FromToRotation((kn - h).normalized, (fwd + outward * 0.12f).normalized);
            AimAround(thigh, h, kn, (fwd + outward * 0.12f).normalized);
            Vector3 kn2 = h + q * (kn - h), an2 = h + q * (an - h);
            AimAround(shin, kn2, an2, (-Vector3.up + fwd * 0.12f).normalized);
            Debug.Log($"[Avalon] sit {ch.name}: collapsed leg, hip {h} knee {kn} ankle {an}");
            return h;
        }

        static void Aim(Transform? bone, Transform? child, Vector3 dir) {
            if (bone == null || child == null) return;
            var cur = child.position - bone.position;
            for (int k = 0; k < 3 && cur.sqrMagnitude < 4e-4f && child.childCount > 0; k++) { child = Child(child) ?? child.GetChild(0); cur = child.position - bone.position; }   // stretch rigs: zero-length bones, aim at the next joint down
            if (cur.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur.normalized, dir) * bone.rotation;
        }

        static Transform? Find(Transform[] all, System.Func<string, bool> pred, Transform? not = null) =>
            all.FirstOrDefault(t => { var n = Clean(t.name); return t != not && !n.Contains("twist") && !n.EndsWith("tw") && !n.Contains("scalecompensation") && !n.Contains("ik") && pred(n); });

        /// the next bone down a limb when it has no usable name: the child with the longest chain, skipping twist helpers
        static Transform? Child(Transform? t) {
            if (t == null) return null;
            Transform? best = null; int most = -1;
            foreach (Transform c in t) {
                var n = Clean(c.name); if (n.Contains("twist") || n.Contains("ik")) continue;
                var k = n.Contains("scalecompensation") && c.childCount > 0 ? c.GetChild(0) : c;
                int cnt = k.GetComponentsInChildren<Transform>().Length;
                if (cnt > most) { most = cnt; best = k; }
            }
            return best;
        }

        static string Clean(string n) {
            n = n.ToLowerInvariant();
            int c = n.LastIndexOf(':'); if (c >= 0) n = n[(c + 1)..];   // mixamorig:LeftArm → leftarm
            n = System.Text.RegularExpressions.Regex.Replace(n, @"^(def-|bip\d+[ _])", "").Replace("upper_arm", "upperarm");   // rigify / 3ds Max biped
            n = System.Text.RegularExpressions.Regex.Replace(n, @"(_\d+)+$", "");   // glTF exports add _015 etc.
            return n.Replace("_end", "").Trim();
        }
    }
}
