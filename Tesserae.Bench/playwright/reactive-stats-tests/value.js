// A value observable (SettableObservable), and what a snapshot does with what it counted.
module.exports = async ({ open, check, diff, kind, ZERO }) => {
    const t = await open(true);

    let snap = await t.run('value');
    const value = kind(snap, 'value');
    check('value: 3 writes in one task, 2 subscribers', [
        ...diff('value', value, { Writes: 3, Notifications: 1, SubscriberRuns: 2, NodesDiscarded: 0 }),
        ...(value && value.LatencyMaxMs > 0 && value.LatencyTotalMs >= value.LatencyMaxMs ? [] : ['value: no wait was recorded between the write and the notification']),
    ]);

    snap = await t.run('value-update');
    check('value: Update() forces one notification', diff('value', kind(snap, 'value'), { Writes: 1, Notifications: 1, SubscriberRuns: 1 }));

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
    await t.step('value-update');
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

    await t.close();
};
