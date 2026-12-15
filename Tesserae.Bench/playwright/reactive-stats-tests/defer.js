// Defer and DeferWithProgress: requests, replacements, the elements thrown away, and what went wrong.
module.exports = async ({ open, check, diff, kind }) => {
    const t = await open(true);

    // A Defer replaces its content: one request, one replacement, and every element it showed is thrown away.
    await t.step('defer-setup');
    await t.wait(600);
    const shown = await t.page.evaluate(() => document.querySelectorAll('#bench-reactive-defer *').length);
    let snap = await t.run('defer-write', 600);
    check('defer: one change replaces the content once', [
        ...(shown >= 4 ? [] : ['the Defer shows ' + shown + ' elements, expected a stack of three text blocks (4 or more)']),
        ...diff('defer', kind(snap, 'defer'), { Writes: 1, Notifications: 1, NodesDiscarded: shown, SubscriberRuns: 0 }),
        ...diff('snapshot', snap, { DeferLoadersShown: 0, DeferStaleResults: 0, DeferErrors: 0 }),
    ]);

    await t.step('defer-stale-setup');
    await t.wait(600);
    snap = await t.run('defer-stale-write', 1200);
    check('defer: a slow result that a newer one overtook is dropped', [
        ...diff('snapshot', snap, { DeferStaleResults: 1, DeferErrors: 0 }),
        ...diff('defer', kind(snap, 'defer'), { Writes: 2, Notifications: 1 }),
    ]);

    // Only the count is checked. What a Defer shows after a failure is defer-error.js's question.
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

    await t.close();
};
