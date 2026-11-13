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


def delete_prefix(bucket, prefix):
    """Xóa mọi object có tiền tố (ảnh của một người dùng). Trả về số object đã xóa."""
    import os

    import boto3
    s3 = boto3.client("s3", region_name=os.environ.get("AWS_REGION"))
    deleted = 0
    for page in s3.get_paginator("list_objects_v2").paginate(Bucket=bucket, Prefix=prefix):
        keys = [{"Key": o["Key"]} for o in page.get("Contents", [])]
        if keys:
            s3.delete_objects(Bucket=bucket, Delete={"Objects": keys})
            deleted += len(keys)
    return deleted
