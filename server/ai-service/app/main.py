"""
ai-service: chấm bức vẽ phía server và cung cấp nét vẽ cho BOT (FastAPI + onnxruntime).
Dùng CHUNG rasterizer/scoring với pipeline train (ml/quickdraw_ml) → kết quả trùng với lúc train và với Unity.

  POST /score            {category, strokes:[{x,y,t}]}  → {final_prob, first_recognized_ms, recognized, top3}
  GET  /bot/strokes      ?category=&difficulty=easy|normal|hard → một bức vẽ người thật + thời gian
  GET  /categories       danh sách đề
  GET  /health
  POST /archive          (tùy chọn) lưu PNG bức vẽ thắng lên S3 khi ARCHIVE_S3_BUCKET được đặt
  --- nội bộ (chỉ Nakama gọi, header X-Internal-Token = INTERNAL_TOKEN) ---
  POST   /internal/mail                  gửi email (mã quên mật khẩu) qua SMTP
  DELETE /internal/user/{user_id}/files  xóa mọi ảnh S3 của người dùng (xóa tài khoản)
"""
import json
import os
import random
from contextlib import asynccontextmanager
from typing import List, Optional

from fastapi import FastAPI, Header, HTTPException, Query
from pydantic import BaseModel, Field

from quickdraw_ml.scoring import OnnxScorer

MODELS_DIR = os.environ.get("MODELS_DIR", os.path.join(os.path.dirname(os.path.dirname(__file__)), "models"))
RECOGNIZE_THRESHOLD = float(os.environ.get("RECOGNIZE_THRESHOLD", "0.5"))
STEP_MS = int(os.environ.get("SCORE_STEP_MS", "250"))
MAX_POINTS = int(os.environ.get("MAX_POINTS", "8000"))
MAX_STROKES = int(os.environ.get("MAX_STROKES", "200"))
NET_EXTENT = 1000.0   # không gian tọa độ nét dùng chung với client (Unity StrokeSpace)



class StrokeIn(BaseModel):
    x: List[float]
    y: List[float]
    t: List[float] = Field(default_factory=list)


class ScoreIn(BaseModel):
    category: str
    strokes: List[StrokeIn]


class ArchiveIn(BaseModel):
    match_id: str
    category: str
    strokes: List[StrokeIn]
    user_id: Optional[str] = None


class MailIn(BaseModel):
    to: str
    subject: str = Field(max_length=200)
    text: str = Field(max_length=5000)
    html: Optional[str] = Field(default=None, max_length=20000)


class _State:
    scorer: Optional[OnnxScorer] = None
    categories: list = []
    bot_cache: dict = {}


S = _State()


def load():
    with open(os.path.join(MODELS_DIR, "categories.json"), encoding="utf-8") as f:
        S.categories = json.load(f)["categories"]
    S.scorer = OnnxScorer(os.path.join(MODELS_DIR, "model.onnx"), [c["id"] for c in S.categories])


@asynccontextmanager
async def lifespan(_app):
    try:
        load()
    except Exception as e:  # dịch vụ vẫn chạy để /health báo lỗi
        print(f"[ai-service] Không nạp được model: {e}")
    yield


app = FastAPI(title="AirDraw ai-service", version="1.0", lifespan=lifespan)


def _require_model():
    if S.scorer is None:
        raise HTTPException(503, "Model chưa được nạp (chép model.onnx + categories.json vào models/)")


def _labels():
    return [c["id"] for c in S.categories]


@app.get("/health")
def health():
    return {"status": "ok" if S.scorer else "degraded", "model_loaded": S.scorer is not None,
            "categories": len(S.categories)}


@app.get("/categories")
def categories():
    _require_model()
    return {"categories": S.categories}


def _validate(strokes: List[StrokeIn]):
    if len(strokes) > MAX_STROKES:
        raise HTTPException(413, "Quá nhiều nét")
    total = 0
    for s in strokes:
        if len(s.x) != len(s.y) or (s.t and len(s.t) != len(s.x)):
            raise HTTPException(422, "x, y, t phải cùng độ dài")
        total += len(s.x)
    if total > MAX_POINTS:
        raise HTTPException(413, "Quá nhiều điểm")


@app.post("/score")
def score(body: ScoreIn):
    """
    Chấm theo thời gian: model đoán lại sau mỗi STEP_MS với các điểm đã vẽ tới mốc đó.
    first_recognized_ms = mốc đầu tiên đề đúng đứng top-1 với xác suất ≥ RECOGNIZE_THRESHOLD.
    Nét không có t → coi như vẽ đều 20 ms/điểm.
    """
    _require_model()
    if body.category not in _labels():
        raise HTTPException(404, f"Đề không tồn tại: {body.category}")
    _validate(body.strokes)
    strokes, times, clock = [], [], 0.0
    for s in body.strokes:
        if not s.x:
            continue
        strokes.append((s.x, s.y))
        if s.t:
            times.append(list(s.t))
        else:
            times.append([clock + 20 * i for i in range(len(s.x))])
            clock = times[-1][-1] + 200
    if not strokes:
        return {"final_prob": 0.0, "first_recognized_ms": None, "recognized": False, "top3": []}
    r = S.scorer.score_timeline(body.category, strokes, times, step_ms=STEP_MS, threshold=RECOGNIZE_THRESHOLD)
    r["recognized"] = r["first_recognized_ms"] is not None
    return r


