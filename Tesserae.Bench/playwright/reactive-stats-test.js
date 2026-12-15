// Regression test for ReactiveStats (Tesserae/src/Helpers/ReactiveStats.cs): the counters must report exactly
// what a known piece of reactive work did. Drives the fixed steps the bench app exposes as
// window.__benchReactive (Tesserae.Bench/src/Reactive/) and compares the snapshot with what each step is
// written to do: so many writes, one notification, so many subscribers, so many elements thrown away.
//
// Every expected number is a count. None is a timing: a test waits long enough for the toolkit's timers to
// fire and then reads totals, so it does not depend on how fast the machine is.
//
// The checks are in reactive-stats-tests/, one file per area, each beside a file of steps in
// src/Reactive/. This runner loads every file there, so a new area adds two files and edits none.
//
// Usage: node reactive-stats-test.js [--url http://127.0.0.1:5099/index.html] [--only value,defer]

const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

function arg(name, def) {
    const i = process.argv.indexOf('--' + name);
    return i >= 0 ? process.argv[i + 1] : def;
}

const URL  = arg('url', 'http://127.0.0.1:5099/index.html');
const ONLY = (arg('only', '') || '').split(',').filter(Boolean);

// Longer than every debounce in play (16 ms per hop, two hops for a combiner) with a wide margin.
const SETTLE = 300;

const results = [];

function check(name, failures) {
    results.push({ name, failures });
    console.log((failures.length ? 'FAIL ' : 'ok   ') + name);
    for (const f of failures) console.log('       ' + f);
}

// Compares the fields named in `expected` and says which differ.
function diff(what, actual, expected) {
    const out = [];
    if (!actual) return [`${what}: missing from the snapshot`];
    for (const key of Object.keys(expected)) {
        if (actual[key] !== expected[key]) out.push(`${what}.${key}: expected ${expected[key]}, got ${actual[key]}`);
    }
    return out;
}

const kind = (snap, name) => snap.Kinds.find(k => k.Kind === name);
const ZERO = { Writes: 0, Notifications: 0, SubscriberRuns: 0, NodesDiscarded: 0 };

// A page of the bench app. withSwitch sets the localStorage key before the app starts, so counting is on from
// its first line.
async function open(browser, withSwitch) {
    const context = await browser.newContext({ viewport: { width: 1200, height: 800 } });
    const page = await context.newPage();

    if (withSwitch) await page.addInitScript(() => { try { localStorage.setItem('tss-reactive-stats', '1'); } catch (e) { } });

    await page.goto(URL, { waitUntil: 'load' });
    await page.waitForFunction(() => !!window.__benchReactive && !!window.__tssReactiveStats, null, { timeout: 30000 });
    await page.waitForTimeout(800);

    const api = {
        page,
        step:  name => page.evaluate(n => window.__benchReactive(n), name),
        reset: () => page.evaluate(() => window.__tssReactiveStats.reset()),
        snap:  top => page.evaluate(t => window.__tssReactiveStats.snapshot(t), top === undefined ? 50 : top),
        wait:  ms => page.waitForTimeout(ms === undefined ? SETTLE : ms),
        close: () => context.close(),
    };

    // One step, from zero: reset, run, let the timers fire, read.
    api.run = async (name, ms) => { await api.reset(); await api.step(name); await api.wait(ms); return api.snap(); };

    return api;
}

(async () => {
    const dir = path.join(__dirname, 'reactive-stats-tests');
    const files = fs.readdirSync(dir).filter(f => f.endsWith('.js')).sort()
        .filter(f => !ONLY.length || ONLY.includes(path.basename(f, '.js')));

    const browser = await chromium.launch({ executablePath: '/opt/pw-browsers/chromium', args: ['--no-sandbox'] });

    for (const file of files) {
        await require(path.join(dir, file))({ browser, open: withSwitch => open(browser, withSwitch), check, diff, kind, ZERO });
    }

    await browser.close();

    const failed = results.filter(r => r.failures.length).length;
    console.log(`\n${results.length - failed} of ${results.length} passed (${files.join(', ')})`);
    if (failed || !results.length) process.exitCode = 1;
})().catch(e => { console.error(e); process.exit(1); });
