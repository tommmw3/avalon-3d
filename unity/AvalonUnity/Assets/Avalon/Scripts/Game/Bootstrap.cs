using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// Spawns everything needed to play: the room and table, the game, the seat camera with hands, and the UI.
    /// The world is built at once so the start menu sits over the real table; Begin() (re)builds it for the chosen
    /// player count and starts the game.
    public class Bootstrap : MonoBehaviour
    {
        public static Bootstrap I;
        public int Players = 5;
        public int Seed = 42;
        public int HumanSeat = 0;
        public bool ShowMenu = true;
        public bool WoodTable = true;                 // the open box on a wooden table (false: the old sci-fi hangar)
        public CardBehaviour MyRoleCard;              // your face-down role card on the wooden table
        /// Harbor Isle (the island settling and trading game) on the same table instead of Avalon
        public static bool IsleMode, IsleBeginner = true, WordMode, WordParty;
        public static string MiniId;   /* one of the smaller table games (MiniTable), or null */

        readonly List<GameObject> _built = new();

        void Awake() {
            I = this;
            StartCoroutine(Boot());
        }
        /// The loading screen goes up first; the heavy build runs once it has been drawn, then the first frames of the
        /// new scene (shader and texture warm-up) render behind it before it fades away.
        System.Collections.IEnumerator Boot() {
            var ls = LoadingScreen.Show(); ls.Target(0.14f, 0);
            yield return null; yield return null;   // (no WaitForEndOfFrame: it never fires in batch mode)
            try { BuildAll(); } catch (System.Exception e) { Debug.LogException(e); }
            ls.Target(0.45f, 1); yield return null;
            float t0 = Time.realtimeSinceStartup, len = Application.isBatchMode ? 0.6f : 1.6f;
            while (Time.realtimeSinceStartup - t0 < len) {
                float k = (Time.realtimeSinceStartup - t0) / len;
                ls.Target(Mathf.Lerp(0.45f, 1f, k), k < 0.45f ? 1 : k < 0.92f ? 2 : 3);
                yield return null;
            }
            ls.Target(1f, 3); yield return new WaitForSecondsRealtime(Application.isBatchMode ? 0.05f : 0.3f);
            ls.FadeOut(Application.isBatchMode ? 0.15f : 0.6f);
        }
        void BuildAll() {
            Build(autoStart: !ShowMenu);
            var ui = new GameObject("UI").AddComponent<GameUI>();
            ui.ShowMenu = ShowMenu; ui.MenuPlayers = Players;
            if (!ShowMenu) ui.HideMenu();
            var room = new GameObject("VoiceRoom");             // video tiles + talking mouths + proximity voice
            room.AddComponent<VoiceRoom>(); new GameObject("SeatedBots").AddComponent<SeatedBots>();
            NetSession.FromArgs();
            PerfProbe.FromArgs();
        }

        /// Start a fresh game with this many players (rebuilds the seats if the count changed).
        public void BeginWords(int players, bool party) { IsleMode = false; WordMode = true; MiniId = null; WordParty = party; BeginNet(players, Random.Range(1, 1_000_000), 0); }
        public void Begin(int players) { IsleMode = false; WordMode = false; MiniId = null; BeginNet(players, Random.Range(1, 1_000_000), 0); }
        /// Start a Harbor Isle game for 3 or 4 players: beginner = the fixed starter island, otherwise a shuffled one.
        public void BeginIsle(int players, bool beginner) { IsleMode = true; WordMode = false; MiniId = null; IsleBeginner = beginner; BeginNet(players, Random.Range(1, 1_000_000), 0); }
        public void BeginMini(string id, int players) { IsleMode = false; WordMode = false; MiniId = id; BeginNet(players, Random.Range(1, 1_000_000), 0); }

        /// Start a game with a given seed and seat (online games: every player uses the host's seed).
        public void BeginNet(int players, int seed, int seat) {
            Players = players; Seed = seed; HumanSeat = seat; MyRoleCard = null;
            foreach (var go in _built) if (go != null) DestroyImmediate(go);
            _built.Clear();
            Build(autoStart: true);
        }

        void Update() {
            // Deal your role card in front of you once the game has roles (wooden-table mode).
            var gc = GameController.I;
            if (!WoodTable || MyRoleCard != null || gc == null || gc.Game == null || _tableRoot == null) return;
            if (TableShow.I != null && !TableShow.I.Dealt) return;   // the table show deals it first
            var go = CardFactory.Create(CardBehaviour.Kind.Role, "your role", Color.white, _tableRoot.transform,
                CardFactory.RoleArt(gc.Game.Roles[HumanSeat], HumanSeat));
            go.transform.SetPositionAndRotation(new Vector3(0.06f, TableShow.I != null ? 0.004f : 0.18f, -0.42f), Quaternion.Euler(0, 6f, 180f));   // dealt from above: it falls and lands face down
            MyRoleCard = go.GetComponent<CardBehaviour>();
            MyRoleCard.OwnerSeat = HumanSeat;
        }

        GameObject _tableRoot;
        void BuildWoodTable(bool autoStart) {
            SeatedBots.Fit(Players);   // the table and room grow for big games, before anything is laid on them
            _tableRoot = BoxTable.Build(); MyRoleCard = null;
            if (IsleMode || WordMode || MiniId != null) {   // only the bare table and its lamps: the Avalon box, boards and tokens go
                foreach (Transform c in _tableRoot.transform) if (c.name != "Table" && c.GetComponent<Light>() == null) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            } else new GameObject("TableShow").AddComponent<TableShow>().transform.SetParent(_tableRoot.transform, false);
            RoomEnv.Build(_tableRoot.transform);   // dining room around the table, river scene outside its window
            var cam = new GameObject("MainCamera").AddComponent<Camera>();
            cam.tag = "MainCamera"; cam.gameObject.AddComponent<AudioListener>(); cam.gameObject.AddComponent<Glow>(); cam.gameObject.AddComponent<CamView>();
            cam.fieldOfView = 56f; cam.nearClipPlane = 0.02f; cam.cullingMask &= ~(1 << VoiceRoom.StudioLayer);
            cam.clearFlags = CameraClearFlags.Skybox; cam.farClipPlane = 200f;
            cam.transform.position = new Vector3(0f, 0.60f, -0.90f);   // seated right at the near edge (eyes ~1.25 m off the floor), close to the board
            GameObject gcGO;
            if (MiniId != null) {
                gcGO = new GameObject("MiniTable");
                var info = MiniTable.Find(MiniId);
                info.Make(gcGO).Begin(info, Players, Seed, _tableRoot.transform);
            } else if (WordMode) {
                gcGO = new GameObject("WordTable");
                gcGO.AddComponent<WordTable>().Begin(Players, WordParty, Seed, _tableRoot.transform);
            } else if (IsleMode) {
                gcGO = new GameObject("IsleTable");
                gcGO.AddComponent<IsleTable>().Begin(Players, IsleBeginner, Seed, _tableRoot.transform);
            } else {
                gcGO = new GameObject("GameController");
                var gc = gcGO.AddComponent<GameController>();
                gc.PlayerCount = Players; gc.Seed = Seed; gc.AutoStart = autoStart;
                gc.HumanSeats = new List<int> { HumanSeat };
                NetSession.I?.Configure(gc);
            }
            var fp = new GameObject("Player").AddComponent<FirstPersonSeat>();
            fp.StartPitch = MiniId != null ? 44f : IsleMode ? 36f : WordMode ? 40f : 42f; fp.Fov = 56f;   // close and focused on the table, like a photo of a game in progress
            var hands = new GameObject("Hands").AddComponent<FirstPersonHands>();
            hands.transform.SetParent(fp.transform);
            hands.Cam = cam; hands.TableY = 0f;
            _built.Add(_tableRoot); _built.Add(cam.gameObject); _built.Add(gcGO); _built.Add(fp.gameObject);
        }

        void Build(bool autoStart) {
            if (WoodTable) { BuildWoodTable(autoStart); return; }
            // Order: SceneBuilder → GameController → TablePresenter → FirstPersonSeat
            var scene = new GameObject("Scene").AddComponent<SceneBuilder>();
            scene.SeatsToPlace = Players;
            scene.HumanSeat = HumanSeat;

            var gcGO = new GameObject("GameController");
            var gc = gcGO.AddComponent<GameController>();
            gc.PlayerCount = Players;
            gc.Seed = Seed;
            gc.AutoStart = autoStart;
            gc.HumanSeats = new List<int> { HumanSeat };
            NetSession.I?.Configure(gc);

            var presenter = gcGO.AddComponent<TablePresenter>();
            presenter.Scene = scene;

            var fp = new GameObject("Player").AddComponent<FirstPersonSeat>();
            fp.Scene = scene;

            var hands = new GameObject("Hands").AddComponent<FirstPersonHands>();
            hands.transform.SetParent(fp.transform);

            _built.Add(scene.gameObject); _built.Add(gcGO); _built.Add(fp.gameObject);
        }
    }
}
