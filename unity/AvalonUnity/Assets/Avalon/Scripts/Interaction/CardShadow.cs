using UnityEngine;

namespace Avalon.Game
{
    /// Soft contact shadow under a card or token, the way product shots of cards (UNO on Sketchfab) ground them:
    /// a blurred rounded-rect blob on whatever is below, tight and dark when the card rests, wider and fainter as it lifts.
    /// Built-in RP has no ambient occlusion, so without this a card on the felt looks pasted on.
    public class CardShadow : MonoBehaviour
    {
        static Texture2D _tex;
        static Material _mat;
        static Mesh _quad;
        Transform _blob;
        MaterialPropertyBlock _mpb;
        Vector2 _size;
        Collider _self;

        const float Reach = 0.25f;     // height at which the shadow has fully faded
        const float Dark = 0.55f;      // alpha when resting

        void Start() {
            var mf = GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { enabled = false; return; }
            var b = mf.sharedMesh.bounds;
            var s = mf.transform.lossyScale;
            _size = new Vector2(b.size.x * s.x, b.size.z * s.z);
            _self = GetComponent<Collider>();

            var go = new GameObject("ContactShadow");
            go.AddComponent<MeshFilter>().sharedMesh = Quad();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _blob = go.transform;
            _mpb = new MaterialPropertyBlock();
        }

        void OnDestroy() { if (_blob) Destroy(_blob.gameObject); }
        void OnDisable() { if (_blob) _blob.gameObject.SetActive(false); }
        void OnEnable() { if (_blob) _blob.gameObject.SetActive(true); }

        void LateUpdate() {
            if (_blob == null) return;
            Vector3 p = transform.position;
            // the nearest surface under the card that isn't the card itself
            float best = float.MaxValue; RaycastHit hit = default;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.002f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != _self && !h.collider.transform.IsChildOf(transform) && h.distance < best) { best = h.distance; hit = h; }
            if (best == float.MaxValue) { _blob.gameObject.SetActive(false); return; }
            _blob.gameObject.SetActive(true);

            float height = Mathf.Max(0f, p.y - hit.point.y);
            float u = Mathf.Clamp01(height / Reach);
            float alpha = Dark * (1f - u) * (1f - u);
            float grow = 1.12f + u * 0.9f;                          // the penumbra spreads as the card rises
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, hit.normal);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(transform.up, hit.normal);
            // a card on its edge throws a thinner shadow along its width
            float flat = Mathf.Abs(Vector3.Dot(transform.up, hit.normal));
            _blob.SetPositionAndRotation(hit.point + hit.normal * 0.00025f, Quaternion.LookRotation(fwd, hit.normal));
            _blob.localScale = new Vector3(_size.x * grow * Mathf.Lerp(0.35f, 1f, flat), 1f, _size.y * grow);
            _mpb.SetColor("_Color", new Color(0, 0, 0, alpha));
            _blob.GetComponent<MeshRenderer>().SetPropertyBlock(_mpb);
        }

        static Mesh Quad() {
            if (_quad) return _quad;
            _quad = new Mesh { name = "ShadowQuad" };
            _quad.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            _quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            _quad.RecalculateNormals(); _quad.RecalculateBounds();
            return _quad;
        }

        static Material Mat() {
            if (_mat) return _mat;
            _mat = new Material(Shader.Find("Sprites/Default")) { name = "ContactShadow", mainTexture = Tex(), renderQueue = 2990 };
            return _mat;
        }

        /// blurred rounded rectangle: solid core out to ~80% of the half-size, smooth fall-off to the edge
        static Texture2D Tex() {
            if (_tex) return _tex;
            const int N = 64;
            _tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ContactShadow" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++) {
                float dx = Mathf.Abs((x + 0.5f) / N * 2 - 1), dy = Mathf.Abs((y + 0.5f) / N * 2 - 1);
                float qx = Mathf.Max(dx - 0.55f, 0), qy = Mathf.Max(dy - 0.55f, 0);
                float d = Mathf.Sqrt(qx * qx + qy * qy) / 0.45f;        // 0 inside the core, 1 at the border
                float a = 1f - Mathf.SmoothStep(0f, 1f, d);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(255 * a * a));
            }
            _tex.SetPixels32(px); _tex.Apply();
            return _tex;
        }
    }
}
