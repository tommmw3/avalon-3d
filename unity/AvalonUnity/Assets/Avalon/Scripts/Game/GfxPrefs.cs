#nullable disable
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// Display, graphics and control settings in the style of big PC games (window mode, resolution, vsync, frame rate
    /// limit, field of view, quality preset with per-item overrides, mouse sensitivity). Saved in PlayerPrefs, applied at
    /// start and again whenever a scene builder resets the quality values.
    public static class GfxPrefs
    {
        public static readonly string[] WinNames = { "Fullscreen", "Windowed fullscreen", "Windowed" };
        public static readonly string[] PresetNames = { "Low", "Medium", "High", "Epic", "Custom" };
        public static readonly string[] ShadowNames = { "Off", "Low", "Medium", "High", "Epic" };
        public static readonly string[] AANames = { "Off", "2x", "4x", "8x" };
        public static readonly string[] TexNames = { "Low", "Medium", "High", "Epic" };
        public static readonly string[] ViewNames = { "Near", "Medium", "Far", "Epic" };
        public static readonly int[] Caps = { 30, 60, 90, 120, 144, 165, 240, 0 };   // 0 = unlimited
        static readonly float[] Far = { 90f, 140f, 200f, 320f };
        static readonly float[] Lod = { 0.7f, 1f, 1.5f, 2f };

        public static int Win, ResW, ResH, VSync, Cap, Preset, Shadows, AA, Tex, View, ShowFps, InvertY, EdgeTurn;
        public static float Fov, Sens;
        static bool _loaded;

        static int P(string k, int d) => PlayerPrefs.GetInt("avalon.g." + k, d);
        public static void Load() {
            if (_loaded) return; _loaded = true;
            Win = P("win", 1); ResW = P("resw", 0); ResH = P("resh", 0); VSync = P("vsync", 1); Cap = P("cap", Caps.Length - 1);
            Preset = P("preset", 2); Shadows = P("shadows", 3); AA = P("aa", 2); Tex = P("tex", 2); View = P("view", 2);
            ShowFps = P("fps", 0); InvertY = P("invy", 0); EdgeTurn = P("edge", 1);
            Fov = PlayerPrefs.GetFloat("avalon.g.fov", 56f); Sens = PlayerPrefs.GetFloat("avalon.g.sens", 1f);
        }
        public static void Save() {
            void S(string k, int v) => PlayerPrefs.SetInt("avalon.g." + k, v);
            S("win", Win); S("resw", ResW); S("resh", ResH); S("vsync", VSync); S("cap", Cap); S("preset", Preset); S("shadows", Shadows);
            S("aa", AA); S("tex", Tex); S("view", View); S("fps", ShowFps); S("invy", InvertY); S("edge", EdgeTurn);
            PlayerPrefs.SetFloat("avalon.g.fov", Fov); PlayerPrefs.SetFloat("avalon.g.sens", Sens); PlayerPrefs.Save();
        }

        /// The sizes this screen can show, smallest first, without refresh-rate duplicates.
        public static Vector2Int[] Resolutions() {
            var l = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Where(v => v.x >= 800 && v.y >= 600).Distinct().ToList();
            var native = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
            if (!l.Contains(native)) l.Add(native);
            return l.OrderBy(v => v.x).ThenBy(v => v.y).ToArray();
        }
        public static Vector2Int CurrentRes() => ResW > 0 && ResH > 0 ? new Vector2Int(ResW, ResH) : new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);

        public static void ApplyDisplay() {
            Load();
            if (Application.isBatchMode || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screen-width") >= 0) { ApplyFrame(); return; }
            var mode = Win == 0 ? FullScreenMode.ExclusiveFullScreen : Win == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            var r = CurrentRes();
            if (Win == 2 && ResW <= 0) r = new Vector2Int(r.x * 3 / 4, r.y * 3 / 4);   // a native-size window would not fit with its title bar
            Screen.SetResolution(r.x, r.y, mode);
            ApplyFrame();
        }

        public static void ApplyFrame() {
            Load();
            QualitySettings.vSyncCount = VSync;
            Application.targetFrameRate = Caps[Cap] == 0 ? -1 : Caps[Cap];   // ignored by Unity while vsync is on
        }

        public static void UsePreset(int p) {
            Preset = p; if (p > 3) return;
            Shadows = new[] { 0, 2, 3, 4 }[p]; AA = new[] { 0, 1, 2, 3 }[p]; Tex = p; View = p;
        }
        /// A starting preset from the graphics card's memory, like the auto-detect button in big PC games.
        public static int Detect() {
            int mb = SystemInfo.graphicsMemorySize;
            return mb >= 7500 ? 3 : mb >= 3500 ? 2 : mb >= 1800 ? 1 : 0;
        }

        public static void ApplyQuality() {
            Load();
            var sq = Shadows == 0 ? ShadowQuality.Disable : Shadows == 1 ? ShadowQuality.HardOnly : ShadowQuality.All;
            if (QualitySettings.shadows != sq) QualitySettings.shadows = sq;
            var sr = (ShadowResolution)Mathf.Clamp(Shadows - 1, 0, 3);
            if (QualitySettings.shadowResolution != sr) QualitySettings.shadowResolution = sr;
            int aa = new[] { 0, 2, 4, 8 }[AA];
            if (QualitySettings.antiAliasing != aa) QualitySettings.antiAliasing = aa;
            int mip = new[] { 2, 1, 0, 0 }[Tex];
            if (QualitySettings.globalTextureMipmapLimit != mip) QualitySettings.globalTextureMipmapLimit = mip;
            var an = Tex == 0 ? AnisotropicFiltering.Disable : Tex == 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
            if (QualitySettings.anisotropicFiltering != an) QualitySettings.anisotropicFiltering = an;
            QualitySettings.lodBias = Lod[View];
            ApplyFrame();
            ApplyView();
        }

        /// View distance: the camera's far plane, with the fog pulled in to match so the city fades instead of being cut off.
        public static void ApplyView() {
            var cam = Camera.main; if (cam == null) return;
            float f = Far[View];
            if (cam.farClipPlane > 20f && !Mathf.Approximately(cam.farClipPlane, f)) cam.farClipPlane = f;
            if (RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear) {
                float end = Mathf.Min(340f, f * 1.7f);   // High (far 200) keeps the city fog the scene was lit with
                if (!Mathf.Approximately(RenderSettings.fogEndDistance, end)) RenderSettings.fogEndDistance = end;
                float start = Mathf.Min(45f, end * 0.3f);
                if (!Mathf.Approximately(RenderSettings.fogStartDistance, start)) RenderSettings.fogStartDistance = start;
            }
        }
    }
}
