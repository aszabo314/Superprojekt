// Browser smoke test. Usage: node tools/smoke.js [baseUrl] [caseName ...]
// The server must be running. Screenshots go to out/smoke-<name>.png.
const fs = require('fs');
const os = require('os');
const path = require('path');

const status = ['#status-power', '#status-fulfilment'];
const cases = [
  { name: 'shell', params: '' },
  { name: 'office-V0', params: 'preset=office&mode=V0', read: status },
  { name: 'office-V1', params: 'preset=office&mode=V1', read: status },
  { name: 'office-V2', params: 'preset=office&mode=V2', read: status },
  { name: 'office-V6', params: 'preset=office&mode=V6', read: status },
  // The shelf rows hide the desk tops of cluster K5 from the default camera.
  { name: 'office-V6-top', params: 'preset=office&mode=V6', keys: ['t'], read: status },
  { name: 'hall-V0', params: 'preset=hall&mode=V0', read: status },
  { name: 'hall-V1', params: 'preset=hall&mode=V1', read: status },
  // The racks hide most of the aisle floors from the default camera.
  { name: 'hall-V1-top', params: 'preset=hall&mode=V1', keys: ['t'], read: status },
  { name: 'office-bench', params: 'preset=office&bench=1', read: status },
  // A panel (52 W) more than the untouched office.
  { name: 'office-edit', params: 'preset=office&script=edit1', read: status, powerAbove: { base: 'office-V0', by: 52, tolerance: 1 } },
  // A fourth zone "Test" (300 lx) on the far wall in y.
  { name: 'office-paint', params: 'preset=office&script=paint1&mode=V2', read: status,
    check: () => {
      const rows = Array.from(document.querySelectorAll('.zn-row .pn-name')).map(e => e.textContent.trim());
      return rows.length === 4 && rows[3] === 'Test' ? '' : 'zone list is [' + rows.join(', ') + '], expected 4 zones, the last one "Test"';
    } },
  // Probe regions of the planted cases: the cause class of the Explain tab.
  { name: 'office-P1', params: 'preset=office&probe=P1&tab=explain', read: status, cause: 'OCC' },
  { name: 'office-P2', params: 'preset=office&probe=P2&tab=explain', read: status, cause: 'COVERAGE' },
  { name: 'office-P3', params: 'preset=office&probe=P3&tab=explain', read: status, cause: 'DIM' },
  { name: 'hall-H1', params: 'preset=hall&probe=H1&tab=explain', read: status, cause: 'OCC' },
  // From the default camera the shelves hide the P1 desk and a rack hides the H1 disc.
  { name: 'office-P1-top', params: 'preset=office&probe=P1&tab=explain', keys: ['t'], read: status, cause: 'OCC' },
  { name: 'hall-H1-top', params: 'preset=hall&probe=H1&tab=explain', keys: ['t'], read: status, cause: 'OCC' },
  { name: 'office-preview', params: 'preset=office&probe=P1&tab=explain&script=previewSB1', read: status,
    check: () => {
      const b = document.querySelector('#preview-banner');
      if (!b || b.classList.contains('hidden')) return 'the preview banner is missing';
      const sim = document.querySelector('#preview-simulated');
      return /lx/.test(b.textContent + sim.textContent) ? '' : 'the simulated gain is not shown (' + sim.textContent + ')';
    } },
  { name: 'office-cost', params: 'preset=office&tab=cost', read: status,
    check: () => {
      const n = document.querySelectorAll('#cost-zones .co-zone-row').length;
      return n === 3 ? '' : 'the zone table has ' + n + ' rows, expected 3';
    } },
  { name: 'office-V4', params: 'preset=office&mode=V4', read: status },
  { name: 'office-V5', params: 'preset=office&mode=V5', read: status },
  // The optimizer must save power and keep the fulfilment.
  { name: 'office-optimize', params: 'preset=office&tab=cost&script=optimize1', read: status, powerBelow: 'office-cost' },
  { name: 'office-P2-sugg', params: 'preset=office&probe=P2&tab=suggestions', read: status, firstKind: ['ADD', 'MOVE'] },
  { name: 'hall-H1-sugg', params: 'preset=hall&probe=H1&tab=suggestions', read: status, firstKind: ['MOVE'] },
  { name: 'hall-H1-apply', params: 'preset=hall&probe=H1&tab=suggestions&script=applyFirst', read: status, fulfilmentAbove: 'hall-V0' },
  // A rack hides the floor of that aisle from the default camera: the same pair from above.
  { name: 'hall-V0-top', params: 'preset=hall&mode=V0', keys: ['t'], read: status },
  { name: 'hall-H1-apply-top', params: 'preset=hall&probe=H1&tab=suggestions&script=applyFirst', keys: ['t'], read: status, fulfilmentAbove: 'hall-V0' },
  { name: 'office-scenarios', params: 'preset=office&tab=scenarios&script=scen1', read: status,
    check: () => (document.querySelector('#scen-row-0') && document.querySelector('#scen-row-1') ? '' : 'the scenario rows #scen-row-0 and #scen-row-1 are missing') },
];

