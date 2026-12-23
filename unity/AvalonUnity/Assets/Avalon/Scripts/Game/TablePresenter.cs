using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Avalon.Core;

namespace Avalon.Game
{
    /// Spawns and moves physical cards/tokens on the table in response to game state changes.
    /// Each seat gets a vote-card pair and a mission-card pair; a leader-token moves to the leader.
    [RequireComponent(typeof(GameController))]
    public class TablePresenter : MonoBehaviour
    {
        public SceneBuilder? Scene;
        public float TableHeight = 0.78f;

        readonly Dictionary<int, GameObject> _voteApprove = new();
        readonly Dictionary<int, GameObject> _voteReject = new();
        readonly Dictionary<int, GameObject> _missionSuccess = new();
        readonly Dictionary<int, GameObject> _missionFail = new();
        GameObject? _leaderToken;
        readonly List<GameObject> _missionTrack = new();
        Phase _lastObserved;

        void Start() {
            if (Scene == null) Scene = FindObjectOfType<SceneBuilder>();
            if (Scene != null) TableHeight = Scene.TableHeight;
            SpawnPerSeatCards();
            SpawnLeaderToken();
            SpawnMissionTrack();
        }

        void Update() {
            var gc = GameController.I;
            if (gc?.Game == null) return;

            if (gc.Game.Phase != _lastObserved) {
                _lastObserved = gc.Game.Phase;
                OnPhaseChanged();
            }
            MoveLeaderToken();
            if (!_rolesSpawned) { _rolesSpawned = true; SpawnRoleCards(gc.Game); }
        }

        bool _rolesSpawned;
        public readonly Dictionary<int, CardBehaviour> RoleCards = new();
        /// Every seat gets its secret role card face down in front of it; yours is the one you pick up and peek at.
        void SpawnRoleCards(Avalon.Core.Game game) {
            if (Scene == null) return;
            for (int i = 0; i < Scene.Seats.Count && i < game.PlayerCount; i++) {
                var seat = Scene.Seats[i];
                var toward = -seat.position; toward.y = 0; toward.Normalize();
                var side = Vector3.Cross(Vector3.up, toward);
                var go = CardFactory.Create(CardBehaviour.Kind.Role, $"Role_{i}", Color.white, transform, CardFactory.RoleArt(game.Roles[i], i));
                go.transform.position = new Vector3(0, TableHeight + 0.004f, 0) - toward * (Scene.TableRadius - 0.22f) - side * 0.12f;
                go.transform.rotation = Quaternion.LookRotation(toward, Vector3.up) * Quaternion.AngleAxis(180f, Vector3.forward);
                var cb = go.GetComponent<CardBehaviour>(); cb.OwnerSeat = i; RoleCards[i] = cb;
            }
        }

