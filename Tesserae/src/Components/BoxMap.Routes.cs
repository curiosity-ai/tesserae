using System;
using System.Collections.Generic;
using Transpose;

namespace Tesserae
{
    /// <summary>
    /// Finds the lines between the boxes of one open box in a <see cref="BoxMap"/>: horizontal and vertical stretches that
    /// go around the boxes in the way. The lines it can use are the middles of the gaps between boxes, so the search is over
    /// a small grid rather than over the plane, and one grid serves every line in the box.
    /// </summary>
    internal sealed class BoxMapRouter
    {
        /// <summary>One end of a line: a point on the border of a box and the direction the line leaves in.</summary>
        internal sealed class End
        {
            public int    Box = -1; // -1 for a point on the border of the box around them all
            public double X, Y, DX, DY;
            public bool   Fixed;    // a gateway stays where it is; otherwise any side of the box will do
        }

        internal sealed class Line
        {
            public string   Key;
            public End      A, B;
            public double[] Points; // x, y, x, y ... or null when there is no way through
        }

        // A bend costs what a detour of this length does, and so does leaving by a side that faces away.
        private const double BEND      = 50;
        private const double SIDE      = 40;
        private const double CLEARANCE = 5;
        private const double MAX_GAP   = 40;
        private const double PORT_STEP = 12;
        private const double LANE_STEP = 6;

        /// <summary>The most boxes a line is searched a way around. Past it only the direct lines are tried.</summary>
        internal const int MAX_BOXES = 150;

        [External]
        [Name("Float64Array")]
        private sealed class Doubles
        {
            public extern Doubles(int length);
            public readonly int length;
            public extern double this[int index] { [Template("{this}[{index}]")] get; [Template("{this}[{index}] = {value}")] set; }
            public extern void set(Doubles values);

            [Template("Float64Array.from({values})")]
            public static extern Doubles From(double[] values);
        }

        [External]
        [Name("Int32Array")]
        private sealed class Ints
        {
            public extern Ints(int length);
            public extern int this[int index] { [Template("{this}[{index}]")] get; [Template("{this}[{index}] = {value}")] set; }
            public extern void set(Ints values);
        }

        [External]
        [Name("Uint8Array")]
        private sealed class Bytes
        {
            public extern Bytes(int length);
            public extern byte this[int index] { [Template("{this}[{index}]")] get; [Template("{this}[{index}] = {value}")] set; }
        }

        private static readonly double[] _dirX = { 1, 0, -1, 0 };
        private static readonly double[] _dirY = { 0, 1, 0, -1 };

        private readonly int        _n;
        private readonly double[]   _l, _t, _r, _b;
        private readonly double[][] _gap; // per box: how far out its right, bottom, left and top lines run

        // Typed arrays: the search reads these a few hundred thousand times for a large map, and an ordinary array is
        // checked on every read.
        private Doubles _xs, _ys;
        private Bytes   _blockedH, _blockedV, _tightH, _tightV;

        // The search's own state, kept between lines and told apart by _query rather than cleared
        private Doubles _cost;
        private Ints   _from, _seen;
        private int          _query;
        private Doubles _heapKey  = new Doubles(1024);
        private Ints   _heapItem = new Ints(1024);
        private int          _heapCount;

        /// <param name="boxes">x, y, width and height of each box.</param>
        /// <param name="around">left, top, right and bottom of the box each one sits in, or null for one on the map itself.</param>
        public BoxMapRouter(List<double[]> boxes, List<double[]> around)
        {
            _n   = boxes.Count;
            _l   = new double[_n];
            _t   = new double[_n];
            _r   = new double[_n];
            _b   = new double[_n];
            _gap = new double[_n][];

            for (int i = 0; i < _n; i++)
            {
                _l[i] = boxes[i][0];
                _t[i] = boxes[i][1];
                _r[i] = _l[i] + boxes[i][2];
                _b[i] = _t[i] + boxes[i][3];
            }

            for (int i = 0; i < _n; i++) _gap[i] = Gaps(i, around[i]);
        }

