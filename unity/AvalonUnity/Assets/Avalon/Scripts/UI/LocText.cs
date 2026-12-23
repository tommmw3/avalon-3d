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
    /// uGUI Text that draws its English text in the current language. Code keeps reading and writing English (.text),
    /// so tests and button lookups are unchanged; only the drawn glyphs are translated.
    public class LocText : Text
    {
        public bool NoTranslate, MixedScripts;
        Font _baseFont; TextAnchor _baseAlign; bool _have;

        protected override void OnEnable() { Loc.Init(); if (font) { Capture(); Apply(); } base.OnEnable(); }

        void Capture() { if (_have) return; _baseFont = font; _baseAlign = alignment; _have = true; }
        void Apply() {
            if (!_have || (NoTranslate && !MixedScripts)) return;
            var f = Loc.FontFor(_baseFont, MixedScripts); if (f && font != f) font = f;
            var al = Loc.Rtl ? Mirror(_baseAlign) : _baseAlign; if (alignment != al) alignment = al;
        }
        public void Relocalize() { if (!_have) Capture(); Apply(); SetAllDirty(); }
        /// Call after changing font or alignment from code so the language switch keeps them.
        public void Rebase() { _have = false; Capture(); Apply(); }

        static TextAnchor Mirror(TextAnchor a) => a switch {
            TextAnchor.UpperLeft => TextAnchor.UpperRight, TextAnchor.UpperRight => TextAnchor.UpperLeft,
            TextAnchor.MiddleLeft => TextAnchor.MiddleRight, TextAnchor.MiddleRight => TextAnchor.MiddleLeft,
            TextAnchor.LowerLeft => TextAnchor.LowerRight, TextAnchor.LowerRight => TextAnchor.LowerLeft, _ => a };

        string Display(float width) {
            if (NoTranslate && !MixedScripts) return m_Text;
            string s = NoTranslate ? m_Text : Loc.T(m_Text);
            if (s == null || !Loc.HasRtl(s)) return s;
            s = Regex.Replace(s, "</?(b|i)>", "");          // tags would be scrambled by the reorder
            if (width <= 0 || horizontalOverflow == HorizontalWrapMode.Overflow)
                return string.Join("\n", s.Split('\n').Select(Loc.Visual));
            var gen = new TextGenerator(); var set = GetGenerationSettings(new Vector2(width, 10000));
            gen.Populate(s, set);
            var lines = gen.lines; var outL = new List<string>();
            for (int i = 0; i < lines.Count; i++) {
                int a = lines[i].startCharIdx, b = i + 1 < lines.Count ? lines[i + 1].startCharIdx : s.Length;
                if (a >= s.Length) break;
                outL.Add(Loc.Visual(s.Substring(a, Mathf.Max(0, b - a)).TrimEnd('\n', ' ')));
            }
            return string.Join("\n", outL);
        }

        protected override void OnPopulateMesh(VertexHelper toFill) {
            string orig = m_Text; m_Text = Display(rectTransform.rect.width);
            try { base.OnPopulateMesh(toFill); } finally { m_Text = orig; }
        }
        public override float preferredWidth { get { string o = m_Text; m_Text = Display(0); try { return base.preferredWidth; } finally { m_Text = o; } } }
        public override float preferredHeight { get { string o = m_Text; m_Text = Display(rectTransform.rect.width); try { return base.preferredHeight; } finally { m_Text = o; } } }
    }
}
