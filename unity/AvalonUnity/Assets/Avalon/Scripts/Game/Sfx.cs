using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// Short table sounds (Kenney casino and interface packs, CC0) from Resources/Sfx.
    /// Files are named key_N; each play picks one of the N at random with a small pitch change, so repeats never sound copied.
    public static class Sfx
    {
        static Dictionary<string, List<AudioClip>> _c;
        static AudioSource[] _pool; static AudioSource _ui; static int _next;
        static readonly Dictionary<string, float> _last = new();   // a whole pile landing at once is one sound, not ten
        static AudioSource _low;

        // Measured mean loudness of each file (ffmpeg volumedetect, dB). Claude can't hear, so the mix is set by numbers:
        // every clip is scaled to one level per group, table sounds about -30 dB and flat ones about -24 dB, never boosted.
        static readonly Dictionary<string, float> _mean = new() {
            ["bad_1"] = -16.4f, ["chip_1"] = -25.1f, ["chip_2"] = -31.5f, ["chip_3"] = -26.5f, ["click_1"] = -16.2f, ["click_2"] = -14.6f,
            ["fail_1"] = -16.2f, ["fan_1"] = -21.8f, ["good_1"] = -14.9f, ["place_1"] = -27.1f, ["place_2"] = -31.7f, ["place_3"] = -32.6f,
            ["place_4"] = -29.2f, ["shuffle_1"] = -32.2f, ["slide_1"] = -27.6f, ["slide_2"] = -25.5f, ["slide_3"] = -26.9f, ["slide_4"] = -27.6f,
            ["stack_1"] = -28.4f, ["stack_2"] = -29.0f, ["turn_1"] = -14.2f, ["you_1"] = -18.9f };
        static float Gain(AudioClip c, float target) => _mean.TryGetValue(c.name, out var m) ? Mathf.Min(1f, Mathf.Pow(10f, (target - m) / 20f)) : 1f;

        static void Load() {
            if (_c != null) return;
            _c = new();
            foreach (var a in Resources.LoadAll<AudioClip>("Sfx")) {
                int u = a.name.LastIndexOf('_'); string k = u > 0 ? a.name.Substring(0, u) : a.name;
                if (!_c.TryGetValue(k, out var l)) _c[k] = l = new();
                l.Add(a);
            }
            var root = new GameObject("Sfx"); Object.DontDestroyOnLoad(root);
            _pool = new AudioSource[12];
            for (int i = 0; i < _pool.Length; i++) {
                var s = new GameObject("src").AddComponent<AudioSource>(); s.transform.SetParent(root.transform, false);
                s.playOnAwake = false; s.spatialBlend = 0.55f; s.minDistance = 0.6f; s.maxDistance = 12f; s.rolloffMode = AudioRolloffMode.Linear;
                _pool[i] = s;
            }
            _ui = root.AddComponent<AudioSource>(); _ui.playOnAwake = false; _ui.spatialBlend = 0f; _ui.ignoreListenerPause = true;
            _low = root.AddComponent<AudioSource>(); _low.playOnAwake = false; _low.spatialBlend = 0f; _low.ignoreListenerPause = true;
        }

        static AudioClip Pick(string key) {
            Load();
            return _c.TryGetValue(key, out var l) && l.Count > 0 ? l[Random.Range(0, l.Count)] : null;
        }

        /// A sound on the table at a world position.
        public static void At(string key, Vector3 world, float vol = 1f, float jitter = 0.07f) {
            if (Application.isBatchMode) return;
            if (_last.TryGetValue(key, out var lt) && Time.unscaledTime - lt < 0.05f) return;
            _last[key] = Time.unscaledTime;
            var clip = Pick(key); if (clip == null) return;
            var s = _pool[_next]; _next = (_next + 1) % _pool.Length;
            s.transform.position = world; s.pitch = 1f + Random.Range(-jitter, jitter);
            s.clip = clip; s.volume = vol * Gain(clip, -30f) * Vol.Fx; s.Play();
        }

        /// A flat (not placed) sound: buttons, the turn banner, results.
        public static void Ui(string key, float vol = 1f, float jitter = 0.04f) {
            if (Application.isBatchMode) return;
            var clip = Pick(key); if (clip == null) return;
            _ui.pitch = 1f + Random.Range(-jitter, jitter);
            _ui.PlayOneShot(clip, vol * Gain(clip, key == "click" ? -27f : -24f) * Vol.Fx);
        }

        /// A big moment (a mission sunk, a team turned down): the short cue plus the same cue an octave and a bit lower,
        /// a beat later and longer, so it lands with weight instead of a 0.1 s blip.
        public static void Sting(string key, float vol = 1f) {
            if (Application.isBatchMode) return;
            Ui(key, vol, 0f);
            var clip = Pick(key); if (clip == null) return;
            _low.Stop(); _low.clip = clip; _low.pitch = 0.5f; _low.volume = 0.8f * vol * Gain(clip, -24f) * Vol.Fx; _low.PlayDelayed(0.07f);
        }
    }
}