        // Half way to whatever a side faces, so that the lines of two neighbours are the same one.
        private double[] Gaps(int i, double[] around)
        {
            var free = new[] { MAX_GAP * 2, MAX_GAP * 2, MAX_GAP * 2, MAX_GAP * 2 };

            if (around is object)
            {
                free[0] = Math.Min(free[0], around[2] - _r[i]);
                free[1] = Math.Min(free[1], around[3] - _b[i]);
                free[2] = Math.Min(free[2], _l[i] - around[0]);
                free[3] = Math.Min(free[3], _t[i] - around[1]);
            }

            for (int j = 0; j < _n; j++)
            {
                if (j == i) continue;

                if (_t[j] < _b[i] && _b[j] > _t[i])
                {
                    if (_l[j] >= _r[i]) free[0] = Math.Min(free[0], _l[j] - _r[i]);
                    if (_r[j] <= _l[i]) free[2] = Math.Min(free[2], _l[i] - _r[j]);
                }

                if (_l[j] < _r[i] && _r[j] > _l[i])
                {
                    if (_t[j] >= _b[i]) free[1] = Math.Min(free[1], _t[j] - _b[i]);
                    if (_b[j] <= _t[i]) free[3] = Math.Min(free[3], _t[i] - _b[j]);
                }
            }

            for (int s = 0; s < 4; s++) free[s] = Math.Max(2, free[s] / 2);
            return free;
        }

        /// <summary>Routes every line, then sets lines that would share a port or a stretch beside each other.</summary>
        public void RouteAll(List<Line> lines)
        {
            Prepare(lines);
            foreach (var line in lines) line.Points = Find(line.A, line.B);
            SpreadPorts(lines);
            SpreadLanes(lines);
            foreach (var line in lines) if (line.Points is object) DropJogs(line);
        }

        // Moving lines apart can leave a step of a pixel or two right at a port. The port takes it up.
        private void DropJogs(Line line)
        {
            var p = line.Points;
            var n = p.Length;
            if (n < 10) return; // the step's other side is a port too

            foreach (var atStart in new[] { true, false })
            {
                var end = atStart ? line.A : line.B;
                if (end.Fixed) continue;

                int port = atStart ? 0 : n - 2, corner = atStart ? 2 : n - 4, next = atStart ? 4 : n - 6;
                var along = Same(p[port], p[corner]) ? 0 : 1;
                var jog   = p[next + along] - p[corner + along];
                if (Math.Abs(jog) > 5) continue;

                p[port + along]   += jog;
                p[corner + along] += jog;
            }
        }

        /// <summary>Routes one line on its own, between the ones that are there.</summary>
        public double[] Route(End a, End b)
        {
            Prepare(new List<Line> { new Line { A = a, B = b } });
            return Find(a, b);
        }

        // ---------------------------------------------------------------------------------------------- the grid

        // The lines a route can run on: the middle of every gap, every port, and nothing else.
        private void Prepare(List<Line> lines)
        {
            if (_n > MAX_BOXES) return;

            var fresh = _xs is null;
            var xs    = new List<double>();
            var ys    = new List<double>();

            if (fresh)
            {
                for (int i = 0; i < _n; i++)
                {
                    xs.Add(_l[i] - _gap[i][2]);
                    xs.Add((_l[i] + _r[i]) / 2);
                    xs.Add(_r[i] + _gap[i][0]);
                    ys.Add(_t[i] - _gap[i][3]);
                    ys.Add((_t[i] + _b[i]) / 2);
                    ys.Add(_b[i] + _gap[i][1]);
                }
            }

            foreach (var line in lines)
            {
                foreach (var end in new[] { line.A, line.B })
                {
                    if (!end.Fixed) continue;
                    var reach = Reach(end, SideOf(end));
                    AddMissing(xs, _xs, end.X + end.DX * reach);
                    AddMissing(ys, _ys, end.Y + end.DY * reach);
                }
            }

            if (!fresh && xs.Count == 0 && ys.Count == 0) return;

            if (!fresh)
            {
                for (int i = 0; i < _xs.length; i++) xs.Add(_xs[i]);
                for (int i = 0; i < _ys.length; i++) ys.Add(_ys[i]);
            }

            _xs = Sorted(xs);
            _ys = Sorted(ys);
            _blockedH = null;
            _tightH   = null;
            _cost = new Doubles((_xs.length * _ys.length * 4 + 4));
            _from = new Ints(_cost.length);
            _seen = new Ints(_cost.length);
            _query = 0;
        }

