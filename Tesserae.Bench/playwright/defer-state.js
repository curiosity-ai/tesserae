// Regression test for what a Defer keeps across a refresh. A refresh replaces the content with new elements;
// the state of the old ones is put back on the new ones, unless the Defer was told ResetStateOnRefresh().
//
// Covered here: the scroll position of elements inside the content, when the content is replaced straight
// away and when the loading message is shown in between.
//
// Drives "A refresh keeps the scroll position" in the Defer sample of the samples gallery: two lists on one
// source, the second with ResetStateOnRefresh(). "Refresh" loads in 50 ms; "Refresh slowly" takes longer than
// the loading-message delay.
//
// Usage: node defer-state.js [--url http://127.0.0.1:5083/index.html]

const { chromium } = require('playwright');

function arg(name, def) {
    const i = process.argv.indexOf('--' + name);
    return i >= 0 ? process.argv[i + 1] : def;
}

const URL = arg('url', 'http://127.0.0.1:5083/index.html');

const KEPT  = '#tss-defer-sample-kept';
const RESET = '#tss-defer-sample-reset';

(async () => {
    const browser = await chromium.launch({ executablePath: '/opt/pw-browsers/chromium', args: ['--no-sandbox'] });
    const page = await browser.newPage({ viewport: { width: 1280, height: 1000 } });

    const pageErrors = [];
    page.on('pageerror', e => pageErrors.push(String(e)));

    let failed = 0;
    const check = (name, ok, detail) => {
        if (!ok) failed++;
        console.log((ok ? 'ok   ' : 'FAIL ') + name + (ok || !detail ? '' : '\n       ' + detail));
    };

    // The list is the one child of the Defer's container.
    const list = defer => defer + ' > *';
    const scrollTop = defer => page.evaluate(s => { const e = document.querySelector(s); return e ? e.scrollTop : null; }, list(defer));
    const scrollTo = (defer, top) => page.evaluate(({ s, t }) => { document.querySelector(s).scrollTop = t; }, { s: list(defer), t: top });
    const showsRun = (defer, run) => page.waitForFunction(({ s, r }) => { const e = document.querySelector(s); return !!e && e.textContent.includes('Run ' + r + ', row 1'); },
        { s: defer, r: run }, { timeout: 10000 });

    await page.goto(URL.replace(/#.*$/, '') + '#/view/DeferSample', { waitUntil: 'networkidle' });
    await page.waitForSelector(KEPT, { timeout: 30000 });
    await showsRun(KEPT, 1);
    await showsRun(RESET, 1);

    // Replaced straight away.
    await scrollTo(KEPT, 300);
    await scrollTo(RESET, 300);
    await page.evaluate(s => { document.querySelector(s).__old = true; }, list(KEPT));

    // What each drawn frame shows of the new content. Read from a timer queued in the frame's callback, which
    // runs once every callback of that frame has, so it sees what the frame is drawn with.
    await page.evaluate(s => {
        window.__drawn = [];
        const sample = () => {
            setTimeout(() => {
                const e = document.querySelector(s);
                if (e && e.textContent.includes('Run 2, row 1')) window.__drawn.push(e.scrollTop);
            }, 0);
            if (window.__drawn.length < 20) requestAnimationFrame(sample);
        };
        requestAnimationFrame(sample);
    }, list(KEPT));

    await page.click('#tss-defer-sample-refresh-fast');
    await showsRun(KEPT, 2);
    await showsRun(RESET, 2);

    check('the content is replaced, not patched', await page.evaluate(s => document.querySelector(s).__old !== true, list(KEPT)));
    let top = await scrollTop(KEPT);
    check('a refresh keeps the scroll position', top === 300, 'scrollTop: expected 300, got ' + top);

    await page.waitForFunction(() => window.__drawn.length >= 5, null, { timeout: 5000 });
    const drawn = await page.evaluate(() => window.__drawn);
    check('no frame shows the new content at the top', drawn.every(t => t === 300), 'scrollTop per frame: ' + drawn.join(', '));
    top = await scrollTop(RESET);
    check('ResetStateOnRefresh() starts at the top', top === 0, 'scrollTop: expected 0, got ' + top);

    // Replaced by the loading message first, and by the content after that.
    await scrollTo(KEPT, 200);
    await scrollTo(RESET, 200);
    await page.click('#tss-defer-sample-refresh-slow');
    const sawLoading = await page.waitForFunction(s => { const e = document.querySelector(s); return !!e && !e.textContent.includes('row 1'); },
        KEPT, { timeout: 5000 }).then(() => true, () => false);
    check('the slow refresh shows the loading message', sawLoading);
    await showsRun(KEPT, 3);
    await showsRun(RESET, 3);

    top = await scrollTop(KEPT);
    check('the position survives the loading message', top === 200, 'scrollTop: expected 200, got ' + top);
    top = await scrollTop(RESET);
    check('ResetStateOnRefresh() starts at the top after the loading message', top === 0, 'scrollTop: expected 0, got ' + top);

    // Content that was never scrolled stays at the top.
    await scrollTo(KEPT, 0);
    await page.click('#tss-defer-sample-refresh-fast');
    await showsRun(KEPT, 4);
    top = await scrollTop(KEPT);
    check('content at the top stays at the top', top === 0, 'scrollTop: expected 0, got ' + top);

    check('nothing was thrown on the page', pageErrors.length === 0, pageErrors.join(' | '));

    await browser.close();

    console.log(failed ? `\n${failed} failed` : '\nall passed');
    if (failed) process.exitCode = 1;
})().catch(e => { console.error(e); process.exit(1); });
