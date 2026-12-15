// CombinedObservable: counted as its own kind, on top of what its sources count.
module.exports = async ({ open, check, diff, kind }) => {
    const t = await open(true);

    const snap = await t.run('combined');
    check('combined: two sources, one notification', [
        ...diff('value', kind(snap, 'value'), { Writes: 2, Notifications: 2, SubscriberRuns: 2 }),
        ...diff('combined', kind(snap, 'combined'), { Writes: 2, Notifications: 1, SubscriberRuns: 1 }),
    ]);

    await t.close();
};
