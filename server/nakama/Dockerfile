# ARG dùng trong FROM phải khai báo trước FROM đầu tiên
ARG NAKAMA_VERSION=3.42.0

# Bước 1: biên dịch module TypeScript → build/index.js
FROM node:20-alpine AS build
WORKDIR /src
RUN apk add --no-cache git
COPY package.json package-lock.json* ./
RUN npm install
COPY tsconfig.json ./
COPY src ./src
RUN npx tsc

# Bước 2: image Nakama kèm module
FROM heroiclabs/nakama:${NAKAMA_VERSION}
COPY --from=build /src/build/index.js /nakama/data/modules/index.js
COPY local.yml /nakama/data/local.yml
