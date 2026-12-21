// Write discipline: an interaction writes to the DOM only what changes, and leaves no listener behind.
//
// Drives samples of the samples gallery and fails when
//   - a component writes a value the element already has: setAttribute, classList.add/remove,
//     an inline style property or textContent set to what is already there. The browser records such
//     a write and recalculates style all the same, and a component that does it on every pointer move
//     does it hundreds of times a second (TimeHistogramPicker did 827 of them in one drag);
//   - more listeners are left on window and document after the interaction than before it.
//
// A no-op is caught where it is made, by comparing the new value with the current one at the call,
// so a write and a change back in the same task are not mistaken for one. Writes made from inside the
// vendored bundle (tss-dep.js: Tippy, Popper) are left out: that code is not ours to change here.
//
// Usage: node dom-writes.js [--url http://127.0.0.1:5098/index.html] [--theme default] [--verbose]

const { chromium } = require('playwright');

function arg(name, def) {
    const i = process.argv.indexOf('--' + name);
    return i >= 0 ? process.argv[i + 1] : def;
}

const URL     = arg('url', 'http://127.0.0.1:5098/index.html');
const THEMES  = arg('theme', 'default,curiosity').split(',');
const VERBOSE = process.argv.includes('--verbose');
const pause   = ms => new Promise(r => setTimeout(r, ms));

