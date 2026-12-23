#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// Runtime translation. Strings live in StreamingAssets/Lang/<code>.json (English text -> translation), the code keeps
    /// writing English, and every LocText translates at draw time: exact match first, then "{0}" templates whose
    /// captured parts are translated again (names lists, "Rabbit 2"). Hebrew lines are reordered for display (RTL).
    public static class Loc
    {
        public static readonly (string code, string name)[] Languages = {
            ("en", "English"), ("he", "עברית"), ("es", "Español"), ("fr", "Français"), ("de", "Deutsch"), ("it", "Italiano"),
            ("pt", "Português"), ("ru", "Русский"), ("uk", "Українська"), ("pl", "Polski"), ("nl", "Nederlands"), ("tr", "Türkçe"),
            ("el", "Ελληνικά"), ("sv", "Svenska"), ("cs", "Čeština"), ("ro", "Română"), ("id", "Bahasa Indonesia"),
            ("vi", "Tiếng Việt"), ("ja", "日本語"), ("ko", "한국어"), ("zh", "中文"),
        };
        public static string Code { get; private set; } = "en";
        public static bool Rtl => Code == "he";
        public static event Action Changed;

        static Dictionary<string, string> _map = new();
        static List<(Regex re, string fmt)> _tpl = new();
        static readonly Dictionary<string, string> _cache = new();
        static readonly Dictionary<string, Font> _fonts = new();
        static bool _init;

        public static void Init() {
            if (_init) return; _init = true;
            string code = PlayerPrefs.GetString("avalon.lang", "en");
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-lang");
            if (i >= 0 && i + 1 < a.Length) code = a[i + 1];
            Load(code);
        }

        public static void Set(string code) {
            Init(); if (code == Code) return;
            Load(code); PlayerPrefs.SetString("avalon.lang", code); PlayerPrefs.Save();
            foreach (var t in UnityEngine.Object.FindObjectsByType<LocText>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.Relocalize();
            Changed?.Invoke();
        }

        public static string NameOf(string code) => Languages.FirstOrDefault(l => l.code == code).name ?? code;

        static void Load(string code) {
            _map = new(); _tpl = new(); _cache.Clear(); Code = "en";
            if (code == "en" || Languages.All(l => l.code != code)) return;
            string p = Path.Combine(Application.streamingAssetsPath, "Lang", code + ".json");
            try { _map = ParseFlat(File.ReadAllText(p, Encoding.UTF8)); Code = code; }
            catch (Exception e) { Debug.LogWarning("[Avalon] language " + code + ": " + e.Message); return; }
            foreach (var kv in _map.Where(k => k.Key.Contains("{0}")).OrderByDescending(k => Regex.Replace(k.Key, @"\{\d\}", "").Length)) {
                string pat = "^" + Regex.Replace(Regex.Escape(kv.Key), @"\\\{(\d)}", "(?<p$1>.+?)") + "$";
                try { _tpl.Add((new Regex(pat, RegexOptions.Singleline), kv.Value)); } catch { }
            }
            Debug.Log($"[Avalon] language {code}: {_map.Count} strings, {_tpl.Count} templates");
        }

        /// English UI text -> current language (rich-text tags and line breaks kept).
        public static string T(string s) {
            if (Code == "en" || string.IsNullOrEmpty(s)) return s;
            if (_cache.TryGetValue(s, out var hit)) return hit;
            string r = Whole(s);
            if (r == null && s.Contains('\n')) r = string.Join("\n", s.Split('\n').Select(l => Whole(l) ?? Segments(l)));
            if (r == null) {   // "Fox: speech line" captions
                var m = Regex.Match(s, @"^([^:\n<]{1,30}): (.+)$", RegexOptions.Singleline);
                if (m.Success) r = Part(m.Groups[1].Value) + ": " + (Whole(m.Groups[2].Value) ?? Segments(m.Groups[2].Value));
            }
            if (r == null) r = Segments(s);
            if (_cache.Count > 4000) _cache.Clear();
            return _cache[s] = r;
        }

        static string Whole(string s) {
            string k = s.Trim(); if (k.Length == 0) return s;
            if (k.StartsWith("✔ ")) { var r = T(k.Substring(2)); return r == null ? null : "✔ " + r; }   // a picked team member keeps its tick
            string lead = s.Substring(0, s.IndexOf(k[0])), tail = s.Substring(lead.Length + k.Length);
            if (_map.TryGetValue(k, out var v)) return lead + v + tail;
            foreach (var (re, fmt) in _tpl) {
                var m = re.Match(k); if (!m.Success) continue;
                string o = fmt;
                for (int g = 0; g < 4; g++) { var grp = m.Groups["p" + g]; if (grp.Success) o = o.Replace("{" + g + "}", Part(grp.Value)); }
                return lead + o + tail;
            }
            return null;
        }

        /// A captured template part: a list "Fox, Bear, you", a name with a number "Rabbit 2", or a plain word.
        static string Part(string s) {
            if (_map.TryGetValue(s, out var v)) return v;
            if (s.Contains(", ")) return string.Join(", ", s.Split(new[] { ", " }, StringSplitOptions.None).Select(Part));
            var m = Regex.Match(s, @"^(.+?) (\d+)$");
            if (m.Success && _map.TryGetValue(m.Groups[1].Value, out var b)) return b + " " + m.Groups[2].Value;
            return Whole(s) ?? s;
        }

        /// Translate the text between rich-text tags piece by piece.
        static string Segments(string s) {
            if (!s.Contains('<')) return Part(s);
            var parts = Regex.Split(s, "(<[^>]+>)");
            for (int i = 0; i < parts.Length; i++) if (!parts[i].StartsWith("<") && parts[i].Trim().Length > 0) parts[i] = Whole(parts[i]) ?? Part(parts[i]);
            return string.Concat(parts);
        }

        // ------------------------------------------------------------------ fonts
        static readonly string[] Universal = { "Segoe UI", "Arial", "Yu Gothic UI", "Malgun Gothic", "Microsoft YaHei UI", "Microsoft YaHei" };
        /// One book face per script, shipped in Resources/Fonts (all SIL OFL): EB Garamond for Latin, Cyrillic, Greek and
        /// Vietnamese; David Libre (Hebrew), Shippori Mincho (Japanese), Nanum Myeongjo (Korean), ZCOOL XiaoWei (Chinese).
        /// Mixed-script text (player names) still uses the wide-coverage Windows fonts.
        public static Font FontFor(Font baseFont, bool mixed = false) {
            if (!mixed) {
                string res = Code switch { "he" => "DavidLibre-Medium", "ja" => "ShipporiMincho-Medium", "ko" => "NanumMyeongjo-Bold", "zh" => "ZCOOLXiaoWei-Regular", _ => null };
                if (res == null) return baseFont;
                if (_fonts.TryGetValue(res, out var rf) && rf) return rf;
                rf = Resources.Load<Font>("Fonts/" + res);
                if (rf) return _fonts[res] = rf;
            }
            string[] names = mixed ? Universal : Code switch {
                "he" => new[] { "FrankRuehl", "Frank Ruehl", "David", "Segoe UI", "Arial" },
                "ja" => new[] { "Yu Mincho", "Yu Gothic UI", "Meiryo", "Segoe UI" },
                "ko" => new[] { "Batang", "Malgun Gothic", "Segoe UI" },
                "zh" => new[] { "SimSun", "Microsoft YaHei UI", "Segoe UI" },
                _ => null,
            };
            if (names == null) return baseFont;
            string key = string.Join("|", names);
            if (_fonts.TryGetValue(key, out var f) && f) return f;
            var have = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
            var use = names.Where(have.Contains).ToArray();
            f = use.Length > 0 ? Font.CreateDynamicFontFromOSFont(use, 32) : baseFont;
            return _fonts[key] = f;
        }

        // ------------------------------------------------------------------ RTL
        static bool IsHeb(char c) => c >= '֐' && c <= '׿';
        public static bool HasRtl(string s) { foreach (var c in s) if (IsHeb(c)) return true; return false; }

        /// One logical line -> display order: Hebrew runs reversed, Latin words and numbers kept left to right.
        public static string Visual(string line) {
            int n = line.Length; if (n == 0 || !HasRtl(line)) return line;
            var ltr = new bool[n]; var strong = new int[n];   // 1 = L, -1 = R, 0 = neutral
            for (int i = 0; i < n; i++) { char c = line[i]; strong[i] = IsHeb(c) ? -1 : (char.IsLetterOrDigit(c) ? 1 : 0); }
            for (int i = 0; i < n; i++) {
                if (strong[i] != 0) { ltr[i] = strong[i] > 0; continue; }
                int a = i - 1; while (a >= 0 && strong[a] == 0) a--;
                int b = i + 1; while (b < n && strong[b] == 0) b++;
                ltr[i] = a >= 0 && b < n && strong[a] > 0 && strong[b] > 0;   // neutrals inside a Latin run stay Latin
            }
            var runs = new List<string>(); var sb = new StringBuilder(); bool cur = ltr[0];
            for (int i = 0; i < n; i++) {
                if (ltr[i] != cur) { runs.Add(Flip(sb.ToString(), cur)); sb.Clear(); cur = ltr[i]; }
                sb.Append(line[i]);
            }
            runs.Add(Flip(sb.ToString(), cur)); runs.Reverse();
            return string.Concat(runs);
        }
        static string Flip(string s, bool ltr) {
            if (ltr) return s;
            var a = s.ToCharArray(); Array.Reverse(a);
            for (int i = 0; i < a.Length; i++) a[i] = a[i] switch { '(' => ')', ')' => '(', '[' => ']', ']' => '[', '<' => '>', '>' => '<', _ => a[i] };
            return new string(a);
        }

        // ------------------------------------------------------------------ tiny JSON (flat object of strings)
        static Dictionary<string, string> ParseFlat(string js) {
            var d = new Dictionary<string, string>(); int i = 0;
            void Ws() { while (i < js.Length && char.IsWhiteSpace(js[i])) i++; }
            string Str() {
                if (js[i] != '"') throw new FormatException("string expected at " + i);
                i++; var sb = new StringBuilder();
                while (js[i] != '"') {
                    char c = js[i++];
                    if (c != '\\') { sb.Append(c); continue; }
                    char e = js[i++];
                    switch (e) {
                        case 'n': sb.Append('\n'); break; case 't': sb.Append('\t'); break; case 'r': break;
                        case 'u': sb.Append((char)Convert.ToInt32(js.Substring(i, 4), 16)); i += 4; break;
                        default: sb.Append(e); break;
                    }
                }
                i++; return sb.ToString();
            }
            if (js.Length > 0 && js[0] == '﻿') i = 1;
            Ws(); if (js[i] != '{') throw new FormatException("object expected"); i++;
            while (true) {
                Ws(); if (js[i] == '}') break;
                string k = Str(); Ws(); i++; Ws(); string v = Str(); d[k] = v; Ws();
                if (js[i] == ',') { i++; continue; }
                if (js[i] == '}') break;
                throw new FormatException("bad json at " + i);
            }
            return d;
        }
    }
}