function findBrowser() {
  if (process.env.PUPPETEER_EXECUTABLE_PATH) return process.env.PUPPETEER_EXECUTABLE_PATH;
  const cache = path.join(os.homedir(), '.cache', 'puppeteer', 'chrome');
  if (fs.existsSync(cache)) {
    const builds = fs.readdirSync(cache).sort().reverse();
    for (const b of builds) {
      const candidates = [
        path.join(cache, b, 'chrome-mac-arm64', 'Google Chrome for Testing.app', 'Contents', 'MacOS', 'Google Chrome for Testing'),
        path.join(cache, b, 'chrome-mac-x64', 'Google Chrome for Testing.app', 'Contents', 'MacOS', 'Google Chrome for Testing'),
        path.join(cache, b, 'chrome-linux64', 'chrome'),
        path.join(cache, b, 'chrome-win64', 'chrome.exe'),
      ];
      for (const c of candidates) if (fs.existsSync(c)) return c;
    }
  }
  const system = [
    '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
    '/usr/bin/google-chrome',
    '/usr/bin/chromium',
    '/usr/bin/chromium-browser',
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
  ];
  for (const c of system) if (fs.existsSync(c)) return c;
  return null;
}

function loadPuppeteer() {
  try { return require('puppeteer-core'); } catch (e) { /* fall through */ }
  try { return require('puppeteer'); } catch (e) { /* fall through */ }
  return null;
}

async function runCase(browser, baseUrl, c, outDir) {
  const page = await browser.newPage();
  await page.setViewport({ width: 1600, height: 900, deviceScaleFactor: 1 });
  const problems = [];
  let power = NaN;
  let fulfilment = NaN;
  page.on('console', m => { if (m.type() === 'error') problems.push('console: ' + m.text()); });
  page.on('pageerror', e => problems.push('pageerror: ' + e.message));
  page.on('requestfailed', r => problems.push('requestfailed: ' + r.url() + ' ' + (r.failure() ? r.failure().errorText : '')));
  page.on('response', r => { if (r.status() >= 400) problems.push('http ' + r.status() + ': ' + r.url()); });
  let detail = '';
  try {
    const url = baseUrl.replace(/\/$/, '') + '/' + (c.params ? '?' + c.params : '');
    await page.goto(url, { waitUntil: 'load', timeout: 180000 });
    await page.waitForFunction(() => document.querySelector('#loading-done') !== null, { timeout: 180000 });
    // #status-busy does not exist in the bare shell; once it exists it must be empty.
    await page.waitForFunction(() => {
      const b = document.querySelector('#status-busy');
      return b === null || b.textContent.trim() === '';
    }, { timeout: 180000 });
    if (c.waitFor) await page.waitForFunction(c.waitFor, { timeout: 180000 });
    await new Promise(r => setTimeout(r, c.settle || 1500));
    if (c.keys) {
      for (const k of c.keys) await page.keyboard.press(k);
      await new Promise(r => setTimeout(r, 1500));
    }
    if (c.firstKind) {
      // List 1 is filled by a server answer.
      await page.waitForFunction(() => {
        const k = document.querySelector('#sugg-0-kind');
        return k !== null && k.textContent.trim() !== '';
      }, { timeout: 180000 });
      await new Promise(r => setTimeout(r, 500));
      const kind = await page.$eval('#sugg-0-kind', e => e.textContent.trim());
      detail += (detail ? ' ' : '') + '#sugg-0-kind="' + kind + '"';
      if (!c.firstKind.includes(kind)) problems.push('#sugg-0-kind is ' + kind + ', expected ' + c.firstKind.join(' or '));
    }
    if (/(^|&)script=/.test(c.params)) {
      await page.waitForFunction(() => document.querySelector('#script-done') !== null, { timeout: 180000 });
      await page.waitForFunction(() => document.querySelector('#status-busy').textContent.trim() === '', { timeout: 180000 });
      await new Promise(r => setTimeout(r, 1500));
    }
    if (/(^|&)tab=explain/.test(c.params)) {
      // The occluder table is filled by a server answer.
      await page.waitForFunction(() => {
        const cause = document.querySelector('#explain-cause');
        const computing = document.querySelector('.ex-computing');
        return cause && cause.textContent.trim() !== '' && computing && computing.classList.contains('hidden');
      }, { timeout: 180000 });
      await new Promise(r => setTimeout(r, 800));
    }
    if (c.cause) {
      const cause = await page.$eval('#explain-cause', e => e.textContent.trim());
      detail += (detail ? ' ' : '') + '#explain-cause="' + cause + '"';
      if (cause !== c.cause) problems.push('#explain-cause is ' + cause + ', expected ' + c.cause);
    }
    if (/(^|&)bench=1/.test(c.params)) {
      await page.waitForFunction(() => {
        const b = document.querySelector('#bench');
        return b !== null && b.textContent.trim() !== '';
      }, { timeout: 180000 });
      const ms = parseFloat(await page.$eval('#bench', e => e.textContent));
      const compute = await page.$eval('#bench', e => e.getAttribute('data-compute'));
      detail = 'bench=' + ms + 'ms (recompute alone ' + compute + 'ms)';
      if (!(ms <= 100)) problems.push('bench ' + ms + ' ms exceeds 100 ms');
    }
    if (c.read) {
      for (const sel of c.read) {
        const t = await page.$eval(sel, e => e.textContent.trim()).catch(() => '<missing>');
        detail += (detail ? ' ' : '') + sel + '="' + t + '"';
        if (t === '<missing>') problems.push('element missing: ' + sel);
        if (sel === '#status-power') power = parseFloat(t);
        if (sel === '#status-fulfilment') fulfilment = parseFloat(t);
      }
    }
    if (c.check) {
      const problem = await page.evaluate(c.check);
      if (problem) problems.push(problem);
    }
    await page.screenshot({ path: path.join(outDir, 'smoke-' + c.name + '.png') });
  } catch (e) {
    problems.push('exception: ' + e.message);
    try { await page.screenshot({ path: path.join(outDir, 'smoke-' + c.name + '.png') }); } catch (e2) { /* ignore */ }
  }
  await page.close();
  return { problems, detail, power, fulfilment };
}

