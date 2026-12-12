// Node 24 + playwright-core. Run once against a fresh Development demo in a temporary directory.
// B4_DB points to that demo's SQLite file. Scenario B expires only its own refresh row.
const { chromium } = require('playwright-core');
const { DatabaseSync } = require('node:sqlite');
const { createHash } = require('node:crypto');
const assert = require('node:assert/strict');
const { readFileSync, realpathSync } = require('node:fs');
const { tmpdir } = require('node:os');
const path = require('node:path');

assert.ok(!readFileSync(__filename, 'utf8').includes('\uFFFD'), 'Unexpected U+FFFD in browser harness. Check UTF-8 encoding.');

const file = realpathSync(process.env.B4_DB);
const relative = path.relative(realpathSync(tmpdir()), file);
assert.ok(relative && !relative.startsWith('..') && !path.isAbsolute(relative));
assert.ok(process.env.Seed__Demo__Password);
const db = new DatabaseSync(file);
db.exec('PRAGMA busy_timeout=5000');
const web = 'http://localhost:5090', api = 'http://localhost:5080/api';
const purchases = api + '/connecting-purchases', auth = api + '/auth/';
const owner = 'yolcu@example.com', other = 'doluluk.yolcusu@example.com';
const compact = id => id.replaceAll('-', '').toLowerCase();
const user = email => db.prepare('SELECT Id FROM AspNetUsers WHERE Email = ? COLLATE NOCASE').get(email).Id;
const slot = (email, pair) => ['connection', user(email), ...pair].map(compact).join(':');
const checkout = pair => '/aktarmali-satin-al/' + pair.join('/');
const raw = p => p.evaluate(() => Object.fromEntries(Object.entries(sessionStorage)));
const token = p => p.evaluate(() => localStorage.getItem('busticket.refreshToken'));
const digest = value => createHash('sha256').update(value).digest('hex').toUpperCase();
const refreshRow = hash => db.prepare('SELECT Id, UserId, RevokedAtUtc FROM RefreshTokens WHERE TokenHash=?').get(hash);
const purchaseRow = (email, key) => db.prepare('SELECT Id, State FROM ConnectingPurchases WHERE UserId=? AND Key=?')
    .get(user(email), key);
const charges = id => db.prepare("SELECT Amount, Succeeded FROM SimulatedPurchaseOperations WHERE PurchaseId=? AND Kind='Charge'")
    .all(id).map(row => [row.Amount, row.Succeeded]);
const button = (p, name) => p.getByRole('button', { name }).first();
const passenger = p => p.getByLabel('1. yolcu ad soyad');
const received = (p, url, method = 'GET') => p.waitForResponse(r => r.url() === url && r.request().method() === method);

async function trips(p, offset) {
    const date = new Date(Date.now() + offset * 86400000 + 10800000).toISOString().slice(0, 10);
    const r = await p.context().request.get(api + '/connecting-trips?originCityId=35&destinationCityId=61&date=' + date + '&page=1&size=10');
    assert.equal(r.status(), 200);
    const [item] = (await r.json()).items;
    return [item.firstLeg.tripId, item.secondLeg.tripId];
}

// Follow a local link through the Blazor router without replacing the document or held fetch.
async function navigate(p, target) {
    await p.evaluate(href => {
        const link = document.createElement('a');
        link.href = href;
        document.body.append(link);
        link.click();
        link.remove();
    }, target);
    await p.waitForURL(web + target);
}

async function login(p, email, target, mode = 'initial') {
    const url = '/giris?returnUrl=' + encodeURIComponent(target);
    if (mode === 'initial') await p.goto(web + url);
    if (mode === 'switch') await navigate(p, url);
    await p.getByLabel('E-posta').fill(email);
    await p.getByLabel('Parola', { exact: true }).fill(process.env.Seed__Demo__Password);
    const response = received(p, auth + 'login', 'POST');
    await p.getByRole('button', { name: 'Giriş yap', exact: true }).click();
    assert.equal((await response).status(), 200);
    await p.waitForURL(web + target);
    const row = refreshRow(digest(await token(p)));
    assert.equal(row.UserId, user(email));
    assert.equal(row.RevokedAtUtc, null);
}

