import assert from 'node:assert/strict';
import { createHash, randomUUID } from 'node:crypto';
import { mkdir, writeFile } from 'node:fs/promises';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const project = fileURLToPath(new URL('../../', import.meta.url));
const endpoint = new URL(process.argv[2] || process.env.AUTOLEDGER_WEB_ORIGIN);
assert.ok(['localhost', '127.0.0.1', '[::1]'].includes(endpoint.hostname), 'Use the isolated local import fixture');
const origin = endpoint.origin;
if (process.env.AUTOLEDGER_WEB_ORIGIN) {
  assert.equal(origin, new URL(process.env.AUTOLEDGER_WEB_ORIGIN).origin, 'Candidate origin differs from fixture origin');
}
const password = process.env.AutoLedger__DemoPassword;
assert.ok(password, 'Load the owner fixture password');
const { chromium } = createRequire(path.join(project, 'web/package.json'))('playwright');
const utc = () => new Date().toISOString();
const sha = data => createHash('sha256').update(data).digest('hex');
const out = path.join(project, 'qa/evidence/imports', utc().replace(/[:.]/g, '-'));
const receipt = { ticket: 'autoledger-002', origin, openedUtc: utc(), passed: false,
  stage: 'setup', inventory: [], requests: [], previews: {}, screenshots: [], logins: 0 };
const save = () => writeFile(path.join(out, 'observations.json'), JSON.stringify(receipt, null, 2));
const api = '/api/v1';
const imports = api + '/vehicle-imports/';
const headers = 'stockId,purchaseAmount,purchaseCurrency';
const prefix = 'QA002-' + randomUUID().slice(0, 8).toUpperCase();
const good = [[prefix + '-A', '12750.25', 'USD'], [prefix + '-B', '8020.50', 'USD']];
const csv = rows => '\uFEFF' + headers + '\r\n' + rows.map(fields =>
  fields.map(value => '"' + value.replaceAll('"', '""') + '"').join(',')).join('\r\n') + '\r\n';
const copy = {
  en: { title: 'Import vehicles', preview: 'Preview', commit: 'Confirm import', valid: 'Valid',
    headings: ['Line', 'Stock ID', 'Purchase price', 'Currency', 'Result'],
    duplicate_in_file: 'This stock ID is repeated in this file.', already_exists: 'This stock ID already exists in inventory.',
    invalid_amount: 'Enter a positive USD amount with up to two decimal places, for example 12000.00.',
    wrong_column_count: 'Include exactly three columns: stockId, purchaseAmount and purchaseCurrency.', unsupported_currency: 'The purchase currency must be USD.',
    invalid_stock_id: 'Enter up to 40 letters, digits or hyphens. Start with a letter or digit.' },
  hy: { title: 'Մեքենաների ներմուծում', preview: 'Նախադիտել', commit: 'Հաստատել ներմուծումը', valid: 'Վավեր է',
    headings: ['Տող', 'Մեքենայի կոդ', 'Գնման գին', 'Արժույթ', 'Արդյունք'],
    duplicate_in_file: 'Մեքենայի այս կոդը կրկնվում է ֆայլում։', already_exists: 'Այս կոդով մեքենան արդեն կա պաշարում։',
    invalid_amount: 'Մուտքագրեք դրական գումար ԱՄՆ դոլարով՝ տասնորդական կետից հետո առավելագույնը երկու թվանշանով, օրինակ՝ 12000.00։',
    wrong_column_count: 'Տողում նշեք ճիշտ երեք սյուն՝ stockId, purchaseAmount և purchaseCurrency։', unsupported_currency: 'Գնման արժույթը պետք է լինի USD։',
    invalid_stock_id: 'Մուտքագրեք մինչև 40 լատինատառ տառ, թվանշան կամ գծիկ։ Սկսեք տառով կամ թվանշանով։' },
  ru: { title: 'Импорт автомобилей', preview: 'Предпросмотр', commit: 'Подтвердить импорт', valid: 'Без ошибок',
    headings: ['Строка', 'Код автомобиля', 'Цена покупки', 'Валюта', 'Результат'],
    duplicate_in_file: 'Этот код автомобиля повторяется в файле.', already_exists: 'Автомобиль с таким кодом уже есть в учёте.',
    invalid_amount: 'Введите положительную сумму в долларах США с точностью до двух знаков после точки, например 12000.00.',
    wrong_column_count: 'Укажите ровно три столбца: stockId, purchaseAmount и purchaseCurrency.', unsupported_currency: 'Валютой покупки должен быть USD.',
    invalid_stock_id: 'Введите до 40 латинских букв, цифр или дефисов. Начните с буквы или цифры.' },
};
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
let browser, page;

