// ObservableList, ObservableDictionary, ObservableHashSet.
module.exports = async ({ open, check, diff, kind }) => {
    const t = await open(true);

    let snap = await t.run('list');
    check('list: 4 writes, 1 subscriber', diff('list', kind(snap, 'list'), { Writes: 4, Notifications: 1, SubscriberRuns: 1 }));

    snap = await t.run('dictionary');
    check('dictionary: 3 writes, 1 subscriber', diff('dictionary', kind(snap, 'dictionary'), { Writes: 3, Notifications: 1, SubscriberRuns: 1 }));

    snap = await t.run('set');
    check('set: adding a member it has is not a write', diff('set', kind(snap, 'set'), { Writes: 2, Notifications: 1, SubscriberRuns: 1 }));

    await t.close();
};
