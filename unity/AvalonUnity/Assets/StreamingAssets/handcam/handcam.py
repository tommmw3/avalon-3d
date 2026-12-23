# Avalon hand camera: reads the webcam, tracks one hand with MediaPipe Hands and streams it to the game over UDP.
# Approach from ganeshsar/UnityPythonMediaPipeHands (MIT): capture on its own thread, MediaPipe Hands with
# model_complexity 0, landmarks piped to Unity. Here they go over UDP, together with a small JPEG of the camera
# for the player's video tile.
#   127.0.0.1:5065  "H x y size c0 c1 c2 c3 c4 pinch thumb" (x, y mirrored 0..1, curls 0..1 thumb..pinky) or "N"
#   127.0.0.1:5066  JPEG frame, 256x192, mirrored
#   127.0.0.1:5067  the game sends "hb" every second; no heartbeat for 6 s and this script exits.
# Usage: python handcam.py [--cam N] [--selftest SECONDS]
import socket, sys, threading, time
import cv2
import numpy as np
import mediapipe as mp

ARGS = sys.argv[1:]
def arg(name, default):
    return type(default)(ARGS[ARGS.index(name) + 1]) if name in ARGS else default

class Capture(threading.Thread):
    daemon = True
    def __init__(self, index):
        super().__init__(); self.frame = None; self.index = index; self.ok = False
    def run(self):
        cap = None
        for i in ([self.index] if self.index >= 0 else [0, 1, 2]):
            c = cv2.VideoCapture(i, cv2.CAP_DSHOW)
            c.set(cv2.CAP_PROP_FRAME_WIDTH, 640); c.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)
            good = False
            for _ in range(15):            # a virtual camera (Animaze) answers with a flat frame; a real one has detail
                r, f = c.read()
                if r and f is not None and (self.index >= 0 or f.std() > 12): good = True; break   # a camera you picked is always taken
                time.sleep(0.05)
            if good: cap = c; print("camera", i, flush=True); break
            c.release()
        if cap is None: print("no camera", flush=True); return
        self.ok = True
        while True:
            r, f = cap.read()
            if r: self.frame = f
            else: time.sleep(0.01)

def angle(a, b, c):
    u, v = a - b, c - b
    cos = np.dot(u, v) / (np.linalg.norm(u) * np.linalg.norm(v) + 1e-6)
    return np.degrees(np.arccos(np.clip(cos, -1, 1)))

FINGERS = [(1, 2, 3, 4), (5, 6, 7, 8), (9, 10, 11, 12), (13, 14, 15, 16), (17, 18, 19, 20)]

def describe(lm, wl):
    p = np.array([[l.x, l.y, l.z] for l in lm.landmark]); w = np.array([[l.x, l.y, l.z] for l in wl.landmark])
    curls = []
    for k, (a, b, c, d) in enumerate(FINGERS):
        bend = (180 - angle(w[0] if k else w[a], w[b], w[c])) + (180 - angle(w[b], w[c], w[d]))
        curls.append(float(np.clip(bend / (110 if k == 0 else 170), 0, 1)))
    size = float(np.linalg.norm(p[0, :2] - p[9, :2]))                 # wrist to middle knuckle, on screen
    pinch = float(np.linalg.norm(w[4] - w[8]) / (np.linalg.norm(w[0] - w[9]) + 1e-6))
    thumb = 0
    if min(curls[1:]) > 0.55 and curls[0] < 0.35:                       # fist with the thumb out: up or down
        dy = (p[4, 1] - p[2, 1]) / (size + 1e-6)
        thumb = 1 if dy < -0.6 else (-1 if dy > 0.6 else 0)
    x, y = float(p[0, 0] * 0.5 + p[9, 0] * 0.5), float(p[0, 1] * 0.5 + p[9, 1] * 0.5)
    return "H %.4f %.4f %.4f %s %.3f %d" % (x, y, size, " ".join("%.3f" % c for c in curls), pinch, thumb)

def main():
    selftest = arg("--selftest", 0.0)
    cap = Capture(arg("--cam", -1)); cap.start()
    out = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    hb = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); hb.bind(("127.0.0.1", 5067)); hb.setblocking(False)
    last_hb = t0 = time.time(); last_jpg = 0; frames = hands_seen = 0
    with mp.solutions.hands.Hands(max_num_hands=1, model_complexity=0,
                                  min_detection_confidence=0.6, min_tracking_confidence=0.5) as hands:
        while True:
            try:
                while True: hb.recvfrom(64); last_hb = time.time()
            except (BlockingIOError, ConnectionResetError): pass
            now = time.time()
            if selftest:
                if now - t0 > selftest: print("selftest frames=%d hands=%d camera=%s" % (frames, hands_seen, cap.ok), flush=True); return
            elif now - last_hb > 6: return
            f = cap.frame
            if f is None: time.sleep(0.02); continue
            cap.frame = None
            f = cv2.flip(f, 1); frames += 1
            rgb = cv2.cvtColor(f, cv2.COLOR_BGR2RGB); rgb.flags.writeable = False
            res = hands.process(rgb)
            if res.multi_hand_landmarks:
                hands_seen += 1
                msg = describe(res.multi_hand_landmarks[0], res.multi_hand_world_landmarks[0])
            else: msg = "N"
            out.sendto(msg.encode(), ("127.0.0.1", 5065))
            if now - last_jpg > 1 / 15:
                last_jpg = now
                ok, jpg = cv2.imencode(".jpg", cv2.resize(f, (256, 192)), [cv2.IMWRITE_JPEG_QUALITY, 70])
                if ok: out.sendto(jpg.tobytes(), ("127.0.0.1", 5066))

if __name__ == "__main__":
    main()