        private static void AddMissing(List<double> target, Doubles have, double value)
        {
            if (have is null || Math.Abs(have[Nearest(have, value)] - value) > 0.01) target.Add(value);
        }

        private static Doubles Sorted(List<double> values)
        {
            values.Sort();
            var result = new List<double>();
            foreach (var v in values) if (result.Count == 0 || v - result[result.Count - 1] > 0.01) result.Add(v);
            return Doubles.From(result.ToArray());
        }

        private static int Nearest(Doubles values, double value)
        {
            int lo = 0, hi = values.length - 1;

            while (lo < hi)
            {
                var mid = (lo + hi) >> 1;
                if (values[mid] < value) lo = mid + 1; else hi = mid;
            }

            return lo > 0 && value - values[lo - 1] < values[lo] - value ? lo - 1 : lo;
        }

        private void Block(double clearance, out Bytes h, out Bytes v)
        {
            int nx = _xs.length, ny = _ys.length;
            h = new Bytes((nx * ny)); // from a crossing to the one on its right
            v = new Bytes((nx * ny)); // ... and to the one below it

            for (int i = 0; i < _n; i++)
            {
                double l = _l[i] - clearance, r = _r[i] + clearance, t = _t[i] - clearance, b = _b[i] + clearance;
                int x0 = Math.Max(0, Nearest(_xs, l) - 2), y0 = Math.Max(0, Nearest(_ys, t) - 2);

                for (int y = y0; y < ny && _ys[y] < b; y++)
                {
                    var insideY = _ys[y] > t;
                    var belowY  = y + 1 < ny && _ys[y + 1] > t;
                    if (!insideY && !belowY) continue;

                    for (int x = x0; x < nx && _xs[x] < r; x++)
                    {
                        if (insideY && x + 1 < nx && _xs[x + 1] > l) h[(y * nx + x)] = 1;
                        if (belowY && _xs[x] > l) v[(y * nx + x)] = 1;
                    }
                }
            }
        }

        // ---------------------------------------------------------------------------------------------- one line

        private static int SideOf(End e) => e.DX > 0 ? 0 : e.DY > 0 ? 1 : e.DX < 0 ? 2 : 3;

        private double Reach(End e, int side) => e.Box >= 0 ? _gap[e.Box][side] : 9;

        private double[] Find(End a, End b)
        {
            var direct = Direct(a, b);
            if (direct is object || _n > MAX_BOXES) return direct;

            if (_blockedH is null) Block(CLEARANCE, out _blockedH, out _blockedV);
            var found = Search(a, b, _blockedH, _blockedV);
            if (found is object) return found;

            // Boxes somebody dragged close to each other: squeeze between them rather than give up
            if (_tightH is null) Block(0.5, out _tightH, out _tightV);
            return Search(a, b, _tightH, _tightV);
        }

