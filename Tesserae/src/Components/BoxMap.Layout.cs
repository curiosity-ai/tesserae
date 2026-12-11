using System;
using System.Collections.Generic;
using System.Linq;

namespace Tesserae
{
    /// <summary>
    /// The arrangement of the boxes inside one open box of a <see cref="BoxMap"/>: a layered drawing flowing left to right
    /// (Sugiyama's scheme: break cycles, assign layers, order each layer to cross few arrows, place along the layer), done
    /// per connected group of boxes, then the groups packed into rows towards a landscape shape.
    /// </summary>
    internal static class BoxMapLayout
    {
        internal const double NODE_GAP      = 26;
        internal const double LAYER_GAP     = 70;
        internal const double COMPONENT_GAP = 34;
        internal const double ASPECT        = 1.7;

        internal sealed class Item
        {
            public double W, H, X, Y;
        }

        internal sealed class Link
        {
            public int    S, T;
            public double W;
        }

        /// <summary>Places <paramref name="items"/> from (0, 0) and returns the size they take.</summary>
        internal static (double W, double H) Arrange(Item[] items, List<Link> links)
        {
            var n = items.Length;
            if (n == 0) return (0, 0);

            var parent = Enumerable.Range(0, n).ToArray();
            Func<int, int> find = null;
            find = i => parent[i] == i ? i : (parent[i] = find(parent[i]));

            foreach (var l in links) parent[find(l.S)] = find(l.T);

            var groups = new Dictionary<int, List<int>>();
            var order  = new List<int>();

            for (var i = 0; i < n; i++)
            {
                var r = find(i);
                if (!groups.TryGetValue(r, out var g))
                {
                    g = new List<int>();
                    groups[r] = g;
                    order.Add(r);
                }
                g.Add(i);
            }

            var boxes = new List<(List<int> Members, double W, double H)>();

            foreach (var r in order)
            {
                var members = groups[r];
                var set     = new HashSet<int>(members);
                var size    = members.Count == 1 ? Single(items[members[0]]) : Layered(items, members, links.Where(l => set.Contains(l.S)).ToList());
                boxes.Add((members, size.W, size.H));
            }

            return Pack(items, boxes);
        }

        private static (double W, double H) Single(Item item)
        {
            item.X = 0;
            item.Y = 0;
            return (item.W, item.H);
        }

        // The groups in rows, in the order they were given, each row as wide as a landscape box of the same area.
        private static (double W, double H) Pack(Item[] items, List<(List<int> Members, double W, double H)> boxes)
        {
            var area   = boxes.Sum(b => (b.W + COMPONENT_GAP) * (b.H + COMPONENT_GAP));
            var target = Math.Max(boxes.Max(b => b.W), Math.Sqrt(area * ASPECT));

            double x = 0, y = 0, rowH = 0, width = 0;

            foreach (var b in boxes)
            {
                if (x > 0 && x + b.W > target)
                {
                    y   += rowH + COMPONENT_GAP;
                    x    = 0;
                    rowH = 0;
                }

                foreach (var m in b.Members)
                {
                    items[m].X += x;
                    items[m].Y += y;
                }

                x    += b.W + COMPONENT_GAP;
                rowH  = Math.Max(rowH, b.H);
                width = Math.Max(width, x - COMPONENT_GAP);
            }

            return (width, y + rowH);
        }