async function language(lang) {
  const selector = page.getByRole('combobox').filter({ has: page.locator('option[value="hy"]') });
  await selector.selectOption(lang);
  await page.locator('html[lang="' + lang + '"]').waitFor({ state: 'attached' });
}

async function onPost(route, click) {
  const [response] = await Promise.all([page.waitForResponse(r =>
    r.url() === origin + route && r.request().method() === 'POST'), click()]);
  receipt.requests.push({ source: 'UI', route, status: response.status(), utc: utc() });
  return response;
}

async function getJson(route) {
  const r = await page.request.get(origin + route);
  assert.equal(r.status(), 200, 'GET ' + route);
  return r.json();
}

async function login() {
  await language('en');
  await page.locator('input[name="userName"]').fill('owner');
  await page.getByLabel('Password', { exact: true }).fill(password);
  const r = await onPost(api + '/login', () => button(page, 'Sign in').click());
  assert.equal(r.status(), 200);
  await button(page, 'Sign out').waitFor();
  const session = await getJson(api + '/session');
  assert.ok(session.authenticated && session.userName === 'owner' && session.role === 'owner');
  receipt.logins++;
}

async function inventory(label, expected) {
  const ids = [];
  let total;
  do {
    const batch = await getJson(api + '/vehicles?limit=100&offset=' + ids.length);
    total ??= batch.total;
    assert.equal(batch.total, total, 'Inventory changed during pagination');
    assert.ok(Number.isSafeInteger(total) && total >= 0 && (batch.items.length || ids.length === total));
    ids.push(...batch.items.map(v => v.stockId));
  } while (ids.length < total);
  ids.sort();
  receipt.inventory.push({ label, total, stockIds: ids, utc: utc() });
  assert.equal(ids.length, total);
  assert.equal(new Set(ids).size, total, 'Duplicate inventory ID');
  if (expected) assert.deepEqual(ids, expected, label);
  return ids;
}

async function openImport() {
  await button(page.getByRole('navigation'), copy.en.title).click();
  await page.getByRole('heading', { name: copy.en.title, exact: true }).waitFor();
  assert.equal(new URL(page.url()).searchParams.get('view'), 'import');
}

async function upload(name, content) {
  const before = receipt.uiImportPosts.length;
  const [chooser] = await Promise.all([page.waitForEvent('filechooser'), page.locator('label.import-picker').click()]);
  await chooser.setFiles(path.join(out, name));
  await page.getByText(name, { exact: true }).waitFor();
  await page.getByRole('table').waitFor({ state: 'hidden' });
  assert.equal(receipt.uiImportPosts.length, before, 'Choosing a file issued an import POST');
  const r = await onPost(imports + 'preview', () => button(page, copy.en.preview).click());
  assert.equal(r.status(), 200);
  assert.deepEqual(r.request().postDataJSON(), { csv: content });
  const result = await r.json();
  assert.deepEqual(result.fileErrors, []);
  assert.equal(result.savedCount, 0);
  await page.getByRole('table').waitFor();
  return result;
}

// A mixed file cannot be committed in the UI. Submit the same owner request to verify the server rejects it too.
async function ownerPost(operation, content, expectedStatus) {
  const session = await getJson(api + '/session');
  assert.equal(session.role, 'owner');
  const r = await page.request.post(origin + imports + operation, {
    headers: { 'X-CSRF-TOKEN': session.csrfToken, Origin: origin }, data: { csv: content },
  });
  receipt.requests.push({ source: 'owner request', route: imports + operation, status: r.status(), utc: utc() });
  assert.equal(r.status(), expectedStatus, operation);
  return r.json();
}

function checkRows(result, fields, errors) {
  assert.deepEqual(result.fileErrors, []);
  assert.deepEqual(result.rows.map(r => [r.line, r.stockId, r.purchaseAmount, r.purchaseCurrency, r.errors]),
    fields.map((row, i) => [i + 2, ...row, errors[i]]));
}

