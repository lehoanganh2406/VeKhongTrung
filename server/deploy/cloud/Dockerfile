# Máy chủ cloud (Render, gói free): Nakama + ai-service trong MỘT container, CSDL Postgres trên Neon.
# Build context = THƯ MỤC GỐC repo:  docker build -f server/deploy/cloud/Dockerfile .
# Chỉ mở một cổng 7350 (Nakama HTTP API + WebSocket); ai-service chỉ nghe 127.0.0.1:8000.
ARG NAKAMA_VERSION=3.42.0

FROM node:20-alpine AS build
WORKDIR /src
COPY server/nakama/package.json server/nakama/package-lock.json ./
RUN npm ci
COPY server/nakama/tsconfig.json ./
COPY server/nakama/src ./src
RUN npx tsc

FROM heroiclabs/nakama:${NAKAMA_VERSION} AS nakama

FROM python:3.11-slim-bookworm
ENV PYTHONUNBUFFERED=1 PIP_NO_CACHE_DIR=1 MODELS_DIR=/app/models PORT=7350
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates tini && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY server/ai-service/requirements.txt ./
RUN pip install -r requirements.txt
COPY ml/quickdraw_ml/__init__.py ml/quickdraw_ml/cleaning.py ml/quickdraw_ml/rasterizer.py ml/quickdraw_ml/scoring.py ml/quickdraw_ml/timing.py ./quickdraw_ml/
COPY server/ai-service/app ./app
COPY server/ai-service/models ./models
COPY --from=nakama /nakama/nakama /nakama/nakama
COPY --from=build /src/build/index.js /nakama/data/modules/index.js
COPY server/nakama/local.yml /nakama/data/local.yml
# Khóa server/http của app (để máy chủ luôn khớp bản app build từ cùng commit)
COPY Assets/Resources/ServerConfig.json /app/ServerConfig.json
COPY server/deploy/cloud/start.sh /start.sh
RUN chmod +x /start.sh && useradd -m -u 1000 user && chown -R user:user /nakama /app
USER user
EXPOSE 7350
ENTRYPOINT ["/usr/bin/tini", "--", "/start.sh"]
