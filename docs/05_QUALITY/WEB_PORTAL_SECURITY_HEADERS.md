# Web portal: security headers and CSP (template, not deployed)
Status: template for the host chosen later (ADR-0014 Q3, ADR-0013). Nothing here is deployed; hosting is undecided.

## Build
`flutter build web --release --no-web-resources-cdn --csp` (from `mobile/`; CI builds exactly this).
- `--no-web-resources-cdn`: CanvasKit/Skwasm are bundled in `build/web/canvaskit/` and served from the portal origin; no CDN, no third-party host, no CDN fonts (Nunito is a bundled asset).
- `--csp`: the compiled JavaScript uses no dynamically generated code.
- Same-origin API: the portal calls `Uri.base.origin` (override with `--dart-define=API_BASE_URL=`). The portal host reverse-proxies `/api/` to the API, so the API needs no CORS. With separate origins add the API origin to `connect-src` and a CORS allow-list limited to the portal origin on the API.

## CSP (also set as a `<meta>` tag in `mobile/web/index.html`)
```
default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline';
img-src 'self' data: blob:; font-src 'self' data:; connect-src 'self'; worker-src 'self' blob:;
manifest-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'
```
Relaxations, and why they are needed (checked in a Chromium run of the real build, no violations reported):
- `'wasm-unsafe-eval'` in `script-src`: CanvasKit is WebAssembly. It does not allow `eval()` of JavaScript.
- `'unsafe-inline'` in `style-src`: Flutter web inserts `<style>` elements and inline styles while starting; there is no nonce on a static host. Scripts stay strict, so this does not open script injection. Revisit if a nonce can be injected by the host (`index.html` is the only page).
- `data:`/`blob:` for images and `blob:` for workers: used by the canvas renderer for decoded images.
- No inline `<script>` exists in `index.html`; `flutter_bootstrap.js` is a same-origin file.

## Headers the meta tag cannot carry (host config)
Nginx (the same lines work in Caddy with `header { ... }`):
```nginx
server {
  listen 443 ssl http2;
  root /srv/portal;                              # contents of mobile/build/web
  add_header Content-Security-Policy "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data:; connect-src 'self'; worker-src 'self' blob:; manifest-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'" always;
  add_header X-Content-Type-Options "nosniff" always;
  add_header Referrer-Policy "no-referrer" always;
  add_header Strict-Transport-Security "max-age=31536000; includeSubDomains" always;
  add_header Permissions-Policy "camera=(), microphone=(), geolocation=(), payment=()" always;
  add_header Cross-Origin-Opener-Policy "same-origin" always;
  location /api/ { proxy_pass http://127.0.0.1:5000; proxy_set_header Host $host; proxy_set_header X-Forwarded-Proto $scheme; }
  location = /index.html { add_header Cache-Control "no-cache" always; }          # re-add the headers above in each location that uses add_header
  location = /flutter_bootstrap.js { add_header Cache-Control "no-cache" always; }
  location / { try_files $uri /index.html; }
  types { application/wasm wasm; }              # CanvasKit needs the wasm MIME type
  gzip on; gzip_types text/javascript application/wasm application/json;   # or brotli
}
```
`add_header` in a `location` replaces the server-level ones in nginx: repeat the security headers there (or use `include`). Do not send `Access-Control-Allow-Origin: *`.

## Token handling (matches the CSP)
Access token in memory; refresh token in `sessionStorage` (key `le_refresh`), cleared on sign-out; nothing in `localStorage` except the UI language. Email links carry the one-time token in the URL **hash** (`/#/confirm-email?userId=..&token=..`), which browsers do not send to servers; `Referrer-Policy: no-referrer` keeps it out of `Referer`. A stolen refresh token is valid 30 days until ADR-0010 rotation lands: **launch prerequisite**.
