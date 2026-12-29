import mysql from 'mysql2/promise';

let centralPool = null;
const customerPools = new Map();

export function validateCustomerId(customerId) {
  const num = Number(customerId);
  if (!Number.isInteger(num) || num <= 0) {
    throw new Error('INVALID_CUSTOMER_ID');
  }
  return num;
}

export function getCustomerDatabaseName(customerId) {
  const id = validateCustomerId(customerId);
  const dbName = `fss_customer_${id}`;
  if (!/^fss_customer_[1-9]\d*$/.test(dbName)) {
    throw new Error('INVALID_CUSTOMER_DB_NAME');
  }
  return dbName;
}

export function shouldAllowPublicKeyRetrieval(
  host = process.env.DB_HOST || 'localhost',
  envFlag = process.env.DB_ALLOW_PUBLIC_KEY_RETRIEVAL
) {
  if (String(envFlag || '').toLowerCase() === 'true') return true;
  return host === '127.0.0.1' || host === 'localhost';
}

export function getCentralPool() {
  if (!centralPool) {
    const host = process.env.DB_HOST || 'localhost';
    centralPool = mysql.createPool({
      host,
      port: Number(process.env.DB_PORT || 3306),
      user: process.env.DB_USER || 'root',
      password: process.env.DB_PASSWORD || '',
      database: process.env.DB_NAME || 'fss_connector_platform',
      allowPublicKeyRetrieval: shouldAllowPublicKeyRetrieval(host),
      waitForConnections: true,
      connectionLimit: 10,
      connectTimeout: 2000
    });
  }
  return centralPool;
}

export function getCustomerPool(customerId) {
  const id = validateCustomerId(customerId);
  if (!customerPools.has(id)) {
    const dbName = getCustomerDatabaseName(id);
    const host = process.env.DB_HOST || 'localhost';
    customerPools.set(id, mysql.createPool({
      host,
      port: Number(process.env.DB_PORT || 3306),
      user: process.env.DB_USER || 'root',
      password: process.env.DB_PASSWORD || '',
      database: dbName,
      allowPublicKeyRetrieval: true,
      waitForConnections: true,
      connectionLimit: 10,
      connectTimeout: 2000
    }));
  }
  return customerPools.get(id);
}

export async function closeCentralPool() {
  if (centralPool) {
    await centralPool.end();
    centralPool = null;
  }
  for (const pool of customerPools.values()) {
    await pool.end();
  }
  customerPools.clear();
}
