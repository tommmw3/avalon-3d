using UnityEngine;

namespace Avalon.Game
{
    /// Air on a thin plate (a playing card): drag along the card's normal is strong, along its face weak, and it acts
    /// a little ahead of the centre, so a dropped card floats, glides and wobbles flat instead of falling like a brick.
    /// Also gives cards and tokens real friction and a dead bounce, so they slide a bit on the table and stop.
    [RequireComponent(typeof(Rigidbody))]
    public class CardAir : MonoBehaviour
    {
        public float Area = 0.0056f;          // 63 x 88 mm
        public float Chord = 0.088f;
        const float Rho = 1.2f, CdFlat = 1.17f, CdEdge = 0.02f;
        Rigidbody _rb;
        float _seed;

        static PhysicsMaterial _cardMat, _tokenMat;
        public static PhysicsMaterial CardMaterial => _cardMat ??= new PhysicsMaterial("card") {
            dynamicFriction = 0.28f, staticFriction = 0.42f, bounciness = 0.04f,
            frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Minimum };
        public static PhysicsMaterial TokenMaterial => _tokenMat ??= new PhysicsMaterial("token") {
            dynamicFriction = 0.45f, staticFriction = 0.6f, bounciness = 0.18f,
            frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Average };

        void Awake() { _rb = GetComponent<Rigidbody>(); _seed = Random.value * 100f; }

        void FixedUpdate() {
            if (_rb.isKinematic || _rb.IsSleeping()) return;
            var v = _rb.linearVelocity;
            float speed = v.magnitude;
            if (speed < 0.05f) return;
            var n = transform.up;
            float vn = Vector3.Dot(v, n);
            var vt = v - n * vn;
            // Normal drag (quadratic) plus a small edge-on drag.
            var drag = -n * (0.5f * Rho * CdFlat * Area * vn * Mathf.Abs(vn)) - vt * (0.5f * Rho * CdEdge * Area * vt.magnitude);
            // Centre of pressure sits a quarter chord toward the leading edge → pitching torque that makes it flutter.
            var lead = vt.sqrMagnitude > 1e-6f ? vt.normalized : Vector3.zero;
            float wobble = 0.6f + 0.4f * Mathf.PerlinNoise(_seed, Time.time * 3f);
            _rb.AddForceAtPosition(drag, _rb.worldCenterOfMass + lead * (Chord * 0.25f * wobble), ForceMode.Force);
        }
    }
}
