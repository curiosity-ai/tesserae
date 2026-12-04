// Regression test for ReactiveStats (Tesserae/src/Helpers/ReactiveStats.cs): the counters must report exactly
// what a known piece of reactive work did. Drives the fixed steps the bench app exposes as
// window.__benchReactive (Tesserae.Bench/src/ReactiveScenarios.cs) and compares the snapshot with what each
// step is written to do: so many writes, one notification, so many subscribers, so many elements thrown away.
//
// Every expected number below is a count. None is a timing: the test waits long enough for the toolkit's
// timers to fire and then reads totals, so it does not depend on how fast the machine is.
//
// Usage: node reactive-stats-test.js [--url http://127.0.0.1:5099/index.html]

const { chromium } = require('playwright');

function arg(name, def) {
    const i = process.argv.indexOf('--' + name);
    return i >= 0 ? process.argv[i + 1] : def;
}

const URL = arg('url', 'http://127.0.0.1:5099/index.html');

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

async function switchTests(browser) {
    const t = await open(browser, false);

    let snap = await t.snap();
    check('off by default', snap.Enabled === false ? [] : ['Enabled: expected false, got ' + snap.Enabled]);

    await t.step('value');
    await t.wait();
    snap = await t.snap();
    check('off: nothing is counted', snap.ActivePlaces === 0 ? [] : ['ActivePlaces: expected 0, got ' + snap.ActivePlaces]);

    // An observable made while counting was off is still counted once counting is on, and says so.
    await t.step('late-create');
    await t.page.evaluate(() => window.__tssReactiveStats.enable());
    await t.step('late-write');
    await t.wait();
    snap = await t.snap();
    const late = snap.Sources.find(s => s.Kind === 'value');
    check('enabled late: counted from the first write', [
        ...(snap.Enabled === true ? [] : ['Enabled: expected true, got ' + snap.Enabled]),
        ...diff('value', late, { Writes: 1, Notifications: 1, Objects: 1, WhereIs: 'first write' }),
    ]);

    await t.page.evaluate(() => window.__tssReactiveStats.disable());
    await t.step('late-write');
    await t.wait();
    snap = await t.snap();
    check('disabled: counting stops, the numbers stay', [
        ...(snap.Enabled === false ? [] : ['Enabled: expected false, got ' + snap.Enabled]),
        ...diff('value', kind(snap, 'value'), { Writes: 1, Notifications: 1 }),
    ]);

    await t.close();
}

