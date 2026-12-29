import 'dotenv/config';
import http from 'http';
import { WebSocketServer } from 'ws';
import { createApp } from './app.js';

const PORT = Number(process.env.PORT || 4000);
const app = createApp();
const server = http.createServer(app);
const wss = new WebSocketServer({ server, path: '/v1/ws' });

wss.on('connection', (ws) => {
  ws.send(JSON.stringify({ event: 'CONNECTED', timestamp: new Date().toISOString() }));
  ws.on('message', (data) => {
    ws.send(JSON.stringify({ event: 'ACK', received: data.toString() }));
  });
});

server.listen(PORT, () => {
  console.log(`FSS Connector Cloud API listening on port ${PORT}`);
});

function shutdown(signal) {
  console.log(`Received ${signal}. Shutting down gracefully...`);
  wss.close(() => {
    server.close(() => {
      process.exit(0);
    });
  });
}

process.on('SIGINT', () => shutdown('SIGINT'));
process.on('SIGTERM', () => shutdown('SIGTERM'));
