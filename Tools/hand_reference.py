#!/usr/bin/env python3
"""
Pipeline THAM CHIẾU nhận diện bàn tay BlazeHand (onnxruntime) — cùng toán với C# Assets/Scripts/Input/HandTracking/BlazeHandMath.cs.
Dùng để kiểm chứng bản C# và sinh file golden cho unit test:
    ml/.venv/bin/python Tools/hand_reference.py                       # ghi Assets/Tests/EditMode/Data/hand_golden.txt
    ml/.venv/bin/python Tools/hand_reference.py --image anh.jpg --out ket_qua.png   # vẽ 21 điểm lên ảnh bất kỳ
Quy ước giống shader ImageTransform của Unity: ảnh gốc DƯỚI-trái, lấy mẫu song tuyến tại tâm texel, ngoài ảnh = đen, giá trị 0..1.
"""
import argparse, os
import numpy as np, onnxruntime as ort
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
HAND = os.path.join(ROOT, "Assets/Resources/AI/Hand")


def T(d): return np.array([[1, 0, d[0]], [0, 1, d[1]]], np.float64)
def S(sx, sy): return np.array([[sx, 0, 0], [0, sy, 0]], np.float64)
def R(t): c, s = np.cos(t), np.sin(t); return np.array([[c, -s, 0], [s, c, 0]], np.float64)
def mul(a, b): return (np.vstack([a, [0, 0, 1]]) @ np.vstack([b, [0, 0, 1]]))[:2]
def inv(a): return np.linalg.inv(np.vstack([a, [0, 0, 1]]))[:2]
def ap(m, p): return m[:, :2] @ np.asarray(p, np.float64) + m[:, 2]


def sample(img, m, n):
    H, W, _ = img.shape
    rows, cols = np.mgrid[0:n, 0:n].astype(np.float64)
    x = m[0, 0] * cols + m[0, 1] * rows + m[0, 2]
    y = m[1, 0] * cols + m[1, 1] * rows + m[1, 2]
    mask = (x >= 0) & (x <= W) & (y >= 0) & (y <= H)
    fx = np.clip(x - 0.5, 0, W - 1); fy = np.clip(y - 0.5, 0, H - 1)
    x0 = np.floor(fx).astype(int); y0 = np.floor(fy).astype(int)
    x1 = np.minimum(x0 + 1, W - 1); y1 = np.minimum(y0 + 1, H - 1)
    ax = (fx - x0)[..., None]; ay = (fy - y0)[..., None]
    c = (img[y0, x0] * (1 - ax) + img[y0, x1] * ax) * (1 - ay) + (img[y1, x0] * (1 - ax) + img[y1, x1] * ax) * ay
    return (c * mask[..., None]).astype(np.float32)


def roi_from_landmarks(lt, scale=2.0):
    d = lt[9] - lt[0]; rot = 0.5 * np.pi - np.arctan2(d[1], d[0])
    ctr = lt.mean(0); c, s = np.cos(-rot), np.sin(-rot)
    p = lt - ctr; q = np.stack([p[:, 0] * c - p[:, 1] * s, p[:, 0] * s + p[:, 1] * c], 1)
    lo, hi = q.min(0), q.max(0); mid = 0.5 * (lo + hi)
    c2, s2 = np.cos(rot), np.sin(rot)
    return ctr + np.array([mid[0] * c2 - mid[1] * s2, mid[0] * s2 + mid[1] * c2]), max(hi - lo) * scale, rot


def decode_palm(anchors, i, b):
    a = 192 * anchors[i, :2]
    d = (a + b[8:10]) - (a + b[4:6]); up = d / np.linalg.norm(d)
    center = a + b[0:2] + 0.5 * max(b[2], b[3]) * up
    return center, max(b[2], b[3]) * 2.6, 0.5 * np.pi - np.arctan2(d[1], d[0])


def same_hand(r1, r2):
    """Hai vùng là CÙNG một bàn tay nếu tâm cách nhau < 0.5 × cạnh nhỏ hơn (giống BlazeHandMath.SameHand)."""
    return np.linalg.norm(np.asarray(r1[0]) - np.asarray(r2[0])) < 0.5 * min(r1[1], r2[1])


