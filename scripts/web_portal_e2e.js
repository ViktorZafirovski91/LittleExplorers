// Manual live check of the F01 web portal (ADR-0014) with Playwright; not run in CI. Drives the real UI through the
// Flutter semantics tree: register -> email link -> confirm -> sign in -> profile -> PIN -> export download ->
// delete + cancel (Cancel only while pending) -> reload -> sign out -> forgot/reset link -> sign in. See SCAFFOLD.md "Web portal".
//   OUTBOX=/tmp/le-outbox BASE=http://127.0.0.1:8090 NODE_PATH=$(npm root -g) node scripts/web_portal_e2e.js
// The API must run with Identity__Email__OutboxPath=$OUTBOX and Identity__Email__WebBaseUrl=$BASE, behind scripts/serve_web_preview.mjs.
const { chromium } = require('playwright');
const fs = require('fs');
const TMP = fs.mkdtempSync(require('os').tmpdir() + '/portal-e2e-');
const OUT = process.env.OUTBOX, BASE = process.env.BASE ?? 'http://127.0.0.1:8090';
const log = (...a) => console.log(...a);
const sleep = ms => new Promise(r => setTimeout(r, ms));
(async () => {
  const browser = await chromium.launch();
  const ctx = await browser.newContext({ acceptDownloads: true, viewport: { width: 1280, height: 800 }, locale: 'en-US' });
  const page = await ctx.newPage();
  const problems = [];
  page.on('console', m => { if (['error','warning'].includes(m.type())) problems.push(m.type() + ': ' + m.text()); });
  page.on('pageerror', e => problems.push('pageerror: ' + e.message));
  const email = `parent${Date.now()}@example.test`, pw = 'Correct-Horse-Battery9';
  const snap = async (tag) => { const s = await page.locator('body').ariaSnapshot().catch(e => 'ERR ' + e.message); log(`--- ${tag}\n${s}`); };
  const step = async (name, fn) => { try { await fn(); log('OK  ', name); } catch (e) { log('FAIL', name, '\n', String(e.message).split('\n').slice(0,6).join('\n')); await snap('at failure: ' + name); throw e; } };
  const waitText = (t) => page.getByText(t).first().waitFor({ timeout: 15000 });
  const field = (name) => { const l = page.getByRole('textbox', { name }); return Object.assign(l, {}) ; };
  // A goto that only changes the hash is a same-document navigation: the already-running app may or may not act on it,
  // which made the reset-link step flaky. Leave the document first so the app always boots fresh on the link, then wait
  // for the app to be interactive: network idle plus a landmark that proves the semantics tree is up. No fixed sleeps.
  const reloadAndWait = async (ready) => { await page.reload(); await page.waitForLoadState('networkidle'); await ready.first().waitFor({ timeout: 20000 }); };
  const gotoHash = async (url, ready) => { await page.goto('about:blank'); await page.goto(url, { waitUntil: 'load' }); await page.waitForLoadState('networkidle'); await ready.first().waitFor({ timeout: 20000 }); };
  const typeIn = async (name, text) => { await page.getByRole('textbox', { name }).click(); await sleep(150); await page.keyboard.press('Control+A'); await page.keyboard.type(text, { delay: 10 }); await sleep(100); };
  await step('load portal', async () => { await page.goto(BASE + '/'); await page.getByRole('button', { name: 'Sign in' }).first().waitFor({ timeout: 30000 }); });
  await snap('login');
  await step('register', async () => {
    await page.getByRole('button', { name: 'Create account' }).click();
    await typeIn('Email', email);
    await typeIn('Password', pw);
    await page.getByRole('checkbox').click();
    await page.getByRole('button', { name: 'Create account' }).click();
    await waitText('Almost there');
  });
  let link;
  await step('read outbox email', async () => {
    for (let i = 0; i < 20 && !link; i++) {
      for (const f of fs.readdirSync(OUT)) { const t = fs.readFileSync(OUT + '/' + f, 'utf8'); if (t.includes('To: ' + email) && t.includes('Confirm')) link = t.match(/https?:\/\/\S+/)[0]; }
      if (!link) await sleep(300);
    }
    log('link:', link);
    if (!link || !link.includes('/#/confirm-email?userId=')) throw new Error('no web link in email');
  });
  await step('open confirm link', async () => { await gotoHash(link, page.getByText('Email confirmed')); });
  await step('go to sign in + sign in', async () => {
    await page.getByRole('button', { name: 'Go to sign in' }).click();
    await typeIn('Email', email); await typeIn('Password', pw);
    await page.keyboard.press('Enter');
    await page.getByRole('button', { name: 'Add child' }).waitFor({ timeout: 15000 }).catch(async()=>{ await snap('after login'); throw new Error('no profiles screen'); });
  });
  const btn = (n, o={}) => page.getByRole('button', { name: n, ...o });
  await step('no password left in the DOM after sign-in (QA D10)', async () => {
    const left = await page.evaluate((secret) => [...document.querySelectorAll('input, textarea')].filter(i => (i.type === 'password' && i.value) || (i.value || '').includes(secret)).map(i => i.type), pw);
    if (left.length) throw new Error('password still in DOM inputs: ' + JSON.stringify(left));
  });
  await step('create profile (no PIN yet: no parent gate, D7)', async () => {
    await btn('Add child profile').click();
    await typeIn('Nickname', 'Mila');
    await btn('Save').click();
    await btn(/Mila/).first().waitFor({ timeout: 15000 });
  });
  await snap('after profile');
  const pinStep = async (label, pin) => { await typeIn(label, pin); await btn('Confirm').click(); await sleep(800); };
  await step('settings: gate asks, then creates PIN', async () => {
    await btn('Settings').click();
    await page.getByRole('textbox', { name: 'Enter your parent PIN' }).waitFor({ timeout: 10000 });
    await pinStep('Enter your parent PIN', '4821');
    await page.getByText('Create a 4-digit parent PIN').first().waitFor({ timeout: 10000 });
    await pinStep('PIN', '4821');
    await page.getByText('Change PIN').first().waitFor({ timeout: 10000 });
  });
  await snap('settings');
  await step('export + browser download', async () => {
    await page.getByRole('button', { name: /Export/ }).first().click();
    await snap('export screen');
    await btn(/Prepare|Get my data|Export/).last().click();
    const dl = page.waitForEvent('download', { timeout: 15000 });
    await btn('Download file').click();
    const d = await dl;
    const p = TMP + '/export.json'; await d.saveAs(p);
    const j = JSON.parse(fs.readFileSync(p, 'utf8'));
    log('downloaded', d.suggestedFilename(), Object.keys(j).join(','), JSON.stringify(j).includes('Mila'), 'learning section:', JSON.stringify(j).includes('"Learning"'));
  });
  await step('back, request deletion with password', async () => {
    await btn('Back').click();
    await page.getByRole('button', { name: /Delete account/ }).first().click();
    await typeIn('Enter your password to confirm.', pw);
    await btn('Delete').click();
    await page.getByRole('button', { name: 'Sign in' }).first().waitFor({ timeout: 15000 });
  });
  await step('sign in again, cancel deletion', async () => {
    await typeIn('Email', email); await typeIn('Password', pw); await page.keyboard.press('Enter');
    await btn('Settings').waitFor({ timeout: 15000 });
    await btn('Settings').click();
    await pinStep('Enter your parent PIN', '4821');
    // Cancel is offered only while a deletion is pending (GET /account/status), so waiting for it also proves that.
    await page.getByRole('button', { name: /Cancel account deletion/ }).click();
    await page.getByText(/it is cancelled/i).first().waitFor({ timeout: 8000 });
    await page.getByRole('button', { name: /Cancel account deletion/ }).waitFor({ state: 'detached', timeout: 8000 });
    log('storage while signed in:', await page.evaluate(() => JSON.stringify(Object.keys(sessionStorage))));
    await btn('Back').click();
    await btn('Settings').waitFor({ timeout: 10000 });
    await reloadAndWait(btn('Settings')); // refresh token in sessionStorage must restore the session without the access token
    log('session restored after reload');
  });
  await step('sign out', async () => {
    await btn('Sign out').click();
    await btn('Sign in').first().waitFor({ timeout: 10000 });
  });
  await step('forgot password -> email link -> reset -> sign in with new password', async () => {
    await btn('Forgot password?').click();
    await typeIn('Email', email);
    await btn('Send reset code').click();
    await page.getByText(/we sent an email/i).first().waitFor({ timeout: 10000 });
    let rl;
    for (let i = 0; i < 20 && !rl; i++) {
      for (const f of fs.readdirSync(OUT).sort()) { const t = fs.readFileSync(OUT + '/' + f, 'utf8'); if (t.includes('To: ' + email) && t.includes('Reset')) rl = t.match(/https?:\/\/\S+/)[0]; }
      if (!rl) await sleep(300);
    }
    log('reset link:', rl.slice(0, 90));
    if (!rl.includes('/#/reset-password?email=')) throw new Error('bad reset link');
    await gotoHash(rl, page.getByRole('textbox', { name: 'New password' }));
    await typeIn('New password', 'Another-Strong-Pass7'); await page.keyboard.press('Enter');
    await page.getByText(/Password changed/).first().waitFor({ timeout: 10000 });
    await btn('Go to sign in').click();
    await typeIn('Email', email); await typeIn('Password', 'Another-Strong-Pass7'); await page.keyboard.press('Enter');
    await btn('Settings').waitFor({ timeout: 15000 });
  });
  await step('with a PIN set, adding a child asks for the parent PIN (D7)', async () => {
    await btn('Add child profile').click();
    await page.getByRole('textbox', { name: 'Enter your parent PIN' }).waitFor({ timeout: 10000 });
    await btn('Cancel').click();
    await page.getByRole('textbox', { name: 'Nickname' }).waitFor({ state: 'detached', timeout: 3000 });
    await btn('Add child profile').click();
    await pinStep('Enter your parent PIN', '4821');
    await page.getByRole('textbox', { name: 'Nickname' }).waitFor({ timeout: 10000 });
    await btn('Back').click();
    await btn('Add child profile').waitFor({ timeout: 10000 });
  });
  await step('narrow viewport (360 px) still usable', async () => {
    await page.setViewportSize({ width: 360, height: 740 });
    await sleep(500);
    await btn('Add child profile').waitFor({ timeout: 5000 });
    await page.screenshot({ path: TMP + '/narrow.png' });
    await page.setViewportSize({ width: 1280, height: 800 }); await sleep(300);
    await page.screenshot({ path: TMP + '/wide.png' });
  });
  log('console problems:', JSON.stringify(problems, null, 1));
  const ss = await page.evaluate(() => JSON.stringify({ session: Object.keys(sessionStorage), local: Object.keys(localStorage) }));
  log('storage keys', ss);
  await browser.close();
})().catch(e => { console.log('E2E ABORT', e.message); process.exit(1); });
