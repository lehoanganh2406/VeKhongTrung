# Môi trường train tái lập được (CPU). Dùng: docker compose -f docker-compose.ml.yml run --rm ml <lệnh>
FROM python:3.11-slim
ENV PYTHONUNBUFFERED=1 PIP_NO_CACHE_DIR=1
WORKDIR /ml
RUN pip install --index-url https://download.pytorch.org/whl/cpu torch \
 && pip install "numpy>=1.26" "onnx>=1.16" "onnxruntime>=1.18" "matplotlib>=3.8" "pytest>=8"
COPY categories.json ./
COPY quickdraw_ml ./quickdraw_ml
COPY tests ./tests
COPY golden ./golden
ENTRYPOINT ["python", "-m", "quickdraw_ml"]
CMD ["all"]