        // Two sides that look at each other: a straight line, or one with a single step half way.
        private double[] Direct(End a, End b)
        {
            if (a.DX != -b.DX || a.DY != -b.DY) return null;

            var flat = a.DX != 0;
            var run  = flat ? (b.X - a.X) * a.DX : (b.Y - a.Y) * a.DY;
            if (run <= 0) return null;

            double p = flat ? a.Y : a.X, q = flat ? b.Y : b.X;

            // A step of a few pixels reads as a mistake, so a port that may move takes the other's height
            if (Math.Abs(p - q) <= 14)
            {
                if (a.Fixed) q = p; else if (b.Fixed) p = q; else p = q = (p + q) / 2;
                if (!(a.Fixed && b.Fixed))
                {
                    var line = flat ? new[] { a.X, p, b.X, q } : new[] { p, a.Y, q, b.Y };
                    if (Clear(line, 0, a.Box, b.Box, CLEARANCE)) return line;
                }
                p = flat ? a.Y : a.X;
                q = flat ? b.Y : b.X;
            }

            if (Math.Abs(p - q) < 0.5)
            {
                var line = new[] { a.X, a.Y, b.X, b.Y };
                return Clear(line, 0, a.Box, b.Box, CLEARANCE) ? line : null;
            }

            var mid  = flat ? (a.X + b.X) / 2 : (a.Y + b.Y) / 2;
            var step = flat ? new[] { a.X, a.Y, mid, a.Y, mid, b.Y, b.X, b.Y } : new[] { a.X, a.Y, a.X, mid, b.X, mid, b.X, b.Y };

            return Clear(step, 0, a.Box, -1, CLEARANCE) && Clear(step, 2, -1, -1, 2) && Clear(step, 4, -1, b.Box, CLEARANCE) ? step : null;
        }

        // Whether the stretch that starts at a point's index misses every box but the two it may touch.
        private bool Clear(double[] p, int at, int mayA, int mayB, double clearance)
        {
            double l = Math.Min(p[at], p[at + 2]) - clearance, r = Math.Max(p[at], p[at + 2]) + clearance;
            double t = Math.Min(p[at + 1], p[at + 3]) - clearance, b = Math.Max(p[at + 1], p[at + 3]) + clearance;

            for (int i = 0; i < _n; i++)
            {
                if (i != mayA && i != mayB && _l[i] < r && _r[i] > l && _t[i] < b && _b[i] > t) return false;
            }

            return true;
        }

        private End[] Sides(End e)
        {
            if (e.Fixed) return new[] { e };

            var ends = new End[4];
            double cx = (_l[e.Box] + _r[e.Box]) / 2, cy = (_t[e.Box] + _b[e.Box]) / 2;

            for (int s = 0; s < 4; s++)
            {
                ends[s] = new End { Box = e.Box, DX = _dirX[s], DY = _dirY[s], X = s == 0 ? _r[e.Box] : s == 2 ? _l[e.Box] : cx, Y = s == 1 ? _b[e.Box] : s == 3 ? _t[e.Box] : cy };
            }

            return ends;
        }

