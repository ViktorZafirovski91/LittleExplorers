# Web

Angular 18 workspace with one app: the content studio (`projects/cms`). The parent web portal is Flutter web in `mobile/` (see [ADR-0014](../docs/01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0014-f01-parent-web-portal-flutter-web.md)); the former Angular `portal` was removed.

- Dev server: `npx ng serve cms` (proxies `/api`, see `projects/cms/proxy.conf.json`).
- Build: `npx ng build cms` (output in `dist/cms`).
- Tests: `CHROME_BIN=<chrome> npx ng test cms --watch=false --browsers=ChromeHeadlessCI`.
