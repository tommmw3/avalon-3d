#nullable disable
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// The 12 cartoon animal people (Resources/SF, Sketchfab CC-BY, see CREDITS.md) and the bone lookups every rig needs.
    /// Fixed order: the original four sit first (seats 1-4); bigger tables bring in the others one by one, so up to 12 seats never repeat a face.
    public static class Cast
    {
        public static readonly string[] Ids = {
            "ch_rabbit", "ch_fox2", "ch_bull", "ch_bear",
            "ch_toad", "ch_cat", "ch_gator", "ch_chicken", "ch_orc", "ch_avian", "ch_tiger", "ch_ant" };

        /// Seat 1 is the rabbit, seat 2 the fox ... seat 0 (usually you, unseen in first person) takes the last one.
        public static string IdFor(int seat) {
            var id = Ids[(((seat - 1) % Ids.Length) + Ids.Length) % Ids.Length];
            var mine = Mine; if (seat == 0) return mine;
            return id == mine ? Ids[Ids.Length - 1] : id;
        }

        /// The animal you play: a big-pawed one, so in first person you see its own paws on the table.
        public static string MineOverride;
        public static string Mine { get {
            if (!string.IsNullOrEmpty(MineOverride)) return MineOverride;
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-animal");
            if (i >= 0 && i + 1 < a.Length) return "ch_" + a[i + 1];
            if (GameAnimal == null) NewGame();
            return GameAnimal;
        } }
        /// every game you are one of the six opening animals, picked at random
        public static readonly string[] Openers = { "ch_rabbit", "ch_fox2", "ch_bull", "ch_bear", "ch_toad", "ch_tiger" };
        public static string GameAnimal;
        public static void NewGame() { GameAnimal = Openers[UnityEngine.Random.Range(0, Openers.Length)]; }

        /// "mixamorig:Head_06", "CC_Base_Head_038", "Bip001 L UpperArm_048_0", "DEF-upper_arm.L_041" → "head", "l upperarm", "upper_arm.l"
        public static string Norm(string s) {
            s = s.ToLowerInvariant().Replace("mixamorig:", "").Replace("cc_base_", "");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"^(def-|bip\d+[ _])", "");
            return System.Text.RegularExpressions.Regex.Replace(s, @"(_\d+)+$", "");
        }

        public static Transform Bone(Transform[] all, params string[] names) =>
            names.Select(n => all.FirstOrDefault(t => Norm(t.name) == n)).FirstOrDefault(t => t != null);

        /// Stands a model up so its head points to the sky: z-up rigs lie on their back, some exports are upside down.
        public static void Upright(Transform ch, Transform head, Bounds b) {
            if (head == null) return;
            var d = head.position - b.center; float side = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z));
            if (d.y < 0f && -d.y > side) { ch.rotation = Quaternion.AngleAxis(180f, Vector3.right) * ch.rotation; return; }
            if (Mathf.Max(b.size.x, b.size.z) > 1.3f * b.size.y && Mathf.Abs(d.y) < side) {   // a T-pose is wide too, but its head is on top
                var axis = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
                ch.rotation = Quaternion.FromToRotation(axis, Vector3.up) * ch.rotation;
            }
        }

        public static Transform Head(Transform[] all) {
            var h = Bone(all, "head");
            if (h != null) return h;
            h = all.FirstOrDefault(t => { var n = Norm(t.name); return n.Contains("head") && !n.Contains("top") && !n.Contains("end") && !n.Contains("twist") && !n.Contains("low") && !n.Contains("hurt") && !n.Contains("buff"); });
            h ??= all.FirstOrDefault(t => System.Text.RegularExpressions.Regex.IsMatch(t.name.ToLowerInvariant(), @"^(def-)?spine[._]006(_\d+)?$"));   // rigify metarig: spine.006 is the head
            return h ?? all.FirstOrDefault(t => System.Text.RegularExpressions.Regex.IsMatch(t.name.ToLowerInvariant(), @"^(def-)?spine[._]005(_\d+)?$"));  // short necks end at spine.005 (the ant)
        }

        public static Transform Arm(Transform[] all, bool left) => left
            ? Bone(all, "leftarm", "l arm", "arm1_l", "upperarm_l", "l_upperarm", "l upperarm", "upper_arm.l", "upper_arm_l")
            : Bone(all, "rightarm", "r arm", "arm1_r", "upperarm_r", "r_upperarm", "r upperarm", "upper_arm.r", "upper_arm_r");
    }
}
