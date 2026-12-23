using UnityEngine;

namespace Avalon.Game
{
    /// Finger poses taken from Valve's SteamVR Unity plugin (BSD-3-Clause, github.com/ValveSoftware/steamvr_unity_plugin):
    /// fallback_relaxed, GrenadePose_pinch, CubePose small and fallback_fist. Each value is how far that joint bends, in degrees,
    /// away from Valve's ReferencePose_OpenHand (measured by work/hands_scripts/valve_angles.py).
    /// Order: thumb 1-3, index 1-3, middle 1-3, ring 1-3, pinky 1-3. Valve's thumb base also carries the thumb's twist toward
    /// the palm, which this rig does not need, so the thumb's first two joints are scaled down.
    public static class HandPoses
    {
        static float[] T(float[] a) { a[0] *= 0.35f; a[1] *= 0.75f; return a; }

        public static readonly float[] Relaxed = T(new[] { 42.8f, 26.5f, 44.0f, 15.2f, 16.3f, 19.6f, 20.6f, 18.4f, 29.7f, 29.8f, 22.6f, 37.1f, 39.2f, 17.0f, 39.5f });
        public static readonly float[] Pinch   = T(new[] { 39.4f, 14.0f, 34.9f, 29.9f, 40.2f, 42.5f, 61.7f, 37.5f, 88.5f, 73.5f, 86.0f, 41.3f, 73.3f, 75.7f, 46.4f });
        public static readonly float[] Hold    = T(new[] { 34.3f,  6.3f, 63.6f, 63.4f, 11.5f, 14.1f, 57.7f,  7.7f, 15.9f, 46.5f, 48.8f, 32.7f, 57.6f, 32.4f, 60.9f });
        public static readonly float[] Fist    = T(new[] { 41.6f, 48.6f, 97.8f, 84.2f,116.6f, 85.1f, 86.1f, 93.7f,105.8f, 82.6f, 93.3f, 97.8f, 79.9f, 78.7f,103.4f });

        /// Cupped hand that shades a card while you peek: Valve's relaxed hand, a little straighter.
        public static readonly float[] Cup = Lerp(Relaxed, new float[15], 0.45f);

        public static float[] Lerp(float[] a, float[] b, float t) {
            var r = new float[15];
            for (int i = 0; i < 15; i++) r[i] = Mathf.LerpUnclamped(a[i], b[i], t);
            return r;
        }
    }

    /// Second-order motion: a spring that can lead and overshoot a little, so a hand eases out, arrives and settles instead of
    /// sliding at constant speed. Same formula as t3ssel8r's "Giving personality to procedural animations" (f = speed in Hz,
    /// z = damping, r = how much it leads the target).
    public class SecondOrder
    {
        readonly float _k1, _k2, _k3;
        Vector3 _xp, _y, _yd; bool _ok;
        public SecondOrder(float f, float z, float r) {
            _k1 = z / (Mathf.PI * f);
            _k2 = 1f / ((2f * Mathf.PI * f) * (2f * Mathf.PI * f));
            _k3 = r * z / (2f * Mathf.PI * f);
        }
        public void Reset(Vector3 x) { _xp = _y = x; _yd = Vector3.zero; _ok = true; }
        public Vector3 Step(Vector3 x, float dt) {
            if (!_ok) Reset(x);
            if (dt <= 0f) return _y;
            var xd = (x - _xp) / dt; _xp = x;
            float k2 = Mathf.Max(_k2, dt * dt / 2f + dt * _k1 / 2f, dt * _k1);
            _y += dt * _yd;
            _yd += dt * (x + _k3 * xd - _y - _k1 * _yd) / k2;
            return _y;
        }
    }
}