async function logout(p, trace, residual = false) {
    const hash = digest(await token(p));
    const row = refreshRow(hash);
    assert.equal(row.UserId, user(owner));
    assert.equal(row.RevokedAtUtc, null);
    await p.locator('.appbar-account:is(button), .appbar-account button').filter({ visible: true }).first().click();
    const response = received(p, auth + 'logout', 'POST');
    await p.getByText('Çıkış yap', { exact: true }).filter({ visible: true }).click();
    const result = await response;
    assert.equal(result.status(), 204);
    assert.equal(digest(result.request().postDataJSON().refreshToken), hash);
    await p.waitForURL(web + '/');
    await p.getByRole('link', { name: 'Giri\u015F yap', exact: true }).and(p.locator('.appbar-action')).filter({ visible: true }).first().waitFor();
    if (residual) assert.equal(digest(await token(p)), hash);
    else assert.equal(await token(p), null);
    assert.equal(trace.logouts, 1);
    const revoked = refreshRow(hash);
    assert.equal(revoked.Id, row.Id);
    assert.ok(revoked.RevokedAtUtc);
    console.log('logout POST 1 x 204, SQLite NULL ->', revoked.Id, revoked.RevokedAtUtc);
}

async function prepare(p, name, seats, card) {
    assert.equal(await passenger(p).inputValue(), '');
    assert.equal(await p.locator('.seat[aria-pressed=true]').count(), 0);
    await passenger(p).fill(name);
    await p.getByLabel('1. yolcu cinsiyet').selectOption('Female');
    for (const [leg, number] of seats.entries()) {
        const map = p.locator('.bus[role=group]').nth(leg);
        const seat = map.getByText(String(number), { exact: true });
        await seat.press(leg ? 'Enter' : 'Space');
        await map.locator('button[aria-pressed=true]').waitFor();
        assert.equal(await seat.getAttribute('aria-pressed'), 'true');
    }
    await button(p, /Özeti incele/).click();
    await p.getByLabel('Test kartı').selectOption(card);
}

async function pay(p, email, pair, expected) {
    const response = received(p, purchases, 'POST');
    await button(p, /öde ve iki ayağı/).click();
    const result = await response;
    assert.equal(result.status(), expected);
    if (expected === 202) {
        await p.locator('.checkout h2').filter({ hasText: 'Sonuç bekleniyor' }).waitFor();
        await button(p, /Aynı işlemi tekrar dene/).waitFor();
    } else {
        await p.locator('.pass__name').first().waitFor();
    }
    const key = await result.request().headerValue('idempotency-key');
    assert.match(key, /^[a-f0-9]{32}$/);
    const row = purchaseRow(email, key);
    assert.equal(row.State, expected === 202 ? 'Pending' : 'Confirmed');
    const value = key + '|' + compact(row.Id);
    assert.equal((await raw(p))[slot(email, pair)], value);
    return { key, id: row.Id, url: purchases + '/' + row.Id.toLowerCase(), value };
}

