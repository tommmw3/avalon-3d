using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Avalon.Game;

namespace Avalon.Editor {
    /// Builds the open game box with every component on a wooden table and renders screenshots.
    /// Batch: Unity -batchmode -force-d3d11 -projectPath ... -executeMethod Avalon.Editor.BoxTool.Shots -shotDir <dir> -quit
    public static class BoxTool {
        const string Dir = "Assets/Avalon/Resources/Box/";
        static readonly Dictionary<string, Material> mats = new();
        static System.Random rng = new(7);
        static float R(float a) => (float)(rng.NextDouble() * 2 - 1) * a;

        // ---- component counts (match the real box contents)
        static readonly string[] Characters = {
            "merlin", "percival", "loyal1", "loyal2", "loyal3", "loyal4", "loyal5", "lancelot_good",
            "assassin", "morgana", "mordred", "oberon", "minion1", "minion2", "minion3", "lancelot_evil" };

        static void PrepTextures() {
            foreach (var path in Directory.GetFiles(Dir, "*.*")) {
                if (!(path.EndsWith(".png") || path.EndsWith(".jpg"))) continue;
                var p = path.Replace('\\', '/');
                if (AssetImporter.GetAtPath(p) is not TextureImporter ti) continue;
                bool nrm = p.Contains("_nor");
                bool dirty = false;
                if (nrm && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (ti.anisoLevel != 8) { ti.anisoLevel = 8; dirty = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        static Material Mat(string tex, float gloss = 0.3f, Color? tint = null, Vector2? tile = null, string normal = null) {
            string key = $"{tex}|{gloss}|{tint}|{tile}|{normal}";
            if (mats.TryGetValue(key, out var m)) return m;
            m = new Material(Shader.Find("Standard")) { name = tex ?? "plain" };
            if (tex != null) {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + tex);
                if (!t) Debug.LogWarning("BoxTool: missing texture " + tex);
                m.mainTexture = t;
            }
            m.color = tint ?? Color.white;
            m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", 0f);
            if (tile.HasValue) m.mainTextureScale = tile.Value;
            if (normal != null) {
                m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + normal));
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
        static GameObject Card(Transform p, string front, string back, Vector3 pos, float yaw, bool faceUp = true) {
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

        static GameObject Token(Transform p, string top, string bottom, Vector3 pos, float yaw, float dia = 0.028f) {
            var mesh = ComponentMeshes.Token(dia, 0.0028f);
            return Piece(top, mesh, p, pos + Vector3.up * 0.0014f, new Vector3(0, yaw, 0), Mat(top + ".png", 0.38f), Mat(bottom + ".png", 0.38f), Board);
        }

        public static GameObject Build() {
            PrepTextures();
            var root = new GameObject("AvalonBox");
            var t = root.transform;

            // ---- table
            var wood = Mat("wood_diff.jpg", 0.32f, new Color(0.62f, 0.60f, 0.58f), new Vector2(1.6f, 1.1f), "wood_nor_gl.jpg");
            Piece("Table", ComponentMeshes.Slab(2.6f, 1.7f, 0.05f, 0.03f, 0.006f, 8), t, new Vector3(0, -0.025f, 0.05f), Vector3.zero, wood, wood, wood);

            // ---- box tray (dark blue, plain) with an insert, and the lid turned face up beside it
            var navy = Plain(new Color(0.07f, 0.09f, 0.17f), 0.3f);
            var navyIn = Plain(new Color(0.10f, 0.12f, 0.22f), 0.15f);
            const float bw = 0.27f, bd = 0.19f, bh = 0.062f;
            var tray = Piece("BoxTray", ComponentMeshes.OpenBox(bw, bd, bh, 0.0025f), t, new Vector3(-0.42f, 0, 0.33f), new Vector3(0, 6, 0), navy, navy, navyIn);
            var tt = tray.transform;
            // insert: a long well for cards (left), token wells (right)
            var ins = Plain(new Color(0.16f, 0.13f, 0.10f), 0.2f);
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
            // game in progress: quest 1 good, quest 2 evil, round marker on quest 3, vote marker on 2
            float bwid = 0.32f, bdep = 0.128f;
            Vector3 Q(int i) => new((i - 2) * bwid * 440f / 2560f, 0.0014f, bdep * (0.5f - 470f / 1024f));
            Token(play, "token_score_good", "token_score_evil", Q(0), 12, 0.036f);
            Token(play, "token_score_evil", "token_score_good", Q(1), -20, 0.036f);
            Token(play, "token_round", "token_round", Q(2), 0, 0.026f);
            Token(play, "token_vote", "token_vote", new Vector3(bwid * (-560 + 260) / 2560f, 0.0014f, bdep * (0.5f - 860f / 1024f)), 8, 0.020f);
            // remaining score markers beside the board
            for (int i = 0; i < 3; i++) Token(t, i % 2 == 0 ? "token_score_good" : "token_score_evil", i % 2 == 0 ? "token_score_evil" : "token_score_good", new Vector3(0.235f + i * 0.004f, i * 0.0028f, 0.12f + i * 0.003f), R(40), 0.036f);

            // ---- character cards: two rows face up
            for (int i = 0; i < Characters.Length; i++) {
                int row = i / 8, col = i % 8;
                var pos = new Vector3(-0.255f + col * 0.073f + R(0.003f), 0, -0.07f - row * 0.103f + R(0.003f));
                Card(t, "char_" + Characters[i], "back_character", pos, R(3.5f));
            }
            // a face-down character deck corner
            Deck(t, "char_loyal1", "back_character", new Vector3(-0.40f, 0, -0.12f), 8, 14);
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
            Piece("Rules", ComponentMeshes.Rules(), t, new Vector3(-0.53f, 0.00016f, -0.13f), new Vector3(0, 14, 0), Mat("rules.png", 0.15f), Plain(new Color(0.93f, 0.91f, 0.86f), 0.2f), Plain(new Color(0.93f, 0.91f, 0.86f), 0.2f));

            // ---- light: warm hanging lamp over the table (main, soft shadows), dim window key, cool fill, candle
            var lamp = new GameObject("Lamp").AddComponent<Light>(); lamp.type = LightType.Spot;
            lamp.transform.position = new Vector3(-0.05f, 1.25f, -0.25f); lamp.transform.LookAt(new Vector3(-0.05f, 0, 0.08f));
            lamp.spotAngle = 95f; lamp.innerSpotAngle = 40f; lamp.range = 4f; lamp.intensity = 2.6f; lamp.color = new Color(1f, 0.86f, 0.66f);
            lamp.shadows = LightShadows.Soft; lamp.shadowStrength = 0.92f; lamp.shadowBias = 0.0004f; lamp.shadowNormalBias = 0.02f; lamp.shadowNearPlane = 0.2f;
            lamp.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
            lamp.transform.SetParent(t);
            var key = new GameObject("Key").AddComponent<Light>(); key.type = LightType.Directional;
            key.transform.eulerAngles = new Vector3(38, 28, 0); key.intensity = 0.55f; key.color = new Color(1f, 0.93f, 0.82f);
            key.shadows = LightShadows.Soft; key.shadowStrength = 0.75f; key.shadowBias = 0.0003f; key.shadowNormalBias = 0.03f;
            key.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
            key.transform.SetParent(t);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional;
            fill.transform.eulerAngles = new Vector3(30, -150, 0); fill.intensity = 0.22f; fill.color = new Color(0.62f, 0.72f, 1f); fill.shadows = LightShadows.None;
            fill.transform.SetParent(t);
            var warm = new GameObject("Candle").AddComponent<Light>(); warm.type = LightType.Point;
            warm.transform.position = new Vector3(0.62f, 0.25f, 0.32f); warm.range = 1.4f; warm.intensity = 0.9f; warm.color = new Color(1f, 0.62f, 0.3f);
            warm.transform.SetParent(t);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.26f, 0.30f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.17f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.05f, 0.04f);
            RenderSettings.reflectionIntensity = 0.5f;
            QualitySettings.shadowDistance = 2.2f; QualitySettings.shadowCascades = 4;
            QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.antiAliasing = 8; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            return root;
        }

        public static void Shots() {
            string dir = Arg("-shotDir") ?? "Shots/box";
            Directory.CreateDirectory(dir);
            try {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Build();
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.04f, 0.035f);
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 10f; cam.allowMSAA = true;
                void Shot(string name, Vector3 pos, Vector3 look, float fov) {
                    cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = fov;
                    Render(cam, Path.Combine(dir, name + ".png"));
                }
                Shot("box_overview", new Vector3(0, 0.95f, -0.78f), new Vector3(0, 0, 0.06f), 44);
                Shot("box_top", new Vector3(0, 1.45f, 0.02f), new Vector3(0, 0, 0.05f), 48);
                Shot("box_cards", new Vector3(0, 0.34f, -0.42f), new Vector3(0, 0, -0.11f), 40);
                Shot("box_board", new Vector3(0.05f, 0.30f, -0.16f), new Vector3(0.03f, 0, 0.11f), 42);
                Shot("box_box", new Vector3(-0.30f, 0.38f, 0.0f), new Vector3(-0.27f, 0.03f, 0.33f), 45);
                Shot("box_tokens", new Vector3(0.42f, 0.24f, -0.12f), new Vector3(0.40f, 0, 0.07f), 40);
                HandShots(cam, dir);
                Debug.Log("BoxTool shots ok -> " + dir);
                EditorApplication.Exit(0);
            } catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void HandsOnly() {
            string dir = Arg("-shotDir") ?? "Shots/box";
            Directory.CreateDirectory(dir);
            try {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Build();
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.04f, 0.035f);
                cam.farClipPlane = 10f; cam.allowMSAA = true;
                HandShots(cam, dir);
                EditorApplication.Exit(0);
            } catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// First-person hands at a seat-like camera, driven by the real FirstPersonHands code.
        static void HandShots(Camera cam, string dir) {
            Avalon.Game.FirstPersonHands.DebugTips = System.Environment.CommandLine.Contains("-debugTips");
            cam.fieldOfView = 55f; cam.nearClipPlane = 0.02f;
            cam.transform.position = new Vector3(0.0f, 0.37f, -0.80f);
            cam.transform.rotation = Quaternion.Euler(25f, 0f, 0f);
            var root = new GameObject("HandShots").transform;
            var role = Avalon.Game.CardFactory.Create(Avalon.Game.CardBehaviour.Kind.Role, "role", Color.white, root, "char_merlin");
            role.transform.SetPositionAndRotation(new Vector3(0.07f, 0.0006f, -0.45f), Quaternion.AngleAxis(180f, Vector3.forward));
            var app = Avalon.Game.CardFactory.Create(Avalon.Game.CardBehaviour.Kind.VoteApprove, "a", Color.white, root);
            app.transform.position = new Vector3(-0.09f, 0.0015f, -0.42f);
            var rej = Avalon.Game.CardFactory.Create(Avalon.Game.CardBehaviour.Kind.VoteReject, "r", Color.white, root);
            rej.transform.position = new Vector3(-0.045f, 0.0015f, -0.40f);
            var hands = new GameObject("Hands").AddComponent<Avalon.Game.FirstPersonHands>();
            hands.Cam = cam; hands.TableY = 0f; hands.Init();
            var card = role.GetComponent<Avalon.Game.CardBehaviour>();
            void Snap(string name) { Render(cam, Path.Combine(dir, name + ".png")); }
            hands.Settle(60); Debug.Log("HANDS " + hands.Describe()); Snap("hands_rest");
            hands.SetHover(role.transform.position, card); hands.Settle(60); Snap("hands_hover");
            hands.Grab(card); for (int i = 0; i < 20; i++) hands.Tick(1f / 60f); Snap("hands_reach");
            hands.Settle(90); Debug.Log("HANDS hold " + hands.Describe()); Snap("hands_hold");
            hands.SetTurn(120f); hands.Settle(2); Snap("hands_turn");
            hands.SetTurn(180f); hands.Settle(2); Snap("hands_back");
            hands.SetTurn(0f); hands.SetPeek(1f); hands.Settle(2); Snap("hands_peek");
            Object.DestroyImmediate(hands.gameObject); Object.DestroyImmediate(root.gameObject);
        }

        static void Render(Camera cam, string path) {
            int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }

        static string Arg(string name) {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