def select_palms(anchors, boxes, logits, threshold=0.5, max_hands=2, existing=()):
    """Giống BlazeHandMath.SelectPalms: ứng viên điểm giảm dần, bỏ ứng viên trùng tay đã chọn / đang bám theo."""
    lim = np.log(threshold / (1 - threshold))
    order = [int(i) for i in np.argsort(-logits, kind="stable") if logits[i] >= lim]
    out = []
    for i in order:
        r = decode_palm(anchors, i, boxes[i].astype(np.float64))
        if any(same_hand(r, e) for e in list(existing) + [o[1] for o in out]): continue
        out.append((i, r))
        if len(out) >= max_hands: break
    return out


def landmarks(lmk, img, M, roi):
    center, bsize, rot = roi
    s2 = bsize / 224.0
    M2 = mul(M, mul(mul(mul(T(center), S(s2, -s2)), R(rot)), T((-112, -112))))
    raw, presence = lmk.run(["Identity", "Identity_1"], {"input_1": sample(img, M2, 224)[None]})
    raw = raw.reshape(21, 3)
    return np.array([ap(M2, raw[k, :2]) for k in range(21)]), float(presence.reshape(-1)[0])


def run_multi(path, max_hands=2):
    """Nhiều bàn tay: detector một lần → chọn tối đa max_hands lòng bàn tay khác nhau → 21 điểm cho từng tay."""
    img = np.asarray(Image.open(path).convert("RGB"), dtype=np.float64)[::-1] / 255.0
    H, W, _ = img.shape
    anchors = np.loadtxt(os.path.join(HAND, "hand_anchors.csv"), delimiter=",")
    det = ort.InferenceSession(os.path.join(HAND, "hand_detector.onnx"), providers=["CPUExecutionProvider"])
    lmk = ort.InferenceSession(os.path.join(HAND, "hand_landmarks_detector.onnx"), providers=["CPUExecutionProvider"])
    size = max(W, H); sc = size / 192.0
    M = mul(T((0.5 * (W - size), 0.5 * (H + size))), S(sc, -sc))
    boxes, scores = det.run(["Identity", "Identity_1"], {"input_1": sample(img, M, 192)[None]})
    hands = []
    for i, roi in select_palms(anchors, boxes[0], scores[0, :, 0], max_hands=max_hands):
        lm, pres = landmarks(lmk, img, M, roi)
        hands.append(dict(index=i, roi=roi, presence=pres, lm=lm))
    return W, H, hands


def run(path):
    img_top = np.asarray(Image.open(path).convert("RGB"), dtype=np.float64) / 255.0
    H, W, _ = img_top.shape
    img = img_top[::-1]
    anchors = np.loadtxt(os.path.join(HAND, "hand_anchors.csv"), delimiter=",")
    det = ort.InferenceSession(os.path.join(HAND, "hand_detector.onnx"), providers=["CPUExecutionProvider"])
    lmk = ort.InferenceSession(os.path.join(HAND, "hand_landmarks_detector.onnx"), providers=["CPUExecutionProvider"])
    size = max(W, H); sc = size / 192.0
    M = mul(T((0.5 * (W - size), 0.5 * (H + size))), S(sc, -sc))
    boxes, scores = det.run(["Identity", "Identity_1"], {"input_1": sample(img, M, 192)[None]})
    i = int(np.argmax(scores[0, :, 0])); b = boxes[0, i].astype(np.float64)
    score = 1 / (1 + np.exp(-np.clip(scores[0, i, 0], -100, 100)))
    a = 192 * anchors[i, :2]
    d = (a + b[8:10]) - (a + b[4:6]); up = d / np.linalg.norm(d)
    center = a + b[0:2] + 0.5 * max(b[2], b[3]) * up; bsize = max(b[2], b[3]) * 2.6
    rot = 0.5 * np.pi - np.arctan2(d[1], d[0])
    s2 = bsize / 224.0
    M2 = mul(M, mul(mul(mul(T(center), S(s2, -s2)), R(rot)), T((-112, -112))))
    raw, presence = lmk.run(["Identity", "Identity_1"], {"input_1": sample(img, M2, 224)[None]})
    raw = raw.reshape(21, 3); presence = float(presence.reshape(-1)[0])
    lm = np.array([ap(M2, raw[k, :2]) for k in range(21)])
    Minv = inv(M); lt = np.array([ap(Minv, p) for p in lm])
    track = roi_from_landmarks(lt)
    # Khung 2 (bám theo): chạy landmarker trên vùng lấy từ 21 điểm khung 1 (không chạy detector)
    lm2, presence2 = landmarks(lmk, img, M, track)
    return dict(W=W, H=H, index=i, score=score, box=b, roi=(center, bsize, rot), presence=presence, lm=lm, track=track,
                lm2=lm2, presence2=presence2)