def _bot_drawings(category):
    if category not in S.bot_cache:
        path = os.path.join(MODELS_DIR, "bot_strokes", f"{category}.json")
        if not os.path.exists(path):
            raise HTTPException(404, f"Chưa có bot_strokes cho {category}")
        with open(path, encoding="utf-8") as f:
            S.bot_cache[category] = json.load(f)["drawings"]
    return S.bot_cache[category]


# Độ khó BOT = chọn bức vẽ theo confidence của model (đã sắp tăng dần) + hệ số thời gian.
# Dữ liệu Quick, Draw! là người vẽ bằng chuột/cảm ứng (~4.7 s/bức); bé vẽ bằng CỬ CHỈ TAY chậm hơn nhiều → bot kéo dài
# thời gian ×2.2–3.4 cho công bằng. Không vượt quá max_ms (mặc định 85% thời gian vẽ 40 s của trận).
DIFFICULTY = {
    "easy": (0.0, 0.45, 3.4),     # (từ phân vị, đến phân vị, hệ số thời gian)
    "normal": (0.35, 0.8, 2.8),
    "hard": (0.75, 1.0, 2.2),
}
BOT_MAX_MS = 34000


@app.get("/bot/strokes")
def bot_strokes(category: str = Query(...), difficulty: str = Query("normal"), seed: Optional[int] = None,
                max_ms: int = Query(BOT_MAX_MS, ge=1000, le=600000)):
    _require_model()
    if difficulty not in DIFFICULTY:
        raise HTTPException(422, "difficulty phải là easy|normal|hard")
    items = _bot_drawings(category)
    lo, hi, speed = DIFFICULTY[difficulty]
    a, b = int(lo * len(items)), max(int(lo * len(items)) + 1, int(hi * len(items)))
    rnd = random.Random(seed)
    it = items[rnd.randrange(a, min(b, len(items)))]
    if it["duration_ms"] > 0:
        speed = min(speed, max_ms / it["duration_ms"])   # bức vẽ dài: nén lại cho vừa thời gian vẽ
    # Quick, Draw! dùng tọa độ 0..255 → đổi sang không gian chung 0..1000 (y xuống) của client
    k = NET_EXTENT / 255.0
    strokes = [{"x": [round(v * k, 1) for v in s[0]], "y": [round(v * k, 1) for v in s[1]],
                "t": [int(t * speed) for t in s[2]]} for s in it["strokes"]]
    return {"category": category, "difficulty": difficulty, "confidence": it["confidence"],
            "duration_ms": int(it["duration_ms"] * speed), "strokes": strokes}


@app.post("/archive")
def archive(body: ArchiveIn):
    """Lưu PNG bức vẽ thắng lên S3 (chỉ khi đặt ARCHIVE_S3_BUCKET). Mặc định tắt."""
    bucket = os.environ.get("ARCHIVE_S3_BUCKET")
    if not bucket:
        return {"stored": False, "reason": "ARCHIVE_S3_BUCKET chưa được đặt"}
    _validate(body.strokes)
    from .archive import render_png, upload
    png = render_png([(s.x, s.y) for s in body.strokes])
    # Ảnh theo người dùng → xóa được khi người dùng xóa tài khoản
    owner = body.user_id or "anonymous"
    key = f"users/{owner}/winners/{body.category}/{body.match_id}.png"
    url = upload(bucket, key, png)
    return {"stored": True, "key": key, "url": url}


# ---------------------------------------------------------------------------------- nội bộ (Nakama → ai-service)

def _check_internal(token: Optional[str]):
    expected = os.environ.get("INTERNAL_TOKEN", "")
    if not expected or token != expected:
        raise HTTPException(401, "Sai hoặc thiếu X-Internal-Token")


@app.post("/internal/mail")
def internal_mail(body: MailIn, x_internal_token: Optional[str] = Header(default=None)):
    """Gửi email qua SMTP. Không ghi nội dung thư vào log (chứa mã đặt lại mật khẩu)."""
    _check_internal(x_internal_token)
    if "@" not in body.to or len(body.to) > 254:
        raise HTTPException(422, "Email không hợp lệ")
    from . import mailer
    try:
        mailer.send(body.to, body.subject, body.text, body.html)
    except Exception as e:  # lỗi SMTP → 502, không lộ chi tiết thư
        print(f"[ai-service] Lỗi gửi email: {type(e).__name__}")
        raise HTTPException(502, "Không gửi được email")
    return {"sent": True}


@app.delete("/internal/user/{user_id}/files")
def internal_delete_user_files(user_id: str, x_internal_token: Optional[str] = Header(default=None)):
    """Xóa mọi ảnh của người dùng trên S3 (prefix users/{id}/). Không có S3 → không có gì để xóa."""
    _check_internal(x_internal_token)
    if not user_id or "/" in user_id or ".." in user_id:
        raise HTTPException(422, "user_id không hợp lệ")
    bucket = os.environ.get("ARCHIVE_S3_BUCKET")
    if not bucket:
        return {"deleted": 0, "reason": "ARCHIVE_S3_BUCKET chưa được đặt"}
    from .archive import delete_prefix
    return {"deleted": delete_prefix(bucket, f"users/{user_id}/")}
