using UnityEngine;

namespace Avalon.Game
{
    /// Seats the main camera at your seat and gives you basic look-around (mouse X/Y).
    /// Session-1 placeholder for a full first-person-hands rig; raycast pickup of cards later.
    public class FirstPersonSeat : MonoBehaviour
    {
        public static FirstPersonSeat I;
        /// A new base field of view from the settings sheet; a zoom the player made with the wheel is kept.
        public void SetBaseFov(float f) { if (Mathf.Abs(_fov - Fov) < 0.01f) _fov = f; Fov = f; }
        public float LookSpeed = 2.5f;
        float _fov = 55f, _lean, _homeYaw; Vector3 _eye; bool _seated; FirstPersonHands _hands;
        public float StartPitch = 34f, Fov = 55f;
        public float PitchMin = -35f, PitchMax = 70f;   // Unity pitch: positive looks down
        public SceneBuilder? Scene;

        float _yaw, _pitch;
        Camera? _cam;

        void Start() {
            if (Scene == null) Scene = FindObjectOfType<SceneBuilder>();
            _cam = Camera.main;
            if (_cam == null) {
                var go = new GameObject("MainCamera");
                _cam = go.AddComponent<Camera>();
                go.tag = "MainCamera";
                _cam.fieldOfView = 55f;
                _cam.nearClipPlane = 0.05f;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0.02f, 0.025f, 0.035f);
                go.AddComponent<AudioListener>();
            }
            SitAt(GameController.I != null ? GameController.I.HumanSeats[0] : 0);
            if (Scene == null) { _yaw = _homeYaw = _cam.transform.eulerAngles.y; _eye = _cam.transform.position; _seated = true; }   // wooden table: pin the camera where it was put, so nothing can push it off centre
            // Look down at the table in front of you
            I = this; Fov = GfxPrefs.Fov;
            _pitch = StartPitch; _fov = Fov;
            ApplyLook();
        }

        public void SitAt(int seatIdx) {
            if (Scene == null || seatIdx < 0 || seatIdx >= Scene.Seats.Count || _cam == null) return;
            var seat = Scene.Seats[seatIdx];
            var eyePos = seat.position + Vector3.up * 1.15f;
            eyePos.x = 0f;   // your chair is in the middle of the near side: look straight down the table
            _cam.transform.position = _eye = eyePos; _seated = true;
            _yaw = _homeYaw = 0f;
            ApplyLook();
        }

        void Update() {
            // Free cursor always. Look around: hold right mouse and drag, push the cursor to a screen edge, or use the arrow keys / A and D.
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            float dt = Time.unscaledDeltaTime, turn = 0, tilt = 0;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) turn -= 1;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) turn += 1;
            if (Input.GetKey(KeyCode.UpArrow)) tilt -= 1;
            if (Input.GetKey(KeyCode.DownArrow)) tilt += 1;
            if (!Application.isBatchMode && Application.isFocused && GfxPrefs.EdgeTurn != 0) {
                var m = Input.mousePosition; float w = Screen.width, e = w * 0.06f;
                if (m.x >= 0 && m.x <= w && m.y >= 0 && m.y <= Screen.height) {
                    if (m.x < e) turn -= 1 - m.x / e;
                    else if (m.x > w - e) turn += 1 - (w - m.x) / e;
                }
            }
            _yaw += turn * 75f * dt; _pitch += tilt * 50f * dt;
            if (Input.GetMouseButton(1)) {   // hold RMB to look
                float ls = LookSpeed * GfxPrefs.Sens;
                _yaw += Input.GetAxis("Mouse X") * ls;
                _pitch -= Input.GetAxis("Mouse Y") * ls * (GfxPrefs.InvertY != 0 ? -1f : 1f);
            }
            // see better: mouse wheel zooms, W / S leans in over the table and back, R resets the view
            if (_cam != null && _seated) {
                if (_hands == null) _hands = FindObjectOfType<FirstPersonHands>();
                if (_hands == null || _hands.IsIdle) _fov = Mathf.Clamp(_fov - Input.mouseScrollDelta.y * 4f, 28f, Mathf.Max(70f, Fov));   // while a card is held the wheel turns it
                if (Input.GetKey(KeyCode.W)) _lean += dt * 0.9f;
                if (Input.GetKey(KeyCode.S)) _lean -= dt * 0.9f;
                if (Input.GetKeyDown(KeyCode.R)) { _fov = Fov; _lean = 0f; _pitch = StartPitch; _yaw = _homeYaw; }
                _lean = Mathf.Clamp01(_lean);
                float k = 1f - Mathf.Exp(-10f * dt);
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, _fov, k);
                var flat = Quaternion.Euler(0, _homeYaw, 0) * Vector3.forward;
                _cam.transform.position = Vector3.Lerp(_cam.transform.position, _eye + flat * (_lean * 0.45f) - Vector3.up * (_lean * 0.12f), k);
            }
            else if (_seated && Application.isBatchMode && _cam != null) _cam.transform.position = _eye;   // tests: always from your chair
            _pitch = Mathf.Clamp(_pitch, PitchMin, PitchMax);
            ApplyLook();
        }

        void ApplyLook() {
            if (_cam != null) _cam.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0);
        }
    }
}