async function checkFileErrors() {
  const maxRows = Array.from({ length: 200 }, (_, i) => [prefix + '-LIMIT-' + i, '1', 'USD']);
  const boundary = csv(maxRows);
  const accepted = await ownerPost('preview', boundary, 200);
  checkRows(accepted, maxRows, maxRows.map(() => []));
  assert.equal(accepted.savedCount, 0);
  const cases = [
    ['empty_file', headers + '\r\n'],
    ['invalid_headers', 'stockId,price,currency\r\nQA-ABC,12,USD'],
    ['invalid_csv', headers + '\r\n"unterminated'],
    ['too_many_rows', boundary + 'QA-201,1,USD\r\n'],
    ['file_too_large', 'x'.repeat(128 * 1024 + 1)],
  ];
  receipt.fileLimits = { acceptedRows: accepted.rows.length, rejected: [] };
  for (const [code, data] of cases) {
    const r = await ownerPost('preview', data, 200);
    assert.deepEqual(r.fileErrors, [code]);
    assert.equal(r.savedCount, 0);
    receipt.fileLimits.rejected.push({ code, bytes: Buffer.byteLength(data) });
  }
}

async function checkLanguage(lang, name, content, fields, errors) {
  await language(lang);
  const text = copy[lang];
  await page.getByRole('heading', { name: text.title, exact: true }).waitFor();
  const table = page.getByRole('table');
  const headings = await table.getByRole('columnheader').allTextContents();
  assert.deepEqual(headings, text.headings);
  assert.equal(await button(page, text.commit).isDisabled(), true);
  assert.equal(await page.locator('#import-filename').innerText(), name);
  const selected = await page.locator('input[type="file"]').evaluate(async input => {
    const file = input.files[0];
    return { name: file.name, bytes: Array.from(new Uint8Array(await file.arrayBuffer())) };
  });
  assert.equal(selected.name, name);
  const fileSha = sha(Buffer.from(selected.bytes));
  assert.equal(fileSha, sha(Buffer.from(content)));
  const rows = await table.locator('tbody tr').evaluateAll(trs => trs.map(tr => Array.from(tr.cells, c => c.textContent.trim())));
  const fieldIndex = { invalid_stock_id: 1, invalid_amount: 2, unsupported_currency: 3,
    duplicate_in_file: 1, already_exists: 1, wrong_column_count: 0 };
  const message = code => text.headings[fieldIndex[code]] + ' · ' + text[code];
  assert.deepEqual(rows, fields.map((r, i) => [String(i + 2), ...r, errors[i].map(message).join('\n') || text.valid]));
  const file = lang + '-import-preview.png';
  const bytes = await page.screenshot({ path: path.join(out, file), fullPage: true });
  receipt.previews[lang] = { name, fileSha, headings, rows };
  receipt.screenshots.push({ file, sha256: sha(bytes), utc: utc() });
  await save();
}

async function checkCards() {
  for (const [id, amount, currency] of good) {
    const url = origin + '/?stock=' + encodeURIComponent(id);
    await page.goto(url);
    await page.getByRole('heading', { name: id, exact: true }).waitFor();
    await page.reload();
    await page.getByRole('heading', { name: id, exact: true }).waitFor();
    const displayed = await page.getByTestId('landed').innerText();
    const formatted = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(Number(amount));
    assert.equal(displayed, formatted + ' USD');
    const card = await getJson(api + '/vehicles/' + id);
    assert.equal(card.stockId, id);
    assert.equal(card.purchaseCurrency, currency);
    assert.equal(Number(card.purchaseAmount), Number(amount));
    assert.equal(Number(card.landedCostUsd), Number(amount));
    receipt.cards.push({ id, displayed, purchaseAmount: card.purchaseAmount, currency });
  }
}

