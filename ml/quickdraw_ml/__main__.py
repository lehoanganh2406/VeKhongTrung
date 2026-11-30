"""
CLI:  python -m quickdraw_ml <lệnh> [tùy chọn]
  download   tải dữ liệu Quick, Draw! (stream N dòng đầu mỗi category)
  train      dựng dataset (cache) + huấn luyện
  evaluate   đánh giá trên tập test → metrics.json, confusion_matrix.png
  export     xuất model.onnx + model_info.json, sinh bot_strokes/, golden file
  all        chạy toàn bộ theo thứ tự
Biến môi trường / tùy chọn: --per-class (mặc định 4000), --epochs (10), --data-dir (data), --out-dir (output).
"""
import argparse
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def main(argv=None):
    ap = argparse.ArgumentParser(prog="quickdraw_ml")
    ap.add_argument("command", choices=["download", "train", "evaluate", "export", "golden", "all"])
    ap.add_argument("--per-class", type=int, default=int(os.environ.get("PER_CLASS", 4000)))
    ap.add_argument("--epochs", type=int, default=int(os.environ.get("EPOCHS", 10)))
    ap.add_argument("--bot-count", type=int, default=int(os.environ.get("BOT_COUNT", 200)))
    ap.add_argument("--data-dir", default=os.environ.get("DATA_DIR", os.path.join(HERE, "data")))
    ap.add_argument("--out-dir", default=os.environ.get("OUT_DIR", os.path.join(HERE, "output")))
    a = ap.parse_args(argv)

    from . import data
    cats = data.load_categories()
    cache = os.path.join(a.data_dir, f"dataset_{a.per_class}_hand.npz")
    os.makedirs(a.out_dir, exist_ok=True)
    t0 = time.time()

    def arrays():
        import numpy as np
        from . import dataset
        if os.path.exists(cache):
            z = np.load(cache)
            return {k: z[k] for k in z.files}
        return dataset.build(a.data_dir, a.per_class, cache)

    if a.command in ("download", "all"):
        data.download(a.data_dir, a.per_class, extra=a.bot_count + 50)
    if a.command in ("train", "all"):
        from .train import train
        model, params = train(arrays(), len(cats), a.out_dir, epochs=a.epochs)
        with open(os.path.join(a.out_dir, "params.json"), "w") as f:
            json.dump({"params": params, "per_class": a.per_class, "epochs": a.epochs}, f)
    if a.command in ("evaluate", "all"):
        from .evaluate import evaluate
        from .export import load_model
        p = json.load(open(os.path.join(a.out_dir, "params.json")))["params"]
        evaluate(load_model(a.out_dir, len(cats)), arrays(), cats, a.out_dir, params=p)
    if a.command in ("export", "all"):
        from .export import export, load_model
        from .bot import export_bot_strokes
        export(load_model(a.out_dir, len(cats)), cats, a.out_dir)
        export_bot_strokes(a.data_dir, a.per_class, a.out_dir, a.bot_count)
    if a.command in ("golden", "export", "all"):
        from . import golden
        golden.write(a.data_dir)
        golden.write_cleaning(a.data_dir)
        if os.path.exists(os.path.join(a.out_dir, "model.onnx")):
            golden.write_model_reference(a.out_dir)
    print(f"[done] {a.command} trong {time.time() - t0:.0f}s")


if __name__ == "__main__":
    sys.exit(main())
