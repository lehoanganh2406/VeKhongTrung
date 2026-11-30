# Build context = THƯ MỤC GỐC repo (để dùng chung code rasterizer/scoring của ml/quickdraw_ml).
FROM python:3.11-slim
ENV PYTHONUNBUFFERED=1 PIP_NO_CACHE_DIR=1 MODELS_DIR=/app/models
WORKDIR /app
ARG WITH_S3=false
COPY server/ai-service/requirements.txt ./
# wheels/: (tùy chọn) wheel tải sẵn trên máy host khi mạng tới PyPI chậm — xem server/README / Makefile "wheels"
COPY server/ai-service/wheels ./wheels
RUN if ls ./wheels/*.whl >/dev/null 2>&1; then OFFLINE="--no-index"; else OFFLINE=""; fi \
 && pip install --default-timeout=300 --retries 10 $OFFLINE --find-links ./wheels -r requirements.txt \
 && if [ "$WITH_S3" = "true" ]; then pip install --default-timeout=300 --retries 10 boto3; fi \
 && rm -rf ./wheels
COPY ml/quickdraw_ml/__init__.py ml/quickdraw_ml/cleaning.py ml/quickdraw_ml/rasterizer.py ml/quickdraw_ml/scoring.py ml/quickdraw_ml/timing.py ./quickdraw_ml/
COPY server/ai-service/app ./app
COPY server/ai-service/models ./models
EXPOSE 8000
HEALTHCHECK --interval=15s --timeout=3s --retries=5 CMD python -c "import urllib.request,sys; sys.exit(0 if urllib.request.urlopen('http://localhost:8000/health').status==200 else 1)"
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
