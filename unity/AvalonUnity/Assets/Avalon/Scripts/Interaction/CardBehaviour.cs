using System;
using UnityEngine;

namespace Avalon.Game
{
    /// Physical card: a thin cuboid with rigidbody + collider. Supports pick-up, flip, and place.
    /// A face material shows one side, a back material shows the other.
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(Rigidbody))]
    public class CardBehaviour : MonoBehaviour
    {
        public enum Kind { Role, VoteApprove, VoteReject, MissionSuccess, MissionFail, Token }
        public Kind CardKind;
        public int OwnerSeat = -1;
        public bool FaceUp = false;
        public bool IsHeld = false;

        [Header("Dimensions")]
        public float Width = 0.063f;
        public float Height = 0.088f;
        public float Thickness = 0.0011f;

        Rigidbody _rb = null!;
        BoxCollider _col = null!;
        Vector3? _placeTarget;
        Quaternion? _placeRot;
        float _placeSpeed = 4f;

        void Awake() {
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<BoxCollider>();
            _col.size = new Vector3(Width, Math.Max(Thickness, 0.0025f), Height);
            _rb.isKinematic = false;                                               // real physics: cards fall, slide and settle
            _rb.mass = 0.0025f;                                                    // a real card is ~2.5 g
            _rb.angularDamping = 0.25f;
            _rb.linearDamping = 0f;                                                // air is modelled by CardAir (plate drag)
            _col.sharedMaterial = CardAir.CardMaterial; _col.contactOffset = 0.002f;
            if (!TryGetComponent<CardAir>(out _)) gameObject.AddComponent<CardAir>();
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _rb.sleepThreshold = 0.0008f;                                          // light card: sleep later, so it finishes settling
            _rb.maxAngularVelocity = 40f;
            _rb.Sleep();
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        void FixedUpdate() {
            if (_placeTarget is Vector3 p) {
                _rb.isKinematic = true;
                transform.position = Vector3.Lerp(transform.position, p, _placeSpeed * Time.fixedDeltaTime);
                if (_placeRot is Quaternion r) transform.rotation = Quaternion.Slerp(transform.rotation, r, _placeSpeed * Time.fixedDeltaTime);
                if (Vector3.Distance(transform.position, p) < 0.002f) { _placeTarget = null; if (!IsHeld) _rb.isKinematic = false; }
            }
            if (!IsHeld && transform.position.y < -2f) {                          // fell through the world: back onto the table
                _rb.linearVelocity = Vector3.zero; transform.position = new Vector3(0, 1.2f, 0);
            }
        }

        /// The hands own the card while they hold it (kinematic); letting go hands it back to physics.
        public void SetHeld(bool held) {
            IsHeld = held;
            _rb.isKinematic = held;
            if (!held) { _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; _rb.WakeUp(); }
        }

        /// Let go in mid-air: the card keeps the hand's motion and falls.
        public void Toss(Vector3 velocity, Vector3 spin) {
            IsHeld = false; _placeTarget = null;
            _rb.isKinematic = false; _rb.WakeUp();
            _rb.linearVelocity = velocity; _rb.angularVelocity = spin;
        }

        public void SetSize(float w, float t, float h) { Width = w; Thickness = t; Height = h; if (_col) _col.size = new Vector3(w, Math.Max(t, 0.004f), h); }

        public void PickUp(Transform parent) {
            IsHeld = true;
            _rb.isKinematic = true;
            _col.enabled = false;
            transform.SetParent(parent, worldPositionStays: false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        public void Drop() {
            IsHeld = false;
            transform.SetParent(null);
            _col.enabled = true;
        }

        public void PlaceAt(Vector3 worldPos, Quaternion rot, float speed = 4f) {
            _placeTarget = worldPos;
            _placeRot = rot;
            _placeSpeed = speed;
            _col.enabled = true;
        }

        public void Flip() {
            FaceUp = !FaceUp;
            transform.rotation = transform.rotation * Quaternion.AngleAxis(180f, Vector3.forward);
        }
    }
}
