using UnityEngine;

namespace Avalon.Game
{
    /// Camera views (C cycles them, also in settings): through your own eyes, from just behind your chair (you see your animal
    /// leaning over the table), or from high over your seat looking down at the whole table.
    /// Game logic always runs from your eyes: this puts the camera back there first thing each frame and moves it to the
    /// chosen view after everything else has moved, so hands, picking and the other players keep working from your seat.
    [DefaultExecutionOrder(-30000)]
    public class CamView : MonoBehaviour
    {
        public static int View;
        public static Vector3 EyePos; public static Quaternion EyeRot = Quaternion.identity;
        internal static bool HasEye;
        internal static Vector3 CurPos; internal static Quaternion CurRot; internal static bool HasCur;
        public static readonly string[] Names = { "Your eyes", "Behind you", "Over the table" };

        void Awake() { View = Mathf.Clamp(PlayerPrefs.GetInt("avalon.view", 0), 0, 2); if (!TryGetComponent<CamViewLate>(out _)) gameObject.AddComponent<CamViewLate>(); }

        public static void Cycle(int d = 1) { View = (View + d + 3) % 3; PlayerPrefs.SetInt("avalon.view", View); }

        void Update() {
            if (HasEye) transform.SetPositionAndRotation(EyePos, EyeRot);
            var es = UnityEngine.EventSystems.EventSystem.current;
            bool typing = es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null;
            if (!typing && Input.GetKeyDown(KeyCode.C)) Cycle();
        }

        /// where the camera goes for a view, given your eyes
        public static void Target(int view, Vector3 eye, Quaternion eyeRot, out Vector3 p, out Quaternion r) {
            var f = eyeRot * Vector3.forward; f.y = 0; f = f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized;
            if (view == 1) {
                p = eye - f * 0.95f + Vector3.up * 0.40f;
                r = Quaternion.LookRotation((eye + f * 0.85f - Vector3.up * 0.42f) - p);
            } else if (view == 2) {
                p = eye - f * 0.25f + Vector3.up * 1.15f;
                r = Quaternion.LookRotation(new Vector3(0f, -0.05f, 0.12f) - p);
            } else { p = eye; r = eyeRot; }
        }
    }

    [DefaultExecutionOrder(30000)]
    public class CamViewLate : MonoBehaviour
    {
        void LateUpdate() {
            CamView.EyePos = transform.position; CamView.EyeRot = transform.rotation; CamView.HasEye = true;
            CamView.Target(CamView.View, CamView.EyePos, CamView.EyeRot, out var p, out var r);
            if (!CamView.HasCur) { CamView.CurPos = p; CamView.CurRot = r; CamView.HasCur = true; }
            float k = 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime);
            CamView.CurPos = Vector3.Lerp(CamView.CurPos, p, k); CamView.CurRot = Quaternion.Slerp(CamView.CurRot, r, k);
            if (CamView.View == 0 && (CamView.CurPos - p).sqrMagnitude < 1e-5f) { CamView.CurPos = p; CamView.CurRot = r; }
            if (Application.isBatchMode) { CamView.CurPos = p; CamView.CurRot = r; }
            transform.SetPositionAndRotation(CamView.CurPos, CamView.CurRot);
        }
    }
}
