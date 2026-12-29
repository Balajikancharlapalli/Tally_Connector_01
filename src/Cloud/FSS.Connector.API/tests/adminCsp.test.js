import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'fs';
import path from 'path';

test('Admin Portal HTML complies with strict CSP (no inline scripts, no inline handlers, no javascript: URLs)', () => {
  const html = fs.readFileSync(path.resolve('public/admin/index.html'), 'utf8');
  assert.doesNotMatch(html, /\son\w+\s*=/i);
  assert.doesNotMatch(html, /javascript:/i);
  assert.match(html, /<script\s+src="\/admin\/admin\.js"\s+defer><\/script>/i);
  assert.doesNotMatch(html, /<script(?![^>]*\bsrc=)[^>]*>/i);
});
