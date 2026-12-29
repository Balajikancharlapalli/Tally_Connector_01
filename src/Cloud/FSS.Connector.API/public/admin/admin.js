let accessToken = null;
const val = (id) => document.getElementById(id).value;
const log = (data) => {
  document.getElementById('output').textContent = JSON.stringify(data, null, 2);
};

async function login() {
  const statusEl = document.getElementById('loginStatus');
  const btn = document.getElementById('btnLogin');
  if (statusEl) statusEl.textContent = 'Signing in...';
  if (btn) btn.disabled = true;
  try {
    const res = await fetch('/v1/auth/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: val('email'), password: val('password'), deviceId: 'ADMIN-WEB' })
    });
    const data = await res.json();
    if (res.ok && data.accessToken) {
      accessToken = data.accessToken;
      document.getElementById('authState').textContent = 'Authenticated';
      document.getElementById('password').value = '';
      if (statusEl) statusEl.textContent = '';
      const gate = document.getElementById('loginGate');
      const sidebar = document.getElementById('adminSidebar');
      const mainWrap = document.getElementById('adminMainWrap');
      if (gate) gate.style.display = 'none';
      if (sidebar) sidebar.style.display = 'flex';
      if (mainWrap) mainWrap.style.display = 'flex';
    } else if (statusEl) {
      statusEl.textContent = data.error || 'Authentication failed.';
    }
    log({ status: res.status, authenticated: Boolean(accessToken) });
  } catch {
    if (statusEl) statusEl.textContent = 'Unable to reach authentication server.';
  } finally {
    if (btn) btn.disabled = false;
  }
}

function logout() {
  accessToken = null;
  document.getElementById('authState').textContent = 'Signed Out';
  const gate = document.getElementById('loginGate');
  const sidebar = document.getElementById('adminSidebar');
  const mainWrap = document.getElementById('adminMainWrap');
  if (gate) gate.style.display = 'flex';
  if (sidebar) sidebar.style.display = 'none';
  if (mainWrap) mainWrap.style.display = 'none';
  log({ signedOut: true });
}

async function callApi(path, method, body) {
  if (!accessToken) return log({ error: 'Please sign in first.' });
  const res = await fetch(path, {
    method,
    headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + accessToken },
    body: body ? JSON.stringify(body) : undefined
  });
  log({ status: res.status, data: await res.json() });
}

document.addEventListener('DOMContentLoaded', () => {
  document.getElementById('btnLogin').addEventListener('click', login);
  document.getElementById('btnLogout').addEventListener('click', logout);
  document.getElementById('btnApprove').addEventListener('click', () => callApi('/v1/admin/customers/' + val('custId') + '/approve', 'POST'));
  document.getElementById('btnReactivate').addEventListener('click', () => callApi('/v1/admin/customers/' + val('custId') + '/reactivate', 'POST'));
  document.getElementById('btnSuspend').addEventListener('click', () => {
    if (confirm('Suspend customer and revoke all sessions?')) {
      callApi('/v1/admin/customers/' + val('custId') + '/suspend', 'POST');
    }
  });
  document.getElementById('btnIssueLicence').addEventListener('click', () => callApi('/v1/admin/licences/issue', 'POST', { customerId: Number(val('custId')) }));
  document.getElementById('btnRevokeLicence').addEventListener('click', () => {
    if (confirm('Revoke licence?')) {
      callApi('/v1/admin/licences/' + val('custId'), 'PUT', { status: 'REVOKED' });
    }
  });
  document.getElementById('btnDesktopOnly').addEventListener('click', () => callApi('/v1/admin/customers/' + val('custId') + '/product-access', 'PUT', { desktopEnabled: true, mobileEnabled: false }));
  document.getElementById('btnMobileOnly').addEventListener('click', () => callApi('/v1/admin/customers/' + val('custId') + '/product-access', 'PUT', { desktopEnabled: false, mobileEnabled: true }));
  document.getElementById('btnBothAccess').addEventListener('click', () => callApi('/v1/admin/customers/' + val('custId') + '/product-access', 'PUT', { desktopEnabled: true, mobileEnabled: true }));
  document.getElementById('btnAuditLogs').addEventListener('click', () => callApi('/v1/admin/audit-logs', 'GET'));
  document.getElementById('btnOverview').addEventListener('click', () => callApi('/v1/admin/overview', 'GET'));
  document.getElementById('btnLoadCustomers').addEventListener('click', () => callApi('/v1/admin/customers?search=' + encodeURIComponent(val('searchQ')), 'GET'));
  document.getElementById('btnLoadActivations').addEventListener('click', () => callApi('/v1/admin/activations', 'GET'));
  document.getElementById('btnLoadSessions').addEventListener('click', () => callApi('/v1/admin/sessions', 'GET'));
  document.getElementById('btnRevokeDesktop').addEventListener('click', () => {
    if (confirm('Revoke Desktop session?')) {
      callApi('/v1/admin/sessions/revoke', 'POST', { customerId: Number(val('custId')), productType: 'DESKTOP' });
    }
  });

  const btnTogglePwd = document.getElementById('btnTogglePassword');
  const pwdInput = document.getElementById('password');
  if (btnTogglePwd && pwdInput) {
    btnTogglePwd.addEventListener('click', () => {
      const hidden = pwdInput.type === 'password';
      pwdInput.type = hidden ? 'text' : 'password';
      btnTogglePwd.textContent = hidden ? 'Hide' : 'Show';
    });
  }

  const navItems = document.querySelectorAll('#adminNav .nav-item');
  const sections = document.querySelectorAll('.section-panel');
  const pageHeading = document.getElementById('pageHeading');
  navItems.forEach((item) => {
    item.addEventListener('click', () => {
      const target = item.getAttribute('data-section');
      navItems.forEach((n) => n.classList.remove('active'));
      item.classList.add('active');
      sections.forEach((s) => s.classList.toggle('active', s.id === 'section-' + target));
      if (pageHeading) pageHeading.textContent = item.textContent;
    });
  });
  document.getElementById('btnRevokeMobile').addEventListener('click', () => {
    if (confirm('Revoke Mobile session?')) {
      callApi('/v1/admin/sessions/revoke', 'POST', { customerId: Number(val('custId')), productType: 'MOBILE' });
    }
  });
});