// Runs in the page before any of its scripts.
function probe() {
    const vendor = /tss-dep(\.min)?\.js/;
    const state = window.__writes = { on: false, noop: {}, global: 0 };

    const stack = () => (new Error().stack || '').split('\n').slice(3);
    const fromVendor = s => s.some(l => vendor.test(l));
    const record = (kind, el) => {
        if (!state.on) return;
        const s = stack();
        if (fromVendor(s)) return;
        const where = (s.map(l => (l.trim().match(/at ([^ (]+)/) || [])[1]).find(f => f && !/^(Object|proto|tl|tokens|HTML\w*|Element|EventTarget|Node|CSSStyleDeclaration)\b/.test(f))) || '?';
        const what = el && el.tagName ? el.tagName.toLowerCase() + [...el.classList].filter(c => c.startsWith('tss-')).slice(0, 1).map(c => '.' + c).join('') : '?';
        const key = kind + ' on ' + what + ' from ' + where;
        state.noop[key] = (state.noop[key] || 0) + 1;
    };

    const setAttribute = Element.prototype.setAttribute;
    Element.prototype.setAttribute = function (name, value) {
        if (state.on && this.getAttribute(name) === String(value)) record('setAttribute ' + name, this);
        return setAttribute.apply(this, arguments);
    };

    const owners = new WeakMap();
    const classList = Object.getOwnPropertyDescriptor(Element.prototype, 'classList');
    Object.defineProperty(Element.prototype, 'classList', { ...classList, get() { const l = classList.get.call(this); owners.set(l, this); return l; } });
    const tokens = DOMTokenList.prototype;
    const add = tokens.add, remove = tokens.remove;
    tokens.add = function () { if (state.on && [...arguments].every(c => this.contains(c))) record('classList.add ' + arguments[0], owners.get(this)); return add.apply(this, arguments); };
    tokens.remove = function () { if (state.on && [...arguments].every(c => !this.contains(c))) record('classList.remove ' + arguments[0], owners.get(this)); return remove.apply(this, arguments); };
    // toggle(c, force) writes nothing when the class is already in that state, so it is never a no-op write.

    const styleOwners = new WeakMap();
    const style = Object.getOwnPropertyDescriptor(HTMLElement.prototype, 'style');
    Object.defineProperty(HTMLElement.prototype, 'style', { ...style, get() { const s = style.get.call(this); styleOwners.set(s, this); return s; } });
    for (const name of Object.getOwnPropertyNames(CSSStyleDeclaration.prototype)) {
        const d = Object.getOwnPropertyDescriptor(CSSStyleDeclaration.prototype, name);
        if (!d || !d.set || name === 'cssText') continue;
        Object.defineProperty(CSSStyleDeclaration.prototype, name, { ...d, set(v) {
            if (state.on && String(this[name]) === String(v ?? '')) record('style.' + name, styleOwners.get(this));
            d.set.call(this, v);
        } });
    }
    const setProperty = CSSStyleDeclaration.prototype.setProperty;
    CSSStyleDeclaration.prototype.setProperty = function (name, value, priority) {
        if (state.on && this.getPropertyValue(name) === String(value ?? '') && (this.getPropertyPriority(name) || '') === (priority || '')) record('style ' + name, styleOwners.get(this));
        return setProperty.apply(this, arguments);
    };

    const text = Object.getOwnPropertyDescriptor(Node.prototype, 'textContent');
    Object.defineProperty(Node.prototype, 'textContent', { ...text, set(v) {
        // An element with child elements is cleared by any assignment, so only a text-only node can be a no-op.
        if (state.on && !(this.firstElementChild) && text.get.call(this) === String(v ?? '')) record('textContent', this);
        text.set.call(this, v);
    } });

    // Listeners on window and document: what is added must be gone again once the interaction is over.
    const live = new Map();
    const addListener = EventTarget.prototype.addEventListener, removeListener = EventTarget.prototype.removeEventListener;
    EventTarget.prototype.addEventListener = function (type, fn, opts) {
        const own = stack(); if (state.on && (this === window || this === document) && !fromVendor(own) && own.some(l => l.includes(location.origin))) {
            const capture = typeof opts === 'boolean' ? opts : !!(opts && opts.capture);
            const k = (this === window ? 'window ' : 'document ') + type + (capture ? ' capture' : '');
            if (!live.has(k)) live.set(k, new Set());
            if (!live.get(k).has(fn)) { live.get(k).add(fn); state.global++; }
        }
        return addListener.apply(this, arguments);
    };
    EventTarget.prototype.removeEventListener = function (type, fn, opts) {
        if (this === window || this === document) {
            const capture = typeof opts === 'boolean' ? opts : !!(opts && opts.capture);
            const k = (this === window ? 'window ' : 'document ') + type + (capture ? ' capture' : '');
            if (live.has(k) && live.get(k).delete(fn)) state.global--;
        }
        return removeListener.apply(this, arguments);
    };
    window.__writesLive = () => [...live].filter(([, s]) => s.size).map(([k, s]) => k + ' x' + s.size);
}

const SCENARIOS = [
    {
        name: 'TimeHistogramPicker: drag both thumbs, then arrow keys at the end',
        route: 'TimeHistogramPickerSample',
        run: async p => {
            const picker = p.locator('.tss-time-histogram-picker').nth(1);
            await picker.scrollIntoViewIfNeeded();
            const track = await picker.locator('.tss-time-histogram-picker-track').boundingBox();
            for (const [side, dx] of [['right', -0.3], ['left', 0.25], ['left', -0.4]]) {
                const t = await picker.locator('.tss-time-histogram-picker-thumb-' + side).boundingBox();
                await p.mouse.move(t.x + t.width / 2, t.y + t.height / 2);
                await p.mouse.down();
                await p.mouse.move(t.x + t.width / 2 + track.width * dx, t.y + t.height / 2, { steps: 40 });
                await p.mouse.up();
            }
            await picker.locator('.tss-time-histogram-picker-thumb-left').focus();
            for (let i = 0; i < 30; i++) await p.keyboard.press('ArrowLeft');
            await picker.locator('.tss-time-histogram-picker-bar').nth(3).hover();
            await picker.locator('.tss-time-histogram-picker-bar').nth(9).hover();
        },
    },
    {
        name: 'ColorPalette: pick swatches, pick one twice',
        route: 'ColorPaletteSample',
        run: async p => {
            const swatches = p.locator('.tss-colorpalette').first().locator('.tss-colorpalette-swatch');
            for (const i of [2, 5, 5, 1]) { await swatches.nth(i).click(); await pause(150); }
        },
    },
    {
        name: 'InlineLabel: Reload the lookups',
        route: 'InlineLabelSample',
        run: async p => {
            await p.getByRole('button', { name: 'Reload', exact: true }).first().click();
            await pause(2500);
        },
    },
    {
        name: 'IconToggle: switch views, pick the same one twice',
        route: 'IconToggleSample',
        run: async p => {
            const toggle = p.locator('.tss-icon-toggle').first();
            for (const i of [1, 2, 2, 0]) { await toggle.locator('button').nth(i).click(); await pause(150); }
        },
    },
    {
        name: 'Sidebar: pick pages, open and close a group, collapse and open the rail twice',
        route: 'SidebarGroupsSample',
        run: async p => {
            const sb = p.locator('.tss-card .tss-sidebar').first();
            await sb.evaluate(e => e.setAttribute('data-dom-writes', ''));
            const s = p.locator('[data-dom-writes]');
            for (const name of ['Search', 'Analytics', 'Search']) { await s.getByText(name, { exact: true }).click(); await pause(150); }
            for (let i = 0; i < 2; i++) { await s.getByText('Workspaces', { exact: true }).click(); await pause(300); }
            // The rail's controls show on hover only; click them the way the keyboard would
            for (let i = 0; i < 2; i++) {
                await s.locator('.tss-sidebar-close-command').evaluate(e => e.click()); await pause(600);
                await s.locator('.tss-sidebar-identity-closed-control').evaluate(e => e.click()); await pause(600);
            }
        },
    },
    {
        name: 'ConversationList: start an agent, finish the running agents',
        route: 'ConversationListSample',
        run: async p => {
            for (const name of ['Start an agent', 'Finish running agents', 'Start an agent']) {
                await p.getByRole('button', { name, exact: true }).click(); await pause(400);
            }
        },
    },
    {
        name: 'Plan: set the status a few times',
        route: 'PlanSample',
        run: async p => {
            for (const name of ['Running', 'Completed', 'Running', 'Failed']) {
                await p.getByRole('button', { name, exact: true }).click(); await pause(300);
            }
        },
    },
    {
        name: 'CronEditor: turn the schedule off and on',
        route: 'CronEditorSample',
        run: async p => {
            const toggle = p.locator('.tss-cron-desc .tss-btn').first();
            for (let i = 0; i < 3; i++) { await toggle.hover(); await pause(400); await toggle.click(); await pause(300); }
        },
    },
];

(async () => {
    const browser = await chromium.launch();
    let failed = false;

    for (const theme of THEMES) {
        for (const s of SCENARIOS) {
            const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });
            await page.addInitScript(t => localStorage.setItem('tss-sample-theme', t), theme);
            await page.addInitScript(probe);
            const errors = [];
            page.on('pageerror', e => errors.push(e.message));

            await page.goto(URL.replace(/#.*$/, '') + '#/view/' + s.route);
            await pause(3000);
            await page.evaluate(() => window.__writes.on = true);
            await s.run(page);
            await pause(600);
            const result = await page.evaluate(() => ({ noop: window.__writes.noop, global: window.__writes.global, live: window.__writesLive() }));
            await page.evaluate(() => window.__writes.on = false);
            await page.close();

            const noops = Object.values(result.noop).reduce((a, b) => a + b, 0);
            const ok = noops === 0 && result.global <= 0 && errors.length === 0;
            failed = failed || !ok;
            console.log(`${ok ? 'PASS' : 'FAIL'} [${theme}] ${s.name}: ${noops} no-op writes, ${Math.max(0, result.global)} listeners left on window/document${errors.length ? ', errors: ' + errors.join(' | ') : ''}`);
            if (!ok || VERBOSE) {
                for (const [k, v] of Object.entries(result.noop).sort((a, b) => b[1] - a[1])) console.log(`    ${v} x ${k}`);
                if (result.global > 0) for (const l of result.live) console.log(`    left: ${l}`);
            }
        }
    }

    await browser.close();
    process.exit(failed ? 1 : 0);
})();
