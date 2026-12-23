using UnityEngine;

namespace Avalon.Game
{
    /// First-person hands, the way card and tabletop games do it: two real skinned forearms + hands that
    /// rest on the table, follow the mouse, and physically pick cards up.
    ///
    /// Controls
    ///   Move the mouse      right hand hovers over the card under the cursor (the card lifts a little)
    ///   Left click          reach, pinch the card at its near corner and lift it up to your eyes
    ///   Mouse wheel         while holding: turn the card in your fingers (see its back, from any angle)
    ///   F                   while holding: flip it over in one move
    ///   Space (hold)        while holding: peek - bring it low and close, left hand cups it so no one sees
    ///   Left click again    put the card back exactly where it was (Esc does the same)
    ///   Right mouse (hold)  look around (camera, handled by FirstPersonSeat)
    ///
    /// How it works: the card has a target pose (on the table, or held in front of the camera). The hand is
    /// solved from the card - the point between thumb tip and finger tips is put on the card's corner, with the
    /// hand turned the same way relative to the card - so fingers and card never drift apart. Free hands
    /// (resting / hovering) are smoothed with frame-rate independent damping.
    public partial class FirstPersonHands : MonoBehaviour
    {
        public float TableY = 0.78f;
        public float Reach = 0.85f;
        public Camera Cam;
        public CardBehaviour HeldCard => _state != State.Idle ? _card : null;
        public CardBehaviour HoverCard => _hover;
        Light _cardLight;   // soft light on the card in your hand, so its face never sits in shadow

        HandRig _r, _l;
        Pose _rp, _lp;                 // current (smoothed) hand poses
        bool _rInit, _lInit;

        enum State { Idle, Reach, Hold, Return }
        State _state = State.Idle;
        float _t;                      // time in current state
        CardBehaviour _card, _hover;
        Vector3 _homePos; Quaternion _homeRot;
        float _s = 1f;                 // which card side was up on the table (+1 = front up)
        float _turn, _turnGoal;        // degrees about the card's long axis, while held
        float _peek, _peekGoal;
        Pose _reachFrom;
        Vector3 _hoverPoint;
        bool _hasHover;

        const float W = 0.063f, H = 0.088f;   // card size (ComponentMeshes.Card)
        const float ReachTime = 0.40f, SlideTime = 0.38f, LiftTime = 0.52f, ReturnTime = 0.55f;

        struct Pose {
            public Vector3 Wrist, Elbow; public Quaternion Frame; public float[] Curl;
            public static Pose Lerp(Pose a, Pose b, float t) => new Pose {
                Wrist = Vector3.Lerp(a.Wrist, b.Wrist, t), Elbow = Vector3.Lerp(a.Elbow, b.Elbow, t),
                Frame = Quaternion.Slerp(a.Frame, b.Frame, t),
                Curl = HandPoses.Lerp(a.Curl, b.Curl, t) };
        }

        // finger poses recorded by Valve for SteamVR (see HandPoses)
        public static float[] Relaxed = HandPoses.Relaxed;
        public static float[] Pinch   = HandPoses.Pinch;
        public static float[] Cup     = HandPoses.Cup;
        /// Holding a card: Valve's pinch for thumb, index and middle; ring and little finger relaxed behind the card.
        // a card is thin: index and middle lie long and fairly flat on its back (Valve's "Hold" pose), only the thumb pinches,
        // ring and little finger tuck loosely under the edge — not the closed fist a pinch of a thick object gives
        public static float[] CardPinch = MakeCardPinch();
        public static float[] Grip = MakeGrip();
        public static float[] RestFlat = HandPoses.Lerp(Relaxed, new float[15], 0.62f);   // resting on the table: fingers long, tips just touching
        static float[] MakeCardPinch() {
            var g = (float[])Pinch.Clone();
            for (int i = 3; i < 9; i++) g[i] = Mathf.Lerp(Pinch[i], HandPoses.Hold[i], 0.65f);
            for (int i = 9; i < 15; i++) g[i] = Mathf.Lerp(HandPoses.Hold[i], Relaxed[i], 0.5f);
            return g;
        }
        static float[] MakeGrip() => (float[])CardPinch.Clone();

        // natural motion
        readonly SecondOrder _rPos = new SecondOrder(2.8f, 0.72f, 1.3f), _lPos = new SecondOrder(2.4f, 0.8f, 1.0f);
        readonly float[] _rFing = new float[15], _lFing = new float[15];
        static readonly float[] FingerRate = { 16f, 21f, 17f, 13.5f, 10.5f };   // index closes first, pinky last: a staggered grasp
        float _clock, _dt = 1f / 60f;
        Vector3 _poleR, _poleL;                 // smoothed elbow pole per arm (no elbow flips)
        GameObject _flexCard; CardFlex _flex; bool _flexOk;   // cached card mesh bend, looked up once per card
        Quaternion _swayRot, _lastCam; Vector3 _swayVel; bool _swayInit;

