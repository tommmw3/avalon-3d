using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// Online play screens: your name, create a room or join one by code, and the room itself (who is in, which seat,
    /// how many seats, start). While playing online a small badge shows the room code and the connection.
    public partial class GameUI
    {
        GameObject _lobby;
        Text _lobbyCode, _lobbyStatus, _lobbyCount, _netBadge, _netNotice;
        Button _lobbyStart, _lobbyDone; GameObject _lobbyHostRow;
        readonly Text[] _seatName = new Text[10]; readonly GameObject[] _seatRow = new GameObject[10], _seatKick = new GameObject[10];
        InputField _nameField, _codeField;

        InputField TextBox(Transform parent, string placeholder, float w, float h = 56) {
            var go = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(InputField)); go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>(); img.color = new Color(1f, 0.97f, 0.9f, 0.95f); Rounded(img, 2.4f);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = w; le.preferredHeight = h;
            _raw = true;
            var t = Label(go.transform, "", (int)(h * 0.42f), new Color(.18f, .11f, .05f), TextAnchor.MiddleLeft, h); Stretch(t.rectTransform, 12); t.supportRichText = false; ((LocText)t).NoTranslate = true;
            var ph = Label(go.transform, placeholder, (int)(h * 0.40f), new Color(.35f, .27f, .2f, .55f), TextAnchor.MiddleLeft, h); Stretch(ph.rectTransform, 12); ph.fontStyle = FontStyle.Italic;
            _raw = false;
            var f = go.GetComponent<InputField>(); f.textComponent = t; f.placeholder = ph; f.lineType = InputField.LineType.SingleLine;
            return f;
        }

        /// The online part of the start menu (under the player count).
        void BuildOnlineMenu(RectTransform col) {
            var ns = NetSession.Ensure();
            var r1 = Row(col, 14, 58);
            Label(r1, "Your name", 24, Color.white, TextAnchor.MiddleRight, 56, 150);
            _nameField = TextBox(r1, "Your name", 300); _nameField.characterLimit = 16; _nameField.text = ns.MyName;
            _nameField.onEndEdit.AddListener(v => { ns.MyName = NetSession.Clean(v); _nameField.text = ns.MyName; PlayerPrefs.SetString("avalon.name", ns.MyName); });
            var r2 = Row(col, 14, 62);
            Button(r2, "Create online room", () => { SyncName(); ns.Host(); ns.SetPlayers(MenuPlayers); ShowLobby(); }, 290, true, 58);
            _codeField = TextBox(r2, "Room code", 170); _codeField.characterLimit = 5;
            Button(r2, "Join", () => { SyncName(); if (_codeField.text.Trim().Length == 5) { ns.Join(_codeField.text); ShowLobby(); } }, 120, false, 58);
            _netNotice = Label(col, "", 22, new Color(1f, 0.72f, 0.55f), TextAnchor.MiddleCenter, 30);
        }

        void SyncName() { var ns = NetSession.Ensure(); ns.MyName = NetSession.Clean(_nameField.text); PlayerPrefs.SetString("avalon.name", ns.MyName); }

        void BuildLobby() {
            _lobby = Panel(transform, "Lobby", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 880), new Color(0.05f, 0.05f, 0.07f, 0.92f));
            var col = Column(_lobby.transform, 10, 34);
            Label(col, "Online room", 30, new Color(.85f, .85f, .85f), TextAnchor.MiddleCenter, 40);
            var cr = Row(col, 16, 84);
            _lobbyCode = Label(cr, "", 72, Gold, TextAnchor.MiddleCenter, 84, 300);
            Button(cr, "Copy code", () => GUIUtility.systemCopyBuffer = NetSession.I != null ? NetSession.I.Code : "", 190, false, 54);
            _lobbyStatus = Label(col, "", 22, new Color(.8f, .8f, .82f), TextAnchor.MiddleCenter, 34);
            // one row per seat; the host gets "Kick" and a 15 minute timeout on everyone else's row
            for (int i = 0; i < 10; i++) {
                var sr = Row(col, 10, 40); _seatRow[i] = sr.gameObject;
                _raw = true; var num = Label(sr, (i + 1).ToString(), 22, Gold, TextAnchor.MiddleCenter, 40, 44); _raw = false; num.fontStyle = FontStyle.Bold;
                _seatName[i] = Label(sr, "", 23, Color.white, TextAnchor.MiddleLeft, 40, 430);
                var kr = new GameObject("Kick", typeof(RectTransform), typeof(HorizontalLayoutGroup)); kr.transform.SetParent(sr, false);
                var kh = kr.GetComponent<HorizontalLayoutGroup>(); kh.spacing = 8; kh.childForceExpandWidth = kh.childForceExpandHeight = false; kh.childAlignment = TextAnchor.MiddleCenter;
                kr.AddComponent<LayoutElement>().preferredWidth = 230; _seatKick[i] = kr;
                int seat = i;
                Button(kr.transform, "Kick", () => KickSeat(seat, false), 100, false, 38);
                Button(kr.transform, "15 min", () => KickSeat(seat, true), 110, false, 38);
            }
            var hr = Row(col, 16, 64); _lobbyHostRow = hr.gameObject;
            Label(hr, "Seats", 26, Color.white, TextAnchor.MiddleRight, 60, 110);
            Button(hr, "−", () => NetSession.I?.SetPlayers(NetSession.I.Players - 1), 70, false);
            _lobbyCount = Label(hr, "5", 34, Gold, TextAnchor.MiddleCenter, 60, 70);
            Button(hr, "+", () => NetSession.I?.SetPlayers(NetSession.I.Players + 1), 70, false);
            var br = Row(col, 20, 70);
            _lobbyStart = Button(br, "Start game", () => NetSession.I?.HostStartGame(), 300, true, 66);
            Button(br, "Leave room", () => { NetSession.I?.Leave(); HideLobby(); _menu.SetActive(true); }, 240, false, 66);
            _lobbyDone = Button(br, "Done", HideLobby, 160, false, 66);
            _lobby.SetActive(false);

            // in game the room badge opens the room list (the host can remove or time out players from there)
            var badge = Panel(_hud.transform, "NetBadge", new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 24), new Vector2(430, 44), Dark);
            _raw = true; _netBadge = Label(badge.transform, "", 20, Cream, TextAnchor.MiddleLeft, 44); Stretch(_netBadge.rectTransform, 14); _raw = false;
            badge.GetComponent<Image>().raycastTarget = true;
            badge.AddComponent<Button>().onClick.AddListener(() => { if (_lobby.activeSelf) HideLobby(); else _lobby.SetActive(true); });
        }

        void ShowLobby() { _menu.SetActive(false); _lobby.SetActive(true); }

        void KickSeat(int seat, bool timeout) {
            var ns = NetSession.I; if (ns == null) return;
            var m = ns.Members.FirstOrDefault(x => x.Seat == seat);
            if (m != null) ns.Kick(m.Cid, timeout);
        }
        public void HideLobby() { if (_lobby != null) _lobby.SetActive(false); }

        /// Keeps the room screen and the in-game badge current; returns true while the room screen is up.
        bool RefreshOnline() {
            var ns = NetSession.I;
            bool inRoom = NetSession.InRoom;
            if (_netNotice != null) _netNotice.text = !inRoom && ns != null ? ns.Status : "";
            if (!inRoom && ns != null && ns.Status != "" && !_menu.activeSelf && GameController.I != null && GameController.I.Remote) {
                HideLobby(); _menu.SetActive(true);   // removed by the host: back to the start menu with the reason
            }
            if (inRoom && !ns.InGame && !_lobby.activeSelf && (_menu.activeSelf || GameController.I == null || GameController.I.Game == null)) ShowLobby();
            if (!inRoom && _lobby.activeSelf) { HideLobby(); _menu.SetActive(true); }
            _netBadge.transform.parent.gameObject.SetActive(inRoom && ns.InGame);
            if (inRoom && ns.InGame) {
                int people = ns.Members.Count(m => m.Online);
                _netBadge.text = $"Online room {ns.Code}  ·  {people} {(people == 1 ? "person" : "people")}" + (ns.Status != "Playing" ? "  ·  " + ns.Status : "");
            }
            if (!_lobby.activeSelf) return false;
            bool host = ns.Mode == NetSession.Kind.Host;
            _lobbyCode.text = ns.Code;
            _lobbyStatus.text = ns.Status;
            _lobbyCount.text = ns.Players.ToString();
            _lobbyHostRow.SetActive(host && !ns.InGame);
            _lobbyStart.gameObject.SetActive(host && !ns.InGame);
            _lobbyDone.gameObject.SetActive(ns.InGame);
            for (int s = 0; s < 10; s++) {
                bool used = s < ns.Players; if (_seatRow[s].activeSelf != used) _seatRow[s].SetActive(used);
                if (!used) continue;
                var m = ns.Members.FirstOrDefault(x => x.Seat == s);
                _seatName[s].text = m == null ? "<color=#8a7458>computer player until someone joins</color>"
                           : m.Name + (m.Cid == ns.MyCid ? "  (you)" : "") + (s == 0 ? "  · host" : "") + (m.Online ? "" : "  · away");
                bool canKick = host && m != null && m.Cid != ns.MyCid && (m.Online || !ns.InGame);
                if (_seatKick[s].activeSelf != canKick) _seatKick[s].SetActive(canKick);
            }
            return !ns.InGame;
        }
    }
}
