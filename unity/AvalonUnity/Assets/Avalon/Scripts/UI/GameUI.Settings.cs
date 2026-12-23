#nullable disable
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// Zoom-style settings on a parchment sheet: microphone choice with a live level meter and mute,
    /// voices volume, camera choice with a live preview and on/off. Opens from the Settings button or Esc.
    public partial class GameUI
    {
        GameObject _settings;
        Text _micName, _micMute, _camState;
        Image _meter; RawImage _preview, _meInset; Camera _pvCam; RenderTexture _pvRt; int _micIdx = -1;
        static string[] _micDevs = new string[0];   // Microphone.devices is slow on Windows (webcams): read it when the sheet opens, never every frame

        void BuildSettings() {
            var gear = Button(transform, "Menu (Esc)", () => { if (PauseOpen || _settings.activeSelf) { ShowSettings(false); ShowPause(false); } else ShowPause(true); }, 230, false, 54);
            var gr = gear.GetComponent<RectTransform>(); gr.anchorMin = gr.anchorMax = gr.pivot = new Vector2(1, 0); gr.anchoredPosition = new Vector2(-24, 24); gr.sizeDelta = new Vector2(230, 54);

            // one parchment sheet in a gold frame, the title on a red ribbon across its top edge
            _settings = Panel(transform, "Settings", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1080, 990), new Color(0.05f, 0.05f, 0.07f, 0.96f));
            var rim = new GameObject("Rim", typeof(RectTransform), typeof(Image)); rim.transform.SetParent(_settings.transform, false);
            Stretch((RectTransform)rim.transform, -10); Skin(rim.GetComponent<Image>(), Frame, 1.1f); rim.GetComponent<Image>().raycastTarget = false;
            var col = Column(_settings.transform, 10, 58); col.GetComponent<VerticalLayoutGroup>().padding.top = 96;

            var rib = new GameObject("Ribbon", typeof(RectTransform), typeof(Image)); rib.transform.SetParent(_settings.transform, false);
            var rr = (RectTransform)rib.transform; rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 1f); rr.anchoredPosition = new Vector2(0, 50); rr.sizeDelta = new Vector2(720, 124);
            Skin(rib.GetComponent<Image>(), Ribbon, 1f); rib.GetComponent<Image>().raycastTarget = false; Depth(rib, 0.55f);
            _raw = true; var title = Label(rib.transform, "Settings", 54, InkHead, TextAnchor.MiddleCenter, 0); _raw = false;
            title.fontStyle = FontStyle.Bold; var ttr = title.rectTransform; Stretch(ttr); ttr.offsetMin = new Vector2(0, 14); ttr.offsetMax = new Vector2(0, -6);
            var ts = title.gameObject.AddComponent<Shadow>(); ts.effectColor = new Color(1f, 0.95f, 0.82f, 0.55f); ts.effectDistance = new Vector2(1, -2);

            var outer = col;
            BuildTabs(outer);
            col = _pages[4];
            SectionHead(col, "Language");
            _langName = Selector(col, null, () => CycleLang(-1), () => CycleLang(1));
            _langName.text = Loc.NameOf(Loc.Code); var lt = (LocText)_langName; lt.NoTranslate = true; lt.MixedScripts = true; lt.Relocalize();

            col = _pages[2];
            SectionHead(col, "Audio");
            _micName = Selector(col, "Microphone", () => CycleMic(-1), () => CycleMic(1));
            { var mt = (LocText)_micName; mt.NoTranslate = true; mt.MixedScripts = true; }   // a device name, never a phrase to translate
            var r = Row(col, 16, 44, TextAnchor.MiddleLeft);
            var il = Label(r, "Input level", 27, Color.white, TextAnchor.MiddleLeft, 44, 230); il.fontStyle = FontStyle.Bold;
            var mb = new GameObject("Meter", typeof(RectTransform), typeof(Image)); mb.transform.SetParent(r, false);
            var mbi = mb.GetComponent<Image>(); Rounded(mbi, 3f); mbi.color = new Color(0.22f, 0.13f, 0.06f, 0.9f);
            var mle = mb.AddComponent<LayoutElement>(); mle.preferredWidth = 650; mle.preferredHeight = 26;
            var mf = new GameObject("Fill", typeof(RectTransform), typeof(Image)); mf.transform.SetParent(mb.transform, false);
            _meter = mf.GetComponent<Image>(); Rounded(_meter, 3.5f); _meter.color = new Color(0.40f, 0.72f, 0.30f);
            var mfr = mf.GetComponent<RectTransform>(); mfr.anchorMin = Vector2.zero; mfr.anchorMax = new Vector2(0, 1); mfr.offsetMin = new Vector2(4, 4); mfr.offsetMax = new Vector2(-4, -4);
            for (int k = 1; k < 10; k++) {   // inked notches along the gauge; the last notch is where a shout starts
                var n = new GameObject("Tick", typeof(RectTransform), typeof(Image)); n.transform.SetParent(mb.transform, false);
                var nr = (RectTransform)n.transform; nr.anchorMin = new Vector2(k / 10f, 0); nr.anchorMax = new Vector2(k / 10f, 1); nr.sizeDelta = new Vector2(2, 0);
                n.GetComponent<Image>().color = new Color(0.08f, 0.04f, 0.02f, 0.45f); n.GetComponent<Image>().raycastTarget = false;
            }

            r = Row(col, 16, 62, TextAnchor.MiddleLeft);
            var ml = Label(r, "Mute", 27, Color.white, TextAnchor.MiddleLeft, 58, 230); ml.fontStyle = FontStyle.Bold;
            _micMute = Button(r, "Mic on (M)", () => { if (VoiceRoom.I) VoiceRoom.I.Muted = !VoiceRoom.I.Muted; }, 250, false, 58).GetComponentInChildren<Text>();
            Gap(r, 24);
            VolCell(r, 0);
            for (int i = 1; i < Vol.Keys.Length; i += 2) {   // a volume bar for each kind of sound, two to a row
                var vr = Row(col, 30, 46, TextAnchor.MiddleLeft);
                VolCell(vr, i); if (i + 1 < Vol.Keys.Length) VolCell(vr, i + 1);
            }

            col = _pages[4];
            SectionHead(col, "Video");
            _viewName = Selector(col, "Camera view", () => CamView.Cycle(-1), () => CamView.Cycle(1));
            r = Row(col, 28, 172, TextAnchor.MiddleLeft);
            Gap(r, 230);
            var pv = new GameObject("Preview", typeof(RectTransform), typeof(Image)); pv.transform.SetParent(r, false);
            var pvi = pv.GetComponent<Image>(); pvi.color = new Color(0.14f, 0.09f, 0.05f); Rounded(pvi, 3f);
            var ple = pv.AddComponent<LayoutElement>(); ple.preferredWidth = 220; ple.preferredHeight = 165;
            var pr = new GameObject("Video", typeof(RectTransform)); pr.transform.SetParent(pv.transform, false);
            _preview = pr.AddComponent<RawImage>(); var prt = pr.GetComponent<RectTransform>(); prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(6, 6); prt.offsetMax = new Vector2(-6, -6);
            var mi = new GameObject("Me", typeof(RectTransform)); mi.transform.SetParent(pv.transform, false);   // your own face, small in the corner
            _meInset = mi.AddComponent<RawImage>(); var mit = mi.GetComponent<RectTransform>(); mit.anchorMin = mit.anchorMax = mit.pivot = new Vector2(1, 0); mit.anchoredPosition = new Vector2(-10, 10); mit.sizeDelta = new Vector2(76, 57);
            mi.AddComponent<Outline>().effectColor = new Color(0.86f, 0.66f, 0.28f, 0.9f);
            var fr = new GameObject("Frame", typeof(RectTransform), typeof(Image)); fr.transform.SetParent(pv.transform, false);
            var frt = fr.GetComponent<RectTransform>(); frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            Skin(fr.GetComponent<Image>(), Frame, 2f); fr.GetComponent<Image>().raycastTarget = false;
            _raw = true; _camState = Label(pv.transform, "", 22, Cream, TextAnchor.MiddleCenter, 0); _raw = false;
            var cst = _camState.rectTransform; cst.anchorMin = Vector2.zero; cst.anchorMax = Vector2.one; cst.offsetMin = cst.offsetMax = Vector2.zero;
            var hint = Label(r, "Your character's mouth moves with your voice. Speak to test your microphone. Press C during a game to change the view.", 23, Color.white, TextAnchor.MiddleLeft, 160, 470);
            hint.fontStyle = FontStyle.Italic;

            col = outer;
            Rule(col, 0.35f);
            var br = Row(col, 12, 70);
            Button(br, "Done (Esc)", () => ShowSettings(false), 320, true, 66);
            SettingsTab(0);
            _settings.SetActive(false);
            _settings.transform.SetAsLastSibling();
        }

        // a section title in red ink between two inked lines
        void SectionHead(Transform col, string text) {
            var r = Row(col, 18, 50);
            var l1 = new GameObject("Rule", typeof(RectTransform), typeof(Image)); l1.transform.SetParent(r, false);
            l1.GetComponent<Image>().color = new Color(InkHead.r, InkHead.g, InkHead.b, 0.55f); var a = l1.AddComponent<LayoutElement>(); a.preferredHeight = 3; a.flexibleWidth = 1;
            var t = Label(r, text, 34, Gold, TextAnchor.MiddleCenter, 50); t.fontStyle = FontStyle.Bold; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var l2 = Instantiate(l1, r); l2.name = "Rule";
        }

        // label · [<] value plate [>] — the value sits in a sunken framed plate
        Text Selector(Transform col, string label, System.Action prev, System.Action next) {
            var r = Row(col, 14, 66, TextAnchor.MiddleLeft);
            if (label != null) { var l = Label(r, label, 27, Color.white, TextAnchor.MiddleLeft, 62, 230); l.fontStyle = FontStyle.Bold; l.resizeTextForBestFit = true; l.resizeTextMinSize = 15; l.resizeTextMaxSize = l.fontSize; }
            else Gap(r, 230);
            Button(r, "<", prev, 62, false, 58);
            var plate = new GameObject("Plate", typeof(RectTransform), typeof(Image)); plate.transform.SetParent(r, false);
            var pi = plate.GetComponent<Image>(); pi.color = new Color(0.30f, 0.18f, 0.08f, 0.16f); Rounded(pi, 2.5f); pi.raycastTarget = false;
            var po = plate.AddComponent<Outline>(); po.effectColor = new Color(0.45f, 0.28f, 0.10f, 0.6f); po.effectDistance = new Vector2(2, -2);
            var ple = plate.AddComponent<LayoutElement>(); ple.preferredWidth = 520; ple.preferredHeight = 58;
            var v = Label(plate.transform, "", 28, Color.white, TextAnchor.MiddleCenter, 0); Stretch(v.rectTransform, 6);
            v.fontStyle = FontStyle.Bold; v.resizeTextForBestFit = true; v.resizeTextMinSize = 16; v.resizeTextMaxSize = v.fontSize;
            Button(r, ">", next, 62, false, 58);
            return v;
        }

        Text _langName;
        void CycleLang(int d) {
            var L = Loc.Languages; int i = System.Array.FindIndex(L, l => l.code == Loc.Code);
            i = ((i + d) % L.Length + L.Length) % L.Length;
            Loc.Set(L[i].code); _langName.text = L[i].name;
            if (_roleArt) _roleArt.texture = null;       // the HUD card redraws with this language's lettering
            if (_revArt && _revArt.texture) CardFactory.ShowInUi(_revArt, _revArt.texture.name);
        }

        public void ShowSettings(bool on) { _settings.SetActive(on); if (on) { _micDevs = Microphone.devices; RefreshSettings(); } ScrimTick(); }

        void CycleMic(int d) {
            var ds = _micDevs = Microphone.devices; if (ds.Length == 0) return;   // works from the start menu too, before any voice room exists
            // by index, not by name: Windows often lists two devices with the same name, and a name search got stuck on the first
            if (_micIdx < 0 || _micIdx >= ds.Length || ds[_micIdx] != MicNow()) _micIdx = Mathf.Max(0, System.Array.IndexOf(ds, MicNow()));
            _micIdx = ((_micIdx + d) % ds.Length + ds.Length) % ds.Length;
            var pick = ds[_micIdx];
            PlayerPrefs.SetString("avalon.mic", pick); PlayerPrefs.Save();
            if (VoiceRoom.I != null) VoiceRoom.I.SetMic(pick);
            _micName.text = MicLabel();
        }
        string MicLabel() {
            var ds = _micDevs; var now = MicNow(); if (now == null) return Loc.T("No microphone found");
            int i = _micIdx >= 0 && _micIdx < ds.Length && ds[_micIdx] == now ? _micIdx : System.Array.IndexOf(ds, now);
            int same = 0; for (int k = 0; k < ds.Length; k++) if (ds[k] == now) same++;
            return ds.Length > 1 ? $"{now}{(same > 1 ? $" #{i + 1}" : "")}   ({i + 1}/{ds.Length})" : now;
        }
        static string MicNow() {
            if (VoiceRoom.I != null && VoiceRoom.I.MicName != null) return VoiceRoom.I.MicName;
            var saved = PlayerPrefs.GetString("avalon.mic", ""); var ds = _micDevs;
            return System.Array.IndexOf(ds, saved) >= 0 ? saved : ds.Length > 0 ? ds[0] : null;
        }
        Text _viewName;
        void VolCell(Transform row, int i) {
            var l = Label(row, Vol.Names[i], 24, Color.white, TextAnchor.MiddleLeft, 44, i == 0 ? 120 : 210); l.fontStyle = FontStyle.Bold;
            var bar = new GameObject("Vol", typeof(RectTransform), typeof(Image)); bar.transform.SetParent(row, false);
            var bi = bar.GetComponent<Image>(); Rounded(bi, 3f); bi.color = new Color(0.22f, 0.13f, 0.06f, 0.9f);
            var le = bar.AddComponent<LayoutElement>(); le.preferredWidth = i == 0 ? 260 : 170; le.preferredHeight = 24;
            var f = new GameObject("Fill", typeof(RectTransform), typeof(Image)); f.transform.SetParent(bar.transform, false);
            var fi = f.GetComponent<Image>(); Rounded(fi, 3.5f); fi.color = new Color(0.86f, 0.66f, 0.28f); fi.raycastTarget = false;
            var fr = (RectTransform)f.transform; fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Vol.Get(i), 1); fr.offsetMin = new Vector2(3, 3); fr.offsetMax = new Vector2(-3, -3);
            _raw = true; var v = Label(row, "", 23, Color.white, TextAnchor.MiddleLeft, 44, 66); _raw = false; ((LocText)v).NoTranslate = true;
            var vb = bar.AddComponent<VolBar>(); vb.Index = i; vb.Fill = fr; vb.Value = v;
        }

        void RefreshSettings() {
            var vr = VoiceRoom.I;
            RefreshGfx();
            var ml = MicLabel(); if (_micName.text != ml) _micName.text = ml;
            float lv = vr != null && !vr.Muted ? Mathf.Clamp01(vr.MicInput * 6f) : 0f;
            var fr = _meter.rectTransform; fr.anchorMax = new Vector2(Mathf.Lerp(fr.anchorMax.x, lv, 0.35f), 1);
            _meter.color = Color.Lerp(new Color(0.40f, 0.72f, 0.30f), new Color(0.80f, 0.22f, 0.12f), Mathf.InverseLerp(0.55f, 0.95f, fr.anchorMax.x));
            _micMute.text = vr != null && vr.Muted ? "Muted" : "Mic on";
            var vn = CamView.Names[Mathf.Clamp(CamView.View, 0, CamView.Names.Length - 1)]; if (_viewName.text != vn) _viewName.text = vn;
            var me = vr != null ? vr.MyVideo : null;   // your own character, live, mouth moving as you talk
            _meInset.texture = me; _meInset.enabled = me != null;
            var main = Camera.main;
            if (main != null && CamView.HasEye) {   // an example of the chosen view, rendered live from your seat (also behind the start menu)
                if (_pvCam == null) {
                    _pvRt = new RenderTexture(416, 312, 24) { antiAliasing = 2 };
                    _pvCam = new GameObject("ViewPreview").AddComponent<Camera>(); _pvCam.enabled = false;
                }
                _pvCam.CopyFrom(main); _pvCam.enabled = false; _pvCam.targetTexture = _pvRt;
                CamView.Target(CamView.View, CamView.EyePos, CamView.EyeRot, out var pp, out var pq);
                _pvCam.transform.SetPositionAndRotation(pp, pq);
                if (Time.frameCount % 2 == 0 || _preview.texture != _pvRt) _pvCam.Render();
                _preview.texture = _pvRt; _preview.enabled = true; _camState.text = "";
            } else {
                _preview.texture = me; _preview.enabled = me != null; _meInset.enabled = false;
                _camState.text = me != null ? "" : Loc.T("Shown during a game");
            }
        }
    }
}
