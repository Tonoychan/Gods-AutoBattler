# The blueprint / admin server. Build from the repo root:  docker build -f server/Dockerfile .
FROM node:22-alpine
WORKDIR /server
COPY server/package.json server/package-lock.json ./
RUN npm ci --omit=dev
COPY server/ ./
# everything it writes goes to GODS_DATA_DIR (a volume), never into the image
ENV NODE_ENV=production PORT=3000 GODS_DATA_DIR=/data
EXPOSE 3000
CMD ["node", "server.js"]
