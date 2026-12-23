using System.Linq;
using System.Text;
using Avalon.Core;


using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// Your name (asked once, then remembered), the "this is your card" reveal after the deal,
    /// the banner that narrates what happens on the table, and the skippable rules trailer.
    public partial class GameUI
    {
        public static bool Trailer;
        /// A full panel (settings or the reveal) is up: voice captions step aside so they never sit on its buttons.
        public static bool Covering => I && ((I._settings && I._settings.activeSelf) || (I._reveal && I._reveal.activeSelf) || (I._hist && I._hist.activeSelf && !I._histHeld));
        GameObject _namePanel, _reveal, _bannerGo, _capGo, _hiddenHands;
        Text _revHead, _bannerT, _capT, _revTitle, _revSide, _revBody, _menuName;
        RawImage _revArt;
        InputField _nameIn;
        bool _nameFirst, _camInit;
        float _trailerT0, _overAt = -1;
        Vector3 _camPos;
        FirstPersonSeat _seatOff;

        void BuildShow() {
            // banner under the prompt: what just happened on the table
            _bannerGo = Panel(_hud.transform, "Banner", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -134), new Vector2(1180, 92), Dark);
            _bannerT = Label(_bannerGo.transform, "", 27, InkC, TextAnchor.MiddleCenter, 92); Stretch(_bannerT.rectTransform, 10);

            BuildReveal();
            _reveal.SetActive(false);

            // trailer: caption at the bottom and a skip button
            _capGo = Panel(transform, "Caption", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(1400, 130), Dark);
            _capT = Label(_capGo.transform, "", 34, InkC, TextAnchor.MiddleCenter, 130); Stretch(_capT.rectTransform, 16);
            var skipBox = Panel(_capGo.transform, "Skip", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, 80), new Vector2(260, 70), new Color(1, 1, 1, 0));
            var sr = Row(skipBox.transform, 0, 66); Stretch(sr);
            Button(sr, "Skip (Esc)", EndTrailer, 240, false, 62);
            _capGo.SetActive(false);

            // your name: asked on the first start, kept in PlayerPrefs
            _namePanel = Panel(transform, "Name", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780, 440), Dark);
            var nc = Column(_namePanel.transform, 16, 34);
            Label(nc, "Welcome to Avalon", 54, InkHead, TextAnchor.MiddleCenter, 72);
            Label(nc, "Your name at the table", 24, InkC, TextAnchor.MiddleCenter, 60);
            var ir = Row(nc, 0, 66); _nameIn = TextBox(ir, "Your name", 460, 64); _nameIn.characterLimit = 16;
            var cr = Row(nc, 0, 66); Button(cr, "Continue", SaveName, 300, true, 66);
            _namePanel.SetActive(false);
            if (ShowMenu && !PlayerPrefs.HasKey("avalon.name")) ShowNamePanel(true);
        }

        void ShowNamePanel(bool first) {
            _nameFirst = first;
            _nameIn.text = PlayerPrefs.HasKey("avalon.name") ? PlayerPrefs.GetString("avalon.name") : "";
            _namePanel.SetActive(true); _namePanel.transform.SetAsLastSibling();
        }
        /// test hook: type a name into the name box
        public void TypeName(string s) { if (_nameIn) _nameIn.text = s; }

        void SaveName() {
            var ns = NetSession.Ensure();
            var name = NetSession.Clean(_nameIn.text);
            if (string.IsNullOrWhiteSpace(name)) return;
            ns.MyName = name; PlayerPrefs.SetString("avalon.name", name); PlayerPrefs.Save();
            if (_nameField) _nameField.text = name;
            _namePanel.SetActive(false);
            if (_nameFirst) StartTrailer();   // first time: show how the game is played
        }

        // ---------------- rules trailer: a whole game played by the computer, narrated, skippable
        void StartTrailer() {
            if (Bootstrap.I == null) return;
            _menu.SetActive(false); _namePanel.SetActive(false);
            Trailer = true; TableShow.AutoAck = true; TableShow.Speed = 1.3f;
            _trailerT0 = Time.time; _overAt = -1; _camInit = false;
            Bootstrap.I.Begin(5);
        }

        void EndTrailer() {
            if (!Trailer) return;
            Trailer = false; TableShow.AutoAck = false; TableShow.Speed = 1f;
            if (GameController.I) GameController.I.enabled = false;
            if (TableShow.I) TableShow.I.enabled = false;
            if (_hiddenHands) _hiddenHands.SetActive(true);
            if (_seatOff) _seatOff.enabled = true;
            _capGo.SetActive(false); _reveal.SetActive(false); _menu.SetActive(true);
        }

        void RefreshShow(GameController gc, bool playing) {
            var ts = TableShow.I;
            string b = playing && ts != null ? ts.Banner : "";
            if (_bannerGo.activeSelf) _bannerGo.SetActive(false);   // the HUD ribbon shows the banner now

            bool rev = playing && ts != null && (ts.Now == TableShow.Stage.Reveal || (_peek && !Trailer));
            if (rev && !_reveal.activeSelf) { FillReveal(gc); _reveal.transform.SetAsLastSibling(); }
            if (_reveal.activeSelf != rev) _reveal.SetActive(rev);
            if (rev) AnimateReveal();

            if (_capGo.activeSelf != Trailer) _capGo.SetActive(Trailer);
            if (Trailer) TrailerTick(gc, ts);
        }

        // ------------------------------------------------------------------ the reveal
        // A dark stage, your card flipping in with a glow in your team's colour, the name in big gold letters,
        // a team banner, one line on your power and the players you know as coloured chips.
        RectTransform _revCard, _revGlowRt, _revKnow, _revBanner; Image _revGlow, _revBannerImg; Text _revBannerT, _revKnowHead, _revHint;
        CanvasGroup _revGroup; float _revT0;
        static Sprite _soft;
        static Sprite Soft {
            get {
                if (_soft) return _soft;
                const int S = 128; var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) {
                    float d = new Vector2(x - S / 2f + .5f, y - S / 2f + .5f).magnitude / (S / 2f);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2.2f)));
                }
                t.Apply(); return _soft = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(.5f, .5f));
            }
        }
        RectTransform Rt(string n, Transform parent, Vector2 pos, Vector2 size, params System.Type[] comps) {
            var go = new GameObject(n, comps); var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false); rt.anchoredPosition = pos; rt.sizeDelta = size; return rt;
        }
        Text RawLabel(Transform p, string text, int size, Color c, TextAnchor a, Vector2 pos, Vector2 box) {
            _raw = true; var t = Label(p, text, size, c, a, 0); _raw = false;
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); rt.anchoredPosition = pos; rt.sizeDelta = box;
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .85f); sh.effectDistance = new Vector2(2, -3);
            return t;
        }

        void BuildReveal() {
            var root = Rt("Reveal", transform, Vector2.zero, Vector2.zero, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            _reveal = root.gameObject; _revGroup = _reveal.GetComponent<CanvasGroup>();
            var bg = _reveal.GetComponent<Image>(); bg.color = new Color(0.015f, 0.015f, 0.03f, 0.93f);
            // a soft pool of light behind the card
            _revGlowRt = Rt("Glow", root, new Vector2(-330, 10), new Vector2(980, 1100), typeof(RectTransform), typeof(Image));
            _revGlow = _revGlowRt.GetComponent<Image>(); _revGlow.sprite = Soft; _revGlow.raycastTarget = false;
            // the card
            _revCard = Rt("Card", root, new Vector2(-330, 10), new Vector2(520, 728), typeof(RectTransform), typeof(Image));
            var frame = _revCard.GetComponent<Image>(); frame.color = new Color(0.86f, 0.69f, 0.32f); Rounded(frame, 1.6f); Depth(frame.gameObject, 0.7f);
            var art = Rt("Art", _revCard, Vector2.zero, new Vector2(-10, -10), typeof(RectTransform), typeof(RawImage));
            art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one; art.offsetMin = new Vector2(5, 5); art.offsetMax = new Vector2(-5, -5);
            _revArt = art.GetComponent<RawImage>();
            // the words, on the right
            const float X = 330;
            _revHead = RawLabel(root, "Your secret character", 30, new Color(1f, .94f, .8f, .85f), TextAnchor.MiddleCenter, new Vector2(X, 300), new Vector2(760, 50));
            _revTitle = RawLabel(root, "", 96, Gold, TextAnchor.MiddleCenter, new Vector2(X, 205), new Vector2(820, 130)); _revTitle.fontStyle = FontStyle.Bold;
            var ol = _revTitle.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(.25f, .14f, .03f, .9f); ol.effectDistance = new Vector2(2, -2);
            _revBanner = Rt("Team", root, new Vector2(X, 100), new Vector2(700, 64), typeof(RectTransform), typeof(Image));
            _revBannerImg = _revBanner.GetComponent<Image>(); Rounded(_revBannerImg, 3f);
            var bo = _revBanner.gameObject.AddComponent<Outline>(); bo.effectColor = new Color(0.86f, 0.69f, 0.32f, .9f); bo.effectDistance = new Vector2(2, -2);
            _revBannerT = RawLabel(_revBanner, "", 30, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(680, 60)); _revBannerT.fontStyle = FontStyle.Bold;
            _revSide = RawLabel(root, "", 28, new Color(1f, .94f, .8f), TextAnchor.MiddleCenter, new Vector2(X, 28), new Vector2(760, 50)); _revSide.gameObject.SetActive(false);
            _revBody = RawLabel(root, "", 32, new Color(1f, .94f, .8f), TextAnchor.MiddleCenter, new Vector2(X, 10), new Vector2(760, 100));
            _revKnowHead = RawLabel(root, "What you know", 30, Gold, TextAnchor.MiddleCenter, new Vector2(X, -85), new Vector2(760, 44));
            _revKnow = Rt("Know", root, new Vector2(X, -158), new Vector2(780, 90), typeof(RectTransform));
            var hl = _revKnow.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 14; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var br = Rt("Ok", root, new Vector2(X, -290), new Vector2(340, 74), typeof(RectTransform));
            var ok = Button(br, "Got it", () => { _peek = false; TableShow.I?.Ack(); }, 340, true, 74);
            var okr = ok.GetComponent<RectTransform>(); okr.anchorMin = okr.anchorMax = new Vector2(.5f, .5f); okr.anchoredPosition = Vector2.zero; okr.sizeDelta = new Vector2(340, 74);
            _revHint = RawLabel(root, "Click your card any time to see it again", 24, new Color(1f, .94f, .8f, .6f), TextAnchor.MiddleCenter, new Vector2(X, -360), new Vector2(760, 40));
            _revHint.fontStyle = FontStyle.Italic;
        }

        void KnowChip(string name, string tag, Color c) {
            var rt = Rt("Chip", _revKnow, Vector2.zero, Vector2.zero, typeof(RectTransform), typeof(Image));
            var img = rt.GetComponent<Image>(); img.color = new Color(c.r * .55f, c.g * .55f, c.b * .55f, .95f); Rounded(img, 2.6f);
            var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(2, -2);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(22, 22, 8, 8); v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;
            _raw = true;
            var n = Label(rt, name, 30, Color.white, TextAnchor.MiddleCenter, 40); n.fontStyle = FontStyle.Bold; n.horizontalOverflow = HorizontalWrapMode.Overflow;
            var t = Label(rt, tag, 19, new Color(1f, .9f, .8f, .85f), TextAnchor.MiddleCenter, 24); t.horizontalOverflow = HorizontalWrapMode.Overflow;
            _raw = false;
        }

        /// Flip-in and a slow breathing glow while the reveal is up.
        void AnimateReveal() {
            float t = Time.unscaledTime - _revT0;
            float k = Mathf.Clamp01(t / 0.55f), e = 1 - Mathf.Pow(1 - k, 3);
            float flip = Mathf.Abs(Mathf.Cos((1 - e) * Mathf.PI * 0.5f * 2f));             // card turns over once as it lands
            _revCard.localScale = new Vector3(Mathf.Lerp(0.2f, 1f, e) * Mathf.Max(0.04f, flip), Mathf.Lerp(0.2f, 1f, e), 1);
            _revCard.localRotation = Quaternion.Euler(0, 0, (1 - e) * -14f);
            _revGroup.alpha = Mathf.Clamp01(t / 0.25f);
            var c = _revGlow.color; c.a = Mathf.Clamp01(t / 0.6f) * (0.55f + 0.12f * Mathf.Sin(t * 2.2f)); _revGlow.color = c;
            _revGlowRt.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(t * 1.7f));
        }

        void FillReveal(GameController gc) {
            _revT0 = Time.unscaledTime;
            var g = gc.Game; int you = gc.HumanSeats.Count > 0 ? gc.HumanSeats[0] : 0;
            var role = g.Roles[you]; var v = g.ViewFor(you);
            bool good = RoleInfo.AlignmentOf(role) == Alignment.Good;
            CardFactory.ShowInUi(_revArt, CardFactory.RoleArt(role, you));
            string me = NetSession.I != null ? NetSession.I.MyName : "";
            _revHead.text = Trailer || string.IsNullOrEmpty(me) ? "Your secret character" : $"{me}, this is your secret character";
            _revTitle.text = Pretty(role);
            var tc = good ? Good : Evil;
            _revGlow.color = new Color(tc.r, tc.g, tc.b, 0);
            _revBannerImg.color = good ? new Color(0.12f, 0.27f, 0.58f, .97f) : new Color(0.50f, 0.09f, 0.08f, .97f);
            _revBannerT.text = good ? "Good: make three missions succeed" : "Evil: make three missions fail";
            _revSide.text = good ? "Good: make three missions succeed" : "Evil: make three missions fail";
            _revBody.text = Ability(role);
            foreach (Transform ch in _revKnow) Destroy(ch.gameObject);
            var evil = v.Seen.Where(s => s.hint == Knowledge.Hint.Evil).Select(s => GameController.NameOf(s.seat)).ToList();
            var mm = v.Seen.Where(s => s.hint == Knowledge.Hint.MerlinOrMorgana).Select(s => GameController.NameOf(s.seat)).ToList();
            foreach (var n in evil) KnowChip(n, "Evil", Evil);
            foreach (var n in mm) KnowChip(n, "Merlin or Morgana", new Color(0.62f, 0.42f, 0.95f));
            bool any = evil.Count + mm.Count > 0;
            _revKnowHead.text = any ? "What you know" : "You know no one. Watch the votes.";
            _revKnow.gameObject.SetActive(any);
            AnimateReveal();
        }

        static string Ability(Role r) => r switch {
            Role.Merlin => "You see evil (not Mordred). Stay hidden from the assassin.",
            Role.Percival => "You see Merlin and Morgana, but not which one is which.",
            Role.Assassin => "If good wins, name Merlin to steal it.",
            Role.Morgana => "Percival sees you as Merlin.",
            Role.Mordred => "Merlin cannot see you.",
            Role.Oberon => "Evil, but alone: no one knows you.",
            Role.MinionOfMordred => "You know the other evil players. Hide.",
            _ => "Find out who to trust.",
        };

        void TrailerTick(GameController gc, TableShow ts) {
            if (gc != null && gc.HumanSeats.Count > 0) gc.AutoSeats.Add(gc.HumanSeats[0]);
            var fh = FindAnyObjectByType<FirstPersonHands>(); if (fh) { _hiddenHands = fh.gameObject; _hiddenHands.SetActive(false); }
            var fs = FindAnyObjectByType<FirstPersonSeat>(); if (fs && fs.enabled) { fs.enabled = false; _seatOff = fs; }
            var g = gc != null ? gc.Game : null;
            string cap = ts == null || g == null ? "Avalon: the loyal servants of Arthur against the minions of Mordred" : ts.Now switch {
                TableShow.Stage.Waiting or TableShow.Stage.Shuffle => "Good against evil, around one table",
                TableShow.Stage.Deal => "Everyone gets one secret card",
                TableShow.Stage.Reveal => "Blue is good, red is evil",
                _ => g.Phase switch {
                    Phase.TeamProposal => "The leader picks the team" + (g.ConsecutiveRejects > 0 ? ". Five rejects and evil wins" : ""),
                    Phase.TeamVote => "Everyone votes, then all flip together",
                    Phase.Mission => "Good must play success. Evil may fail",
                    Phase.Assassination => "If the assassin finds Merlin, evil wins",
                    Phase.GameOver => (g.Winner == Winner.Good ? "Good wins this one" : "Evil wins this one") + ". Now it's your turn",
                    _ => ""
                }
            };
            if (ts != null && (ts.Banner.StartsWith("Mission ") || ts.Banner.StartsWith("Card ")))
                cap = "One fail sinks the mission. Three wins the game";
            if (_capT.text != cap) _capT.text = cap;
            if (g != null && g.Phase == Phase.GameOver) { if (_overAt < 0) _overAt = Time.time; if (Time.time - _overAt > 6f) EndTrailer(); }

            // camera: close on the deck while dealing, then a slow sweep over the whole table
            var cam = Camera.main; if (cam == null) return;
            bool close = ts == null || ts.Now == TableShow.Stage.Shuffle || ts.Now == TableShow.Stage.Deal || ts.Now == TableShow.Stage.Waiting;
            float t = Time.time - _trailerT0;
            Vector3 target = close ? new Vector3(0, 0, -0.17f) : new Vector3(0, -0.1f, 0.12f);
            float a = (close ? 0 : Mathf.Sin(t * 0.11f) * 32f) * Mathf.Deg2Rad;
            float R = close ? 0.62f : 2.05f, H = close ? 0.55f : 1.30f;
            var want = target + new Vector3(Mathf.Sin(a) * R, H, -Mathf.Cos(a) * R);
            _camPos = _camInit ? Vector3.Lerp(_camPos, want, 1 - Mathf.Exp(-1.5f * Time.deltaTime)) : want; _camInit = true;
            cam.transform.SetPositionAndRotation(_camPos, Quaternion.LookRotation(target - _camPos));
        }
    }
}
