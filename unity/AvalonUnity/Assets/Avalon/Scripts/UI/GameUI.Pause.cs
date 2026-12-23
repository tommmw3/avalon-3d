#nullable disable
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// The volume of each kind of sound, kept between games.
    public static class Vol
    {
        public static readonly string[] Keys = { "master", "chat", "voices", "fx", "street" };
        public static readonly string[] Names = { "Master", "Voice chat", "Character voices", "Table and effects", "Street noise" };
        static float[] _v;
        static void Load() {
            if (_v != null) return;
            _v = new float[Keys.Length];
            for (int i = 0; i < Keys.Length; i++) _v[i] = PlayerPrefs.GetFloat("avalon.vol." + Keys[i], i == 4 ? 0.7f : 1f);
            AudioListener.volume = _v[0];
        }
        public static float Get(int i) { Load(); return _v[i]; }
        public static void Set(int i, float v) {
            Load(); _v[i] = Mathf.Clamp01(v); PlayerPrefs.SetFloat("avalon.vol." + Keys[i], _v[i]); PlayerPrefs.Save();
            if (i == 0) AudioListener.volume = _v[0];
        }
        public static float Chat => Get(1);
        public static float Voices => Get(2);
        public static float Fx => Get(3);
        public static float Street => Get(4);
    }

    /// A volume bar you click or drag along.
    public class VolBar : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public int Index; public RectTransform Fill; public Text Value;
        void Update() {
            float v = Vol.Get(Index); Fill.anchorMax = new Vector2(v, 1);
            if (Value) { var s = Mathf.RoundToInt(v * 100) + "%"; if (Value.text != s) Value.text = s; }
        }
        public void OnPointerDown(PointerEventData e) => Pick(e);
        public void OnDrag(PointerEventData e) => Pick(e);
        void Pick(PointerEventData e) {
            var rt = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp))
                Vol.Set(Index, Mathf.Round(Mathf.InverseLerp(rt.rect.xMin + 6, rt.rect.xMax - 6, lp.x) * 20f) / 20f);
        }
    }

    /// The menu Esc opens: carry on, settings, privacy policy, credits, and leaving (asked twice).
    public partial class GameUI
    {
        GameObject _pause, _confirm, _info; Text _infoTitle, _infoBody, _leaveLabel, _confirmBody;
        bool InGameNow => ((GameController.I != null && GameController.I.Game != null) || IsleTable.I != null || WordTable.I != null || MiniTable.I != null) && _menu != null && !_menu.activeSelf;
        public const string Privacy = "Last updated: 14 December 2026\n\n1. About this policy\nAvalon is a free game made by Tom Kodner. This policy explains what the game does with your information.\n\n2. What stays on your computer\nYour player name, language, microphone choice, volume levels and other settings are saved only on this computer. Uninstalling the game removes them.\n\n3. Microphone\nThe microphone is used only to move your character's mouth and, in an online room, to show the other players how loud you are. Your voice is never recorded, saved or sent anywhere.\n\n4. Camera\nIf you use hand tracking, the camera picture is processed on this computer only. It is never recorded, saved or sent anywhere.\n\n5. Online rooms\nWhen you play online, your player name, your seat and your moves are sent to the other players in the room through a free public message server (broker.hivemq.com or broker.emqx.io). These messages are not encrypted, so do not use your full real name or any private details as your player name. The game keeps nothing after the room closes.\n\n6. No accounts, ads or tracking\nThe game has no accounts, no advertising, no analytics and no crash reporting. Your information is never sold or shared.\n\n7. Children\nThe game asks for no personal information. Younger players should play online only with a parent's permission.\n\n8. Changes\nIf this policy changes, the new version will appear here with a new date.";
        const string CreditsText = "Avalon\nCreated by Tom Kodner: game design and programming.\nWritten in C# with the Unity 6 engine.\n\n3D models (Sketchfab, Creative Commons Attribution 4.0):\nRoom: \"Modern Dining Room\" by dylanheyes\nCity: \"City at night low poly skyscrapers\" by dasy444, \"CCity Building Set 1\" by Neberkenezer\nRabbit, bull, crocodile and rooster: \"Rabbit Man Warrior\", \"Stylized Epic Bull Man Warrior\", \"Alligator Man\", \"Legendary Chicken Warrior\" by Jungle Jim\nFox: \"DefectiveFox\" by DefectiveFox    Toad: \"Toad Warrior\" by SmugglersStudio\nCat: \"Cat cartoon cute\" by OSCAR CREATIVO    Eagle: \"Avian Wind-female\" by milakpro\nTiger: \"Tiger Ranger\" by theamazingdonovan207    Orc: \"Orc Warrior\" by SamThePie\nAnt: \"Rigged Stylized Green Ant Character\" by HayqArt    Bear: \"A bear character\" by Hamdoon-Animation\nMap: \"Old Map 3D Model\" by Johana-PS\nStreet cars: \"Generic passenger car pack\" and \"Generic civil service vehicles pack\" by Comrade1280\nTable sounds: Kenney \"Casino audio\" and \"Interface sounds\" (CC0)\n\nChairs: Poly Haven (CC0). Hands: made with MakeHuman/MPFB.\nCard paintings: made with Stable Diffusion XL. Bot voices: Windows speech.\nCard bending: based on Deform by Keenan Woodall (MIT licence).\nFonts: EB Garamond, David Libre, Shippori Mincho, Nanum Myeongjo, ZCOOL XiaoWei (SIL Open Font License).\n\nBased on the board game The Resistance: Avalon by Don Eskridge.";

        GameObject Sheet(string name, string title, Vector2 size, out RectTransform col, out Text titleText) {
            var p = Panel(transform, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -24), size, new Color(0.05f, 0.05f, 0.07f, 0.96f));
            var rim = new GameObject("Rim", typeof(RectTransform), typeof(Image)); rim.transform.SetParent(p.transform, false);
            Stretch((RectTransform)rim.transform, -10); Skin(rim.GetComponent<Image>(), Frame, 1.1f); rim.GetComponent<Image>().raycastTarget = false;
            col = Column(p.transform, 14, 58); col.GetComponent<VerticalLayoutGroup>().padding.top = 104;
            var rib = new GameObject("Ribbon", typeof(RectTransform), typeof(Image)); rib.transform.SetParent(p.transform, false);
            var rr = (RectTransform)rib.transform; rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 1f); rr.anchoredPosition = new Vector2(0, 50); rr.sizeDelta = new Vector2(Mathf.Min(720, size.x - 40), 124);
            Skin(rib.GetComponent<Image>(), Ribbon, 1f); rib.GetComponent<Image>().raycastTarget = false; Depth(rib, 0.55f);
            _raw = true; titleText = Label(rib.transform, title, 50, InkHead, TextAnchor.MiddleCenter, 0); _raw = false;
            titleText.fontStyle = FontStyle.Bold; var ttr = titleText.rectTransform; Stretch(ttr); ttr.offsetMin = new Vector2(0, 14); ttr.offsetMax = new Vector2(0, -6);
            p.SetActive(false);
            return p;
        }

        void BuildPause() {
            _pause = Sheet("Pause", "Paused", new Vector2(700, 800), out var col, out _);
            Button(Row(col, 0, 78), "Resume", () => ShowPause(false), 470, true, 72);
            Button(Row(col, 0, 78), "Settings", () => { ShowPause(false); ShowSettings(true); }, 470, false, 72);
            Button(Row(col, 0, 78), "Privacy policy", () => ShowInfo("Privacy policy", Privacy, false), 470, false, 72);
            Button(Row(col, 0, 78), "Credits", () => ShowInfo("Credits", CreditsText, true), 470, false, 72);
            Rule(col, 0.3f);
            _leaveLabel = Button(Row(col, 0, 78), "Leave game", () => ShowConfirm(true), 470, false, 72).GetComponentInChildren<Text>();
            var hint = Label(col, "Press Esc to come back to the game", 22, Color.white, TextAnchor.MiddleCenter, 40); hint.fontStyle = FontStyle.Italic;

            _confirm = Sheet("LeaveConfirm", "Are you sure?", new Vector2(860, 470), out var cc, out _);
            _confirmBody = Label(cc, "", 29, Color.white, TextAnchor.MiddleCenter, 130);
            var br = Row(cc, 26, 78);
            Button(br, "Yes, leave", DoLeave, 300, true, 72);
            Button(br, "Stay", () => ShowConfirm(false), 300, false, 72);

            _info = Sheet("Info", "", new Vector2(1240, 920), out var ic, out _infoTitle);
            _infoBody = Label(ic, "", 23, Color.white, TextAnchor.UpperLeft, 660);
            _infoBody.lineSpacing = 1.1f;
            Button(Row(ic, 0, 78), "Back", () => { _info.SetActive(false); _pause.SetActive(true); ScrimTick(); }, 300, true, 72);
        }

        public void ShowPause(bool on) {
            _pause.SetActive(on); if (!on) { _confirm.SetActive(false); _info.SetActive(false); }
            _leaveLabel.text = InGameNow ? "Leave game" : "Quit to desktop";
            _pause.transform.SetAsLastSibling(); ScrimTick();
        }
        public void ShowConfirm(bool on) {
            _confirm.SetActive(on); _pause.SetActive(!on);
            _confirmBody.text = (InGameNow ? "You leave the table and go back to the main menu. This game ends for you." : "The game closes.");
            _confirm.transform.SetAsLastSibling(); ScrimTick();
        }
        public void ShowCredits() => ShowInfo("Credits", CreditsText, true);
        void ShowInfo(string title, string body, bool raw) {
            _pause.SetActive(false); _info.SetActive(true); _info.transform.SetAsLastSibling();
            _infoTitle.text = title;
            var lt = (LocText)_infoBody; lt.NoTranslate = raw; _infoBody.text = body; lt.Relocalize();
            _infoBody.fontSize = raw ? 22 : 30; _infoBody.resizeTextForBestFit = true; _infoBody.resizeTextMinSize = 14; _infoBody.resizeTextMaxSize = raw ? 30 : 30; _infoBody.verticalOverflow = VerticalWrapMode.Truncate; ScrimTick();   // long texts shrink to fit the sheet
        }
        void DoLeave() {
            bool game = InGameNow; ShowPause(false);
            if (!game) { Application.Quit(); return; }
            NetSession.I?.Leave(); _menu.SetActive(true);
        }
        bool PauseOpen => _pause != null && (_pause.activeSelf || _confirm.activeSelf || _info.activeSelf);
        void EscPressed() {
            if (_confirm.activeSelf) ShowConfirm(false);
            else if (_info.activeSelf) { _info.SetActive(false); _pause.SetActive(true); ScrimTick(); }
            else if (_settings.activeSelf) { ShowSettings(false); ShowPause(true); }
            else ShowPause(!_pause.activeSelf);
        }
    }
}
