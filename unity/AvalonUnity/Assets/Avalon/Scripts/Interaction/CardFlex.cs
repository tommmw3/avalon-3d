using UnityEngine;

namespace Avalon.Game
{
    /// A small flex in a held card. The bend math is Deform's BendDeformer (BendJob), copied from github.com/keenanwoodall/Deform
    /// (MIT License, Copyright (c) 2019 Keenan Woodall). Burst and the job system are dropped: a card has about 1k vertices,
    /// so a plain loop is enough. The bend runs from the pinch line to the far edge, so the part between the fingers stays flat.
    [RequireComponent(typeof(MeshFilter))]
    public class CardFlex : MonoBehaviour
    {
        public float MaxAngle = 9f;        // degrees of bend over the free part of the card while held
        public float Speed = 6f;           // how fast the flex comes and goes (1/s)

        Mesh _mesh, _shared;
        Vector3[] _base, _work, _baseN;
        float _angle, _target, _pinchZ, _away = 1f;
        int _heldFrame = -1;

        void Awake() {
            var mf = GetComponent<MeshFilter>();
            _shared = mf.sharedMesh;
            _mesh = Instantiate(_shared); _mesh.name = _shared.name + "_flex"; _mesh.MarkDynamic();
            mf.sharedMesh = _mesh;
            _base = _shared.vertices; _baseN = _shared.normals; _work = new Vector3[_base.Length];
        }

        /// Call every frame while a hand holds the card. pinchZ: local z of the pinch; away: +1/-1, which way the card bows.
        public void Hold(float pinchZ, float away) { _pinchZ = pinchZ; _away = away; _target = MaxAngle; _heldFrame = Time.frameCount; }

        void LateUpdate() {
            if (_heldFrame < Time.frameCount - 1) _target = 0f;
            _angle = Mathf.Lerp(_angle, _target, 1f - Mathf.Exp(-Speed * Time.deltaTime));
            if (_angle < 0.01f && _target == 0f) {
                if (_angle != 0f) { _angle = 0f; Apply(0f); }
                return;
            }
            Apply(_angle);
        }

        void Apply(float angle) {
            if (angle == 0f) { _mesh.vertices = _base; _mesh.normals = _baseN; _mesh.RecalculateBounds(); return; }
            // Axis space as Deform uses it: y runs along the bend (card length, from the pinch toward the far edge),
            // x is the direction the card bows (card thickness).
            float dir = _pinchZ >= 0f ? -1f : 1f;
            float half = _shared.bounds.extents.z;
            float bottom = dir * _pinchZ, top = half;
            if (top - bottom < 0.005f) bottom = top - 0.005f;

            // --- Deform BendJob.Execute (limitBottom = true, limitTop = true) ---
            float angleRadians = angle * Mathf.Deg2Rad;
            float scale = 1f / (angleRadians * (1f / (top - bottom)));
            for (int i = 0; i < _base.Length; i++) {
                var v = _base[i];
                float px = v.y * _away, py = v.z * dir;
                float ux = px, uy = py;
                float limitedY = Mathf.Max(bottom, Mathf.Min(top, py));
                float rotation = (limitedY - bottom) / (top - bottom) * angleRadians;
                float c = Mathf.Cos(Mathf.PI - rotation), s = Mathf.Sin(Mathf.PI - rotation);
                px = scale * c + scale - ux * c;
                py = scale * s - ux * s;
                if (uy > top) { py += -c * (uy - top); px += s * (uy - top); }
                else if (uy < bottom) { py += -c * (uy - bottom); px += s * (uy - bottom); }
                py += bottom;
                // --- end of Deform code ---
                _work[i] = new Vector3(v.x, px * _away, py * dir);
            }
            _mesh.vertices = _work;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }
}
