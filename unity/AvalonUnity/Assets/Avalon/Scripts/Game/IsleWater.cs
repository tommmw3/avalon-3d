using UnityEngine;

namespace Avalon.Game
{
    /// Real planar reflection for the Harbor Isle sea: a mirrored camera renders the room, the players and the board
    /// into a texture the IsleWater shader samples. The reflection maths (mirror matrix, oblique near plane,
    /// inverted culling) is taken from Unity's Standard Assets Water.cs
    /// (github.com/Unity-Technologies/UniversalRenderingExamples, Standard Assets/Environment/Water).
    [RequireComponent(typeof(MeshRenderer))]
    public class IsleWater : MonoBehaviour
    {
        public float clipPlaneOffset = 0.0012f;
        Camera _rc; RenderTexture _rt; Renderer _r;
        static bool s_InsideWater;

        void Awake() { _r = GetComponent<Renderer>(); gameObject.layer = 4; }   /* layer 4 = Water: never seen by its own mirror */

        void OnWillRenderObject()
        {
            var cam = Camera.current;
            if (!cam || s_InsideWater || !enabled || _r == null || !_r.enabled || !_r.sharedMaterial || cam == _rc) return;
            s_InsideWater = true;
            try {
                int w = Mathf.Clamp(cam.pixelWidth / 2, 256, 1024), h = Mathf.Clamp(cam.pixelHeight / 2, 144, 1024);
                if (_rt == null || _rt.width != w || _rt.height != h) {
                    if (_rt) DestroyImmediate(_rt);
                    _rt = new RenderTexture(w, h, 24, cam.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default) { name = "IsleReflection", hideFlags = HideFlags.DontSave };
                }
                if (_rc == null) {
                    var go = new GameObject("IsleReflectionCam") { hideFlags = HideFlags.HideAndDontSave };
                    _rc = go.AddComponent<Camera>(); _rc.enabled = false;
                }
                _rc.CopyFrom(cam); _rc.enabled = false;
                _rc.targetTexture = _rt; _rc.cullingMask = cam.cullingMask & ~(1 << 4);
                _rc.useOcclusionCulling = false; _rc.allowMSAA = false;

                Vector3 pos = transform.position, n = transform.up;
                float d = -Vector3.Dot(n, pos) - clipPlaneOffset;
                var refl = Reflection(new Vector4(n.x, n.y, n.z, d));
                Vector3 oldpos = cam.transform.position;
                _rc.worldToCameraMatrix = cam.worldToCameraMatrix * refl;
                _rc.projectionMatrix = cam.CalculateObliqueMatrix(CameraSpacePlane(_rc, pos, n, 1f));
                _rc.cullingMatrix = cam.projectionMatrix * cam.worldToCameraMatrix;
                _rc.transform.position = refl.MultiplyPoint(oldpos);
                var e = cam.transform.eulerAngles; _rc.transform.eulerAngles = new Vector3(-e.x, e.y, e.z);
                bool inv = GL.invertCulling; GL.invertCulling = !inv;
                _rc.Render();
                GL.invertCulling = inv;
                _r.sharedMaterial.SetTexture("_ReflectionTex", _rt);
            } finally { s_InsideWater = false; }
        }

        void OnDisable()
        {
            if (_rt) { DestroyImmediate(_rt); _rt = null; }
            if (_rc) { DestroyImmediate(_rc.gameObject); _rc = null; }
        }

        Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 offsetPos = pos + normal * clipPlaneOffset;
            Matrix4x4 m = cam.worldToCameraMatrix;
            Vector3 cpos = m.MultiplyPoint(offsetPos);
            Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        }

        static Matrix4x4 Reflection(Vector4 p)
        {
            var r = Matrix4x4.zero;
            r.m00 = 1f - 2f * p[0] * p[0]; r.m01 = -2f * p[0] * p[1];      r.m02 = -2f * p[0] * p[2];      r.m03 = -2f * p[3] * p[0];
            r.m10 = -2f * p[1] * p[0];     r.m11 = 1f - 2f * p[1] * p[1];  r.m12 = -2f * p[1] * p[2];      r.m13 = -2f * p[3] * p[1];
            r.m20 = -2f * p[2] * p[0];     r.m21 = -2f * p[2] * p[1];      r.m22 = 1f - 2f * p[2] * p[2];  r.m23 = -2f * p[3] * p[2];
            r.m33 = 1f;
            return r;
        }
    }
}
