using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Avalon.Game
{
    /// The open Avalon box on a wooden table (runtime copy of Editor/BoxTool.Build) with physics on the loose pieces.
    public static class BoxTable
    {
        const string Dir = "Assets/Avalon/Resources/Box/";
        public static float LampIntensity = 2.6f;
        static readonly Dictionary<string, Material> mats = new();
        static System.Random rng = new(7);
        static float R(float a) => (float)(rng.NextDouble() * 2 - 1) * a;

        // ---- component counts (match the real box contents)
        static readonly string[] Characters = {
            "merlin", "percival", "loyal1", "loyal2", "loyal3", "loyal4", "loyal5", "lancelot_good",
            "assassin", "morgana", "mordred", "oberon", "minion1", "minion2", "minion3", "lancelot_evil" };


        static Material Mat(string tex, float gloss = 0.3f, Color? tint = null, Vector2? tile = null, string normal = null) {
            string key = $"{tex}|{gloss}|{tint}|{tile}|{normal}";
            if (mats.TryGetValue(key, out var m)) return m;
            m = new Material(Shader.Find("Standard")) { name = tex ?? "plain" };
            if (tex != null) {
                var t = Tex(tex);
                if (!t) Debug.LogWarning("BoxTool: missing texture " + tex);
                m.mainTexture = t;
            }
            m.color = tint ?? Color.white;
            m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", 0f);
            if (tile.HasValue) m.mainTextureScale = tile.Value;
            if (normal != null) {
                m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", Tex(normal));
                m.SetFloat("_BumpScale", 0.8f);
                if (tile.HasValue) m.SetTextureScale("_BumpMap", tile.Value);
            }
            mats[key] = m; return m;
        }
        static Material Plain(Color c, float gloss = 0.25f) => Mat(null, gloss, c);

        static GameObject Piece(string name, Mesh mesh, Transform parent, Vector3 pos, Vector3 euler, params Material[] m) {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localEulerAngles = euler;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = m;
            return go;
        }

        // Paper edge, card stock.
        static Material Paper => Plain(new Color(0.86f, 0.83f, 0.76f), 0.32f);   // light card-stock edge
        static Material Board => Plain(new Color(0.12f, 0.10f, 0.09f), 0.2f);

        /// card lying face up (faceUp) or face down at pos (y = table height under it), yaw in degrees
        internal static GameObject Card(Transform p, string front, string back, Vector3 pos, float yaw, bool faceUp = true) {
            var mesh = ComponentMeshes.Card();
            var e = faceUp ? new Vector3(0, yaw, 0) : new Vector3(180, yaw, 0);
            return Piece(front, mesh, p, pos + Vector3.up * 0.00058f, e, Mat(front + ".png", 0.5f), Mat(back + ".png", 0.5f), Paper);
        }

        const float CardT = 0.00125f;   // card is 1.1 mm, plus a hair of air between cards
        /// a squared-up deck of n cards (face down unless faceUp), slight per-card drift like a real pile
        static void Deck(Transform p, string front, string back, Vector3 pos, float yaw, int n, bool faceUp = false) {
            for (int i = 0; i < n; i++)
                Card(p, front, back, pos + new Vector3(R(0.0007f), i * CardT, R(0.0007f)), yaw + R(0.8f), faceUp && i == n - 1);
        }

        /// centre of quest circle i on the in-play board, in the board's own space
        internal static Vector3 QuestLocal(int i) => new((i - 2) * 0.32f * 440f / 2560f, 0.0014f, 0.128f * (0.5f - 470f / 1024f));
        internal static GameObject Token(Transform p, string top, string bottom, Vector3 pos, float yaw, float dia = 0.028f) {
            var mesh = ComponentMeshes.Token(dia, 0.0028f);
            return Piece(top, mesh, p, pos + Vector3.up * 0.0014f, new Vector3(0, yaw, 0), Mat(top + ".png", 0.38f), Mat(bottom + ".png", 0.38f), Board);
        }

        public static GameObject Build() {
            var root = new GameObject("AvalonBox");
            var t = root.transform;

            // ---- table
            var wood = Mat("wood_diff.jpg", 0.32f, new Color(0.62f, 0.60f, 0.58f), new Vector2(1.6f, 1.1f), "wood_nor_gl.jpg");
            Piece("Table", ComponentMeshes.Slab(2.6f, 1.7f, 0.05f, 0.03f, 0.006f, 8), t, new Vector3(0, -0.025f, 0.05f), Vector3.zero, wood, wood, wood);

            // ---- box tray (dark blue, plain) with an insert, and the lid turned face up beside it
            var navy = Plain(new Color(0.06f, 0.08f, 0.17f), 0.62f);              // lacquered midnight blue
            var navyIn = Plain(new Color(0.30f, 0.05f, 0.07f), 0.04f);           // burgundy velvet lining
            var gold = new Material(Plain(new Color(0.95f, 0.72f, 0.33f), 0.7f)) { name = "gold_trim" }; gold.SetFloat("_Metallic", 0.9f);
            const float bw = 0.27f, bd = 0.19f, bh = 0.062f;
            var tray = Piece("BoxTray", ComponentMeshes.OpenBox(bw, bd, bh, 0.0025f), t, new Vector3(-0.42f, 0, 0.33f), new Vector3(0, 6, 0), navy, navy, navyIn);
            var tt = tray.transform;
            // gold trim around the rim of the tray
            foreach (var zs in new[] { -1f, 1f }) Piece("TrimZ", ComponentMeshes.Block(bw + 0.004f, 0.004f, 0.004f), tt, new Vector3(0, bh - 0.0005f, zs * bd * 0.5f), Vector3.zero, gold);
            foreach (var xs in new[] { -1f, 1f }) Piece("TrimX", ComponentMeshes.Block(0.004f, 0.004f, bd + 0.004f), tt, new Vector3(xs * bw * 0.5f, bh - 0.0005f, 0), Vector3.zero, gold);
            // insert: a long well for cards (left), token wells (right)
            var ins = navyIn;
            Piece("Divider1", ComponentMeshes.Block(0.002f, 0.040f, bd - 0.006f), tt, new Vector3(-0.02f, 0.022f, 0), Vector3.zero, ins);
            Piece("Divider2", ComponentMeshes.Block(bw * 0.5f - 0.024f, 0.040f, 0.002f), tt, new Vector3(0.0635f, 0.022f, 0.005f), Vector3.zero, ins);
            // stacks inside the tray: quest cards & loyalty cards on edge-less stacks, tokens in wells
            float floorY = 0.0025f;
            for (int i = 0; i < 16; i++) Card(tt, i < 8 ? "quest_success" : "quest_fail", "back_quest", new Vector3(-0.088f, floorY + i * CardT, 0.0f) + new Vector3(R(0.001f), 0, R(0.001f)), 90 + R(1.5f), false);
            for (int i = 0; i < 20; i++) {
                var top = i % 2 == 0 ? "token_approve" : "token_reject";
                Token(tt, top, top, new Vector3(0.03f + (i % 3) * 0.03f + R(0.003f), floorY + (i / 6) * 0.0028f, 0.05f + ((i / 3) % 2) * 0.0f + R(0.004f)), R(180));
            }
            for (int i = 0; i < 5; i++) Token(tt, "token_team", "token_team", new Vector3(0.05f + R(0.02f), floorY + i * 0.0028f, -0.045f + R(0.004f)), R(180));
            Token(tt, "token_vote", "token_vote", new Vector3(0.10f, floorY, -0.06f), 20, 0.022f);

            var lidTop = Mat("box_lid.png", 0.45f); var lidSide = new Material(Mat("box_side.png", 0.45f)) { name = "lid_side", mainTextureScale = new Vector2(-1, -1), mainTextureOffset = new Vector2(1, 1) };
            Piece("BoxLid", ComponentMeshes.OpenBox(bw + 0.004f, bd + 0.004f, bh + 0.002f, 0.0025f), t, new Vector3(-0.10f, bh + 0.002f, 0.36f), new Vector3(180, -4, 0), lidTop, lidSide, navyIn);

            // ---- the four boards: three stacked at the back right, the 7-player board in play
            var bmesh = ComponentMeshes.Board(); var bback = Mat("board_back.png", 0.3f);
            for (int i = 0; i < 3; i++) {
                string n = new[] { "board_8", "board_6", "board_5" }[i];
                Piece(n, bmesh, t, new Vector3(0.36f + i * 0.012f, 0.0014f + i * 0.0029f, 0.36f - i * 0.022f), new Vector3(0, -8 + i * 5, 0), Mat(n + ".png", 0.35f), bback, Board);
            }
            var play = Piece("board_7", bmesh, t, new Vector3(0.02f, 0.0014f, 0.11f), new Vector3(0, -1.5f, 0), Mat("board_7.png", 0.35f), bback, Board).transform;
            // a fresh game: the round marker waits on quest 1, score markers arrive as missions end (TableShow)
            float bwid = 0.32f, bdep = 0.128f;
            Vector3 Q(int i) => QuestLocal(i);
            Token(play, "token_round", "token_round", Q(0) + new Vector3(0, 0.002f, 0.031f), 0, 0.020f);
            Token(play, "token_vote", "token_vote", new Vector3(bwid * (-560 + 260) / 2560f, 0.0014f, bdep * (0.5f - 860f / 1024f)), 8, 0.020f);
            // remaining score markers beside the board
            for (int i = 0; i < 3; i++) Token(t, i % 2 == 0 ? "token_score_good" : "token_score_evil", i % 2 == 0 ? "token_score_evil" : "token_score_good", new Vector3(0.235f + i * 0.004f, i * 0.0028f, 0.12f + i * 0.003f), R(40), 0.036f);

            // character cards are not laid out: TableShow shuffles and deals them in the middle of the table
            Deck(t, "quest_success", "back_quest", new Vector3(-0.40f, 0, -0.025f), -5, 10);
            Deck(t, "loyalty_nochange", "back_loyalty", new Vector3(0.58f, 0, -0.06f), 12, 7);

            // ---- quest cards fanned (left)
            for (int i = 0; i < 5; i++) Card(t, "quest_success", "back_quest", new Vector3(-0.47f + i * 0.022f, i * CardT, 0.10f - i * 0.004f), -18 + i * 7);
            for (int i = 0; i < 5; i++) Card(t, "quest_fail", "back_quest", new Vector3(-0.30f + i * 0.022f, i * CardT, 0.10f - i * 0.004f), -18 + i * 7);
            // ---- loyalty cards fanned (right front)
            for (int i = 0; i < 7; i++) Card(t, i < 5 ? "loyalty_nochange" : "loyalty_switch", "back_loyalty", new Vector3(0.40f + i * 0.02f, i * CardT, -0.16f + i * 0.002f), -15 + i * 5);

            // ---- tokens on the table (right)
            for (int i = 0; i < 5; i++) Token(t, "token_approve", "token_approve", new Vector3(0.34f + i * 0.031f, 0, 0.05f + R(0.003f)), R(15));
            for (int i = 0; i < 5; i++) Token(t, "token_reject", "token_reject", new Vector3(0.34f + i * 0.031f, 0, 0.015f + R(0.003f)), R(15));
            Token(t, "token_leader", "token_leader", new Vector3(0.34f, 0, 0.10f), -10, 0.036f);
            Token(t, "token_lady", "token_lady", new Vector3(0.385f, 0, 0.105f), 8, 0.036f);
            for (int i = 0; i < 3; i++) Token(t, "token_team", "token_team", new Vector3(0.43f + i * 0.031f, 0, 0.10f), R(20));

            // ---- rules sheet (left front, partly under the deck)
            Piece("Rules", ComponentMeshes.Rules(), t, new Vector3(-0.53f, 0.00016f, -0.13f), new Vector3(0, 14, 0), Mat("rules.png", 0.05f, new Color(0.55f, 0.52f, 0.47f)), Plain(new Color(0.5f, 0.48f, 0.44f), 0.05f), Plain(new Color(0.5f, 0.48f, 0.44f), 0.05f));   // toned down: white paper under the lamp blew out

            // ---- light: warm hanging lamp over the table (main, soft shadows), dim window key, cool fill, candle
            var lamp = new GameObject("Lamp").AddComponent<Light>(); lamp.type = LightType.Spot;
            lamp.transform.position = new Vector3(0f, 1.15f, 0.04f); lamp.transform.LookAt(new Vector3(0f, 0, -0.05f));   // under the room's pendant lights
            lamp.spotAngle = 92f; lamp.innerSpotAngle = 60f; lamp.range = 4f; lamp.intensity = LampIntensity; lamp.color = new Color(1f, 0.85f, 0.68f);   // wide soft pool, no hot spot
            lamp.shadows = LightShadows.Soft; lamp.shadowStrength = 0.6f; lamp.shadowBias = 0.0004f; lamp.shadowNormalBias = 0.02f; lamp.shadowNearPlane = 0.2f;
            lamp.shadowResolution = UnityEngine.Rendering.LightShadowResolution.High;
            lamp.transform.SetParent(t);
            var key = new GameObject("Key").AddComponent<Light>(); key.type = LightType.Directional;
            key.transform.eulerAngles = new Vector3(38, 28, 0); key.intensity = 0f; key.enabled = false;   // the room's window sun (RoomEnv) is the key now key.color = new Color(1f, 0.93f, 0.82f);
            key.shadows = LightShadows.Soft; key.shadowStrength = 0.75f; key.shadowBias = 0.0003f; key.shadowNormalBias = 0.03f;
            key.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
            key.transform.SetParent(t);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional;
            fill.transform.eulerAngles = new Vector3(30, -150, 0); fill.intensity = 0.15f; fill.color = new Color(0.62f, 0.72f, 1f); fill.shadows = LightShadows.None;
            fill.transform.SetParent(t);
            var warm = new GameObject("Candle").AddComponent<Light>(); warm.type = LightType.Point;
            warm.transform.position = new Vector3(0.62f, 0.25f, 0.32f); warm.range = 1.4f; warm.intensity = 0f; warm.enabled = false; warm.color = new Color(1f, 0.62f, 0.3f);
            warm.transform.SetParent(t);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.26f, 0.30f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.17f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.05f, 0.04f);
            RenderSettings.reflectionIntensity = 0.5f; RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = RoomEnv.RoomCube();   /* the stored scene reflection holds NaN texels (black pieces) */
            QualitySettings.shadowDistance = 2.2f; QualitySettings.shadowCascades = 4;
            QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.antiAliasing = 4; QualitySettings.vSyncCount = 1; Application.targetFrameRate = -1; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            GfxPrefs.ApplyQuality();   // the player's own quality settings win over the scene's defaults
            AddPhysics(t);
            return root;
        }

        static Texture2D Tex(string file) => Resources.Load<Texture2D>("Box/" + Path.GetFileNameWithoutExtension(file));

        /// Table and box are solid; loose cards and tokens are rigidbodies that fall, slide and settle
        /// (they start asleep, so the layout stays put until something hits them). Stacked decks stay static.
        static void AddPhysics(Transform t) {
            var floor = new GameObject("Floor").AddComponent<BoxCollider>();
            floor.transform.SetParent(t, false); floor.center = new Vector3(0, -0.78f, 0);   // the room's floor floor.size = new Vector3(12, 0.1f, 12);
            var deckNames = new HashSet<Transform>();
            foreach (Transform c in t) {
                if (c.GetComponent<CardBehaviour>() != null || c.GetComponent<MeshFilter>() == null) continue;
                bool card = c.name.StartsWith("quest_") || c.name.StartsWith("loyalty_") || c.name.StartsWith("char_");
                bool token = c.name.StartsWith("token_") && c.position.y < 0.01f && c.position.x > 0.3f;
                var bc = c.gameObject.AddComponent<BoxCollider>();
                bc.contactOffset = 0.0006f;
                if (!(card || token) || IsDeck(c, t)) continue;          // static: table, box, boards, decks, tray pieces
                var rb = c.gameObject.AddComponent<Rigidbody>();
                rb.mass = card ? 0.0025f : 0.006f; rb.linearDamping = card ? 0f : 0.2f; rb.angularDamping = card ? 0.25f : 0.6f;
                bc.sharedMaterial = card ? CardAir.CardMaterial : CardAir.TokenMaterial;
                if (card) c.gameObject.AddComponent<CardAir>();
                c.gameObject.AddComponent<CardShadow>();
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.Sleep();
            }
        }
        // a card with another card right above or below it at nearly the same spot belongs to a squared deck
        static bool IsDeck(Transform c, Transform t) {
            foreach (Transform o in t)
                if (o != c && o.name == c.name && (o.position - c.position).sqrMagnitude < 0.002f * 0.002f + 0.003f * 0.003f
                    && Mathf.Abs(o.position.y - c.position.y) < 0.0016f && Mathf.Abs(Vector3.Dot(o.forward, c.forward)) > 0.999f) return true;
            return false;
        }
    }
}
