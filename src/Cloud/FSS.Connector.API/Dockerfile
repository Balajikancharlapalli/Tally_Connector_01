FROM node:22-alpine
WORKDIR /app

COPY src/Cloud/FSS.Connector.API/package*.json ./
RUN npm ci --omit=dev

COPY src/Cloud/FSS.Connector.API/src ./src
COPY src/Cloud/FSS.Connector.API/public ./public
COPY database ./database

ENV NODE_ENV=production
EXPOSE 4000

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD wget -qO- http://127.0.0.1:4000/health || exit 1

CMD ["node", "src/server.js"]
