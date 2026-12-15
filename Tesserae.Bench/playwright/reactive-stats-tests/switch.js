// The switch: off by default, on from code, on from localStorage, and off again.
module.exports = async ({ open, check, diff, kind }) => {
    let t = await open(false);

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

    t = await open(true);
    snap = await t.snap();
    check('localStorage switch turns it on at load', snap.Enabled === true ? [] : ['Enabled: expected true, got ' + snap.Enabled]);
    await t.close();
};
