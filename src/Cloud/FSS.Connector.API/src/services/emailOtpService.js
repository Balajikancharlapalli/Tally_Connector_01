let cachedTransport = null;
let cachedConfigKey = '';

export function getSmtpConfig() {
  return {
    host: (process.env.SMTP_HOST || '').trim(),
    port: Number(process.env.SMTP_PORT || 587),
    secure: String(process.env.SMTP_SECURE || 'false').toLowerCase() === 'true',
    user: (process.env.SMTP_USER || '').trim(),
    password: process.env.SMTP_PASSWORD || '',
    fromEmail: (process.env.SMTP_FROM_EMAIL || '').trim(),
    fromName: (process.env.SMTP_FROM_NAME || 'Friends Software Solutions - FSS Tally Connector').trim()
  };
}

export function isSmtpConfigured(cfg = getSmtpConfig()) {
  return Boolean(cfg.host && cfg.port > 0 && cfg.user && cfg.password && cfg.fromEmail);
}

function classifySmtpError(err) {
  const code = String(err?.code || '').toUpperCase();
  const responseCode = Number(err?.responseCode || 0);
  const msg = String(err?.message || '').toLowerCase();

  if (code === 'EAUTH' || responseCode === 535 || msg.includes('invalid login') || msg.includes('authentication')) {
    return { error: 'SMTP_AUTH_FAILED', reason: 'Authentication failed' };
  }
  if (code === 'ESOCKET' || msg.includes('tls') || msg.includes('ssl') || msg.includes('certificate')) {
    return { error: 'SMTP_TLS_ERROR', reason: 'TLS handshake or socket error' };
  }
  if (code === 'ETIMEDOUT' || msg.includes('timeout')) {
    return { error: 'SMTP_TIMEOUT', reason: 'SMTP connection or socket timeout' };
  }
  if (code === 'ECONNREFUSED' || code === 'ENOTFOUND' || code === 'EHOSTUNREACH') {
    return { error: 'SMTP_CONNECTION_FAILED', reason: 'Unable to reach SMTP server' };
  }
  return { error: 'SMTP_DELIVERY_FAILED', reason: 'SMTP delivery failed' };
}

async function getReusableTransport(cfg) {
  const key = `${cfg.host}:${cfg.port}:${cfg.secure}:${cfg.user}:${cfg.fromEmail}`;
  if (cachedTransport && cachedConfigKey === key) {
    return cachedTransport;
  }
  const nodemailer = (await import('nodemailer')).default;
  cachedTransport = nodemailer.createTransport({
    host: cfg.host,
    port: cfg.port,
    secure: cfg.secure,
    requireTLS: !cfg.secure,
    pool: true,
    maxConnections: 3,
    maxMessages: 50,
    connectionTimeout: 10000,
    greetingTimeout: 10000,
    socketTimeout: 15000,
    tls: {
      minVersion: 'TLSv1.2'
    },
    auth: {
      user: cfg.user,
      pass: cfg.password
    }
  });
  cachedConfigKey = key;
  return cachedTransport;
}

export function resetSmtpTransportCache() {
  if (cachedTransport && typeof cachedTransport.close === 'function') {
    try { cachedTransport.close(); } catch {}
  }
  cachedTransport = null;
  cachedConfigKey = '';
}

export async function verifySmtpConnection(customTransport = null) {
  const cfg = getSmtpConfig();
  if (!customTransport && !isSmtpConfigured(cfg)) {
    return { ok: false, status: 503, error: 'SMTP_NOT_CONFIGURED' };
  }
  try {
    const transport = customTransport || await getReusableTransport(cfg);
    if (typeof transport.verify === 'function') {
      await transport.verify();
    }
    return { ok: true, status: 200, host: cfg.host, port: cfg.port, secure: cfg.secure };
  } catch (err) {
    const classified = classifySmtpError(err);
    console.error('[SMTP] verify_error', {
      timestamp: new Date().toISOString(),
      operation: 'verify',
      code: err?.code || null,
      error: classified.error,
      reason: classified.reason
    });
    return { ok: false, status: 502, error: classified.error };
  }
}

export async function sendOtpEmail(toEmail, otp, customTransport = null) {
  if (!toEmail || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(toEmail)) {
    return { ok: false, status: 400, error: 'INVALID_EMAIL' };
  }

  const cfg = getSmtpConfig();
  if (!customTransport && !isSmtpConfigured(cfg)) {
    return { ok: false, status: 503, error: 'SMTP_NOT_CONFIGURED' };
  }

  try {
    const transport = customTransport || await getReusableTransport(cfg);
    const info = await transport.sendMail({
      from: `"${cfg.fromName}" <${cfg.fromEmail || 'noreply@fss.local'}>`,
      to: toEmail,
      subject: 'FSS Tally Connector – Your Verification OTP',
      text: `Your verification code is ${otp}. It expires in 5 minutes.`
    });
    const accepted = Array.isArray(info?.accepted) ? info.accepted : [];
    const rejected = Array.isArray(info?.rejected) ? info.rejected : [];
    if (rejected.includes(toEmail) || (info && Array.isArray(info.accepted) && accepted.length === 0)) {
      return { ok: false, status: 502, error: 'SMTP_RECIPIENT_REJECTED' };
    }
    return { ok: true, status: 200 };
  } catch (err) {
    const classified = classifySmtpError(err);
    console.error('[SMTP] otp_email_error', {
      timestamp: new Date().toISOString(),
      operation: 'sendOtpEmail',
      code: err?.code || null,
      error: classified.error,
      reason: classified.reason
    });
    return { ok: false, status: 502, error: classified.error };
  }
}

export async function sendActivationEmail(toEmail, subject, bodyText, customTransport = null) {
  if (!toEmail || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(toEmail)) {
    return { ok: false, sent: false, status: 400, error: 'INVALID_EMAIL' };
  }
  const cfg = getSmtpConfig();
  if (!customTransport && !isSmtpConfigured(cfg)) {
    return { ok: false, sent: false, status: 503, error: 'SMTP_NOT_CONFIGURED' };
  }
  try {
    const transport = customTransport || await getReusableTransport(cfg);
    const info = await transport.sendMail({
      from: `"${cfg.fromName}" <${cfg.fromEmail || 'noreply@fss.local'}>`,
      to: toEmail,
      subject,
      text: bodyText
    });
    const accepted = Array.isArray(info?.accepted) ? info.accepted : [];
    const rejected = Array.isArray(info?.rejected) ? info.rejected : [];
    const isRejected = rejected.includes(toEmail) || (info && Array.isArray(info.accepted) && accepted.length === 0);

    console.info('[SMTP] activation_email_result', {
      timestamp: new Date().toISOString(),
      operation: 'sendActivationEmail',
      messageId: info?.messageId || null,
      acceptedCount: accepted.length,
      rejectedCount: rejected.length
    });

    if (isRejected) {
      return {
        ok: false,
        sent: false,
        status: 502,
        error: 'SMTP_RECIPIENT_REJECTED',
        accepted,
        rejected
      };
    }

    return {
      ok: true,
      sent: true,
      status: 200,
      messageId: info?.messageId || null,
      accepted,
      rejected
    };
  } catch (err) {
    const classified = classifySmtpError(err);
    console.error('[SMTP] activation_email_error', {
      timestamp: new Date().toISOString(),
      operation: 'sendActivationEmail',
      code: err?.code || null,
      error: classified.error,
      reason: classified.reason
    });
    return { ok: false, sent: false, status: 502, error: classified.error };
  }
}
