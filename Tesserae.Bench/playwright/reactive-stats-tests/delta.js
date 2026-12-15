// DeltaComponent: how often it is asked to patch, and how many nodes it swaps where it could not.
module.exports = async ({ open, check, diff }) => {
    const t = await open(true);

    await t.step('delta-setup');
    await t.reset();
    await t.step('delta-patch');
    let snap = await t.snap();
    check('delta: text that grows is patched', diff('snapshot', snap, { DeltaPatches: 1, DeltaNodesSwapped: 0 }));

    await t.step('delta-swap');
    snap = await t.snap();
    check('delta: another component is swapped in', diff('snapshot', snap, { DeltaPatches: 2, DeltaNodesSwapped: 1 }));

    await t.close();
};