async function accountSwitch(p, trace) {
    await p.addInitScript(() => {
        const fetch = window.fetch.bind(window);
        window.fetch = async (...args) => {
            const response = await fetch(...args);
            if (window.holdUrl && response.url === window.holdUrl) {
                const signal = args[1]?.signal ?? args[0]?.signal;
                const data = await response.clone().json();
                const gate = new Promise(resolve => { window.releaseStatus = resolve; });
                window.held = { status: response.status, state: data.state, id: data.purchaseId,
                    name: data.legs[0].booking.tickets[0].passengerName };
                await gate;
                window.held.aborted = signal?.aborted;
                window.held.released = true;
            }
            return response;
        };
    });
    const pair = await trips(p, 8);
    const target = checkout(pair);
    await login(p, owner, target);
    await prepare(p, 'Deniz Birinci', [1, 3], 'tok_success');
    const a = await pay(p, owner, pair, 201);
    assert.deepEqual(await raw(p), { [slot(owner, pair)]: a.value });
    assert.equal(charges(a.id).length, 1);
    await p.evaluate(url => { window.holdUrl = url; }, a.url);
    const status = received(p, a.url);
    await navigate(p, target);
    assert.ok((await (await status).request().headerValue('authorization'))?.startsWith('Bearer '));
    await p.waitForFunction(() => !!window.held);
    const held = await p.evaluate(() => window.held);
    assert.deepEqual(held, { status: 200, state: 'Confirmed', id: a.id.toLowerCase(), name: 'Deniz Birinci' });
    console.log('A held authenticated GET', held.status, held.state, a.id, 'storage', Object.keys(await raw(p)));
    await logout(p, trace);
    assert.deepEqual(await raw(p), {});
    console.log('A storage after logout', await raw(p));
    await login(p, other, target, 'switch');
    await prepare(p, 'Ekin İkinci', [15, 16], 'tok_gateway_error');
    const b = await pay(p, other, pair, 202);
    assert.notEqual(a.key, b.key);
    const expected = { [slot(other, pair)]: b.value };
    assert.deepEqual(await raw(p), expected);
    const snapshot = () => p.locator('.checkout').evaluate(el => ({
        text: el.innerText, detail: el.querySelector('a[href*="aktarmali-islemler/"]')?.href,
        card: el.querySelector('select')?.value, controls: [...el.querySelectorAll('button')].map(x => x.disabled),
    }));
    const before = await snapshot();
    assert.match(before.text, /Ekin İkinci.*1\. ayak koltuk 15.*2\. ayak koltuk 16/);
    assert.doesNotMatch(before.text, /Deniz Birinci|İki rezervasyon da onaylandı/);
    assert.ok(before.detail.endsWith(b.id.toLowerCase()));
    assert.equal(before.card, 'tok_gateway_error');
    await p.evaluate(() => {
        window.mutations = [];
        for (const method of ['setItem', 'removeItem', 'clear']) {
            const original = Storage.prototype[method];
            Storage.prototype[method] = function (...args) {
                if (this === sessionStorage) window.mutations.push(method);
                return original.apply(this, args);
            };
        }
        window.releaseStatus();
    });
    await p.waitForFunction(() => window.held.released);
    await p.waitForLoadState('networkidle');
    await p.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    assert.deepEqual(await snapshot(), before);
    assert.deepEqual(await raw(p), expected);
    assert.deepEqual(await p.evaluate(() => window.mutations), []);
    assert.equal(refreshRow(digest(await token(p))).RevokedAtUtc, null);
    assert.equal(purchaseRow(owner, a.key).State, 'Confirmed');
    assert.equal(trace.posts, 2);
    assert.equal(trace.logouts, 1);
    console.log('A released, abort signal', await p.evaluate(() => window.held.aborted),
        'B Pending', b.id, '15/16 DOM unchanged, mutations 0, storage', Object.keys(await raw(p)));
}