async function countTests(browser) {
    const t = await open(browser, true);

    let snap = await t.snap();
    check('localStorage switch turns it on at load', snap.Enabled === true ? [] : ['Enabled: expected true, got ' + snap.Enabled]);

    snap = await t.run('value');
    const value = kind(snap, 'value');
    check('value: 3 writes in one task, 2 subscribers', [
        ...diff('value', value, { Writes: 3, Notifications: 1, SubscriberRuns: 2, NodesDiscarded: 0 }),
        ...(value && value.LatencyMaxMs > 0 && value.LatencyTotalMs >= value.LatencyMaxMs ? [] : ['value: no wait was recorded between the write and the notification']),
    ]);

    snap = await t.run('value-update');
    check('value: Update() forces one notification', diff('value', kind(snap, 'value'), { Writes: 1, Notifications: 1, SubscriberRuns: 1 }));

    snap = await t.run('list');
    check('list: 4 writes, 1 subscriber', diff('list', kind(snap, 'list'), { Writes: 4, Notifications: 1, SubscriberRuns: 1 }));

    snap = await t.run('dictionary');
    check('dictionary: 3 writes, 1 subscriber', diff('dictionary', kind(snap, 'dictionary'), { Writes: 3, Notifications: 1, SubscriberRuns: 1 }));

    snap = await t.run('set');
    check('set: adding a member it has is not a write', diff('set', kind(snap, 'set'), { Writes: 2, Notifications: 1, SubscriberRuns: 1 }));

    snap = await t.run('combined');
    check('combined: two sources, one notification', [
        ...diff('value', kind(snap, 'value'), { Writes: 2, Notifications: 2, SubscriberRuns: 2 }),
        ...diff('combined', kind(snap, 'combined'), { Writes: 2, Notifications: 1, SubscriberRuns: 1 }),
    ]);

    snap = await t.run('same-place');
    const place = snap.Sources.find(s => s.Kind === 'value');
    check('five observables from one line are one place', [
        ...(snap.ActivePlaces === 1 ? [] : ['ActivePlaces: expected 1, got ' + snap.ActivePlaces]),
        ...diff('place', place, { Objects: 5, Writes: 5, Notifications: 5, SubscriberRuns: 5, WhereIs: 'created' }),
        ...(place && /app\.js/.test(place.Where) ? [] : ['place.Where: no frame of the application (app.js) in the trace:\n' + (place && place.Where)]),
        ...(place && !/NewSource|ReactiveStats/.test(place.Where.split('\n')[0]) ? [] : ['place.Where: the trace starts inside ReactiveStats: ' + (place && place.Where.split('\n')[0])]),
    ]);

    // Two places are active; asking for one returns one and still says there are two.
    await t.reset();
    await t.step('value');
    await t.step('list');
    await t.wait();
    snap = await t.snap(1);
    check('snapshot(top) limits the list, not the count', [
        ...(snap.Sources.length === 1 ? [] : ['Sources.length: expected 1, got ' + snap.Sources.length]),
        ...(snap.ActivePlaces === 2 ? [] : ['ActivePlaces: expected 2, got ' + snap.ActivePlaces]),
    ]);

    await t.reset();
    snap = await t.snap();
    check('reset: every counter is zero', [
        ...(snap.ActivePlaces === 0 ? [] : ['ActivePlaces: expected 0, got ' + snap.ActivePlaces]),
        ...snap.Kinds.flatMap(k => diff(k.Kind, k, ZERO)),
        ...diff('snapshot', snap, { DeferLoadersShown: 0, DeferStaleResults: 0, DeferErrors: 0, DeltaPatches: 0, DeltaNodesSwapped: 0 }),
    ]);

    // A Defer replaces its content: one request, one replacement, and every element it showed is thrown away.
    await t.step('defer-setup');
    await t.wait(600);
    const shown = await t.page.evaluate(() => document.querySelectorAll('#bench-reactive-defer *').length);
    snap = await t.run('defer-write', 600);
    check('defer: one change replaces the content once', [
        ...(shown >= 4 ? [] : ['the Defer shows ' + shown + ' elements, expected a stack of three text blocks (4 or more)']),
        ...diff('defer', kind(snap, 'defer'), { Writes: 1, Notifications: 1, NodesDiscarded: shown, SubscriberRuns: 0 }),
        ...diff('value', kind(snap, 'value'), { Writes: 1, Notifications: 1, SubscriberRuns: 1 }),
        ...diff('snapshot', snap, { DeferLoadersShown: 0, DeferStaleResults: 0, DeferErrors: 0 }),
    ]);

    await t.step('defer-stale-setup');
    await t.wait(600);
    snap = await t.run('defer-stale-write', 1200);
    check('defer: a slow result that a newer one overtook is dropped', [
        ...diff('snapshot', snap, { DeferStaleResults: 1, DeferErrors: 0 }),
        ...diff('defer', kind(snap, 'defer'), { Writes: 2, Notifications: 1 }),
    ]);

    // Only the count is checked. What a plain Defer shows after a failure is a separate question.
    snap = await t.run('defer-error', 600);
    check('defer: a failed generator is counted', [
        ...diff('snapshot', snap, { DeferErrors: 1, DeferStaleResults: 0 }),
        ...diff('defer', kind(snap, 'defer'), { Writes: 1, Notifications: 1 }),
    ]);

    snap = await t.run('defer-loader', 900);
    check('defer: the loading message is counted', [
        ...diff('snapshot', snap, { DeferLoadersShown: 1, DeferErrors: 0 }),
        ...diff('defer', kind(snap, 'defer'), { Writes: 1, Notifications: 1 }),
    ]);

    snap = await t.run('defer-progress', 600);
    check('defer with progress: one request, one replacement', [
        ...diff('defer', kind(snap, 'defer'), { Writes: 1, Notifications: 1 }),
        ...diff('snapshot', snap, { DeferErrors: 0 }),
    ]);

    await t.step('delta-setup');
    await t.reset();
    await t.step('delta-patch');
    snap = await t.snap();
    check('delta: text that grows is patched', diff('snapshot', snap, { DeltaPatches: 1, DeltaNodesSwapped: 0 }));

    await t.step('delta-swap');
    snap = await t.snap();
    check('delta: another component is swapped in', diff('snapshot', snap, { DeltaPatches: 2, DeltaNodesSwapped: 1 }));

    await t.close();
}

(async () => {
    const browser = await chromium.launch({ executablePath: '/opt/pw-browsers/chromium', args: ['--no-sandbox'] });

    await switchTests(browser);
    await countTests(browser);

    await browser.close();

    const failed = results.filter(r => r.failures.length).length;
    console.log(`\n${results.length - failed} of ${results.length} passed`);
    if (failed) process.exitCode = 1;
})().catch(e => { console.error(e); process.exit(1); });
