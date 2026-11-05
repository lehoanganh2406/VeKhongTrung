"""Vẽ PNG 256x256 từ nét (Pillow) và upload S3 (boto3; thông tin xác thực lấy từ IAM role / biến môi trường AWS)."""
import io

from PIL import Image, ImageDraw

from quickdraw_ml import rasterizer


def render_png(strokes, size=256, pad=16):
    px = rasterizer.to_pixels(strokes, size=size, pad=pad)
    img = Image.new("RGB", (size, size), "white")
    d = ImageDraw.Draw(img)
    for xs, ys in px:
        pts = list(zip(xs, ys))
        if len(pts) == 1:
            x, y = pts[0]
            d.ellipse([x - 3, y - 3, x + 3, y + 3], fill="black")
        else:
            d.line(pts, fill="black", width=6, joint="curve")
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


def upload(bucket, key, data):
    import os

    import boto3
    s3 = boto3.client("s3", region_name=os.environ.get("AWS_REGION"))
    s3.put_object(Bucket=bucket, Key=key, Body=data, ContentType="image/png")
    return f"s3://{bucket}/{key}"
