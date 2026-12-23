using UnityEngine;

namespace Avalon.Game
{
    /// Cartoon look for the Sketchfab characters: bright, self-lit colours so they glow in the dim room
    /// (like the blue bear, whose model ships emissive). Each material is copied onto Standard with its
    /// own base texture fed back in as emission.
    public static class Toon
    {
        public static void Glow(GameObject go, float glow = 0.85f, Color? tint = null) {
            var std = Shader.Find("Standard");
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) {
                    var src = mats[i]; if (src == null) continue;
                    Texture tex = null; Color col = Color.white;
                    foreach (var n in new[] { "baseColorTexture", "_BaseMap", "_MainTex" }) if (src.HasProperty(n) && src.GetTexture(n)) { tex = src.GetTexture(n); break; }
                    foreach (var n in new[] { "baseColorFactor", "_BaseColor", "_Color" }) if (src.HasProperty(n)) { col = src.GetColor(n); break; }
                    if (tint.HasValue) col *= tint.Value;
                    var m = new Material(std) { name = src.name + "_toon", mainTexture = tex, color = col };
                    m.SetFloat("_Glossiness", 0.35f); col = Color.Lerp(col, new Color(col.maxColorComponent, col.maxColorComponent, col.maxColorComponent), -0.25f); col.a = 1f;   // a touch more saturated m.SetFloat("_Metallic", 0f);
                    m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    if (tex) m.SetTexture("_EmissionMap", tex);
                    m.SetColor("_EmissionColor", col * glow);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }
    }
}
