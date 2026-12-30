// Self-check: node --test scripts/serve_web_preview.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createServer, resolveInside } from './serve_web_preview.mjs';

const listen = (s) => new Promise((r) => s.listen(0, '127.0.0.1', () => r(s.address().port)));
const get = (port, p, opts = {}) => new Promise((resolve, reject) => {
  http.request({ port, host: '127.0.0.1', path: p, ...opts }, (r) => {
    let body = ''; r.on('data', (d) => body += d); r.on('end', () => resolve({ status: r.statusCode, headers: r.headers, body }));
  }).on('error', reject).end();
});

test('serves files, wasm mime, SPA fallback, blocks traversal, proxies /api', async () => {
  const outer = fs.mkdtempSync(path.join(os.tmpdir(), 'web-'));
  const root = path.join(outer, 'root');
  fs.mkdirSync(root);
  fs.writeFileSync(path.join(outer, 'secret.txt'), 'SECRET');
  fs.writeFileSync(path.join(root, 'index.html'), '<html>app</html>');
  fs.writeFileSync(path.join(root, 'a.wasm'), 'x');
  const upstream = http.createServer((req, res) => res.end(`api:${req.method}:${req.url}`));
  const upPort = await listen(upstream);
  const server = createServer({ root, apiTarget: `http://127.0.0.1:${upPort}` });
  const port = await listen(server);
  try {
    assert.match((await get(port, '/')).body, /app/);
    assert.equal((await get(port, '/a.wasm')).headers['content-type'], 'application/wasm');
    assert.match((await get(port, '/some/route')).body, /app/);
    assert.equal((await get(port, '/missing.js')).status, 404);
    for (const p of ['/../secret.txt', '/..%2fsecret.txt', '/%2e%2e/secret.txt']) assert.doesNotMatch((await get(port, p)).body, /SECRET/);
    assert.equal((await get(port, '/%00')).status, 403);
    assert.equal((await get(port, '/api/v1/x?y=1', { method: 'POST' })).body, 'api:POST:/api/v1/x?y=1');
  } finally { server.close(); upstream.close(); }
  assert.equal(resolveInside('/srv/w', '/../etc/passwd'), '/srv/w/etc/passwd');
  assert.equal(resolveInside('/srv/w', '/%00'), null);
});
