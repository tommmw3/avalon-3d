#nullable disable
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// A soft dark backdrop that fades in behind whichever big panel is open (menu, lobby, settings, game over,
    /// the history on screen), so the panel stands out from the busy table behind it.
    public partial class GameUI
    {
        Image _scrim; float _scrimA;
        /// How dark the backdrop is now (0 = no big panel open). The camera tiles fade out behind a big panel.
        public static float ScrimA => I != null ? I._scrimA : 0f;

        void ScrimTick() {
            GameObject top = null;
            foreach (var p in new[] { _menu, _lobby, _over, _hist, _settings, _pause, _confirm, _info })
                if (p != null && p.activeInHierarchy && p.transform.parent == transform && (p != _hist || !_histHeld)) top = p;
            if (_scrim == null) {
                var go = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
                var rt = go.GetComponent<RectTransform>(); rt.SetParent(transform, false);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                _scrim = go.GetComponent<Image>(); _scrim.raycastTarget = false; _scrim.color = new Color(0.03f, 0.02f, 0.015f, 0f);
            }
            _scrimA = Mathf.MoveTowards(_scrimA, top == null ? 0f : top == _settings ? 0.86f : top == _pause || top == _confirm || top == _info ? 0.78f : 0.5f, Time.unscaledDeltaTime * 2.5f);
            if (top == _settings) _scrimA = 0.86f;
            _scrim.color = new Color(0.03f, 0.02f, 0.015f, _scrimA);
            _scrim.enabled = _scrimA > 0.003f;
            if (top != null) {   // sit right under the panel that is open, so HUD bits above it stay readable
                int want = top.transform.GetSiblingIndex(), have = _scrim.transform.GetSiblingIndex();
                if (have != want - 1) _scrim.transform.SetSiblingIndex(have < want ? want - 1 : want);
            }
        }
    }
}
