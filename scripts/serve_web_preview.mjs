#!/usr/bin/env node
// Local test preview of the Flutter web build (docs/01_ARCHITECTURE/PROPOSALS/P1_FLUTTER_WEB_TEST_TARGET.md).
// Serves mobile/build/web with SPA fallback and proxies /api to the API. Binds 127.0.0.1 only. No dependencies.
//   node scripts/serve_web_preview.mjs            (PORT=8080, API_TARGET=http://localhost:5000, WEB_ROOT=mobile/build/web)
// Build the app with --dart-define=API_BASE_URL=http://localhost:8080 so the browser calls this origin.
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const MIME = {
  '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8', '.json': 'application/json; charset=utf-8', '.wasm': 'application/wasm',
  '.png': 'image/png', '.jpg': 'image/jpeg', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.otf': 'font/otf',
  '.ttf': 'font/ttf', '.woff2': 'font/woff2', '.txt': 'text/plain; charset=utf-8', '.map': 'application/json',
};

/** Resolves a URL path to a file inside root, or null when it would escape root. */
export function resolveInside(root, urlPath) {
  let decoded;
  try { decoded = decodeURIComponent(urlPath); } catch { return null; }
  if (decoded.includes('\0')) return null;
  const rootAbs = path.resolve(root);
  const target = path.resolve(rootAbs, '.' + path.posix.normalize('/' + decoded));
  return target === rootAbs || target.startsWith(rootAbs + path.sep) ? target : null;
}

export function createServer({ root, apiTarget }) {
  const api = new URL(apiTarget);
  return http.createServer((req, res) => {
    const url = new URL(req.url, 'http://local');
    if (url.pathname === '/api' || url.pathname.startsWith('/api/')) return proxy(req, res, api);
    if (req.method !== 'GET' && req.method !== 'HEAD') { res.writeHead(405).end(); return; }
    let file = resolveInside(root, url.pathname);
    if (!file) { res.writeHead(403).end('Forbidden'); return; }
    if (fs.existsSync(file) && fs.statSync(file).isDirectory()) file = path.join(file, 'index.html');
    if (!fs.existsSync(file)) {
      if (path.extname(url.pathname)) { res.writeHead(404).end('Not found'); return; }
      file = path.join(path.resolve(root), 'index.html'); // SPA fallback
    }
    if (!fs.existsSync(file)) { res.writeHead(404).end('Not found (build the web app first)'); return; }
    res.writeHead(200, { 'Content-Type': MIME[path.extname(file).toLowerCase()] ?? 'application/octet-stream', 'Cache-Control': 'no-store' });
    if (req.method === 'HEAD') res.end(); else fs.createReadStream(file).pipe(res);
  });
}

function proxy(req, res, api) {
  const out = http.request({
    hostname: api.hostname, port: api.port || 80, path: req.url, method: req.method,
    headers: { ...req.headers, host: api.host },
  }, (r) => { res.writeHead(r.statusCode, r.headers); r.pipe(res); });
  out.on('error', () => { if (!res.headersSent) res.writeHead(502, { 'Content-Type': 'text/plain' }); res.end('API not reachable'); });
  req.pipe(out);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const here = path.dirname(fileURLToPath(import.meta.url));
  const root = process.env.WEB_ROOT ?? path.join(here, '..', 'mobile', 'build', 'web');
  const apiTarget = process.env.API_TARGET ?? 'http://localhost:5000';
  const port = Number(process.env.PORT ?? 8080);
  createServer({ root, apiTarget }).listen(port, '127.0.0.1', () =>
    console.log(`Web preview (local testing only): http://127.0.0.1:${port}  ->  /api proxied to ${apiTarget}`));
}