(async () => {
  const args = process.argv.slice(2);
  const baseUrl = args.length > 0 && /^https?:/.test(args[0]) ? args.shift() : 'http://localhost:8002';
  const unknown = args.filter(a => !cases.some(c => c.name === a));
  if (unknown.length > 0) {
    console.log('SMOKE NOT RUN: unknown case ' + unknown.join(', '));
    process.exit(2);
  }
  const selected = args.length > 0 ? cases.filter(c => args.includes(c.name)) : cases;
  const outDir = path.join(__dirname, '..', 'out');
  fs.mkdirSync(outDir, { recursive: true });

  const puppeteer = loadPuppeteer();
  const exe = findBrowser();
  if (!puppeteer || !exe) {
    console.log('SMOKE NOT RUN: ' + (!puppeteer ? 'puppeteer-core is not installed (run `npm install` in tools/)' : 'no Chrome executable found'));
    process.exit(2);
  }
  const browser = await puppeteer.launch({
    executablePath: exe,
    headless: true,
    // On a Mac whose display sleeps, headless Chrome with the Metal backend of
    // ANGLE presents one frame and then none (requestAnimationFrame stops), so
    // the page never finishes loading. The OpenGL backend keeps presenting.
    args: ['--enable-webgl', '--ignore-gpu-blocklist', '--window-size=1600,900',
           '--use-angle=' + (process.env.SMOKE_ANGLE || (process.platform === 'darwin' ? 'gl' : 'default'))],
  });
  let passed = 0, failed = 0;
  const powers = {};
  const fulfilments = {};
  for (const c of selected) {
    // A comparison needs the values of its base case, also when that case was not asked for.
    const baseName = c.powerAbove ? c.powerAbove.base : (c.powerBelow || c.fulfilmentAbove);
    if (baseName && !(baseName in powers)) {
      const base = await runCase(browser, baseUrl, cases.find(x => x.name === baseName), outDir);
      powers[baseName] = base.power;
      fulfilments[baseName] = base.fulfilment;
    }
    const r = await runCase(browser, baseUrl, c, outDir);
    powers[c.name] = r.power;
    fulfilments[c.name] = r.fulfilment;
    if (c.powerBelow) {
      r.detail += ' (' + c.powerBelow + ': ' + powers[c.powerBelow] + ' W, ' + fulfilments[c.powerBelow] + ' %)';
      if (!(r.power < powers[c.powerBelow])) r.problems.push('power ' + r.power + ' W is not lower than ' + powers[c.powerBelow] + ' W of ' + c.powerBelow);
      if (!(r.fulfilment >= fulfilments[c.powerBelow])) r.problems.push('fulfilment ' + r.fulfilment + ' % is lower than ' + fulfilments[c.powerBelow] + ' % of ' + c.powerBelow);
    }
    if (c.fulfilmentAbove) {
      const base = fulfilments[c.fulfilmentAbove];
      r.detail += ' (' + c.fulfilmentAbove + ': ' + base + ' %)';
      if (!(r.fulfilment > base)) r.problems.push('fulfilment ' + r.fulfilment + ' % is not higher than ' + base + ' % of ' + c.fulfilmentAbove);
    }
    if (c.powerAbove) {
      const expected = powers[c.powerAbove.base] + c.powerAbove.by;
      r.detail += ' expected ' + expected + ' W (' + c.powerAbove.base + ' + ' + c.powerAbove.by + ')';
      if (!(Math.abs(r.power - expected) <= c.powerAbove.tolerance)) r.problems.push('power ' + r.power + ' W is not ' + expected + ' W');
    }
    if (r.problems.length === 0) { passed++; console.log(c.name + ' PASS ' + r.detail); }
    else { failed++; console.log(c.name + ' FAIL ' + r.detail + ' | ' + r.problems.slice(0, 6).join(' | ')); }
  }
  await browser.close();
  console.log('SUMMARY passed=' + passed + ' failed=' + failed);
  process.exit(failed === 0 ? 0 : 1);
})();
