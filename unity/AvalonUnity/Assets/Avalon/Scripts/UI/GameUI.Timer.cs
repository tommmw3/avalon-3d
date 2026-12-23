using UnityEngine;
using UnityEngine.UI;
using Avalon.Core;

namespace Avalon.Game
{
    /// The turn clock: a round wax-seal dial at the right end of the ribbon with the seconds left for this decision.
    /// It turns red for the last ten seconds and pulses; when it runs out the computer decides for whoever is late.
    public partial class GameUI
    {
        GameObject _clock; Image _clockRing; Text _clockText;

        void BuildClock() {
            _clock = new GameObject("TurnClock", typeof(RectTransform), typeof(Image)); _clock.transform.SetParent(_ribbon.transform.parent, false);
            var r = _clock.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1); r.anchoredPosition = new Vector2(560, -20); r.sizeDelta = new Vector2(84, 84);
            var bg = _clock.GetComponent<Image>(); bg.sprite = Soft; bg.color = new Color(0.08f, 0.06f, 0.05f, 0.86f); bg.raycastTarget = false; Depth(_clock, 0.4f);
            var ring = new GameObject("Ring", typeof(RectTransform), typeof(Image)); ring.transform.SetParent(_clock.transform, false);
            var rr = ring.GetComponent<RectTransform>(); Stretch(rr, 6);
            _clockRing = ring.GetComponent<Image>(); _clockRing.sprite = RingSprite; _clockRing.type = Image.Type.Filled; _clockRing.fillMethod = Image.FillMethod.Radial360;
            _clockRing.fillOrigin = (int)Image.Origin360.Top; _clockRing.fillClockwise = false; _clockRing.raycastTarget = false;
            _raw = true; _clockText = Label(_clock.transform, "", 30, Cream, TextAnchor.MiddleCenter, 0); _raw = false;
            Stretch(_clockText.rectTransform); _clockText.fontStyle = FontStyle.Bold;
            _clock.SetActive(false);
        }

        static Sprite _ringS;
        static Sprite RingSprite {
            get {
                if (_ringS != null) return _ringS;
                const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01((0.06f - Mathf.Abs(d - 0.9f)) * 60f);   // a soft-edged ring, 12% thick
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                t.SetPixels32(px); t.Apply();
                return _ringS = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            }
        }

        void TickClock(Avalon.Core.Game g) {
            if (_clock == null) BuildClock();
            var gc = GameController.I;
            bool decide = g.Phase is Phase.TeamProposal or Phase.TeamVote or Phase.Mission or Phase.LadyOfTheLake or Phase.Assassination;
            bool show = decide && gc != null && (_ribbon.activeSelf || gc.WaitingOnMe) && (gc.WaitingOnMe || TableShow.I == null || string.IsNullOrEmpty(TableShow.I.Banner))   // your own turn always shows your clock
                        && (gc.Remote || gc.WaitingOnPeople);
            if (_clock.activeSelf != show) _clock.SetActive(show);
            if (!show) return;
            float left = gc.TurnLeft, frac = gc.Limit > 0 ? left / gc.Limit : 0;
            int s = Mathf.CeilToInt(left);
            _clockText.text = s.ToString();
            bool late = left <= Mathf.Min(10f, gc.Limit * 0.3f);
            var c = late ? new Color(0.92f, 0.28f, 0.20f) : Color.Lerp(new Color(0.92f, 0.55f, 0.22f), Gold, Mathf.Clamp01((frac - 0.17f) * 3f));
            _clockRing.color = c; _clockRing.fillAmount = frac;
            _clockText.color = late ? new Color(1f, 0.55f, 0.45f) : Cream;
            float pulse = late ? 1f + 0.07f * Mathf.Max(0, Mathf.Sin(Time.time * Mathf.PI * 2f)) : 1f;
            _clock.transform.localScale = Vector3.one * pulse;
        }
    }
}