        void SpawnPerSeatCards() {
            if (Scene == null) return;
            for (int i = 0; i < Scene.Seats.Count; i++) {
                var seat = Scene.Seats[i];
                var seatOrigin = new Vector3(seat.position.x, TableHeight + 0.0006f, seat.position.z);
                var toward = (new Vector3(0, TableHeight, 0) - seat.position); toward.y = 0; toward.Normalize();
                var side = Vector3.Cross(Vector3.up, toward);
                seatOrigin = new Vector3(0, TableHeight + 0.003f, 0) - toward * (Scene.TableRadius + 0.10f);   // measured from the table rim, so the cards land on the table
                // long side pointing away from the player, painted side down (rolled 180 about the long axis)
                var faceDown = Quaternion.LookRotation(toward, Vector3.up) * Quaternion.AngleAxis(180f, Vector3.forward);

                var approve = CardFactory.Create(CardBehaviour.Kind.VoteApprove, $"Approve_{i}",
                                  CardFactory.ColorFor(CardBehaviour.Kind.VoteApprove), transform);
                approve.transform.position = seatOrigin + toward * 0.34f + side * 0.045f;
                approve.transform.rotation = faceDown; _voteApprove[i] = approve;

                var reject = CardFactory.Create(CardBehaviour.Kind.VoteReject, $"Reject_{i}",
                                 CardFactory.ColorFor(CardBehaviour.Kind.VoteReject), transform);
                reject.transform.position = seatOrigin + toward * 0.34f - side * 0.045f;
                reject.transform.rotation = faceDown; _voteReject[i] = reject;

                var ms = CardFactory.Create(CardBehaviour.Kind.MissionSuccess, $"Succ_{i}",
                             CardFactory.ColorFor(CardBehaviour.Kind.MissionSuccess), transform);
                ms.transform.position = seatOrigin + toward * 0.46f + side * 0.04f;
                ms.transform.rotation = faceDown; _missionSuccess[i] = ms;

                var mf = CardFactory.Create(CardBehaviour.Kind.MissionFail, $"Fail_{i}",
                             CardFactory.ColorFor(CardBehaviour.Kind.MissionFail), transform);
                mf.transform.position = seatOrigin + toward * 0.46f - side * 0.04f;
                mf.transform.rotation = faceDown; _missionFail[i] = mf;
            }
        }

        void SpawnLeaderToken() {
            var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown.name = "LeaderToken";
            crown.transform.SetParent(transform);
            crown.transform.localScale = new Vector3(0.09f, 0.04f, 0.09f);
            var m = new Material(Shader.Find("Standard"));
            m.color = new Color(0.9f, 0.75f, 0.1f);
            m.SetFloat("_Metallic", 0.8f);
            m.SetFloat("_Glossiness", 0.9f);
            crown.GetComponent<Renderer>().sharedMaterial = m;
            Destroy(crown.GetComponent<SphereCollider>());
            _leaderToken = crown;
        }

        void MoveLeaderToken() {
            if (_leaderToken == null || Scene == null) return;
            var gc = GameController.I; if (gc?.Game == null) return;
            int seat = gc.Game.LeaderSeat;
            if (seat >= Scene.Seats.Count) return;
            var seatT = Scene.Seats[seat];
            var toward = (Vector3.zero - new Vector3(seatT.position.x, 0, seatT.position.z)).normalized;
            var target = seatT.position + Vector3.up * (TableHeight + 0.02f) + toward * 0.05f;
            _leaderToken.transform.position = Vector3.Lerp(_leaderToken.transform.position, target, Time.deltaTime * 4f);
        }

        void SpawnMissionTrack() {
            // 5 slots in a row at the center of the table
            for (int i = 0; i < 5; i++) {
                var slot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                slot.name = $"MissionSlot_{i+1}";
                slot.transform.SetParent(transform);
                slot.transform.localScale = new Vector3(0.09f, 0.005f, 0.09f);
                slot.transform.position = new Vector3((i - 2) * 0.12f, TableHeight + 0.008f, -0.3f);
                var m = new Material(Shader.Find("Standard"));
                m.color = new Color(0.4f, 0.4f, 0.4f);
                slot.GetComponent<Renderer>().sharedMaterial = m;
                Destroy(slot.GetComponent<CapsuleCollider>());
                _missionTrack.Add(slot);
            }
        }

        void OnPhaseChanged() {
            var gc = GameController.I; if (gc?.Game == null) return;

            // Mission track: paint resolved missions blue (success) or purple (fail)
            for (int i = 0; i < _missionTrack.Count; i++) {
                if (i >= gc.Game.Missions.Count) continue;
                var m = gc.Game.Missions[i];
                var r = _missionTrack[i].GetComponent<Renderer>();
                var mat = r.sharedMaterial;
                mat.color = m.Succeeded == true
                    ? CardFactory.ColorFor(CardBehaviour.Kind.MissionSuccess)
                    : CardFactory.ColorFor(CardBehaviour.Kind.MissionFail);
            }
        }
    }
}