        // A* over crossings and the direction a line arrives at them in, so that a bend can have a price.
        private double[] Search(End a, End b, Bytes blockedH, Bytes blockedV)
        {
            int nx = _xs.length, ny = _ys.length;
            var starts   = Sides(a);
            var goals    = Sides(b);
            var goalCell = new int[goals.Length];
            var goalX    = new double[goals.Length];
            var goalY    = new double[goals.Length];
            var goalCost = new double[goals.Length];
            var last     = nx * ny * 4;

            _query++;
            _heapCount = 0;

            for (int g = 0; g < goals.Length; g++)
            {
                var reach = Reach(goals[g], SideOf(goals[g]));
                var gx = Nearest(_xs, goals[g].X + goals[g].DX * reach);
                var gy = Nearest(_ys, goals[g].Y + goals[g].DY * reach);
                goalCell[g] = gy * nx + gx;
                goalX[g]    = _xs[gx];
                goalY[g]    = _ys[gy];
                goalCost[g] = reach + (goals[g].DX == b.DX && goals[g].DY == b.DY ? 0 : SIDE);
            }

            for (int s = 0; s < starts.Length; s++)
            {
                var side  = SideOf(starts[s]);
                var reach = Reach(starts[s], side);
                var cell  = Nearest(_ys, starts[s].Y + starts[s].DY * reach) * nx + Nearest(_xs, starts[s].X + starts[s].DX * reach);
                Visit(cell * 4 + side, -1 - s, reach + (starts[s].DX == a.DX && starts[s].DY == a.DY ? 0 : SIDE), goalX, goalY, nx);
            }

            while (_heapCount > 0)
            {
                var state = Pop();

                if (state >= last) return Trace(state, state - last, starts, goals, nx);
                if (_seen[state] < 0) continue; // done with a cheaper way here
                _seen[state] = -_query;

                int cell = state >> 2, dir = state & 3, x = cell % nx, y = (cell - x) / nx;
                var cost = _cost[state];

                for (int g = 0; g < goals.Length; g++)
                {
                    if (goalCell[g] != cell) continue;
                    var side = SideOf(goals[g]);
                    if (side == dir) continue;
                    var total = cost + goalCost[g] + (((side + 2) & 3) == dir ? 0 : BEND);
                    if (Known(last + g) && _cost[last + g] <= total) continue;
                    _cost[last + g] = total;
                    _from[last + g] = state;
                    _seen[last + g] = _query;
                    Push(total, last + g);
                }

                for (int d = 0; d < 4; d++)
                {
                    if (((d + 2) & 3) == dir) continue;

                    int next;
                    double length;

                    if (d == 0)      { if (x + 1 >= nx || blockedH[cell] != 0) continue;  next = cell + 1;  length = _xs[x + 1] - _xs[x]; }
                    else if (d == 2) { if (x == 0 || blockedH[cell - 1] != 0) continue;   next = cell - 1;  length = _xs[x] - _xs[x - 1]; }
                    else if (d == 1) { if (y + 1 >= ny || blockedV[cell] != 0) continue;  next = cell + nx; length = _ys[y + 1] - _ys[y]; }
                    else             { if (y == 0 || blockedV[cell - nx] != 0) continue;  next = cell - nx; length = _ys[y] - _ys[y - 1]; }

                    Visit(next * 4 + d, state, cost + length + (d == dir ? 0 : BEND), goalX, goalY, nx);
                }
            }

            return null;
        }

        private bool Known(int state) => _seen[state] == _query || _seen[state] == -_query;

        private void Visit(int state, int from, double cost, double[] goalX, double[] goalY, int nx)
        {
            if (_seen[state] == -_query || (_seen[state] == _query && _cost[state] <= cost)) return;

            _cost[state] = cost;
            _from[state] = from;
            _seen[state] = _query;

            int cell = state >> 2, dir = state & 3, xi = cell % nx;
            double x = _xs[xi], y = _ys[(cell - xi) / nx];
            var left = double.MaxValue;

            for (int g = 0; g < goalX.Length; g++)
            {
                double dx = goalX[g] - x, dy = goalY[g] - y;
                // Short of the goal in the other direction, or running away from it: at least one bend is still to come
                var bends = (dir & 1) == 0 ? (Math.Abs(dy) > 0.01 || dx * _dirX[dir] < 0) : (Math.Abs(dx) > 0.01 || dy * _dirY[dir] < 0);
                left = Math.Min(left, Math.Abs(dx) + Math.Abs(dy) + (bends ? BEND : 0));
            }

            // A little greedy: on open ground every way with the same corners costs the same, and this looks at one of them
            Push(cost + left * 1.2, state);
        }

