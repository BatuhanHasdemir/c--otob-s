// Run only against a fresh isolated Development demo with Node 24 and playwright-core.
const { chromium } = require('playwright-core');
const { DatabaseSync } = require('node:sqlite');
const { createHash } = require('node:crypto');
const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const db = new DatabaseSync(process.env.B4_DB, { readOnly: true });
const web = 'http://localhost:5090', api = 'http://localhost:5080';
const groups = api + '/api/connecting-purchases', books = api + '/api/bookings';
const owner = 'yolcu@example.com', other = 'doluluk.yolcusu@example.com';
const failure = { status: 503, json: {}, headers: { 'Access-Control-Allow-Origin': web } };
const day = n => new Date(Date.now() + n * 86400000 + 10800000).toISOString().slice(0, 10);
async function main() {
    const browser = await chromium.launch();
    const ctx = await browser.newContext({ viewport: { width: 1360, height: 900 } });
    const p = await ctx.newPage();
    p.setDefaultTimeout(15000);
    const errors = [], requests = [];
    p.on('request', r => requests.push(r.method() + ' ' + r.url()));
    p.on('pageerror', e => errors.push(e.message));
    p.on('console', m => { if (/Exception|Unhandled|crit:/.test(m.text())) errors.push(m.text()); });
    const count = url => requests.filter(x => x === 'GET ' + url).length;
    const button = name => p.getByRole('button', { name }).first();
    const name = i => p.getByLabel(i + '. yolcu ad soyad');
    const map = i => p.locator('.bus[role=group]').nth(i);
    const seat = (i, n) => map(i).getByText(String(n), { exact: true });
    const checkout = ids => '/aktarmali-satin-al/' + ids.join('/');
    const go = path => p.goto(web + path);
    const review = () => button(/Özeti incele/).click();
    const pay = async () => {
        const response = p.waitForResponse(r => r.url() === groups && r.request().method() === 'POST');
        await button(/öde ve iki ayağı/).click();
        return response;
    };
    async function pair(n) {
        const r = await ctx.request.get(api + '/api/connecting-trips?originCityId=35&destinationCityId=61&date=' + day(n) + '&page=1&size=10');
        const [item] = (await r.json()).items;
        return [item.firstLeg.tripId, item.secondLeg.tripId];
    }
    async function login(email, path) {
        await go('/giris?returnUrl=' + encodeURIComponent(path));
        await p.getByLabel('E-posta').fill(email);
        await p.getByLabel('Parola', { exact: true }).fill(process.env.Seed__Demo__Password);
        await p.getByRole('button', { name: 'Giriş yap', exact: true }).click();
        await p.waitForURL(web + path);
        await name(1).waitFor();
        assert.equal(await name(1).inputValue(), '');
    }
    async function logout(label) {
        const plain = await p.evaluate(() => localStorage.getItem('busticket.refreshToken'));
        const hash = createHash('sha256').update(plain).digest('hex').toUpperCase();
        const revoked = () => db.prepare('select RevokedAtUtc from RefreshTokens where TokenHash=?').get(hash).RevokedAtUtc;
        assert.equal(revoked(), null);
        const posts = () => requests.filter(x => x === 'POST ' + api + '/api/auth/logout').length;
        const before = posts();
        await p.locator('.appbar-account:is(button), .appbar-account button').filter({ visible: true }).first().click();
        const response = p.waitForResponse(r => r.url().endsWith('/api/auth/logout') && r.request().method() === 'POST');
        await p.getByText('Çıkış yap', { exact: true }).filter({ visible: true }).click();
        const result = await response;
        await p.waitForURL(u => ['/', '/giris'].includes(u.pathname));
        assert.ok(result.ok() && revoked());
        assert.equal(posts() - before, 1);
        assert.deepEqual(errors, []);
        console.log(label, result.status(), posts() - before, revoked());
    }
    async function fill(i, n) {
        await p.locator('.person input[type=radio]').nth(i - 1).check();
        await name(i).fill('Deniz Test ' + String.fromCharCode(64 + i));
        await p.getByLabel(i + '. yolcu cinsiyet').selectOption('Female');
        if (n) for (const leg of [0, 1]) await seat(leg, n).click();
    }
    async function keyboard() {
        for (const leg of [0, 1]) {
            const group = map(leg);
            assert.match(await group.getAttribute('aria-label'), new RegExp((leg + 1) + '. ayak.*1. yolcu'));
            const first = group.locator('button:enabled').first();
            await first.focus();
            await p.keyboard.press('Tab');
            await p.keyboard.press('Shift+Tab');
            assert.ok(await first.evaluate(el => el === document.activeElement));
            for (const key of ['ArrowRight', 'ArrowDown', 'ArrowLeft', 'ArrowUp']) {
                const before = await p.evaluate(() => document.activeElement.textContent);
                await p.keyboard.press(key);
                assert.notEqual(await p.evaluate(() => document.activeElement.textContent), before);
            }
            await p.keyboard.press(leg ? 'Enter' : 'Space');
            await group.locator('button[aria-pressed=true]').first().waitFor();
            assert.match(await first.getAttribute('aria-label'), /1. yolcuya ait/);
        }
        const widths = await p.evaluate(() => [document.documentElement.scrollWidth,
            ...Array.from(document.querySelectorAll('.bus'), el => [el.clientWidth, el.scrollWidth, el.getBoundingClientRect().top])]);
        console.log('keyboard', widths);
        assert.equal(widths[0], p.viewportSize().width);
        assert.ok(widths.slice(1).every(([client, scroll]) => scroll <= client));
    }
    async function refresh(ids, size) {
        const [a,b] = ids.map(id => api + '/api/trips/' + id + '/seats');
        const snapshot = () => p.locator('.person').evaluateAll(rows => rows.map(el =>
            [el.querySelector('input[aria-label]').value, el.querySelector('select').value, el.innerText]));
        const before = await snapshot();
        assert.equal(before.length, size);
        await p.route(b, route => route.fulfill(failure));
        await button(/Koltukları yenile/).click();
        const retry = button(/2. ayağı tekrar dene/);
        await retry.waitFor();
        assert.deepEqual(await snapshot(), before);
        assert.ok(await button(/Özeti incele/).isDisabled());
        await p.unroute(b);
        const reads = count(a);
        await retry.click();
        await map(1).waitFor();
        assert.equal(count(a), reads);
        assert.deepEqual(await snapshot(), before);
        console.log('refresh', size, count(a), count(b));
    }
    async function pdf(pnr) {
        const download = p.waitForEvent('download');
        await button(new RegExp(pnr + ' Koltuk .* PDF')).click();
        const bytes = await fs.readFile(await (await download).path());
        assert.equal(bytes.subarray(0, 5).toString(), '%PDF-');
        console.log('PDF', pnr, bytes.length);
    }
    try {
        const ids = await pair(8), path = checkout(ids);
        await login(owner, path);
        await logout('empty');
        await login(owner, path);
        await review();
        await p.waitForFunction(() => document.activeElement.getAttribute('aria-label') === '1. yolcu ad soyad');
        await fill(1);
        await keyboard();
        await refresh(ids, 1);
        await review();
        await p.getByLabel('Test kartı').selectOption('tok_gateway_error');
        const pending = await pay();
        assert.equal(pending.status(), 202);
        const status = groups + '/' + (await pending.json()).purchaseId;
        const check = button(/Durumu kontrol et/);
        await check.waitFor();
        let release;
        const held = new Promise(resolve => { release = resolve; });
        await p.route(status, async route => { await held; await route.continue(); });
        const started = p.waitForRequest(status);
        await check.click();
        await started;
        await logout('pending GET');
        await login(other, path);
        release();
        await p.unroute(status);
        assert.equal(await name(1).inputValue(), '');
        assert.ok(!(await p.locator('.checkout').innerText()).includes('Deniz Test'));
        await fill(1, 12);
        await review();
        await p.getByLabel('Test kartı').selectOption('tok_declined');
        assert.equal((await pay()).status(), 402);
        await button(/Yeni satın alma başlat/).waitFor();
        await logout('declined');
        const sale = await pair(9);
        await login(owner, checkout(sale));
        await p.setViewportSize({ width: 360, height: 800 });
        await p.getByLabel('Yolcu sayısı').selectOption('5');
        await fill(1);
        await keyboard();
        for (let i = 2; i <= 5; i++) await fill(i, i);
        await refresh(sale, 5);
        await review();
        await p.route(groups, route => route.fulfill({ ...failure, status: 409, json: {
            code: 'seat_unavailable', errors: { test: [7] }, legIndex: 'two', purchaseId: {}, seatNumbers: [1.5] } }));
        assert.equal((await pay()).status(), 409);
        await check.waitFor();
        await p.unroute(groups);
        await button(/Aynı işlemi tekrar dene/).waitFor();
        assert.equal(count(groups + '/by-key'), 1);
        console.log('malformed 409, by-key', count(groups + '/by-key'));
        const replay = p.waitForResponse(r => r.url() === groups && r.request().method() === 'POST');
        await button(/Aynı işlemi tekrar dene/).click();
        const confirmed = await replay;
        assert.equal(confirmed.status(), 201);
        const purchase = await confirmed.json();
        const [one,two] = purchase.legs.map(l => l.booking.pnr);
        console.log('sale', purchase.state, one, two, purchase.total);
        await p.waitForURL('**/aktarmali-islemler/*');
        await p.setViewportSize({ width: 1360, height: 900 });
        await pdf(one);
        await pdf(two);
        const next = await pair(10);
        await go(checkout(next));
        await fill(1, 12);
        const auth = await ctx.request.post(api + '/api/auth/login', {data: {email: other, password: process.env.Seed__Demo__Password}});
        const sold = await ctx.request.post(books, {
            headers: { Authorization: 'Bearer ' + (await auth.json()).accessToken, 'Idempotency-Key': crypto.randomUUID() },
            data: { tripId: next[1], passengers: [{ fullName: 'Ada Test', gender: 'Female', seatNumber: 12 }], paymentToken: 'tok_success' }
        });
        assert.equal(sold.status(), 201);
        await button(/Koltukları yenile/).click();
        await p.locator('.person').getByText(/2. ayak.*—/).waitFor();
        assert.match(await p.locator('.person').innerText(), /1. ayak.*12/);
        console.log('seat loss', await p.locator('.person span').allTextContents());
        await go('/biletlerim/' + (await sold.json()).pnr);
        await p.getByText(/Bu PNR ile size ait/).waitFor();
        assert.equal(await p.locator('.ticket').count(), 0);
        await go('/sefer/' + next[0]);
        await seat(0, 12).press('Space');
        await p.getByLabel('Ad soyad').fill('Ada Test');
        await p.getByText('Kadın', {exact:true}).filter({visible:true}).click();
        const direct = p.waitForResponse(r => r.url() === books && r.request().method() === 'POST');
        await p.getByRole('button', { name: 'Satın al', exact: true }).click();
        const d = await direct;
        assert.equal(d.status(), 201);
        const {pnr} = await d.json();
        await p.waitForURL('**/biletlerim/' + pnr + '**');
        const cancel = () => button(/biletini iptal et/i);
        await cancel().waitFor();
        const retry = button(/İptal koşullarını tekrar dene/);
        async function fallback(code, url) {
            await p.route(url, route => route.fulfill(failure));
            const before = count(books + '/' + code);
            await go('/biletlerim/' + code);
            await retry.waitFor();
            assert.equal(await cancel().count(), 0);
            await pdf(code);
            await p.unroute(url);
            await retry.click();
            await cancel().waitFor();
            assert.equal(count(books + '/' + code) - before, 1);
            console.log('fallback + retry', code);
        }
        await fallback(pnr, books);
        await fallback(one, groups + '/' + purchase.purchaseId);
        const newer = crypto.randomUUID();
        await p.route(groups + '/' + newer, route => route.fulfill(failure));
        await p.route(groups, async route => {
            const response = await route.fetch();
            const list = await response.json();
            await route.fulfill({response, json: [{...list.find(x => x.state === 'Confirmed'), purchaseId: newer}, ...list]});
        });
        await go('/biletlerim/' + one);
        await cancel().waitFor();
        assert.equal(count(groups + '/' + newer), 1);
        await pdf(one);
        await p.unroute(groups);
        await cancel().click();
        const cancelled = p.waitForResponse(r => r.url().endsWith('/cancel') && r.request().method() === 'POST');
        await p.getByRole('dialog').getByRole('button', {name:'Bileti iptal et', exact:true}).click();
        assert.equal((await cancelled).status(), 200);
        await go('/biletlerim/' + two);
        await pdf(two);
        for (const size of [1, 5, 12]) {
            const start = requests.length;
            const items = Array.from({ length:size }, () => ({...purchase, purchaseId:crypto.randomUUID()}));
            await p.route(groups, route => route.fulfill({...failure, status:200, json:items}));
            await p.route(groups + '/*', route => route.fulfill(failure));
            await go('/biletlerim');
            await p.waitForFunction(n => document.querySelectorAll('section[aria-label="Aktarmalı satın alma"]').length === n, Math.min(5,size));
            await p.waitForLoadState('networkidle');
            const reads = requests.slice(start).filter(x => x === 'GET ' + books || x.startsWith('GET ' + groups)).length;
            console.log('history', size, reads);
            assert.equal(reads, Math.min(5,size) + 2);
            await p.unroute(groups);
            await p.unroute(groups + '/*');
        }
        assert.deepEqual(errors, []);
    } catch (e) {
        console.error(p.url(), errors, (await p.locator('body').innerText()).slice(0,800));
        throw e;
    } finally {
        db.close();
        await browser.close();
    }
}
main().catch(e => { console.error(e); process.exitCode = 1; });