async function expiration(p, trace) {
    const pair = await trips(p, 9);
    const target = checkout(pair);
    await login(p, owner, target);
    await prepare(p, 'Deniz Bekleyen', [5, 7], 'tok_gateway_error');
    const a = await pay(p, owner, pair, 202);
    const expected = { [slot(owner, pair)]: a.value };
    assert.deepEqual(await raw(p), expected);

    async function recovered(action) {
        const status = received(p, a.url);
        await action();
        const result = await status;
        assert.equal(result.status(), 200);
        assert.ok((await result.request().headerValue('authorization'))?.startsWith('Bearer '));
        await p.locator('.checkout h2').filter({ hasText: 'Sonuç bekleniyor' }).waitFor();
        assert.deepEqual(await raw(p), expected);
        assert.equal(purchaseRow(owner, a.key).Id, a.id);
        assert.equal(purchaseRow(owner, a.key).State, 'Pending');
        assert.deepEqual(charges(a.id), []);
        assert.equal(trace.posts, 1);
        assert.equal(trace.logouts, 0);
    }

    const refresh = received(p, auth + 'refresh', 'POST');
    await recovered(() => p.reload());
    assert.equal((await refresh).status(), 200);
    console.log('B reload refresh 200, GET 200, same key + id', a.id);
    const row = refreshRow(digest(await token(p)));
    assert.equal(row.UserId, user(owner));
    assert.equal(row.RevokedAtUtc, null);
    const expired = db.prepare("UPDATE RefreshTokens SET ExpiresAtUtc=datetime('now','-1 minute') WHERE Id=? AND UserId=? AND RevokedAtUtc IS NULL")
        .run(row.Id, row.UserId);
    assert.equal(expired.changes, 1);
    const rejected = received(p, auth + 'refresh', 'POST');
    await p.reload();
    assert.equal((await rejected).status(), 401);
    await p.getByLabel('E-posta').waitFor();
    assert.equal(await token(p), null);
    assert.deepEqual(await raw(p), expected);
    await recovered(() => login(p, owner, target, 'reauthenticate'));
    console.log('B expired row', row.Id, 'refresh 401, same-user GET 200, Pending, same raw value, POST 1, charges 0');
}

async function navigation(p, trace) {
    const first = await trips(p, 10), second = await trips(p, 11);
    await login(p, owner, checkout(first));
    const keep = {
        'unrelated': 'unchanged',
        ['connection:' + compact(user(owner)) + ':preferences']: 'unchanged',
        [slot(other, first)]: compact(crypto.randomUUID()),
    };
    await p.evaluate(values => {
        for (const [key, value] of Object.entries(values)) sessionStorage.setItem(key, value);
    }, keep);
    await prepare(p, 'Deniz İlk', [4, 4], 'tok_gateway_error');
    const pending = await pay(p, owner, first, 202);
    await navigate(p, checkout(second));
    await prepare(p, 'Deniz Son', [6, 8], 'tok_success');

    // Let the API commit a real sale, then lose only its POST response at the browser boundary.
    let serverStatus;
    await p.route(purchases, async route => {
        if (route.request().method() !== 'POST') return route.continue();
        serverStatus = (await route.fetch()).status();
        await route.abort('connectionreset');
    });
    const sent = p.waitForRequest(r => r.url() === purchases && r.method() === 'POST');
    const lookup = received(p, purchases + '/by-key');
    await button(p, /öde ve iki ayağı/).click();
    const key = await (await sent).headerValue('idempotency-key');
    const result = await lookup;
    assert.equal(serverStatus, 201);
    assert.equal(result.status(), 200);
    assert.equal(await result.request().headerValue('idempotency-key'), key);
    const confirmed = purchaseRow(owner, key);
    assert.equal(confirmed.State, 'Confirmed');
    assert.deepEqual(charges(confirmed.Id), [[153000, 1]]);
    await p.locator('.pass__name').first().waitFor();
    await p.locator('.appbar-actions a[href$="biletlerim"]').first().click();
    await p.waitForURL(web + '/biletlerim');
    const detail = id => p.locator('a[href$="' + id.toLowerCase() + '"]').first();
    await detail(pending.id).waitFor();
    await detail(confirmed.Id).waitFor();
    assert.equal(await p.locator('.checkout').count(), 0);
    assert.deepEqual(await raw(p), { ...keep, [slot(owner, first)]: pending.value,
        [slot(owner, second)]: key + '|' + compact(confirmed.Id) });
    console.log('C Biletlerim storage before logout', Object.keys(await raw(p)));
    await logout(p, trace);
    assert.deepEqual(await raw(p), keep);
    await p.evaluate(async id => {
        const session = await import(new URL('/js/session.js', location.href).href);
        session.clearConnectingAttempts(id);
    }, compact(user(owner)));
    assert.deepEqual(await raw(p), keep);
    console.log('C after logout and repeated cleanup', Object.keys(await raw(p)));
    await login(p, owner, '/biletlerim', 'switch');
    await detail(pending.id).waitFor();
    await detail(confirmed.Id).waitFor();
    await p.locator('.pass__name').filter({ hasText: 'Deniz Son' }).first().waitFor();
    assert.equal(purchaseRow(owner, pending.key).State, 'Pending');
    assert.equal(purchaseRow(owner, key).State, 'Confirmed');
    assert.deepEqual(charges(confirmed.Id), [[153000, 1]]);
    assert.deepEqual(await raw(p), keep);
    assert.equal(trace.posts, 2);
    assert.equal(trace.logouts, 1);
    console.log('C lost 201 -> same-key GET 200, single charge 153000, both purchases in Biletlerim', pending.id, confirmed.Id);
}

