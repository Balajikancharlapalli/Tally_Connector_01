import jwt from 'jsonwebtoken';

export function getJwtSecret() {
  if (process.env.NODE_ENV === 'production' && !process.env.JWT_SECRET) {
    throw new Error('FATAL: JWT_SECRET must be set in production.');
  }
  return process.env.JWT_SECRET || 'fss-tally-connector-dev-secret-change-in-prod';
}

const JWT_SECRET = getJwtSecret();

export function signAccessToken(payload) {
  return jwt.sign({ ...payload, tokenType: 'access' }, JWT_SECRET, { expiresIn: '15m' });
}

export function signRefreshToken(payload) {
  return jwt.sign({ ...payload, tokenType: 'refresh' }, JWT_SECRET, { expiresIn: '7d' });
}

export function verifyRefreshToken(token) {
  const decoded = jwt.verify(token, JWT_SECRET);
  if (decoded.tokenType !== 'refresh') {
    throw new Error('INVALID_REFRESH_TOKEN');
  }
  return decoded;
}

export function authenticate(req, res, next) {
  const authHeader = req.headers.authorization;
  if (!authHeader || !authHeader.startsWith('Bearer ')) {
    return res.status(401).json({ error: 'UNAUTHORIZED', message: 'Missing Bearer token' });
  }
  const token = authHeader.slice(7);
  try {
    const decoded = jwt.verify(token, JWT_SECRET);
    if (decoded.tokenType === 'refresh') {
      return res.status(401).json({ error: 'INVALID_TOKEN', message: 'Refresh token cannot be used as access token' });
    }
    const userId = decoded.userId ?? decoded.sub;
    if (!userId || !decoded.customerId || !decoded.role) {
      return res.status(401).json({ error: 'INVALID_TOKEN', message: 'Token missing required identity claims' });
    }
    // Resolve customer identity strictly from authenticated credentials
    req.user = {
      userId,
      customerId: decoded.customerId,
      role: decoded.role,
      deviceId: decoded.deviceId,
      email: decoded.email
    };
    return next();
  } catch {
    return res.status(401).json({ error: 'INVALID_TOKEN', message: 'Token invalid or expired' });
  }
}

export function requireRole(...roles) {
  return (req, res, next) => {
    if (!req.user || !roles.includes(req.user.role)) {
      return res.status(403).json({ error: 'FORBIDDEN', message: 'Insufficient permissions' });
    }
    return next();
  };
}
