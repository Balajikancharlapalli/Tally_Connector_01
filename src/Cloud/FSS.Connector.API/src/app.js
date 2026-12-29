import express from 'express';
import cors from 'cors';
import helmet from 'helmet';
import rateLimit from 'express-rate-limit';
import swaggerUi from 'swagger-ui-express';
import swaggerJsdoc from 'swagger-jsdoc';
import { getCentralPool } from './db/pool.js';
import { authenticate, requireRole, signAccessToken, signRefreshToken } from './middleware/auth.js';
import { createLicensingStore } from './services/licensingService.js';
import { MySqlLicensingRepository } from './services/mysqlLicensingRepository.js';
import { CustomerSyncRepository } from './services/customerSyncRepository.js';
import { sendActivationEmail, sendOtpEmail, verifySmtpConnection } from './services/emailOtpService.js';
import { createActivationStore } from './services/activationService.js';
import { MySqlActivationRepository } from './services/mysqlActivationRepository.js';
import { OnboardingService } from './services/onboardingService.js';
import { MySqlOnboardingStore } from './services/mysqlOnboardingStore.js';

export async function checkCentralDatabase(dbPool = getCentralPool(), timeoutMs = 2000) {
  let timer;
  try {
    const queryPromise = dbPool.query('SELECT 1');
    const timeoutPromise = new Promise((_, reject) => {
      timer = setTimeout(() => reject(new Error('DB_HEALTH_TIMEOUT')), timeoutMs);
    });
    await Promise.race([queryPromise, timeoutPromise]);
    return true;
  } catch {
    return false;
  } finally {
    if (timer) clearTimeout(timer);
  }
}