        void Start() {
            if (Cam == null) Cam = Camera.main;
            var sb = FindFirstObjectByType<SceneBuilder>();
            if (sb != null && sb.isActiveAndEnabled) TableY = sb.TableHeight;
            Init();
        }

        public void Init() {
            if (_r != null) return;
            _r = HandRig.Spawn(true, transform);
            _l = HandRig.Spawn(false, transform);
        }

        public bool Holding => _card != null && _state != State.Idle;

        // ---------- camera-relative helpers (yaw only, so the resting hands do not swing with the head pitch)
        Vector3 C => Cam.transform.position;
        Vector3 Fh { get { var f = Cam.transform.forward; f.y = 0; return f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized; } }
        Vector3 Rh => Vector3.Cross(Vector3.up, Fh);
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void Update() {
            if (Cam == null) { Cam = Camera.main; if (Cam == null) return; }
            Init(); if (_r == null) return;
            if (_cardLight == null) {
                _cardLight = new GameObject("CardLight").AddComponent<Light>(); _cardLight.type = LightType.Point;
                _cardLight.transform.SetParent(Cam.transform, false); _cardLight.transform.localPosition = new Vector3(0, 0.12f, 0.02f);
                _cardLight.range = 0.75f; _cardLight.color = new Color(1f, 0.93f, 0.82f); _cardLight.shadows = LightShadows.None; _cardLight.intensity = 0;
            }
            _cardLight.intensity = Mathf.Lerp(_cardLight.intensity, HeldCard != null ? 1.1f : 0f, 1f - Mathf.Exp(-8f * Time.deltaTime));
            _cardLight.enabled = _cardLight.intensity > 0.01f;
            ReadInput();
            Tick(Time.deltaTime);
        }

        // ---------- webcam hand (HandCam): your real hand moves the right hand; pinch picks up, open hand puts back,
        // raise the hand toward your face to peek
        bool _tracked, _pinched; readonly float[] _trackedCurl = new float[15];
        float[] TrackedCurl(HandCam hc) {
            for (int f = 0; f < 5; f++) for (int j = 0; j < 3; j++) _trackedCurl[f * 3 + j] = HandPoses.Fist[f * 3 + j] * Mathf.Clamp01(hc.Curl[f] * 1.15f);
            return _trackedCurl;
        }
        bool ReadHandCam() {
            var hc = HandCam.I; _tracked = hc != null && hc.Tracking;
            if (!_tracked) { _pinched = false; return false; }
            bool down = _pinched ? hc.Pinch < 0.42f : hc.Pinch < 0.26f; bool pressed = down && !_pinched, released = !down && _pinched; _pinched = down;
            if (_state == State.Idle) {
                var p = Flat(C) + Fh * Mathf.Lerp(0.62f, 0.20f, hc.Y) + Rh * (hc.X - 0.5f) * 0.95f; p.y = TableY;
                _hoverPoint = p; _hasHover = true; _hover = null;
                float best = 0.09f;
                foreach (var hit in Physics.OverlapSphere(p, 0.09f)) {
                    var cb = hit.GetComponentInParent<CardBehaviour>();
                    if (cb == null || Vector3.Distance(Flat(p), Flat(C)) > Reach) continue;
                    float d = Vector3.Distance(Flat(cb.transform.position), Flat(p));
                    if (d < best) { best = d; _hover = cb; }
                }
                if (_hover != null && pressed) Grab(_hover);
            } else if (_state == State.Hold) {
                PeekOn = hc.Y < 0.33f; _peekGoal = PeekOn ? 1f : 0f;
                if (released) Release();
            }
            return true;
        }