        private double[] Trace(int state, int goal, End[] starts, End[] goals, int nx)
        {
            var back = new List<double[]> { new[] { goals[goal].X, goals[goal].Y } };
            var at   = _from[state];

            while (at >= 0)
            {
                int cell = at >> 2, x = cell % nx;
                back.Add(new[] { _xs[x], _ys[(cell - x) / nx] });
                at = _from[at];
            }

            var start = starts[-1 - at];
            back.Add(new[] { start.X, start.Y });
            back.Reverse();

            // Only the corners
            var points = new List<double>();

            for (int i = 0; i < back.Count; i++)
            {
                if (i > 0 && i < back.Count - 1)
                {
                    double[] p = back[i - 1], c = back[i], n = back[i + 1];
                    if ((Same(p[0], c[0]) && Same(c[0], n[0])) || (Same(p[1], c[1]) && Same(c[1], n[1]))) continue;
                }
                points.Add(back[i][0]);
                points.Add(back[i][1]);
            }

            return points.ToArray();
        }

        private static bool Same(double a, double b) => Math.Abs(a - b) < 0.02;

        private void Push(double key, int item)
        {
            if (_heapCount == _heapKey.length)
            {
                var keys  = new Doubles(_heapCount * 2);
                var items = new Ints(_heapCount * 2);
                keys.set(_heapKey);
                items.set(_heapItem);
                _heapKey  = keys;
                _heapItem = items;
            }

            var i = _heapCount++;

            while (i > 0)
            {
                var up = (i - 1) >> 1;
                if (_heapKey[up] <= key) break;
                _heapKey[i]  = _heapKey[up];
                _heapItem[i] = _heapItem[up];
                i = up;
            }

            _heapKey[i]  = key;
            _heapItem[i] = item;
        }

        private int Pop()
        {
            var top  = _heapItem[0];
            var key  = _heapKey[--_heapCount];
            var item = _heapItem[_heapCount];
            var i    = 0;

            while (true)
            {
                var child = i * 2 + 1;
                if (child >= _heapCount) break;
                if (child + 1 < _heapCount && _heapKey[child + 1] < _heapKey[child]) child++;
                if (_heapKey[child] >= key) break;
                _heapKey[i]  = _heapKey[child];
                _heapItem[i] = _heapItem[child];
                i = child;
            }

            _heapKey[i]  = key;
            _heapItem[i] = item;
            return top;
        }

        // ---------------------------------------------------------------------------------------------- lines beside each other

        private sealed class Port
        {
            public Line   Line;
            public bool   AtStart, Straight;
            public double Order;
        }

