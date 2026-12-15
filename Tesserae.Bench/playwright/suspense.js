// Regression test for UI.Suspense, driven against the Suspense sample of the samples gallery.
//
// Covered:
// - the first load shows the fallback, then the content;
// - a reload keeps the old content on screen in every drawn frame until the new content replaces it,
//   and IsPending is true in between;
// - the swap carries over the scroll position of a scrolled list and the focused field with its caret;
// - a Suspense inside the new content holds the swap until it has its own content, so nothing is drawn half done;
// - a failed load shows the error fallback, and its reset loads again.
//
// Usage: node suspense.js [--url http://127.0.0.1:5083/index.html]

const { chromium } = require('playwright');

function arg(name, def) {
    const i = process.argv.indexOf('--' + name);
    return i >= 0 ? process.argv[i + 1] : def;
}

const URL = arg('url', 'http://127.0.0.1:5083/index.html');

const LIST    = '.tss-suspense-sample-list';
const NOTE    = '.tss-suspense-sample-note';
const PENDING = '.tss-suspense-sample-pending';
const NESTED  = '.tss-suspense-sample-nested';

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

    // The TextBox class may sit on the input or on a wrapper around it.
    const input = sel => `input${sel}, ${sel} input`;

    // Records, for every drawn frame, what a function of the page returns. Read from a timer queued in the
    // frame's callback, which runs once every callback of that frame has, so it sees what the frame is drawn with.
    const startFrames = fn => page.evaluate(src => {
        const read = new Function('return (' + src + ')()');
        window.__frames = [];
        window.__sampling = true;
        const tick = () => {
            if (!window.__sampling) return;
            setTimeout(() => window.__frames.push(read()), 0);
            requestAnimationFrame(tick);
        };
        requestAnimationFrame(tick);
    }, fn.toString());
    const stopFrames = () => page.evaluate(() => { window.__sampling = false; return window.__frames; });

    await page.goto(URL.replace(/#.*$/, '') + '#/view/SuspenseSample', { waitUntil: 'networkidle' });

    // First load: fallback, then content.
    await page.waitForSelector('.tss-suspense', { timeout: 30000 });
    const firstHasList = await page.$(LIST);
    check('the first load shows the fallback before the content', !firstHasList);
    await page.waitForSelector(LIST, { timeout: 10000 });
    check('the first load shows the content', (await page.textContent(LIST)).includes('Amsterdam'));

    // Reload with a source change: the list scrolled, the note focused with its caret inside.
    await page.evaluate(s => { const e = document.querySelector(s); e.scrollTop = 60; e.__old = true; }, LIST);
    await page.fill(input(NOTE), 'hello');
    await page.focus(input(NOTE));
    await page.evaluate(s => document.querySelector(s).setSelectionRange(2, 2), input(NOTE));

    await startFrames(() => {
        const list = document.querySelector('.tss-suspense-sample-list');
        const pending = document.querySelector('.tss-suspense-sample-pending');
        return {
            list: !!list,
            old: !!list && !!list.__old,
            pending: !!pending && pending.textContent.includes('Updating'),
        };
    });

    // Change the source without moving the focus: the filter's value, then its input event.
    await page.evaluate(s => {
        const f = document.querySelector(s);
        f.value = 'o';
        f.dispatchEvent(new Event('input', { bubbles: true }));
    }, input('.tss-suspense-sample-filter'));

    await page.waitForFunction(s => { const e = document.querySelector(s); return !!e && !e.__old; }, LIST, { timeout: 10000 });
    await page.waitForTimeout(100);
    const frames = await stopFrames();

    check('every frame during the reload shows a list', frames.every(f => f.list), JSON.stringify(frames.filter(f => !f.list).length) + ' frames without');
    check('the old list stays until the new one replaces it', frames.findIndex(f => !f.old) === -1 || frames.slice(frames.findIndex(f => !f.old)).every(f => !f.old));
    check('IsPending is true while the old list is shown', frames.some(f => f.old && f.pending));
    check('IsPending is false once the new list is in', !(await page.textContent(PENDING)).includes('Updating'));

    const after = await page.evaluate(({ l, n }) => {
        const list = document.querySelector(l);
        const note = document.querySelector(n);
        return {
            text: list.textContent,
            scrollTop: list.scrollTop,
            focused: document.activeElement === note,
            value: note.value,
            caret: note.selectionStart,
        };
    }, { l: LIST, n: input(NOTE) });

    check('the new list is filtered', !after.text.includes('Amsterdam') && after.text.includes('Barcelona'), after.text.slice(0, 80));
    check('the scroll position is carried over', after.scrollTop === 60, 'scrollTop ' + after.scrollTop);
    check('the focus is carried over to the new field', after.focused);
    check('the caret is carried over', after.caret === 2, 'caret ' + after.caret);

    // Nested: the next round shows only once its inner Suspense has content.
    await page.waitForFunction(s => { const e = document.querySelector(s); return !!e && e.textContent.includes('Inner content of round 1'); }, NESTED, { timeout: 10000 });

    await startFrames(() => {
        const e = document.querySelector('.tss-suspense-sample-nested');
        const t = e ? e.textContent : '';
        return { round2: t.includes('Round 2'), inner2: t.includes('Inner content of round 2'), empty: !e };
    });
    await page.click('.tss-suspense-sample-next');
    await page.waitForFunction(s => { const e = document.querySelector(s); return !!e && e.textContent.includes('Inner content of round 2'); }, NESTED, { timeout: 10000 });
    await page.waitForTimeout(100);
    const nested = await stopFrames();

    check('the nested content is never empty', nested.every(f => !f.empty));
    check('the next round is never drawn without its inner content', nested.every(f => !f.round2 || f.inner2), nested.filter(f => f.round2 && !f.inner2).length + ' frames half done');

    // Error and reset.
    await page.waitForSelector('.tss-suspense-sample-error', { timeout: 10000 });
    check('a failed load shows the error fallback', (await page.textContent('.tss-suspense-sample-error')).includes('The first attempt fails'));
    await page.click('.tss-suspense-sample-error button');
    await page.waitForFunction(() => document.body.textContent.includes('Loaded on attempt 2'), null, { timeout: 10000 });
    check('reset loads again', !(await page.$('.tss-suspense-sample-error')));

    check('no page errors', pageErrors.length === 0, pageErrors.join('\n'));

    await browser.close();
    console.log(failed === 0 ? '\nall checks passed' : `\n${failed} check(s) failed`);
    process.exit(failed === 0 ? 0 : 1);
})();