await mkdir(out, { recursive: true });
try {
  await save();
  browser = await chromium.launch(process.env.AUTOLEDGER_QA_BROWSER
    ? { executablePath: process.env.AUTOLEDGER_QA_BROWSER } : { channel: process.env.AUTOLEDGER_BROWSER_CHANNEL || 'msedge' });
  const context = await browser.newContext({ locale: 'en-US', viewport: { width: 1440, height: 960 } });
  page = await context.newPage();
  receipt.uiImportPosts = [];
  page.on('request', req => {
    if (req.method() === 'POST' && req.url().startsWith(origin + imports)) {
      receipt.uiImportPosts.push({ operation: new URL(req.url()).pathname.slice(imports.length), utc: utc() });
    }
  });
  receipt.stage = 'owner login and baseline';
  await page.goto(origin);
  await login();
  const baseline = await inventory('before');
  assert.ok(baseline.length && !baseline.some(id => id.startsWith(prefix)), 'Expected seeded, isolated fixture');
  const existing = baseline[0];
  const repeated = prefix + '-REP';
  const fields = [good[0], [good[1][0], '-2', 'USD'], [prefix + '-CUR', '900', 'AMD'],
    [repeated, '123', 'USD'], [repeated, '456', 'USD'], [existing, '100', 'USD'], ['BAD, "ID"', '200', 'USD'],
    [prefix + '-SHORT', '70', '']];
  const errors = [[], ['invalid_amount'], ['unsupported_currency'], ['duplicate_in_file'],
    ['duplicate_in_file'], ['already_exists'], ['invalid_stock_id'], ['wrong_column_count']];
  // The API pads the two-field line's display with an empty currency.
  const mixed = csv([...fields.slice(0, -1), fields.at(-1).slice(0, 2)]), fixed = csv(good);
  const mixedFile = 'dealer.csv';
  await writeFile(path.join(out, 'original-dealer.csv'), mixed);
  await writeFile(path.join(out, mixedFile), mixed);
  receipt.stage = 'mixed preview and language changes';
  await openImport();
  const preview = await upload(mixedFile, mixed);
  checkRows(preview, fields, errors);
  await inventory('mixed preview', baseline);
  for (const lang of ['hy', 'ru', 'en']) await checkLanguage(lang, mixedFile, mixed, fields, errors);
  receipt.stage = 'invalid commit and cancel';
  const rejected = await ownerPost('commit', mixed, 409);
  checkRows(rejected, fields, errors);
  assert.equal(rejected.savedCount, 0);
  await inventory('mixed commit rejected', baseline);
  await button(page, 'Cancel').click();
  assert.equal(await page.locator('#import-file').evaluate(input => input === document.activeElement && !input.files.length), true);
  assert.equal(await page.locator('#import-filename').innerText(), '');
  await page.getByRole('table').waitFor({ state: 'hidden' });
  await button(page.getByRole('navigation'), 'Vehicle records').click();
  await openImport();
  assert.equal(await page.locator('input[type="file"]').evaluate(input => input.files.length), 0);
  await inventory('cancel and reopen', baseline);
  receipt.stage = 'file validation';
  await checkFileErrors();
  await inventory('file validation previews', baseline);
  receipt.stage = 'corrected preview and commit';
  await upload(mixedFile, mixed);
  await writeFile(path.join(out, mixedFile), fixed);
  const ready = await upload(mixedFile, fixed);
  checkRows(ready, good, [[], []]);
  await inventory('corrected preview', baseline);
  const committed = await onPost(imports + 'commit', () => button(page, copy.en.commit).click());
  assert.ok(committed.ok(), 'Corrected import returned ' + committed.status());
  assert.deepEqual(committed.request().postDataJSON(), { csv: fixed });
  const result = await committed.json();
  assert.equal(result.savedCount, good.length);
  assert.deepEqual(result.fileErrors, []);
  const status = page.getByRole('region', { name: copy.en.title }).getByRole('status');
  await status.filter({ hasText: 'Vehicles saved · ' + good.length }).waitFor();
  receipt.commit = { savedCount: result.savedCount, visibleStatus: await status.innerText() };
  const expected = [...baseline, ...good.map(([id]) => id)].sort();
  await inventory('after one save', expected);
  receipt.stage = 'fresh login, refreshed cards and replay';
  const logout = await onPost(api + '/logout', () => button(page, 'Sign out').click());
  assert.ok(logout.ok());
  assert.equal((await getJson(api + '/session')).authenticated, false);
  await login();
  receipt.cards = [];
  await checkCards();
  await inventory('fresh owner login and reload', expected);
  await openImport();
  const replay = await upload(mixedFile, fixed);
  checkRows(replay, good, good.map(() => ['already_exists']));
  assert.equal(await button(page, copy.en.commit).isDisabled(), true);
  const replayCommit = await ownerPost('commit', fixed, 409);
  checkRows(replayCommit, good, good.map(() => ['already_exists']));
  assert.equal(replayCommit.savedCount, 0);
  await inventory('replay rejected', expected);
  assert.equal(receipt.uiImportPosts.filter(r => r.operation === 'commit').length, 1);
  assert.equal(receipt.screenshots.length, 3);
  receipt.stage = 'complete';
  receipt.passed = true;
} catch (error) {
  receipt.error = String(error.message).replaceAll(password, '[redacted]').replaceAll(project, '[project]/');
  process.exitCode = 1;
} finally {
  try { await browser?.close(); }
  finally { receipt.closedUtc = utc(); await save(); console.log(path.join(out, 'observations.json'), receipt.stage); }
}