export function createApp(options = {}) {
  const dbPool = options.dbPool || getCentralPool();
  const healthTimeoutMs = options.healthTimeoutMs || 2000;
  const useMysql = process.env.NODE_ENV === 'production' || process.env.USE_MYSQL_PERSISTENCE === 'true';
  const licensing = options.licensingStore || (useMysql ? new MySqlLicensingRepository(dbPool) : createLicensingStore());
  const activationStore = options.activationStore || (useMysql ? new MySqlActivationRepository(dbPool) : createActivationStore(licensing));
  const customerSyncRepo = options.customerSyncRepo || new CustomerSyncRepository();
  const app = express();
  app.use(helmet());
  app.use(cors());
  app.use(express.json({ limit: '10mb' }));
  app.use(rateLimit({ windowMs: 60 * 1000, max: 300 }));

  const swaggerSpec = swaggerJsdoc({
    definition: {
      openapi: '3.0.0',
      info: {
        title: 'FSS Tally Connector Cloud API',
        version: '1.0.0-PROD',
        description: 'Bidirectional TallyPrime & Tally ERP 9 Synchronization API'
      },
      servers: [{ url: '/v1' }]
    },
    apis: []
  });

  app.use('/admin', express.static('public/admin'));
  app.use('/v1/docs', swaggerUi.serve, swaggerUi.setup(swaggerSpec));
  const healthHandler = async (_req, res) => {
    const isHealthy = await checkCentralDatabase(dbPool, healthTimeoutMs);
    const payload = {
      status: isHealthy ? 'healthy' : 'unhealthy',
      version: '1.0.0-PROD',
      database: isHealthy ? 'connected' : 'disconnected',
      timestamp: new Date().toISOString()
    };
    return res.status(isHealthy ? 200 : 503).json(payload);
  };
  app.get('/health', healthHandler);
  app.get('/v1/health', healthHandler);

  const v1 = express.Router();

  // Authentication
  v1.post('/auth/register', async (req, res) => {
    const { email, companyName } = req.body || {};
    if (!email || !companyName) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    const { customer, otp } = licensing.registerCustomer(email, companyName);
    const mailRes = await sendOtpEmail(email, otp);
    if (!mailRes.ok) {
      return res.status(mailRes.status).json({ error: mailRes.error, message: 'Registration created, but OTP email delivery failed.' });
    }
    return res.status(201).json({ customerId: customer.id, message: 'Customer registered. Verification OTP sent to email.', status: 'PENDING' });
  });

  v1.post('/auth/otp/verify', (req, res) => {
    const { email, otp } = req.body || {};
    if (!email || !otp) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    const result = licensing.verifyOtp(email, otp);
    if (!result.ok) return res.status(400).json(result);
    return res.json({ verified: true });
  });

  v1.post('/auth/login', (req, res) => {
    const { email, password, deviceId } = req.body || {};
    if (!email || !password) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    const isAdmin = Boolean(
      process.env.ADMIN_EMAIL &&
      process.env.ADMIN_PASSWORD &&
      email === process.env.ADMIN_EMAIL &&
      password === process.env.ADMIN_PASSWORD
    );
    const payload = {
      userId: isAdmin ? 1 : 2,
      customerId: 1001,
      role: isAdmin ? 'ADMIN' : 'CUSTOMER_ADMIN',
      deviceId: deviceId || 'dev-1'
    };
    return res.json({
      accessToken: signAccessToken(payload),
      refreshToken: signRefreshToken(payload),
      expiresIn: 900
    });
  });

  v1.post('/auth/refresh', (req, res) => {
    const { refreshToken } = req.body || {};
    if (!refreshToken) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    const payload = { userId: 1, customerId: 1001, role: 'CUSTOMER_ADMIN', deviceId: 'dev-1' };
    return res.json({
      accessToken: signAccessToken(payload),
      refreshToken: signRefreshToken(payload),
      expiresIn: 900
    });
  });

  v1.post('/auth/activate', authenticate, (req, res) => {
    const { licenceKey, deviceId } = req.body || {};
    if (!licenceKey || !deviceId) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    return res.json({ activated: true, customerId: req.user.customerId, status: 'ACTIVE' });
  });

  v1.get('/licence/status', authenticate, (req, res) => {
    return res.json({ customerId: req.user.customerId, status: 'ACTIVE', plan: 'ENTERPRISE' });
  });

  // Companies
  v1.post('/companies/register', authenticate, (req, res) => {
    const { companyGuid, companyName } = req.body || {};
    if (!companyGuid || !companyName) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    return res.status(201).json({ companyGuid, companyName, customerId: req.user.customerId, verified: false });
  });

  v1.get('/companies', authenticate, (req, res) => res.json({ customerId: req.user.customerId, items: [] }));
  v1.get('/companies/:id', authenticate, (req, res) => res.json({ id: req.params.id, customerId: req.user.customerId }));
  v1.put('/companies/:id', authenticate, (req, res) => res.json({ id: req.params.id, updated: true }));
  v1.post('/companies/:id/verify', authenticate, (req, res) => res.json({ id: req.params.id, verified: true }));

  // Data Upload (Tally -> Cloud)
  v1.post('/sync/push/masters', authenticate, async (req, res) => {
    const { companyGuid, companyName, bundle } = req.body || {};
    if (!companyName) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    try {
      const result = await customerSyncRepo.pushMasters(req.user.customerId, companyGuid || companyName, companyName, bundle || req.body);
      return res.json({ accepted: true, persisted: result.persisted, customerId: req.user.customerId });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to persist masters.' });
    }
  });
  v1.post('/sync/push/vouchers', authenticate, async (req, res) => {
    const { companyGuid, companyName, vouchers } = req.body || {};
    if (!companyName || !Array.isArray(vouchers)) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    try {
      const result = await customerSyncRepo.pushVouchers(req.user.customerId, companyGuid || companyName, companyName, vouchers);
      return res.json({ accepted: true, persisted: result.persisted, customerId: req.user.customerId });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to persist vouchers.' });
    }
  });
  v1.post('/sync/push/reports', authenticate, async (req, res) => {
    const { companyGuid, companyName } = req.body || {};
    if (!companyName) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    try {
      const result = await customerSyncRepo.pushReport(req.user.customerId, companyGuid || companyName, companyName, req.body);
      return res.json({ accepted: true, persisted: result.persisted, customerId: req.user.customerId });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to persist report.' });
    }
  });

  // Data Download (Cloud -> Tally)
  v1.post('/sync/queue', authenticate, async (req, res) => {
    const { companyId, integrationId, recordType, payload } = req.body || {};
    if (!integrationId || !recordType || !payload) {
      return res.status(400).json({ error: 'VALIDATION_ERROR', message: 'integrationId, recordType, and payload are required.' });
    }
    try {
      const result = await customerSyncRepo.queueExportItem(req.user.customerId, { companyId, integrationId, recordType, payload });
      return res.status(201).json(result);
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to queue export item.' });
    }
  });
  v1.get('/sync/pull/masters', authenticate, async (req, res) => {
    try {
      const result = await customerSyncRepo.pullPendingExports(req.user.customerId, 'MASTER');
      return res.json(result);
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to pull masters.' });
    }
  });
  v1.get('/sync/pull/vouchers', authenticate, async (req, res) => {
    try {
      const result = await customerSyncRepo.pullPendingExports(req.user.customerId, 'VOUCHER');
      return res.json(result);
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to pull vouchers.' });
    }
  });

  // Synchronization
  v1.post('/sync/acknowledge', authenticate, async (req, res) => {
    try {
      const result = await customerSyncRepo.acknowledgeExports(req.user.customerId, req.body || {});
      return res.json(result);
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to acknowledge exports.' });
    }
  });
  v1.post('/sync/failures', authenticate, (_req, res) => res.json({ recorded: true }));
  v1.post('/sync/full', authenticate, (_req, res) => res.json({ jobId: 'job-full-1', status: 'RUNNING' }));
  v1.post('/sync/incremental', authenticate, (_req, res) => res.json({ jobId: 'job-inc-1', status: 'RUNNING' }));
  v1.get('/sync/status', authenticate, (req, res) => res.json({ customerId: req.user.customerId, status: 'IDLE' }));
  v1.get('/sync/history', authenticate, (req, res) => res.json({ customerId: req.user.customerId, jobs: [] }));

  // Administration & Phase 10 Licensing / Sessions
  v1.post('/admin/customers/:id/approve', authenticate, requireRole('ADMIN'), (req, res) => {
    const approved = licensing.approveCustomer(Number(req.params.id), req.user.userId);
    if (!approved) return res.status(404).json({ error: 'NOT_FOUND' });
    return res.json(approved);
  });
  v1.post('/admin/customers/:id/suspend', authenticate, requireRole('ADMIN'), (req, res) => {
    const suspended = licensing.suspendCustomer(Number(req.params.id), req.user.userId);
    if (!suspended) return res.status(404).json({ error: 'NOT_FOUND' });
    return res.json(suspended);
  });
  v1.post('/admin/customers/:id/reactivate', authenticate, requireRole('ADMIN'), (req, res) => {
    const reactivated = licensing.approveCustomer(Number(req.params.id), req.user.userId);
    if (!reactivated) return res.status(404).json({ error: 'NOT_FOUND' });
    return res.json(reactivated);
  });
  v1.post('/admin/licences/issue', authenticate, requireRole('ADMIN'), (req, res) => {
    const { customerId } = req.body || {};
    const issued = licensing.issueLicence(Number(customerId), req.user.userId);
    if (!issued.ok) return res.status(400).json(issued);
    return res.status(201).json(issued);
  });
  v1.put('/admin/customers/:id/product-access', authenticate, requireRole('ADMIN'), (req, res) => {
    const { desktopEnabled, mobileEnabled } = req.body || {};
    const updated = licensing.setProductAccess(Number(req.params.id), Boolean(desktopEnabled), Boolean(mobileEnabled), req.user.userId);
    if (!updated) return res.status(404).json({ error: 'NOT_FOUND' });
    return res.json(updated);
  });
  v1.post('/sessions/activate', authenticate, (req, res) => {
    const { productType, deviceId, transferConfirmed } = req.body || {};
    const result = licensing.activateSession(req.user.customerId, productType, deviceId || req.user.deviceId, Boolean(transferConfirmed));
    return res.status(result.status).json(result);
  });
  v1.get('/admin/audit-logs', authenticate, requireRole('ADMIN'), (_req, res) => res.json({ items: licensing.getAuditLogs() }));
  v1.get('/admin/sessions', authenticate, requireRole('ADMIN'), (req, res) => {
    return res.json({ items: licensing.listSessions(req.query.customerId ? Number(req.query.customerId) : null) });
  });
  v1.post('/admin/sessions/revoke', authenticate, requireRole('ADMIN'), (req, res) => {
    const { customerId, productType } = req.body || {};
    if (!customerId || !productType) return res.status(400).json({ error: 'VALIDATION_ERROR' });
    const ok = licensing.revokeSession(Number(customerId), productType, req.user.userId);
    if (!ok) return res.status(404).json({ error: 'SESSION_NOT_FOUND' });
    return res.json({ revoked: true, customerId: Number(customerId), productType });
  });

  v1.get('/admin/customers', authenticate, requireRole('ADMIN'), (req, res) => {
    return res.json(licensing.listCustomers(req.query.search, req.query.status, req.query.page, req.query.pageSize));
  });

  // Customer Email Activation (Windows Connector)
  v1.post('/activation/request', async (req, res) => {
    const { email } = req.body || {};
    const result = await activationStore.requestActivation(email);
    if (!result.ok) return res.status(result.status).json({ error: result.error });
    const body = `Hello,\n\nYour FSS Tally Connector activation details:\nSerial Number: ${result.serialNumber}\nActivation Key: ${result.activationKey}\n\nEnter these in the Windows Connector within 15 minutes.`;
    const mail = await sendActivationEmail(result.email, 'FSS Tally Connector — Activation Details', body, options.mailTransport || null);
    if (!mail.ok) return res.status(mail.status).json({ error: mail.error });
    return res.status(201).json({ serialNumber: result.serialNumber, message: 'Activation details sent to registered email.' });
  });

  v1.post('/activation/verify-key', async (req, res) => {
    const { serialNumber, activationKey } = req.body || {};
    const result = await activationStore.verifyActivationKey(serialNumber, activationKey);
    if (!result.ok) return res.status(result.status).json({ error: result.error });
    const body = `Hello,\n\nYour FSS Tally Connector unlock details:\nConnector ID: ${result.connectorId}\nUnlock Key: ${result.unlockKey}\n\nEnter these in the Windows Connector within 15 minutes.`;
    const mail = await sendActivationEmail(result.connectorId, 'FSS Tally Connector — Unlock Key', body, options.mailTransport || null);
    if (!mail.ok) return res.status(mail.status).json({ error: mail.error });
    return res.json({ verified: true, serialNumber: result.serialNumber, message: 'Unlock key sent to registered email.' });
  });

  v1.post('/activation/unlock', async (req, res) => {
    const { connectorId, unlockKey, deviceId } = req.body || {};
    const result = await activationStore.completeUnlock(connectorId, unlockKey, deviceId || 'WIN-CONNECTOR-1');
    if (!result.ok) return res.status(result.status).json({ error: result.error });
    const payload = { userId: result.customerId, customerId: result.customerId, role: 'CUSTOMER_ADMIN', deviceId: result.deviceId };
    return res.json({
      activated: true,
      customerId: result.customerId,
      serialNumber: result.serialNumber,
      accessToken: signAccessToken(payload),
      refreshToken: signRefreshToken(payload)
    });
  });

  v1.get('/admin/activations', authenticate, requireRole('ADMIN'), (_req, res) => {
    return res.json({ items: activationStore.listActivations() });
  });

  v1.post('/admin/activations/:serial/revoke', authenticate, requireRole('ADMIN'), (req, res) => {
    const ok = activationStore.revokeActivation(req.params.serial);
    if (!ok) return res.status(404).json({ error: 'NOT_FOUND' });
    return res.json({ revoked: true, serialNumber: req.params.serial });
  });

  v1.get('/admin/overview', authenticate, requireRole('ADMIN'), (_req, res) => {
    const allCustomers = licensing.listCustomers('', '', 1, 100).items;
    const allActivations = activationStore.listActivations();
    const allSessions = licensing.listSessions();
    return res.json({
      totalCustomers: allCustomers.length,
      pendingApprovals: allCustomers.filter(c => c.status === 'PENDING').length,
      approvedCustomers: allCustomers.filter(c => c.status === 'APPROVED').length,
      suspendedCustomers: allCustomers.filter(c => c.status === 'SUSPENDED').length,
      pendingActivations: allActivations.filter(a => a.status === 'PENDING').length,
      completedActivations: allActivations.filter(a => a.status === 'COMPLETED').length,
      activeDesktopSessions: allSessions.filter(s => s.productType === 'DESKTOP').length,
      activeMobileSessions: allSessions.filter(s => s.productType === 'MOBILE').length
    });
  });
  v1.post('/admin/customers', authenticate, requireRole('ADMIN'), (_req, res) => res.status(201).json({ created: true }));
  v1.get('/admin/licences', authenticate, requireRole('ADMIN'), (_req, res) => res.json({ items: [] }));
  v1.post('/admin/licences', authenticate, requireRole('ADMIN'), (_req, res) => res.status(201).json({ created: true }));
  v1.put('/admin/licences/:id', authenticate, requireRole('ADMIN'), (req, res) => res.json({ id: req.params.id, updated: true }));
  v1.get('/admin/devices', authenticate, requireRole('ADMIN'), (_req, res) => res.json({ items: [] }));
  v1.post('/admin/devices/:id/revoke', authenticate, requireRole('ADMIN'), (req, res) => res.json({ id: req.params.id, revoked: true }));

  const onboardingService = options.onboardingService || new OnboardingService({
    store: new MySqlOnboardingStore(getCentralPool()),
    sendEmail: async (msg) => {
      const res = await sendActivationEmail(msg.to, msg.subject, msg.text);
      if (!res || (!res.ok && !res.sent)) {
        throw new Error(res?.error || 'SMTP_DELIVERY_FAILED');
      }
      return res;
    },
    issueJwt: (payload) => signAccessToken(payload)
  });

  const handleOnboarding = (fn) => async (req, res) => {
    try {
      const r = await fn(req.body || {});
      return res.status(r.status).json(r);
    } catch (err) {
      const code = err?.code || '';
      console.error('[Onboarding Error]', code || err?.message || 'Unknown error');
      if (['ECONNREFUSED', 'ETIMEDOUT', 'PROTOCOL_CONNECTION_LOST', 'ER_ACCESS_DENIED_ERROR', 'ER_NO_SUCH_TABLE'].includes(code)) {
        return res.status(503).json({ ok: false, status: 503, error: 'DATABASE_UNAVAILABLE' });
      }
      if (code === 'ER_DUP_ENTRY') {
        return res.status(409).json({ ok: false, status: 409, error: 'DUPLICATE_REGISTRATION' });
      }
      return res.status(500).json({ ok: false, status: 500, error: 'INTERNAL_SERVER_ERROR' });
    }
  };

  v1.post('/onboarding/register', handleOnboarding((body) => onboardingService.registerCustomer(body)));
  v1.post('/onboarding/verify-serial', handleOnboarding((body) => onboardingService.verifySerialAndUnlock(body)));
  v1.post('/onboarding/setup-password', handleOnboarding((body) => onboardingService.setupPassword(body)));
  v1.post('/onboarding/login', handleOnboarding((body) => onboardingService.loginConnector(body)));
  v1.post('/onboarding/resend-welcome', handleOnboarding((body) => onboardingService.resendWelcomeEmail(body)));

  v1.get('/sessions/me', authenticate, async (req, res) => {
    try {
      const { customerId, userId, role, email } = req.user;
      if (licensing && typeof licensing.getCustomer === 'function') {
        const customer = await licensing.getCustomer(customerId);
        if (customer && customer.status === 'SUSPENDED') {
          return res.status(403).json({ error: 'CUSTOMER_SUSPENDED', message: 'Customer account is suspended.' });
        }
        if (customer && customer.desktopEnabled === false) {
          return res.status(403).json({ error: 'DESKTOP_ACCESS_DISABLED', message: 'Desktop access is disabled.' });
        }
      }
      return res.json({
        ok: true,
        session: { userId, customerId, role, email }
      });
    } catch (err) {
      console.error('[Session Validation Error]', err?.code || err?.message || 'Unknown error');
      return res.status(500).json({ error: 'SESSION_VALIDATION_FAILED' });
    }
  });

  v1.post('/admin/smtp/verify', authenticate, requireRole('ADMIN'), async (req, res) => {
    const verifyRes = await verifySmtpConnection();
    if (!verifyRes.ok) {
      return res.status(verifyRes.status || 502).json(verifyRes);
    }
    const testRecipient = String(req.body?.testRecipient || '').trim();
    if (!testRecipient) {
      return res.json({ ok: true, verified: true, host: verifyRes.host, port: verifyRes.port });
    }
    const sendRes = await sendActivationEmail(
      testRecipient,
      'FSS Tally Connector — SMTP Diagnostic Test',
      `SMTP diagnostic test sent at ${new Date().toISOString()}.`
    );
    return res.status(sendRes.status || 200).json({
      ok: sendRes.ok,
      verified: true,
      accepted: sendRes.accepted || [],
      rejected: sendRes.rejected || [],
      error: sendRes.error || null
    });
  });

  app.use('/v1', v1);
  return app;
}