async function attemptStorageFailure(p, trace) {
    const pair = await trips(p, 12);
    await login(p, owner, checkout(pair));
    await prepare(p, 'Deniz Silme Hatası', [9, 11], 'tok_gateway_error');
    const a = await pay(p, owner, pair, 202);
    const expected = { [slot(owner, pair)]: a.value };
    const warning = p.waitForEvent('console', {
        predicate: entry => entry.text().includes('Could not clear connecting attempts (JSException).'),
    });
    await p.evaluate(slot => {
        const remove = Storage.prototype.removeItem;
        Storage.prototype.removeItem = function (key) {
            if (this === sessionStorage && key === slot) {
                window.attemptCleanupFailures = (window.attemptCleanupFailures || 0) + 1;
                throw new DOMException('Injected tab storage failure', 'SecurityError');
            }
            return remove.call(this, key);
        };
    }, slot(owner, pair));
    await logout(p, trace);
    const message = await warning;
    assert.equal(await p.evaluate(() => window.attemptCleanupFailures), 1);
    assert.deepEqual(await raw(p), expected);
    assert.equal(purchaseRow(owner, a.key).State, 'Pending');
    assert.deepEqual(charges(a.id), []);
    console.log('D logged JSException, token revoked, purchase untouched, residual raw intention proven', message.type());
}

async function logoutResponseRace(p, trace) {
    const pair = await trips(p, 13);
    const target = checkout(pair);
    await login(p, owner, target);
    await prepare(p, 'Deniz Çıkış Yarışı', [13, 15], 'tok_gateway_error');
    const a = await pay(p, owner, pair, 202);
    const hash = digest(await token(p));
    const original = refreshRow(hash);
    let unholdLogout;
    const heldLogout = new Promise(resolve => { unholdLogout = resolve; });
    let reached;
    const atServer = new Promise(resolve => { reached = resolve; });
    await p.route(auth + 'logout', async route => {
        const actual = await route.fetch();
        reached({ status: actual.status(), hash: digest(route.request().postDataJSON().refreshToken) });
        await heldLogout;
        await route.fulfill({ response: actual });
    });
    try {
        await p.locator('.appbar-account:is(button), .appbar-account button').filter({ visible: true }).first().click();
        await p.getByText('Çıkış yap', { exact: true }).filter({ visible: true }).click();
        const server = await atServer;
        assert.deepEqual(server, { status: 204, hash });
        assert.equal(trace.logouts, 1);
        assert.equal(refreshRow(hash).Id, original.Id);
        assert.ok(refreshRow(hash).RevokedAtUtc);
        assert.equal(await token(p), null);
        assert.deepEqual(await raw(p), {});
        await login(p, other, target, 'switch');
        await prepare(p, 'Ekin Yeni İşlem', [17, 19], 'tok_gateway_error');
        const b = await pay(p, other, pair, 202);
        const newHash = digest(await token(p));
        const expected = { [slot(other, pair)]: b.value };
        assert.deepEqual(await raw(p), expected);
        const summary = p.locator('.checkout');
        const before = await summary.innerText();
        assert.match(before, /Ekin Yeni \u0130\u015Flem.*1\. ayak koltuk 17.*2\. ayak koltuk 19/);
        assert.notEqual(a.key, b.key);
        const completion = received(p, auth + 'logout', 'POST');
        unholdLogout();
        assert.equal((await completion).status(), 204);
        await p.waitForLoadState('networkidle');
        await p.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
        assert.deepEqual(await raw(p), expected);
        assert.equal(p.url(), web + target);
        assert.equal(await summary.innerText(), before);
        assert.equal(trace.logouts, 1);
        assert.equal(refreshRow(newHash).UserId, user(other));
        assert.equal(digest(await token(p)), newHash);
        console.log('E revoked A / active B', original.Id, refreshRow(newHash).Id);
        assert.equal(refreshRow(newHash).RevokedAtUtc, null);
        assert.equal(purchaseRow(owner, a.key).State, 'Pending');
        assert.equal(purchaseRow(other, b.key).State, 'Pending');
        assert.equal(trace.posts, 2);
        console.log('E old 204 released, new B token and intent untouched, current path', new URL(p.url()).pathname);
    } finally {
        unholdLogout();
    }
}

