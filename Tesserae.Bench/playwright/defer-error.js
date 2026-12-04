// Regression test for a Defer whose generator fails: it must show the error, say so on the console,
// complete a pending RefreshAsync(), and show content again once the generator works.
//
// A faulted task is also a completed one. The Defer used to ask IsCompleted and then read Result,
// which throws for a faulted task: the container stayed empty and RefreshAsync() never completed.
//
// The error branch also handed a component to appendChild where it wanted an element, so a Defer that did
// reach it (DeferWithProgress asked IsFaulted first) threw there instead and showed nothing either.
//
// Drives "When loading fails" in the Defer and the Defer With Progress samples of the samples gallery: Fail
// and Load set what the generator does on its next run, Refresh awaits RefreshAsync() and then writes
// "Refreshed".
//
// Usage: node defer-error.js [--url http://127.0.0.1:5083/index.html]

const { chromium } = require('playwright');

function arg(name, def) {
    const i = process.argv.indexOf('--' + name);
    return i >= 0 ? process.argv[i + 1] : def;
}

const URL = arg('url', 'http://127.0.0.1:5083/index.html');

const SAMPLES = [
    { name: 'Defer',             view: 'DeferSample',             id: 'tss-defer-sample' },
    { name: 'DeferWithProgress', view: 'DeferWithProgressSample', id: 'tss-deferprogress-sample' },
];
const ERROR  = 'Error rendering async element';
const REASON = 'The server did not answer.';

async function runSample(browser, sample) {
    const DEFER  = '#' + sample.id + '-failing';
    const STATUS = '#' + sample.id + '-status';

    const page = await browser.newPage({ viewport: { width: 1280, height: 1000 } });

    const consoleErrors = [];
    const pageErrors = [];
    page.on('console', m => { if (m.type() === 'error') consoleErrors.push(m.text()); });
    page.on('pageerror', e => pageErrors.push(String(e)));

    let failed = 0;
    const check = (name, ok, detail) => {
        if (!ok) failed++;
        console.log((ok ? 'ok   ' : 'FAIL ') + sample.name + ': ' + name + (ok || !detail ? '' : '\n       ' + detail));
    };

    const text = selector => page.evaluate(s => { const e = document.querySelector(s); return e ? e.textContent : null; }, selector);

    // Waits for the text, and reports what was there instead when it does not come.
    const expectText = async (name, selector, wanted, timeout) => {
        try {
            await page.waitForFunction(({ s, w }) => { const e = document.querySelector(s); return !!e && e.textContent.includes(w); },
                { s: selector, w: wanted }, { timeout: timeout || 5000 });
            check(name, true);
        } catch (e) {
            check(name, false, `expected "${wanted}" in ${selector}, found: ${JSON.stringify(await text(selector))}`);
        }
    };

    await page.goto(URL.replace(/#.*$/, '') + '#/view/' + sample.view, { waitUntil: 'networkidle' });
    await page.waitForSelector(DEFER, { timeout: 30000 });

    await expectText('first load shows the content', DEFER, 'Loaded.');

    await page.click('#' + sample.id + '-fail');
    await expectText('a failed generator shows the error', DEFER, ERROR);
    await expectText('the error names the reason', DEFER, REASON);
    check('the failure is on the console', consoleErrors.some(t => t.includes('Defer: the generator failed')),
        'console errors: ' + JSON.stringify(consoleErrors.map(t => t.slice(0, 120))));
    check('nothing else failed while showing it', !consoleErrors.some(t => t.includes('FireAndForget')),
        'console errors: ' + JSON.stringify(consoleErrors.map(t => t.slice(0, 200))));

    await page.click('#' + sample.id + '-refresh');
    await expectText('RefreshAsync() completes when the generator fails', STATUS, 'Refreshed');
    await expectText('the error is still shown after that refresh', DEFER, ERROR);

    await page.click('#' + sample.id + '-load');
    await expectText('the next successful run shows the content', DEFER, 'Loaded.');
    const after = await text(DEFER);
    check('the error is gone once it loads', !!after && !after.includes(ERROR), 'found: ' + JSON.stringify(after));

    check('nothing was thrown on the page', pageErrors.length === 0, pageErrors.join(' | '));

    await page.close();

    return failed;
}

(async () => {
    const browser = await chromium.launch({ executablePath: '/opt/pw-browsers/chromium', args: ['--no-sandbox'] });

    let failed = 0;
    for (const sample of SAMPLES) failed += await runSample(browser, sample);

    await browser.close();

    console.log(failed ? `\n${failed} failed` : '\nall passed');
    if (failed) process.exitCode = 1;
})().catch(e => { console.error(e); process.exit(1); });