def main():
    ap_ = argparse.ArgumentParser()
    ap_.add_argument("--image", default=os.path.join(ROOT, "Assets/Tests/EditMode/Data/hand_sample.jpg"))
    ap_.add_argument("--golden", default=os.path.join(ROOT, "Assets/Tests/EditMode/Data/hand_golden.txt"))
    ap_.add_argument("--out", help="ảnh PNG vẽ 21 điểm (gốc trên-trái)")
    ap_.add_argument("--multi-golden", default=os.path.join(ROOT, "Assets/Tests/EditMode/Data/hand_golden_multi.txt"))
    a = ap_.parse_args()
    W, H, hands = run_multi(a.image)
    print(f"nhiều tay: tìm thấy {len(hands)} bàn tay · " + ", ".join(
        f"anchor {h['index']} có tay {h['presence']:.3f} tâm ({h['roi'][0][0]:.1f},{h['roi'][0][1]:.1f})" for h in hands))
    r = run(a.image)
    print(f"ảnh {r['W']}x{r['H']} · detector anchor {r['index']} điểm {r['score']:.3f} · có tay {r['presence']:.3f}")
    if a.out:
        im = Image.open(a.image).convert("RGB"); dr = ImageDraw.Draw(im)
        for h in hands:
            for k, (x, y) in enumerate(h["lm"]):
                yy = H - y; dr.ellipse([x - 6, yy - 6, x + 6, yy + 6], fill=(255, 0, 0) if k == 8 else (0, 255, 0))
        im.save(a.out); print("đã vẽ:", a.out)
        return
    (cx, cy), bs, rt = r["roi"]; (tx, ty), ts, tr = r["track"]
    with open(a.golden, "w") as f:
        f.write("# Golden BlazeHand (Tools/hand_reference.py, onnxruntime). Tọa độ texture: gốc dưới-trái, pixel.\n")
        f.write(f"size {r['W']} {r['H']}\n")
        f.write(f"detector {r['index']} {r['score']:.6f}\n")
        f.write("box " + " ".join(f"{v:.6f}" for v in r["box"]) + "\n")
        f.write(f"roi {cx:.6f} {cy:.6f} {bs:.6f} {rt:.6f}\n")
        f.write(f"presence {r['presence']:.6f}\n")
        for k, (x, y) in enumerate(r["lm"]): f.write(f"lm {k} {x:.4f} {y:.4f}\n")
        f.write(f"track {tx:.6f} {ty:.6f} {ts:.6f} {tr:.6f}\n")
        f.write(f"presence2 {r['presence2']:.6f}\n")
        for k, (x, y) in enumerate(r["lm2"]): f.write(f"lm2 {k} {x:.4f} {y:.4f}\n")
    print("đã ghi golden:", a.golden)
    with open(a.multi_golden, "w") as f:
        f.write("# Golden nhiều bàn tay (Tools/hand_reference.py run_multi). hand <k> <anchor> <presence> <tâm x> <tâm y> <cạnh> <góc>; hlm <k> <i> <x> <y>\n")
        for k, h in enumerate(hands):
            (cx, cy), bs, rt = h["roi"]
            f.write(f"hand {k} {h['index']} {h['presence']:.6f} {cx:.6f} {cy:.6f} {bs:.6f} {rt:.6f}\n")
            for i, (x, y) in enumerate(h["lm"]): f.write(f"hlm {k} {i} {x:.4f} {y:.4f}\n")
    print("đã ghi golden nhiều tay:", a.multi_golden)


if __name__ == "__main__":
    main()