        private static (double W, double H) Layered(Item[] items, List<int> members, List<Link> links)
        {
            // Local indices, in the order the boxes were given: that order is the tie-breaker everywhere below.
            var count = members.Count;
            var local = new Dictionary<int, int>();
            for (var i = 0; i < count; i++) local[members[i]] = i;

            var weight = new Dictionary<long, double>();

            foreach (var l in links)
            {
                if (l.S == l.T) continue;
                var key = (long)local[l.S] * count + local[l.T];
                weight[key] = (weight.TryGetValue(key, out var w) ? w : 0) + l.W;
            }

            var outs = new List<int>[count];
            for (var i = 0; i < count; i++) outs[i] = new List<int>();
            foreach (var key in weight.Keys.OrderBy(k => k)) outs[(int)(key / count)].Add((int)(key % count));

            // 1. Break cycles: a depth-first walk in model order turns every edge back to a box still on the stack around.
            var state = new int[count];
            var dag   = new List<(int S, int T, double W)>();

            Action<int> visit = null;
            visit = u =>
            {
                state[u] = 1;

                foreach (var v in outs[u])
                {
                    var w = weight[(long)u * count + v];

                    if (state[v] == 1) dag.Add((v, u, w));
                    else
                    {
                        dag.Add((u, v, w));
                        if (state[v] == 0) visit(v);
                    }
                }

                state[u] = 2;
            };

            for (var i = 0; i < count; i++) if (state[i] == 0) visit(i);

            // 2. Layers: the longest path from a source, then each source pulled up to just before what it points at.
            var succ = new List<int>[count];
            var pred = new List<int>[count];
            for (var i = 0; i < count; i++) { succ[i] = new List<int>(); pred[i] = new List<int>(); }

            foreach (var e in dag)
            {
                if (e.S == e.T || succ[e.S].Contains(e.T)) continue;
                succ[e.S].Add(e.T);
                pred[e.T].Add(e.S);
            }

            var layer = new int[count];
            var indeg = pred.Select(p => p.Count).ToArray();
            var queue = new List<int>();
            for (var i = 0; i < count; i++) if (indeg[i] == 0) queue.Add(i);

            for (var q = 0; q < queue.Count; q++)
            {
                var u = queue[q];
                foreach (var v in succ[u])
                {
                    layer[v] = Math.Max(layer[v], layer[u] + 1);
                    if (--indeg[v] == 0) queue.Add(v);
                }
            }

            for (var i = 0; i < count; i++)
            {
                if (pred[i].Count == 0 && succ[i].Count > 0) layer[i] = Math.Max(0, succ[i].Min(v => layer[v]) - 1);
            }

            var used     = layer.Distinct().OrderBy(l => l).ToList();
            var layerOf  = new Dictionary<int, int>();
            for (var i = 0; i < used.Count; i++) layerOf[used[i]] = i;
            for (var i = 0; i < count; i++) layer[i] = layerOf[layer[i]];

            // A dense group has long paths, and one column per step would stretch it into a strip far wider than any screen.
            // So the layers are capped at what gives the group a landscape shape, neighbouring layers sharing a column.
            var avgW      = members.Average(m => items[m].W) + LAYER_GAP;
            var avgH      = members.Average(m => items[m].H) + NODE_GAP;
            var maxLayers = Math.Max(2, (int)Math.Ceiling(Math.Sqrt(ASPECT * count * avgH / avgW)));
            var layerCount = used.Count;

            if (layerCount > maxLayers * 5 / 4)
            {
                for (var i = 0; i < count; i++) layer[i] = layer[i] * maxLayers / layerCount;
                layerCount = maxLayers;
            }

            var layers = new List<int>[layerCount];
            for (var l = 0; l < layers.Length; l++) layers[l] = new List<int>();
            for (var i = 0; i < count; i++) layers[layer[i]].Add(i);

            // 3. Order each layer by the mean place of its neighbours, sweeping down and back up a few times.
            var near = new List<(int N, double W)>[count];
            for (var i = 0; i < count; i++) near[i] = new List<(int, double)>();

            foreach (var e in dag)
            {
                if (e.S == e.T) continue;
                near[e.S].Add((e.T, e.W));
                near[e.T].Add((e.S, e.W));
            }

            var rank = new double[count];
            Action renumber = () => { foreach (var ly in layers) for (var i = 0; i < ly.Count; i++) rank[ly[i]] = i; };
            renumber();

            for (var sweep = 0; sweep < 8; sweep++)
            {
                var down = sweep % 2 == 0;

                for (var s = 1; s < layers.Length; s++)
                {
                    var l    = down ? s : layers.Length - 1 - s;
                    var ly   = layers[l];
                    var bary = new Dictionary<int, double>();

                    foreach (var u in ly)
                    {
                        double sum = 0, total = 0;

                        foreach (var (v, w) in near[u])
                        {
                            if (down ? layer[v] >= l : layer[v] <= l) continue;
                            sum   += rank[v] * w;
                            total += w;
                        }

                        bary[u] = total > 0 ? sum / total : rank[u];
                    }

                    var sorted = ly.Select((u, i) => (u, i)).OrderBy(p => bary[p.u]).ThenBy(p => p.i).Select(p => p.u).ToList();
                    layers[l] = sorted;
                    for (var i = 0; i < sorted.Count; i++) rank[sorted[i]] = i;
                }
            }

            // A column far taller than the shape calls for (a hub and everything it uses) is split into several, in order.
            var perColumn = Math.Max(4, (int)Math.Ceiling((double)count / maxLayers));

            if (layers.Any(ly => ly.Count > perColumn * 2))
            {
                var split = new List<List<int>>();
                foreach (var ly in layers)
                {
                    for (var i = 0; i < ly.Count; i += perColumn) split.Add(ly.Skip(i).Take(perColumn).ToList());
                }

                layers = split.ToArray();
                for (var l = 0; l < layers.Length; l++) foreach (var u in layers[l]) layer[u] = l;
            }

            // 4. Columns by layer; along a column each box as close to its neighbours as the boxes before it allow.
            var x = 0.0;

            foreach (var ly in layers)
            {
                var w = ly.Max(u => items[members[u]].W);
                foreach (var u in ly) items[members[u]].X = x + (w - items[members[u]].W) / 2;
                x += w + LAYER_GAP;
            }

            foreach (var ly in layers)
            {
                var y = 0.0;
                foreach (var u in ly)
                {
                    items[members[u]].Y = y;
                    y += items[members[u]].H + NODE_GAP;
                }
            }

            for (var pass = 0; pass < 6; pass++)
            {
                var down = pass % 2 == 0;

                for (var s = 0; s < layers.Length; s++)
                {
                    var ly      = layers[down ? s : layers.Length - 1 - s];
                    var desired = new double[ly.Count];

                    for (var i = 0; i < ly.Count; i++)
                    {
                        var    it  = items[members[ly[i]]];
                        double sum = 0, total = 0;

                        foreach (var (v, w) in near[ly[i]])
                        {
                            var o = items[members[v]];
                            sum   += (o.Y + o.H / 2) * w;
                            total += w;
                        }

                        desired[i] = total > 0 ? sum / total - it.H / 2 : it.Y;
                    }

                    Settle(ly.Select(u => items[members[u]]).ToList(), desired);
                }
            }

            var top = members.Min(m => items[m].Y);
            foreach (var m in members) items[m].Y -= top;

            return (x - LAYER_GAP, members.Max(m => items[m].Y + items[m].H));
        }

        // The tops closest (least squares) to the desired ones that keep the column's order and gaps: pool adjacent violators
        // over the tops shifted by the room the boxes above them take.
        private static void Settle(List<Item> column, double[] desired)
        {
            var n      = column.Count;
            var offset = new double[n];
            for (var i = 1; i < n; i++) offset[i] = offset[i - 1] + column[i - 1].H + NODE_GAP;

            var value = new List<double>();
            var size  = new List<int>();

            for (var i = 0; i < n; i++)
            {
                value.Add(desired[i] - offset[i]);
                size.Add(1);

                while (value.Count > 1 && value[value.Count - 2] > value[value.Count - 1])
                {
                    var a = value.Count - 2;
                    var merged = (value[a] * size[a] + value[a + 1] * size[a + 1]) / (size[a] + size[a + 1]);
                    value[a] = merged;
                    size[a] += size[a + 1];
                    value.RemoveAt(a + 1);
                    size.RemoveAt(a + 1);
                }
            }

            var k = 0;
            for (var b = 0; b < value.Count; b++)
            {
                for (var j = 0; j < size[b]; j++, k++) column[k].Y = value[b] + offset[k];
            }
        }
    }
}
