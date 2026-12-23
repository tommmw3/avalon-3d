using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// Builds the physical cards and vote tokens: the rounded 1.1 mm card mesh (ComponentMeshes.Card) with the
    /// painted face and back from Resources/Box, a laminated sheen, a light card-stock edge and a soft contact shadow.
    public static class CardFactory
    {
        static readonly Dictionary<string, Material> Mats = new();

        public static Material Mat(string tex, float gloss) {
            string key = tex + "|" + gloss;
            if (Mats.TryGetValue(key, out var m) && m) return m;
            bool lettered = tex != null && Lettered(tex);
            var face = lettered ? Resources.Load<Shader>("Shaders/CardFace") : null;
            m = new Material(face ? face : Shader.Find("Standard")) { name = tex ?? "edge" };
            if (tex != null) {
                var t = Resources.Load<Texture2D>("Box/" + tex);
                if (t == null) Debug.LogWarning("[Avalon] missing card art Box/" + tex);
                m.mainTexture = t;
                if (face) m.SetTexture("_TextTex", TextLayer(tex));
            } else m.color = new Color(0.86f, 0.83f, 0.76f);   // light card-stock edge that catches the light, like printed cards
            m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", 0f);
            Mats[key] = m;
            return m;
        }

        // ------------------------------------------------------------ per-language card lettering
        // The painted faces in Resources/Box carry no words; the name plate text for each language is a transparent
        // layer in StreamingAssets/Lang/<code>/<card>.png, drawn over the art by the Avalon/CardFace shader.
        static readonly Dictionary<string, Texture2D> Layers = new();
        static bool _hooked;
        public static bool Lettered(string tex) => tex.StartsWith("char_") || tex.StartsWith("quest_s") || tex.StartsWith("quest_f") || tex == "token_approve" || tex == "token_reject";

        public static Texture2D TextLayer(string tex) {
            if (!_hooked) { _hooked = true; Loc.Init(); Loc.Changed += Relang; }
            string key = Loc.Code + "/" + tex;
            if (Layers.TryGetValue(key, out var t) && t) return t;
            t = Load(Loc.Code, tex) ?? (Loc.Code != "en" ? Load("en", tex) : null);
            if (t == null) { t = new Texture2D(1, 1); t.SetPixel(0, 0, Color.clear); t.Apply(); }
            return Layers[key] = t;
        }
        static Texture2D Load(string code, string tex) {
            string p = System.IO.Path.Combine(Application.streamingAssetsPath, "Lang", code, tex + ".png");
            if (!System.IO.File.Exists(p)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = code + "_" + tex, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            t.LoadImage(System.IO.File.ReadAllBytes(p), true);
            return t;
        }
        static void Relang() {
            foreach (var m in Mats.Values) if (m && m.HasProperty("_TextTex") && m.mainTexture) m.SetTexture("_TextTex", TextLayer(m.name));
        }

        /// Shows a card face in the UI: the art plus a child RawImage carrying this language's lettering.
        public static void ShowInUi(UnityEngine.UI.RawImage img, string tex) {
            img.texture = Resources.Load<Texture2D>("Box/" + tex);
            var tr = img.transform.Find("Lettering");
            UnityEngine.UI.RawImage l;
            if (tr == null) {
                var go = new GameObject("Lettering", typeof(RectTransform), typeof(UnityEngine.UI.RawImage)); go.transform.SetParent(img.transform, false);
                var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                l = go.GetComponent<UnityEngine.UI.RawImage>(); l.raycastTarget = false;
            } else l = tr.GetComponent<UnityEngine.UI.RawImage>();
            l.texture = Lettered(tex) ? TextLayer(tex) : null; l.enabled = l.texture != null;
            l.uvRect = img.uvRect;
        }

        public static (string front, string back) ArtFor(CardBehaviour.Kind kind) => kind switch {
            CardBehaviour.Kind.VoteApprove    => ("token_approve", "token_vote"),
            CardBehaviour.Kind.VoteReject     => ("token_reject", "token_vote"),
            CardBehaviour.Kind.MissionSuccess => ("quest_success", "back_quest"),
            CardBehaviour.Kind.MissionFail    => ("quest_fail", "back_quest"),
            CardBehaviour.Kind.Token          => ("token_leader", "token_leader"),
            _                                 => ("char_loyal1", "back_character"),
        };

        public static GameObject Create(CardBehaviour.Kind kind, string displayName, Color faceColor, Transform parent, string frontArt = null) {
            var go = new GameObject($"Card_{displayName}");
            if (parent != null) go.transform.SetParent(parent);
            var (front, back) = ArtFor(kind);
            if (frontArt != null) front = frontArt;
            bool token = kind == CardBehaviour.Kind.VoteApprove || kind == CardBehaviour.Kind.VoteReject || kind == CardBehaviour.Kind.Token;

            var vis = new GameObject("Mesh");
            vis.transform.SetParent(go.transform, false);
            vis.AddComponent<MeshFilter>().sharedMesh = token ? ComponentMeshes.Token(0.034f, 0.003f) : ComponentMeshes.Card();
            var mr = vis.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { Mat(front, token ? 0.4f : 0.42f), Mat(back, token ? 0.4f : 0.42f), Mat(null, 0.32f) };

            go.AddComponent<CardShadow>();
            var cb = go.AddComponent<CardBehaviour>();
            cb.CardKind = kind;
            if (token) cb.SetSize(0.034f, 0.003f, 0.034f); else cb.SetSize(0.063f, 0.0011f, 0.088f);
            return go;
        }

        /// Character card for a role (art names from Resources/Box).
        public static string RoleArt(Avalon.Core.Role role, int n = 0) => role switch {
            Avalon.Core.Role.Merlin          => "char_merlin",
            Avalon.Core.Role.Percival        => "char_percival",
            Avalon.Core.Role.Assassin        => "char_assassin",
            Avalon.Core.Role.Morgana         => "char_morgana",
            Avalon.Core.Role.Mordred         => "char_mordred",
            Avalon.Core.Role.Oberon          => "char_oberon",
            Avalon.Core.Role.MinionOfMordred => "char_minion" + (1 + n % 3),
            _                                => "char_loyal" + (1 + n % 5),
        };

        public static Color ColorFor(CardBehaviour.Kind kind) => Color.white;
    }
}
