using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// Builds the room from Sketchfab models (glTFast-imported GLBs in Resources/SF):
    /// the sci-fi hangar, the glowing round table, pilot chairs, seated characters for the other
    /// players and props. Every model is sized from its measured bounds, so the real table-top
    /// height and radius are read back for card placement.
    [DefaultExecutionOrder(-100)]
    public class SceneBuilder : MonoBehaviour
    {
        public int SeatsToPlace = 5;
        public int HumanSeat = 0;
        [Tooltip("Table diameter in metres after fitting.")] public float TableDiameter = 2.7f;
        public float ChairHeight = 1.15f;
        public float CharacterHeight = 1.78f;

        // Read back after fitting.
        public float TableRadius { get; private set; } = 1.35f;
        public float TableHeight { get; private set; } = 0.78f;
        public float FloorY { get; private set; }

        public readonly List<Transform> Seats = new();
        public readonly List<GameObject> SeatedCharacters = new();

        static readonly string[] CharacterIds = {
            "ch_cyber", "ch_astro", "ch_supersoldier", "ch_male", "ch_robot",
        };

        Transform _root = null!;

        bool _built;
        void Awake() => Build();

        public void Build() {
            if (_built) return;
            _built = true;
            _root = transform;
            BuildRoom();
            BuildTable();
            BuildSeats();
            BuildProps();
            ConfigureLighting();
        }

        // ---------- room ----------
        public bool ShowHangar = false;   // only the table: no hangar map around it
        void BuildRoom() {
            if (!ShowHangar) {
                // Invisible floor so dropped cards still land and settle under the table.
                var floor = new GameObject("Floor");
                floor.transform.SetParent(_root, false);
                var bc = floor.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, -0.05f, 0); bc.size = new Vector3(20, 0.1f, 20);
                FloorY = 0; RenderSettings.skybox = null;
                return;
            }
            var hangar = Spawn("hangar", _root);
            if (hangar == null) return;
            hangar.name = "Hangar";
            AddMeshColliders(hangar);
            var b = WorldBounds(hangar);
            // Centre the hangar on the origin, then find its floor straight below the centre.
            hangar.transform.position -= new Vector3(b.center.x, 0, b.center.z);
            Physics.SyncTransforms();
            var top = new Vector3(0, b.max.y - 0.5f, 0);
            FloorY = Physics.Raycast(top, Vector3.down, out var hit, b.size.y) ? hit.point.y : b.min.y;
            hangar.transform.position -= Vector3.up * FloorY;
            FloorY = 0;
            Physics.SyncTransforms();
        }

        // ---------- table ----------
        void BuildTable() {
            var table = Spawn("table", _root);
            if (table == null) { TableHeight = 0.78f; return; }
            table.name = "Table";
            // The Sketchfab table ships with its own stools ("Stuhl"); we use the pilot chairs instead.
            foreach (var t in table.GetComponentsInChildren<Transform>(true))
                if (t != table.transform && t.name.StartsWith("Stuhl")) t.gameObject.SetActive(false);
            FitWidth(table, TableDiameter);
            PlaceOnFloor(table, Vector3.zero);
            AddMeshColliders(table);
            Physics.SyncTransforms();
            var b = WorldBounds(table);
            TableRadius = Mathf.Min(b.extents.x, b.extents.z);
            // Real table-top height: cast down onto the rim where the cards lie.
            var probe = new Vector3(TableRadius * 0.75f, b.max.y + 0.5f, 0);
            TableHeight = Physics.Raycast(probe, Vector3.down, out var hit, b.size.y + 1f) ? hit.point.y : b.max.y;
        }

        // ---------- seats, chairs, characters ----------
        void BuildSeats() {
            var seatsRoot = new GameObject("Seats").transform;
            seatsRoot.SetParent(_root);
            Seats.Clear(); SeatedCharacters.Clear();
            for (int i = 0; i < SeatsToPlace; i++) {
                float a = i / (float)SeatsToPlace * Mathf.PI * 2f - Mathf.PI / 2f;
                float r = TableRadius + 0.5f;
                var seat = new GameObject($"Seat_{i}").transform;
                seat.SetParent(seatsRoot);
                seat.position = new Vector3(Mathf.Cos(a) * r, FloorY, Mathf.Sin(a) * r);
                seat.rotation = Quaternion.LookRotation(new Vector3(-seat.position.x, 0, -seat.position.z));
                Seats.Add(seat);

                var chair = Spawn("chair", seat);
                if (chair != null) {
                    chair.name = "Chair";
                    FitHeight(chair, ChairHeight);
                    chair.transform.rotation = seat.rotation * chair.transform.rotation;
                    PlaceOnFloor(chair, seat.position - seat.forward * 0.1f);
                    AddMeshColliders(chair);
                }

                if (i == HumanSeat) { SeatedCharacters.Add(null!); continue; }
                var ch = Spawn(CharacterIds[(i - 1 + CharacterIds.Length) % CharacterIds.Length], seat);
                if (ch != null) {
                    ch.name = "Player";
                    FitHeight(ch, CharacterHeight);
                    ch.transform.rotation = seat.rotation * ch.transform.rotation;
                    PlaceOnFloor(ch, seat.position);
                    SitPose.Apply(ch, seat, TableHeight);
                }
                SeatedCharacters.Add(ch!);
            }
        }

        // ---------- props ----------
        void BuildProps() {
            var holo = Spawn("holo", _root);
            if (holo != null) {
                holo.name = "HoloProjector";
                FitHeight(holo, 0.32f);
                PlaceOn(holo, new Vector3(0, TableHeight, 0));
            }
            // Cargo crates stacked against the hangar walls.
            var spots = new[] {
                new Vector3(-4.2f, 0, 2.8f), new Vector3(-4.2f, 0, 1.6f), new Vector3(4.4f, 0, -2.6f),
                new Vector3(3.6f, 0, 3.4f),
            };
            for (int i = 0; i < (ShowHangar ? spots.Length : 0); i++) {
                var c = Spawn("crate", _root);
                if (c == null) break;
                c.name = $"Crate_{i}";
                FitWidth(c, 1.1f);
                c.transform.rotation = Quaternion.Euler(0, 17f * i + 8f, 0) * c.transform.rotation;
                PlaceOnFloor(c, spots[i]);
                AddMeshColliders(c);
            }
        }

        void ConfigureLighting() {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.2f, 0.28f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.1f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.04f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.05f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.025f;

            // Cool key light from above the table, cyan glow from the table itself, warm rim lights.
            AddLight("TableKey", new Vector3(0, TableHeight + 2.6f, 0), LightType.Spot, new Color(0.85f, 0.92f, 1f), 6f, 6f, 75f, true);
            AddLight("TableGlow", new Vector3(0, TableHeight + 0.15f, 0), LightType.Point, new Color(0.3f, 0.85f, 1f), 1.6f, 3.2f, 0, false);
            for (int i = 0; i < 4; i++) {
                float a = i * Mathf.PI / 2f + Mathf.PI / 4f;
                AddLight($"Rim_{i}", new Vector3(Mathf.Cos(a) * 4.5f, 3.2f, Mathf.Sin(a) * 4.5f), LightType.Point,
                         i % 2 == 0 ? new Color(1f, 0.62f, 0.35f) : new Color(0.45f, 0.6f, 1f), 1.4f, 7f, 0, false);
            }
        }

        void AddLight(string name, Vector3 pos, LightType type, Color c, float intensity, float range, float angle, bool shadows) {
            var go = new GameObject(name);
            go.transform.SetParent(_root);
            go.transform.position = pos;
            if (type == LightType.Spot) go.transform.rotation = Quaternion.LookRotation(Vector3.down);
            var l = go.AddComponent<Light>();
            l.type = type; l.color = c; l.intensity = intensity; l.range = range;
            if (type == LightType.Spot) l.spotAngle = angle;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        // ---------- helpers ----------
        public static GameObject? Spawn(string id, Transform parent) {
            var prefab = Resources.Load<GameObject>("SF/" + id);
            if (prefab == null) { Debug.LogWarning($"[Avalon] missing model Resources/SF/{id}"); return null; }
            return Instantiate(prefab, parent);
        }

        public static Bounds WorldBounds(GameObject go) {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public static void FitHeight(GameObject go, float h) {
            var b = WorldBounds(go);
            if (b.size.y > 1e-4f) go.transform.localScale *= h / b.size.y;
        }

        public static void FitWidth(GameObject go, float w) {
            var b = WorldBounds(go);
            float cur = Mathf.Max(b.size.x, b.size.z);
            if (cur > 1e-4f) go.transform.localScale *= w / cur;
        }

        /// Moves the model so its bounds' bottom-centre sits on `p`.
        public static void PlaceOn(GameObject go, Vector3 p) {
            var b = WorldBounds(go);
            go.transform.position += p - new Vector3(b.center.x, b.min.y, b.center.z);
        }

        void PlaceOnFloor(GameObject go, Vector3 p) => PlaceOn(go, new Vector3(p.x, FloorY, p.z));

        public static void AddMeshColliders(GameObject go) {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && !mf.TryGetComponent<Collider>(out _))
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
    }
}