        // Lines that leave a box by the same side leave it beside each other, in the order they then turn off in.
        private void SpreadPorts(List<Line> lines)
        {
            var ports = new Dictionary<int, List<Port>>();

            foreach (var line in lines)
            {
                if (line.Points is null) continue;

                foreach (var atStart in new[] { true, false })
                {
                    var end = atStart ? line.A : line.B;
                    if (end.Fixed) continue;

                    var p  = line.Points;
                    var n  = p.Length;
                    var x  = atStart ? p[0] : p[n - 2];
                    var y  = atStart ? p[1] : p[n - 1];
                    var x1 = atStart ? p[2] : p[n - 4];
                    var y1 = atStart ? p[3] : p[n - 3];

                    var side  = Same(y, y1) ? (x1 > x ? 0 : 2) : (y1 > y ? 1 : 3);
                    var along = (side & 1) == 0 ? 1 : 0;
                    var turn  = n == 4 ? 0 : atStart ? 4 : n - 6; // the point after the first corner
                    var far   = atStart ? n - 2 : 0;
                    var key   = end.Box * 4 + side;

                    if (!ports.TryGetValue(key, out var list)) ports[key] = list = new List<Port>();
                    list.Add(new Port { Line = line, AtStart = atStart, Straight = n == 4, Order = n == 4 ? p[along] : p[turn + along] + p[far + along] / 10000 });
                }
            }

            foreach (var kv in ports)
            {
                var list = kv.Value;
                if (list.Count < 2) continue;

                int box = kv.Key >> 2, side = kv.Key & 3;
                var along  = (side & 1) == 0 ? 1 : 0;
                var length = along == 1 ? _b[box] - _t[box] : _r[box] - _l[box];
                var step   = Math.Min(PORT_STEP, Math.Max(0, length - 16) / list.Count);

                list.Sort((a, b) => a.Order.CompareTo(b.Order));

                // A straight line cannot be shifted at one end, so the others keep clear of it
                var fixedAt = list.FindIndex(p => p.Straight);
                var middle  = fixedAt >= 0 ? fixedAt : (list.Count - 1) / 2.0;

                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Straight) continue;

                    var p     = list[i].Line.Points;
                    var at    = list[i].AtStart ? 0 : p.Length - 4;
                    var shift = (i - middle) * step;

                    p[at + along]     += shift;
                    p[at + 2 + along] += shift;

                    if (Math.Abs(shift) * 2 > length - 8 || !Clear(p, at, box, -1, 2))
                    {
                        p[at + along]     -= shift;
                        p[at + 2 + along] -= shift;
                    }
                }
            }
        }

        private sealed class Stretch
        {
            public double[] Points;
            public int      At, Lane;
            public double   Line, From, To;
        }

        private static void Shift(List<Stretch> all, int from, int end, int across, int lanes, double step)
        {
            for (int i = from; i < end; i++)
            {
                var s     = all[i];
                var shift = (s.Lane - (lanes - 1) / 2.0) * step;
                s.Points[s.At + across]     += shift;
                s.Points[s.At + 2 + across] += shift;
            }
        }

        // Lines that share a gap run beside each other in it.
        private void SpreadLanes(List<Line> lines)
        {
            foreach (var across in new[] { 0, 1 }) // 0: stretches that go up and down, told apart by x
            {
                var all = new List<Stretch>();

                foreach (var line in lines)
                {
                    var p = line.Points;
                    if (p is null) continue;

                    for (int at = 2; at + 4 < p.Length; at += 2)
                    {
                        if (!Same(p[at + across], p[at + 2 + across])) continue;
                        double u = p[at + 1 - across], v = p[at + 3 - across];
                        all.Add(new Stretch { Points = p, At = at, Line = p[at + across], From = Math.Min(u, v), To = Math.Max(u, v) });
                    }
                }

                all.Sort((a, b) => Math.Round(a.Line / 3) != Math.Round(b.Line / 3) ? a.Line.CompareTo(b.Line) : a.From != b.From ? a.From.CompareTo(b.From) : a.To.CompareTo(b.To));

                for (int i = 0; i < all.Count;)
                {
                    // Everything on this line that overlaps, one lane each as long as it lasts
                    var reach = all[i].To;
                    var lanes = new List<double>();
                    var end   = i;

                    while (end < all.Count && Math.Round(all[end].Line / 3) == Math.Round(all[i].Line / 3) && (end == i || all[end].From < reach + 4))
                    {
                        var s    = all[end];
                        var lane = lanes.FindIndex(to => to + 4 < s.From);
                        if (lane < 0) { lane = lanes.Count; lanes.Add(0); }
                        lanes[lane] = s.To;
                        s.Lane      = lane;
                        reach       = Math.Max(reach, s.To);
                        end++;
                    }

                    // As wide as the gap lets them, in the narrowest place they run through
                    var step = lanes.Count < 2 ? 0 : Math.Min(LANE_STEP, 40.0 / lanes.Count);

                    for (int attempt = 0; attempt < 4 && step > 0; attempt++)
                    {
                        Shift(all, i, end, across, lanes.Count, step);
                        var fits = true;
                        for (int s = i; s < end && fits; s++) fits = Clear(all[s].Points, all[s].At, -1, -1, 3);
                        if (fits) break;
                        Shift(all, i, end, across, lanes.Count, -step);
                        step /= 2;
                    }

                    i = end;
                }
            }
        }
    }
}
