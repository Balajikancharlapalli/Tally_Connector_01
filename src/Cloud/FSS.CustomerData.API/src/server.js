import 'dotenv/config';
import http from 'http';
import mysql from 'mysql2/promise';
import { createCustomerDataApp } from './app.js';

const PORT = Number(process.env.PORT || 4100);
const CUSTOMER_API_KEY = process.env.CUSTOMER_API_KEY || '';

if (!CUSTOMER_API_KEY) {
  console.error('FATAL: CUSTOMER_API_KEY must be set.');
  process.exit(1);
}

const pool = mysql.createPool({
  host: process.env.DB_HOST || '127.0.0.1',
  port: Number(process.env.DB_PORT || 3306),
  user: process.env.DB_USER,
  password: process.env.DB_PASSWORD,
  database: process.env.DB_NAME,
  waitForConnections: true,
  connectionLimit: 10
});

const app = createCustomerDataApp({
  pool,
  apiKey: CUSTOMER_API_KEY,
  allowedTenantId: process.env.ALLOWED_TENANT_ID || ''
});

const server = http.createServer(app);
server.listen(PORT, () => {
  console.log(`FSS Customer Data API listening on port ${PORT}`);
});

async function shutdown(signal) {
  console.log(`Received ${signal}. Shutting down gracefully...`);
  server.close(async () => {
    await pool.end().catch(() => {});
    process.exit(0);
  });
}

process.on('SIGINT', () => shutdown('SIGINT'));
process.on('SIGTERM', () => shutdown('SIGTERM'));
