// Counts what the reactive layer does: writes to observables, notifications, subscriber runs and how late
// they ran, and the elements Defer and DeltaComponent replace. Reads Tesserae's own counters
// (tss.ReactiveStats, exposed as window.__tssReactiveStats), so it works on any Tesserae application.
//
//   node reactive-stats.js --url http://127.0.0.1:5099/index.html --label before
//   node reactive-stats.js --url http://127.0.0.1:5099/index.html --label after --top 40
//   node reactive-stats.js --url http://127.0.0.1:8080/ --wait 8000 --label app      (any other app)
//
// On the bench app (window.__bench) it walks the ten pages and drives the Defer and toast scenarios.
// On any other page it loads, waits --wait milliseconds and reports what happened in that time; to
// measure an interaction there, drive the page from your own script and read
// window.__tssReactiveStats.snapshot() - enabling is one localStorage key, set below.
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const args = process.argv.slice(2);
const arg = (name, fallback) => { const i = args.indexOf('--' + name); return i >= 0 ? args[i + 1] : fallback; };

const URL   = arg('url', 'http://127.0.0.1:5099/index.html');
const LABEL = arg('label', 'run');
const TOP   = parseInt(arg('top', '8'), 10);
const WAIT  = parseInt(arg('wait', '4000'), 10);
const CHURN = parseInt(arg('churn', '20'), 10);
const FRAMES = parseInt(arg('frames', '5'), 10);

const PAGES = ['dashboard', 'data', 'form', 'list', 'surfaces', 'search', 'tooltips', 'defer', 'chat', 'admin'];
const OUT = path.join(__dirname, 'out');

const sleep = ms => new Promise(r => setTimeout(r, ms));
const pad = (v, n) => String(v).padStart(n);
const ms = v => (Math.round(v * 10) / 10).toFixed(1);

function printKinds(title, snap) {
    console.log('\n' + title);
    console.log('  kind        objects   writes  notified  subscriber runs  nodes discarded  avg wait ms  max wait ms');
    for (const k of snap.Kinds) {
        const avg = k.Notifications ? k.LatencyTotalMs / k.Notifications : 0;
        console.log('  ' + k.Kind.padEnd(10) + pad(k.Count, 9) + pad(k.Writes, 9) + pad(k.Notifications, 10) +
            pad(k.SubscriberRuns, 17) + pad(k.NodesDiscarded, 17) + pad(ms(avg), 13) + pad(ms(k.LatencyMaxMs), 13));
    }
    console.log('  defer: loading message shown ' + snap.DeferLoadersShown + ', stale results dropped ' + snap.DeferStaleResults +
        ', errors ' + snap.DeferErrors + '   delta: patches ' + snap.DeltaPatches + ', nodes swapped ' + snap.DeltaNodesSwapped);
}

function printSources(snap) {
    console.log('\nBusiest ' + snap.Sources.length + ' of ' + snap.ActivePlaces + ' places (by subscriber runs, a Defer by nodes discarded)');
    for (const s of snap.Sources) {
        console.log('  ' + s.Kind.padEnd(10) + pad(s.Objects, 4) + ' object(s)  writes ' + pad(s.Writes, 5) + '  notified ' + pad(s.Notifications, 5) +
            '  runs ' + pad(s.SubscriberRuns, 5) + '  discarded ' + pad(s.NodesDiscarded, 6) + '  max wait ' + pad(ms(s.LatencyMaxMs), 7) + ' ms   (' + s.WhereIs + ')');
        for (const line of s.Where.split('\n').slice(0, FRAMES)) console.log('      ' + line);
    }
}

(async () => {
    fs.mkdirSync(OUT, { recursive: true });

    const browser = await chromium.launch({ executablePath: '/opt/pw-browsers/chromium', args: ['--no-sandbox'] });
    const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });

    const errors = [];
    page.on('pageerror', e => errors.push(String(e)));

    // On from the first line of the application, so start-up is counted and every trace is a creation.
    await page.addInitScript(() => { try { localStorage.setItem('tss-reactive-stats', '1'); } catch (e) { } });

    await page.goto(URL, { waitUntil: 'load' });
    await sleep(1500);

    const hasStats = await page.evaluate(() => !!window.__tssReactiveStats);
    if (!hasStats) {
        console.error('window.__tssReactiveStats is missing: this build of Tesserae has no ReactiveStats, or the page created no observable yet.');
        await browser.close();
        process.exit(2);
    }

    const snapshot = top => page.evaluate(t => window.__tssReactiveStats.snapshot(t), top);
    const reset = () => page.evaluate(() => window.__tssReactiveStats.reset());

    const result = { url: URL, label: LABEL, phases: {} };

    result.phases.startup = await snapshot(TOP);
    printKinds('Start-up', result.phases.startup);

    const isBench = await page.evaluate(() => !!window.__bench);

    if (isBench) {
        await reset();
        for (const p of PAGES) {
            await page.evaluate(id => window.__bench.go(id), p);
            await sleep(700);
        }
        result.phases.navigation = await snapshot(TOP);
        printKinds('Navigation over ' + PAGES.length + ' pages', result.phases.navigation);
        printSources(result.phases.navigation);

        await page.evaluate(() => window.__bench.go('defer'));
        await sleep(1200);
        await reset();
        await page.evaluate(n => window.__bench.churnDefer(n), CHURN);
        await sleep(1500);
        result.phases.deferChurn = await snapshot(TOP);
        printKinds('Defer page, ' + CHURN + ' writes in one task', result.phases.deferChurn);

        // The same writes, one per timer tick: what a source fed by separate browser events looks like.
        await reset();
        await page.evaluate(async n => {
            for (let i = 0; i < n; i++) { window.__bench.churnDefer(1); await new Promise(r => setTimeout(r, 5)); }
        }, CHURN);
        await sleep(1500);
        result.phases.deferStream = await snapshot(TOP);
        printKinds('Defer page, ' + CHURN + ' writes 5 ms apart', result.phases.deferStream);
        printSources(result.phases.deferStream);
    } else {
        await reset();
        await sleep(WAIT);
        result.phases.idle = await snapshot(TOP);
        printKinds('After start-up, ' + WAIT + ' ms', result.phases.idle);
        printSources(result.phases.startup);
    }

    const file = path.join(OUT, LABEL + '-reactive-stats.json');
    fs.writeFileSync(file, JSON.stringify(result, null, 2));
    console.log('\nwrote ' + file);

    if (errors.length) console.log('\npage errors:\n  ' + errors.join('\n  '));

    await browser.close();
})();