async function refreshStorageFailure(p, trace) {
    const pair = await trips(p, 14);
    await login(p, owner, checkout(pair));
    await prepare(p, 'Deniz Oturum Hatası', [10, 12], 'tok_gateway_error');
    const a = await pay(p, owner, pair, 202);
    const hash = digest(await token(p));
    assert.equal(refreshRow(hash).RevokedAtUtc, null);
    await p.evaluate(() => {
        const remove = Storage.prototype.removeItem;
        Storage.prototype.removeItem = function (key) {
            if (this === localStorage && key === 'busticket.refreshToken') {
                throw new DOMException('Injected token storage write failure', 'SecurityError');
            }
            return remove.call(this, key);
        };
    });
    const warning = p.waitForEvent('console', {
        predicate: entry => entry.text().includes('Could not clear refresh token (JSException).'),
    });
    await logout(p, trace, true);
    await warning;
    assert.deepEqual(await raw(p), {});
    assert.equal(purchaseRow(owner, a.key).State, 'Pending');
    assert.deepEqual(charges(a.id), []);
}

async function main() {
    const browser = await chromium.launch();
    console.log('Chromium', browser.version(), 'playwright-core', require('playwright-core/package.json').version);
    try {
        for (const [label, scenario] of [['A', accountSwitch], ['B', expiration], ['C', navigation],
            ['D', attemptStorageFailure], ['E', logoutResponseRace], ['F', refreshStorageFailure]]) {
            const ctx = await browser.newContext({ viewport: { width: 1360, height: 900 } });
            const p = await ctx.newPage();
            p.setDefaultTimeout(20000);
            const trace = { posts: 0, logouts: 0, auth: [], errors: [] };
            p.on('request', r => {
                if (r.method() === 'POST' && r.url() === purchases) trace.posts++;
                if (r.method() === 'POST' && r.url() === auth + 'logout') trace.logouts++;
            });
            p.on('response', r => {
                if (r.request().method() === 'POST' && r.url().startsWith(auth))
                    trace.auth.push(r.url().slice(auth.length) + ' ' + r.status());
            });
            p.on('pageerror', e => trace.errors.push(e.message));
            p.on('console', m => {
                if (/Unhandled exception|ObjectDisposedException|CancellationTokenSource_Disposed|crit:|fail:/.test(m.text()))
                    trace.errors.push(m.text());
            });
            try {
                await scenario(p, trace);
                assert.deepEqual(trace.errors, []);
                console.log(label, 'PASS', trace);
            } catch (error) {
                process.exitCode = 1;
                console.error(label, 'FAIL', p.url(), trace, error);
            } finally {
                await ctx.close();
            }
        }
    } finally {
        await browser.close();
    }
}
main().catch(error => { console.error(error); process.exitCode = 1; }).finally(() => db.close());
