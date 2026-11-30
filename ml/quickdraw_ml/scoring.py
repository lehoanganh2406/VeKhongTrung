"""
Chấm một bức vẽ theo thời gian (dùng chung cho xuất bot_strokes và ai-service):
cho model đoán lại ở các mốc thời gian (mỗi step_ms) với các điểm đã vẽ tới mốc đó;
first_recognized_ms = mốc đầu tiên top-1 == đề và xác suất ≥ threshold.
"""
import numpy as np

from . import cleaning, rasterizer


def strokes_until(strokes, times, t_ms):
    out = []
    for (xs, ys), ts in zip(strokes, times):
        k = 0
        while k < len(ts) and ts[k] <= t_ms:
            k += 1
        if k > 0:
            out.append((xs[:k], ys[:k]))
    return out


class OnnxScorer:
    def __init__(self, model_path, labels):
        import onnxruntime as ort
        self.sess = ort.InferenceSession(model_path, providers=["CPUExecutionProvider"])
        self.labels = labels

    def probs(self, strokes):
        img = rasterizer.rasterize(cleaning.clean(strokes)).astype(np.float32)[None, None]
        return self.sess.run(["probs"], {"input": img})[0][0]

    def top3(self, strokes):
        p = self.probs(strokes)
        idx = np.argsort(-p)[:3]
        return [{"category": self.labels[i], "prob": float(p[i])} for i in idx]

    def score_timeline(self, category, strokes, times, step_ms=250, threshold=0.5):
        ci = self.labels.index(category)
        end = max((ts[-1] for ts in times if ts), default=0)
        first = None
        t = step_ms
        while t <= end + step_ms:
            part = strokes_until(strokes, times, t)
            if part:
                p = self.probs(part)
                if int(np.argmax(p)) == ci and p[ci] >= threshold:
                    first = t
                    break
            t += step_ms
        final = self.probs(strokes) if strokes else np.zeros(len(self.labels))
        idx = np.argsort(-final)[:3]
        return {"final_prob": float(final[ci]), "first_recognized_ms": first,
                "top3": [{"category": self.labels[i], "prob": float(final[i])} for i in idx]}
