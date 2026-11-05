"""Tải dữ liệu Quick, Draw! (simplified ndjson) — chỉ đọc N dòng đầu mỗi category (stream, không tải cả file)."""
import json
import os
import urllib.parse
import urllib.request

BASE_URL = "https://storage.googleapis.com/quickdraw_dataset/full/simplified/"
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def load_categories(path=None):
    path = path or os.path.join(HERE, "categories.json")
    with open(path, encoding="utf-8") as f:
        return json.load(f)["categories"]


def raw_path(data_dir, cat_id):
    return os.path.join(data_dir, "raw", f"{cat_id}.ndjson")


def download(data_dir, per_class, extra=250, categories=None, log=print):
    """Tải per_class + extra bức vẽ "recognized" đầu tiên của mỗi category vào data_dir/raw/."""
    os.makedirs(os.path.join(data_dir, "raw"), exist_ok=True)
    for c in categories or load_categories():
        dst = raw_path(data_dir, c["id"])
        need = per_class + extra
        if os.path.exists(dst):
            with open(dst, encoding="utf-8") as f:
                have = sum(1 for _ in f)
            if have >= need:
                log(f"[download] {c['en']}: đã có {have} bức vẽ")
                continue
        url = BASE_URL + urllib.parse.quote(c["en"]) + ".ndjson"
        got = 0
        with urllib.request.urlopen(url, timeout=60) as resp, open(dst, "w", encoding="utf-8") as out:
            for raw in resp:
                d = json.loads(raw)
                if not d.get("recognized", False):
                    continue
                out.write(json.dumps({"key_id": d["key_id"], "drawing": d["drawing"]}) + "\n")
                got += 1
                if got >= need:
                    break
        log(f"[download] {c['en']}: {got} bức vẽ → {dst}")


def read_drawings(data_dir, cat_id, limit=None):
    out = []
    with open(raw_path(data_dir, cat_id), encoding="utf-8") as f:
        for line in f:
            out.append(json.loads(line)["drawing"])
            if limit and len(out) >= limit:
                break
    return out