        void ReadInput() {
            if (ReadHandCam()) return;
            if (_state == State.Idle) {
                _hasHover = false; _hover = null;
                var ray = Cam.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out var hit, 3f)) {
                    var cb = hit.collider.GetComponentInParent<CardBehaviour>();
                    if (cb != null && Vector3.Distance(Flat(hit.point), Flat(C)) < Reach) _hover = cb;
                    _hoverPoint = hit.point; _hasHover = true;
                } else if (new Plane(Vector3.up, new Vector3(0, TableY, 0)).Raycast(ray, out var d)) { _hoverPoint = ray.GetPoint(d); _hasHover = true; }
                if (_hover != null) _hoverPoint = _hover.transform.position;
                if (_hover != null && Input.GetMouseButtonDown(0) && !OverUI()) Grab(_hover);
            } else if (_state == State.Hold) {
                _turnGoal += Input.mouseScrollDelta.y * 30f;
                if (Input.GetKeyDown(KeyCode.F)) Flip();
                if (Input.GetKeyDown(KeyCode.Space)) PeekOn = true;
                if (Input.GetKeyUp(KeyCode.Space)) PeekOn = false;
                _peekGoal = PeekOn ? 1f : 0f;
                if (Input.GetKeyDown(KeyCode.G)) DropCard();
                else if ((Input.GetMouseButtonDown(0) && !OverUI()) || Input.GetKeyDown(KeyCode.Escape)) Release();
            }
        }

        // ---------- public API (also used by the screenshot tool)
        public void Grab(CardBehaviour card) {
            if (_state != State.Idle || card == null) return;
            _card = card; card.SetHeld(true); PeekOn = false;
            _homePos = card.transform.position; _homeRot = card.transform.rotation;
            _s = Vector3.Dot(card.transform.up, Vector3.up) >= 0 ? 1f : -1f;
            _turn = _turnGoal = 0f; _peek = _peekGoal = 0f;
            _reachFrom = _rp; _state = State.Reach; _t = 0f;
        }
        public void Release() { if (_card == null || _state != State.Hold) return; _state = State.Return; _t = 0f; PeekOn = false; }
        public bool IsHolding => _state == State.Hold;
        public bool IsIdle => _state == State.Idle;
        float _placeT = -9f; Vector3 _placeAt;
        /// the right hand reaches out and lays something down at this world point (your vote token, your mission card)
        public void Place(Vector3 world) { _placeAt = world; _placeT = _clock; }
        public Vector3 RightWrist => _rp.Wrist;
        public HandRig RightRig => _r;
        public HandRig LeftRig => _l;
        float _slamT = -9f;
        /// both hands rise and bang down flat on the table (your shout)
        public void Slam() { _slamT = _clock; }
        public bool Slamming => _clock - _slamT < 0.9f;
        public bool PeekOn;
        public void Flip() { if (_state == State.Hold) _turnGoal = Mathf.Round((_turnGoal + 180f) / 180f) * 180f; }
        /// Open the fingers: the card drops out of the hand with physics and lands wherever it lands.
        public void DropCard() {
            if (_card == null || _state != State.Hold) return;
            var spin = new Vector3(UnityEngine.Random.Range(-3f, 3f), UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(-3f, 3f));
            // Throw in a small arc that lands on the table ~25 cm inside the rim in front of you (you hold the
            // card over the gap between chair and table, so a straight drop would fall to the floor).
            var from = _card.transform.position;
            var scene = FindAnyObjectByType<Avalon.Game.SceneBuilder>();
            var dir = Fh; dir.y = 0; dir.Normalize();
            Vector3 land = from + dir * 0.42f; land.y = TableY + 0.01f;
            if (scene != null) {
                var toCentre = new Vector3(-from.x, 0, -from.z);
                float d = Mathf.Max(0.15f, toCentre.magnitude - (scene.TableRadius - 0.25f));
                land = from + toCentre.normalized * d; land.y = scene.TableHeight + 0.01f;
            }
            const float up = 1.1f;                                   // m/s upward to start the arc
            float g = -Physics.gravity.y, dy = from.y - land.y;
            float time = (up + Mathf.Sqrt(up * up + 2f * g * Mathf.Max(dy, 0.01f))) / g;
            var flat = land - from; flat.y = 0;
            _card.Toss(flat / time + Vector3.up * up, spin);
            _card = null; _state = State.Idle; _t = 0f; PeekOn = false; _peek = _peekGoal = 0f;
        }
        static bool OverUI() => UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        public void SetTurn(float deg) { _turn = _turnGoal = deg; }
        public void SetPeek(float p) { _peek = _peekGoal = p; }
        public void SetHover(Vector3 p, CardBehaviour card) { _hoverPoint = p; _hasHover = true; _hover = card; }

        public void Tick(float dt) {
            _t += dt; _clock += dt; _dt = dt;
            float k = 1f - Mathf.Exp(-14f * dt);
            Sway(dt);
            _turn = Mathf.Lerp(_turn, _turnGoal, 1f - Mathf.Exp(-12f * dt));
            _peek = Mathf.Lerp(_peek, _peekGoal, 1f - Mathf.Exp(-9f * dt));
            float breathe = Mathf.Sin(_clock * 1.7f) * 0.0025f;

            Pose rRest = RestPose(true, breathe), lRest = RestPose(false, -breathe);
            Pose rTarget = rRest;
            bool attached = false; float snapW = 0f;

            if (_state == State.Idle && _hasHover) {
                // hover: right hand drifts toward the cursor, staying above the table
                var p = _hoverPoint; p.y = TableY;
                if (Vector3.Distance(Flat(p), Flat(C)) < Reach + 0.15f) {
                    var dir = Flat(p - (C + Rh * 0.22f)).normalized;
                    var hov = rRest;
                    hov.Frame = Quaternion.LookRotation((dir - Vector3.up * 0.30f).normalized, (Vector3.up + Rh * 0.2f).normalized);
                    hov.Wrist = p - dir * 0.10f + Vector3.up * (_hover != null ? 0.075f : 0.055f);
                    hov.Curl = Relaxed;
                    if (_tracked) { hov.Wrist += Vector3.up * Mathf.Lerp(0.07f, 0.0f, Mathf.InverseLerp(0.5f, 0.2f, HandCam.I.Pinch)); hov.Curl = TrackedCurl(HandCam.I); }
                    rTarget = Pose.Lerp(rRest, hov, _tracked ? 1f : _hover != null ? 0.9f : 0.4f);
                }
            }

            if (_placeT > -1f && _state == State.Idle) {
                float pu = (_clock - _placeT) / 0.9f;
                if (pu >= 1f) _placeT = -9f;
                else {
                    float w = pu < 0.35f ? Smooth(pu / 0.35f) : pu < 0.6f ? 1f : 1f - Smooth((pu - 0.6f) / 0.4f);
                    var p = _placeAt; p.y = TableY;
                    var dir = Flat(p - (C + Rh * 0.22f)).normalized;
                    var pl = rRest;
                    pl.Frame = Quaternion.LookRotation((dir - Vector3.up * 0.45f).normalized, (Vector3.up + Rh * 0.2f).normalized);
                    pl.Wrist = p - dir * 0.09f + Vector3.up * 0.045f;
                    pl.Curl = HandPoses.Hold;
                    rTarget = Pose.Lerp(rTarget, pl, w);
                }
            }

            if (_clock - _slamT < 0.9f) {   // up over the table, then both fists bang down together
                float su = (_clock - _slamT) / 0.9f;
                float w = su < 0.15f ? Smooth(su / 0.15f) : su < 0.75f ? 1f : 1f - Smooth((su - 0.75f) / 0.25f);
                float up = su < 0.22f ? Smooth(su / 0.22f) : su < 0.31f ? 1f - Smooth((su - 0.22f) / 0.09f) : 0f;
                var fw = Fh;
                for (int s = -1; s <= 1; s += 2) {
                    var sl = s > 0 ? rTarget : lRest;
                    var at = C + fw * 0.98f + Rh * (0.15f * s);
                    at.y = TableY + 0.035f + up * 0.17f;
                    sl.Wrist = at;
                    sl.Frame = Quaternion.LookRotation((fw - Vector3.up * 0.3f).normalized, (Vector3.up - fw * 0.2f).normalized);
                    sl.Curl = HandPoses.Hold;
                    if (s > 0) rTarget = Pose.Lerp(rTarget, sl, w); else lRest = Pose.Lerp(lRest, sl, w);
                }
            }

            if (_card != null) {
                var table = new UnityEngine.Pose(_homePos, _homeRot);
                var hold = HoldPose();
                UnityEngine.Pose cardPose = table;
                if (_state == State.Reach) {
                    if (_t < ReachTime) {
                        float u = Smooth(_t / ReachTime);
                        cardPose = new UnityEngine.Pose(_homePos + Vector3.up * 0.002f * u, _homeRot);
                        var pick = SolveGrip(_r, cardPose, CardPinch, 0f);
                        var from = _reachFrom.Curl == null ? rRest : _reachFrom;
                        var mid = Pose.Lerp(from, pick, u);
                        mid.Wrist += Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.05f;     // arc over the table
                        rTarget = mid; attached = true;
                    } else if (_t < ReachTime + SlideTime) {
                        // a card lies flat, so you can't pinch it: drag it toward you with the fingertips, then the
                        // near edge tips up off the table and the thumb gets under it
                        cardPose = PrePose(Mathf.Clamp01((_t - ReachTime) / SlideTime));
                        rTarget = SolveGrip(_r, cardPose, CardPinch, 0f); attached = true;
                    } else {
                        float u = Smooth((_t - ReachTime - SlideTime) / LiftTime);
                        cardPose = ArcPose(PrePose(1f), hold, u);
                        rTarget = Pose.Lerp(SolveGrip(_r, cardPose, CardPinch, u), HandFor(cardPose), u); attached = true; snapW = u;
                        if (_t >= ReachTime + SlideTime + LiftTime) { _state = State.Hold; _t = 0f; }
                    }
                } else if (_state == State.Hold) {
                    rTarget = HandFor(Turned(hold, _turn, out _)); attached = true; snapW = 1f;
                } else { // Return
                    float u = Smooth(_t / ReturnTime);
                    var c0 = ArcPose(hold, new UnityEngine.Pose(_homePos + Vector3.up * 0.016f, _homeRot), u);
                    var c1 = Turned(c0, _turn * (1f - u), out _);
                    rTarget = Pose.Lerp(SolveGrip(_r, c1, CardPinch, 1f - u), HandFor(c1), 1f - u); attached = true;
                    cardPose = c1; snapW = 1f - u;
                    if (_t >= ReturnTime) {                                             // fingers open: the card drops the last cm
                        _card.transform.SetPositionAndRotation(c1.position, c1.rotation);
                        _card.Toss(Vector3.down * 0.12f - Fh * 0.03f, Vector3.zero);
                        _card = null; _state = State.Idle; _t = 0f; cardPose = c1;
                    }
                }
                if (_card != null) _card.transform.SetPositionAndRotation(cardPose.position, cardPose.rotation);
            }

            MapTick(dt, ref lRest);
            MapRight(dt, _card == null && _state == State.Idle, ref rTarget);
            if (!_rInit) { _rp = rTarget; _rInit = true; _rPos.Reset(rTarget.Wrist); System.Array.Copy(rTarget.Curl, _rFing, 15); }
            if (!_lInit) { _lp = lRest; _lInit = true; _lPos.Reset(lRest.Wrist); System.Array.Copy(lRest.Curl, _lFing, 15); }
            if (attached) { _rp = rTarget; _rPos.Reset(rTarget.Wrist); }
            else { var w = _rPos.Step(rTarget.Wrist, dt); _rp = Pose.Lerp(_rp, rTarget, k); _rp.Wrist = w; }
            Fingers(_rFing, _rp.Curl, dt, _state == State.Idle && !_hasHover && _mapRW < 0.01f);
            Place(_r, _rp, _rFing);
            if (_card != null && snapW > 0f) {                                       // HandPosing: the card follows the authored grip
                // close the fingers until thumb and index pads meet the card (contact closing, as VR grab systems do)
                {
                    Vector3 th = _r.ThumbTip, fi = (_r.IndexTip + _r.MiddleTip) * 0.5f, mid = (th + fi) * 0.5f, n = (fi - th).normalized;
                    float w = snapW;
                    _r.ReachTip(0, Vector3.Lerp(th, mid - n * 0.004f, w));
                    _r.ReachTip(1, Vector3.Lerp(_r.IndexTip, mid + n * 0.004f, w));
                    _r.ReachTip(2, Vector3.Lerp(_r.MiddleTip, mid + n * 0.004f + (_r.MiddleTip - _r.IndexTip) * 0.8f, w));
                }
                var g = SnapToGrip(_r);
                g.rotation = Quaternion.LookRotation(g.rotation * Vector3.forward, -(g.rotation * Vector3.up) * _s);
                var c = _card.transform;
                c.SetPositionAndRotation(Vector3.Lerp(c.position, g.position, snapW), Quaternion.Slerp(c.rotation, g.rotation, snapW));
                if (_peek > 0.01f && _state == State.Hold)                          // poker peek: left hand cups the card
                    lRest = Pose.Lerp(lRest, SolveGrip(_l, new UnityEngine.Pose(c.position, c.rotation), HandPoses.Hold, 1f, 0f, -1f), Smooth(_peek));
            }
            if (_card != null && _card.gameObject != _flexCard) {                       // card stock flexes while held (Deform's bend, see CardFlex)
                _flexCard = _card.gameObject; _flex = null; _flexOk = false;
                var vis = _card.transform.Find("Mesh");
                if (vis != null && vis.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("slab")) {
                    if (!vis.TryGetComponent(out _flex)) _flex = vis.gameObject.AddComponent<CardFlex>();
                    _flexOk = true;
                }
            }
            if (_card != null && snapW > 0.5f && _flexOk && _flex != null) {
                var flex = _flex;
                flex.Hold(_card.transform.InverseTransformPoint((_r.ThumbTip + _r.IndexTip) * 0.5f).z,
                          Vector3.Dot(_card.transform.up, _card.transform.position - Cam.transform.position) >= 0 ? 1f : -1f);
            }
            if (DebugTips) {
                if (_dbg == null) { _dbg = new Transform[3]; for (int i = 0; i < 3; i++) { var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); g.transform.localScale = Vector3.one * 0.008f; g.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = i == 0 ? Color.red : i == 1 ? Color.green : Color.blue }; _dbg[i] = g.transform; } }
                _dbg[0].position = _r.ThumbTip; _dbg[1].position = _r.IndexTip; _dbg[2].position = _r.Wrist;
            }
            { var w = _lPos.Step(lRest.Wrist, dt); _lp = Pose.Lerp(_lp, lRest, k); _lp.Wrist = w; }
            Fingers(_lFing, _lp.Curl, dt, false);
            Place(_l, _lp, _lFing);
            MapAfter();
        }

        string CardPos() => _card ? _card.transform.position.ToString("F3") : "-";
        public string Describe() => _r.Describe() + "\n" + _l.Describe() + $"\nrightTarget wrist={_rp.Wrist:F3} card={CardPos()} thumb={_r.ThumbTip:F3} index={_r.IndexTip:F3} grip={_gripKnown} {_gripPos:F3} gap={Vector3.Distance(_r.ThumbTip, (_r.IndexTip + _r.MiddleTip) * 0.5f):F3} state={_state}";

        /// Snap both hands to their targets (screenshots).
        public void Settle(int frames = 90) { for (int i = 0; i < frames; i++) Tick(1f / 60f); }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void Apply(HandRig h, Pose p) { var w = Reachable(h, p.Wrist); h.Place(w, p.Frame, ArmElbow(h, w), 75f); h.Bend(p.Curl); }
        void Place(HandRig h, Pose p, float[] fingers) { var w = Reachable(h, p.Wrist); h.Place(w, p.Frame, ArmElbow(h, w), 75f); h.Bend(fingers); }

        // reach limits (the "wingspan" check from procedural hand IK): a target too close to the shoulder is pushed out
        // so the arm never folds flat; a far one is reached by leaning in (ArmElbow clamps the elbow, the forearm follows the hand).
        Vector3 Reachable(HandRig h, Vector3 wrist) {
            var S = Shoulder(h.Right); var d = wrist - S; float len = d.magnitude;
            if (len < 1e-4f) return wrist;
            float min = Mathf.Abs(UpperArm - h.ForeLen) + 0.10f;
            return len >= min ? wrist : S + d / len * min;
        }

        // ---------- arm: two-bone IK, as the Animation Rigging package's Two Bone IK constraint does it
        // (root = shoulder fixed on the body, tip = wrist target, hint = where the elbow should point).
        // Law of cosines gives the elbow angle; the hint picks the plane. Reaching far straightens the arm,
        // a card held up near the face folds the elbow down under it, so the forearm always comes from the body.
        const float UpperArm = 0.30f;
        Vector3 Shoulder(bool right) => C + Rh * (right ? 0.20f : -0.20f) - Vector3.up * 0.27f - Fh * 0.04f;
        Vector3 ArmElbow(HandRig h, Vector3 wrist) {
            float side = h.Right ? 1f : -1f;
            var S = Shoulder(h.Right);
            float a = UpperArm, b = h.ForeLen;
            var d = wrist - S; float len = d.magnitude;
            if (len < 1e-4f) return S - Vector3.up * a;
            var dn = d / len;
            len = Mathf.Clamp(len, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-4f);
            float ang = Mathf.Acos(Mathf.Clamp((a * a + len * len - b * b) / (2f * a * len), -1f, 1f));
            // pole (hint) target: on the table the elbow points out and back; raised to the face it drops under the hand
            float up = Smooth((wrist.y - TableY) / 0.30f);
            var hint = Vector3.Lerp(Rh * side * 0.80f - Vector3.up * 0.55f - Fh * 0.25f,
                                    Rh * side * 0.45f - Vector3.up * 0.90f - Fh * 0.05f, up);
            var perp = Vector3.ProjectOnPlane(hint, dn);
            if (perp.sqrMagnitude < 1e-6f) perp = Vector3.ProjectOnPlane(-Vector3.up, dn);
            perp.Normalize();
            ref Vector3 pole = ref (h.Right ? ref _poleR : ref _poleL);              // blend the pole, never snap it
            pole = pole.sqrMagnitude < 0.5f ? perp : Vector3.Slerp(pole, perp, 1f - Mathf.Exp(-12f * _dt));
            perp = Vector3.ProjectOnPlane(pole, dn).normalized;
            if (perp.sqrMagnitude < 0.5f) perp = Vector3.ProjectOnPlane(-Vector3.up, dn).normalized;
            return S + (dn * Mathf.Cos(ang) + perp * Mathf.Sin(ang)) * a;
        }

        /// Fingers follow their pose at different speeds and never sit perfectly still; an idle right index taps the table now and then.
        void Fingers(float[] cur, float[] goal, float dt, bool fidget) {
            float c = _clock % 7f, tap = c < 0.6f ? -24f * Mathf.Abs(Mathf.Sin(c / 0.3f * Mathf.PI)) : 0f;
            for (int f = 0; f < 5; f++) {
                float a = 1f - Mathf.Exp(-FingerRate[f] * dt);
                for (int j = 0; j < 3; j++) {
                    int i = f * 3 + j;
                    float g = goal[i] + (Mathf.PerlinNoise(f * 3.7f + j * 1.3f, _clock * 0.35f) - 0.5f) * 6f;
                    if (fidget && f == 1) g += tap * (j == 0 ? 1f : 0.35f);
                    cur[i] = Mathf.Lerp(cur[i], g, a);
                }
            }
        }

        /// Hand sway, after marcospgp/hand-sway (Unlicense): a frame that trails the camera on a spring, so a held card lags
        /// behind when you look around and swings back into place.
        void Sway(float dt) {
            var cam = Cam.transform.rotation;
            if (!_swayInit) { _swayRot = _lastCam = cam; _swayInit = true; }
            _swayVel *= Mathf.Max(0f, 1f - 20f * dt);
            _swayRot = Quaternion.Slerp(_swayRot, _swayRot * (Quaternion.Inverse(_lastCam) * cam), 0.75f);
            float ang = Quaternion.Angle(_swayRot, cam);
            if (ang > 0.01f) {
                (Quaternion.Inverse(_swayRot) * cam).ToAngleAxis(out float a, out var ax);
                if (a > 180f) ax = -ax;
                _swayVel += (_swayRot * ax).normalized * 250f * ang * dt;
            }
            if (_swayVel.sqrMagnitude > 1e-8f) _swayRot = Quaternion.AngleAxis(_swayVel.magnitude * dt, _swayVel.normalized) * _swayRot;
            _lastCam = cam;
        }

        // ---------- poses
        Pose RestPose(bool right, float breathe) {
            float side = right ? 1f : -1f;
            var f = Fh; var r = Rh;
            // shoulder-width apart, forearms angled in from the body, palms down and fingers long on the table
            // far enough onto the table that your animal's paws rest in view at the bottom of the screen
            var wrist = C + f * 0.58f + r * side * 0.22f;   // the near edge of the table is well in front of the camera
            wrist.y = TableY + 0.036f + breathe;
            var fingers = (f - r * side * 0.42f - Vector3.up * 0.10f).normalized;
            var back = (Vector3.up + r * side * 0.18f).normalized;      // only slightly rolled onto the little finger
            return new Pose { Wrist = wrist, Frame = Quaternion.LookRotation(fingers, back), Elbow = Elbow(right), Curl = RestFlat };
        }

        Vector3 Elbow(bool right) {
            float side = right ? 1f : -1f;
            var e = C + Fh * 0.12f + Rh * side * 0.28f; e.y = TableY - 0.03f;
            return e;
        }

        /// Card held up in front of the eyes, picture side facing you whichever way it lay on the table.
        UnityEngine.Pose HoldPose() {
            Vector3 tf = _swayRot * Vector3.forward, tu = _swayRot * Vector3.up, tr = _swayRot * Vector3.right;   // trails the camera
            float dist = Mathf.Lerp(0.36f, 0.30f, _peek), drop = Mathf.Lerp(0.035f, 0.05f, _peek);   // far enough that the hand reads as a hand, not a blob
            var pos = C + tf * dist - tu * drop + tr * Mathf.Lerp(0.045f, 0.012f, _peek);
            pos += (tu * (Mathf.PerlinNoise(_clock * 0.45f, 1.3f) - 0.5f) + tr * (Mathf.PerlinNoise(2.1f, _clock * 0.45f) - 0.5f)) * 0.008f;  // a held hand is never still
            if (_tracked && !PeekOn) pos += tr * (HandCam.I.X - 0.5f) * 0.22f + tu * (0.55f - HandCam.I.Y) * 0.14f;   // the card follows your real hand
            var up = Quaternion.AngleAxis(-20f - 14f * _peek, tr) * tu;                 // lean back a little, more while peeking
            var rot = Quaternion.LookRotation(up, -tf);                          // the picture side (local +Y) always faces you
            return new UnityEngine.Pose(pos, rot);
        }

        // HandPosing (MephestoKhaan/HandPosing, MIT) idea: the grip is authored once on the hand (Valve's recorded pinch) and
        // stored as the card's offset in the hand frame; to hold the card somewhere, place the hand so that offset lands there.
        public static bool DebugTips; Transform[] _dbg;
        Vector3 _gripPos = new Vector3(-0.03f, -0.02f, 0.13f); Quaternion _gripRot = Quaternion.identity; bool _gripKnown;

        /// Card pose from the hand's actual fingertips: corner pinched between thumb pad and index/middle pads, Y toward the thumb.
        UnityEngine.Pose SnapToGrip(HandRig h) {
            Vector3 thumb = h.ThumbTip, fing = (h.IndexTip + h.MiddleTip) * 0.5f;
            var grip = (thumb + fing) * 0.5f;
            var across = (fing - thumb).normalized;
            var along = Vector3.ProjectOnPlane(grip - h.Wrist, across).normalized;
            var rot = Quaternion.LookRotation(along, -across);
            float xs = Vector3.Dot(rot * Vector3.right, h.HandRotationFrame * Vector3.right) >= 0 ? -1f : 1f;
            var pos = grip + rot * new Vector3(xs * (W * 0.5f - 0.012f), 0f, H * 0.5f - 0.018f);
            if (h == _r && _state == State.Hold) {
                var inv = Quaternion.Inverse(h.HandRotationFrame);
                _gripPos = inv * (pos - h.Wrist); _gripRot = inv * rot; _gripKnown = true;
            }
            return new UnityEngine.Pose(pos, rot);
        }

        /// Hand pose that puts the card at c (thumb on the side facing you).
        Pose HandFor(UnityEngine.Pose c) {
            var gRot = Quaternion.LookRotation(c.rotation * Vector3.forward, -(c.rotation * Vector3.up) * _s);
            var frame = gRot * Quaternion.Inverse(_gripKnown ? _gripRot : Quaternion.identity);
            var wrist = c.position - frame * _gripPos;
            return new Pose { Wrist = wrist, Frame = frame, Elbow = Elbow(true), Curl = Grip };
        }

        UnityEngine.Pose Turned(UnityEngine.Pose c, float turn, out Vector3 handShift) {
            var q = c.rotation; Vector3 X = q * Vector3.right, Z = q * Vector3.forward;
            float gx = Vector3.Dot(X, Cam.transform.right) >= 0 ? 1f : -1f;
            float t = Mathf.Repeat(turn, 360f); if (t > 180f) t = 360f - t;
            var R = Quaternion.AngleAxis(t * -gx * _s, Z);
            var g = c.position + X * gx * (W * 0.5f - 0.010f) - Z * (H * 0.5f - 0.020f);
            handShift = R * (g - c.position) - (g - c.position);
            return new UnityEngine.Pose(c.position, R * q);
        }

        /// Card on the table during the pick-up: u 0..0.6 slides it 4.5 cm toward you, u 0.45..1 tips the pinched
        /// (near, -Z) edge up 22 degrees about the far edge, which stays on the table.
        UnityEngine.Pose PrePose(float u) {
            float s = Smooth(u / 0.6f), t = Smooth((u - 0.45f) / 0.55f);
            var pos = _homePos - Fh * 0.045f * s + Vector3.up * 0.0008f;
            var Z = _homeRot * Vector3.forward;
            var pivot = pos + Z * (H * 0.5f);
            var axis = Vector3.Cross(Vector3.up, Z); if (axis.sqrMagnitude < 1e-6f) axis = Rh;
            var q = Quaternion.AngleAxis(22f * t, axis.normalized);
            var near = -Z * H;                                                    // near edge relative to the pivot
            if ((q * near).y < near.y) q = Quaternion.Inverse(q);
            return new UnityEngine.Pose(pivot + q * (pos - pivot), q * _homeRot);
        }

        static UnityEngine.Pose ArcPose(UnityEngine.Pose a, UnityEngine.Pose b, float u) {
            var p = Vector3.Lerp(a.position, b.position, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.04f;
            return new UnityEngine.Pose(p, Quaternion.Slerp(a.rotation, b.rotation, u));
        }

        /// Right hand pinching the card's near-right corner: fingers on the upper (s) side, thumb under it.
        /// Once lifted, the upper side faces away, so you see the thumb on the card and the fingers behind it.
        /// lift 0 = card on the table, 1 = in the air (elbow drops so the forearm comes up from below).
        Pose SolveGrip(HandRig h, UnityEngine.Pose card, float[] curl, float lift) => SolveGrip(h, card, curl, lift, 0f, 1f);

        /// centre 0 = pinch the near corner (picking up off the table), 1 = the middle of the bottom edge (held up, free to turn).
        /// side +1 = right hand on the player's right corner, -1 = left hand on the left corner.
        Pose SolveGrip(HandRig h, UnityEngine.Pose card, float[] curl, float lift, float centre, float side) {
            var q = card.rotation;
            Vector3 X = q * Vector3.right, Y = q * Vector3.up, Z = q * Vector3.forward;
            float gx = side * (Vector3.Dot(X, Cam.transform.right) >= 0 ? 1f : -1f);   // corner on that hand's side
            float c = Mathf.Clamp01(centre);
            var grip = card.position + X * gx * (W * 0.5f - 0.010f) * (1f - c) - Z * (H * 0.5f - 0.020f + 0.004f * c);
            var inward = -X * gx * (1f - 0.8f * c);
            var up = _s * Y;
            var fingers = (inward * 0.55f + Z * 0.75f - up * 0.15f).normalized;
            var back = (up + inward * 0.25f).normalized;
            var frame = Quaternion.LookRotation(fingers, back);
            var pose = new Pose { Wrist = grip, Frame = frame, Elbow = Elbow(side > 0), Curl = curl };
            Apply(h, pose);                                                             // measure the pinch on the real rig
            var pinch = (h.ThumbTip + (h.IndexTip + h.MiddleTip) * 0.5f) * 0.5f;
            var off = Quaternion.Inverse(h.HandRotationFrame) * (pinch - h.Wrist);
            pose.Wrist = grip - frame * off;
            pose.Elbow = Vector3.Lerp(Elbow(side > 0), C + Rh * 0.20f * side - Vector3.up * 0.48f + Fh * 0.12f, lift);
            return pose;
        }

        Pose CupPose(UnityEngine.Pose card) {
            var t = Cam.transform;
            // poker-style shield: the left hand stands as a cupped wall beside the card, palm toward it
            var p = card.position - t.right * 0.055f + t.forward * 0.035f + t.up * 0.005f;
            var fingers = (t.up * 0.9f + t.right * 0.12f + t.forward * 0.25f).normalized;
            var back = (-t.right * 0.8f - t.forward * 0.4f).normalized;
            return new Pose { Wrist = p - fingers * 0.06f, Frame = Quaternion.LookRotation(fingers, back),
                              Elbow = C - t.right * 0.2f - Vector3.up * 0.5f + Fh * 0.1f, Curl = Cup };
        }
    }
}
