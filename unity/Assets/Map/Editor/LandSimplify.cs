// Far versions of the lands (#138): the same surface with far fewer triangles, for the view of the whole map. Corners on the
// edge of a part (borders between lands, the coast, the top of a cliff) never move, so neighbours still meet to the last
// point and no crack opens, even between a near land and a far one.
using System.Collections.Generic;
using UnityEngine;

namespace Game.Map.EditorTools
{
    public static class LandSimplify
    {
        private struct Quadric
        {
            private double xx, xy, xz, xd, yy, yz, yd, zz, zd, dd;
            public void Add(Vector3 n, Vector3 p, double weight)
            {
                double a = n.x, b = n.y, c = n.z, d = -(a * p.x + b * p.y + c * p.z);
                xx += weight * a * a; xy += weight * a * b; xz += weight * a * c; xd += weight * a * d;
                yy += weight * b * b; yz += weight * b * c; yd += weight * b * d;
                zz += weight * c * c; zd += weight * c * d; dd += weight * d * d;
            }
            public void Add(in Quadric q)
            {
                xx += q.xx; xy += q.xy; xz += q.xz; xd += q.xd; yy += q.yy; yz += q.yz; yd += q.yd; zz += q.zz; zd += q.zd; dd += q.dd;
            }
            public double At(Vector3 p)
            {
                double x = p.x, y = p.y, z = p.z;
                return x * x * xx + y * y * yy + z * z * zz + 2 * (x * y * xy + x * z * xz + y * z * yz + x * xd + y * yd + z * zd) + dd;
            }
        }

        private struct Move { public double Cost; public int From, To, Stamp; }

        /// <summary>The triangles left when about <paramref name="target"/> remain; they use the same corners.</summary>
        public static int[] Reduce(Vector3[] p, int[] triangles, int target)
        {
            int faces = triangles.Length / 3, alive = faces;
            var tri = (int[])triangles.Clone();
            var gone = new bool[faces];
            var around = new List<int>[p.Length];
            var quadrics = new Quadric[p.Length];
            var locked = new bool[p.Length];
            var stamp = new int[p.Length];
            var edges = new Dictionary<long, int>();
            for (var f = 0; f < faces; f++)
            {
                var n = Vector3.Cross(p[tri[3 * f + 1]] - p[tri[3 * f]], p[tri[3 * f + 2]] - p[tri[3 * f]]);
                var area = n.magnitude;
                for (var k = 0; k < 3; k++)
                {
                    int a = tri[3 * f + k], b = tri[3 * f + (k + 1) % 3];
                    (around[a] ??= new List<int>()).Add(f);
                    if (area > 1e-12f) quadrics[a].Add(n / area, p[a], area);
                    var key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                    edges[key] = edges.TryGetValue(key, out var many) ? many + 1 : 1;
                }
            }
            foreach (var edge in edges)
                if (edge.Value != 2) locked[(int)(edge.Key >> 32)] = locked[(int)(edge.Key & 0xffffffff)] = true;

            var heap = new List<Move>();
            void Push(Move m)
            {
                heap.Add(m);
                for (var i = heap.Count - 1; i > 0;)
                {
                    var up = (i - 1) / 2;
                    if (heap[up].Cost <= heap[i].Cost) break;
                    (heap[up], heap[i]) = (heap[i], heap[up]);
                    i = up;
                }
            }
            Move Pop()
            {
                var top = heap[0];
                heap[0] = heap[^1];
                heap.RemoveAt(heap.Count - 1);
                for (var i = 0; ;)
                {
                    int l = 2 * i + 1, r = l + 1, least = i;
                    if (l < heap.Count && heap[l].Cost < heap[least].Cost) least = l;
                    if (r < heap.Count && heap[r].Cost < heap[least].Cost) least = r;
                    if (least == i) return top;
                    (heap[least], heap[i]) = (heap[i], heap[least]);
                    i = least;
                }
            }

            var ring = new HashSet<int>();
            void Neighbours(int v, HashSet<int> into)
            {
                into.Clear();
                foreach (var f in around[v])
                    if (!gone[f])
                        for (var k = 0; k < 3; k++)
                            if (tri[3 * f + k] != v) into.Add(tri[3 * f + k]);
            }
            // The best way out for a corner: onto the neighbour that changes the surface least.
            void Offer(int from)
            {
                if (locked[from] || around[from] == null) return;
                Neighbours(from, ring);
                var best = new Move { Cost = double.MaxValue, From = from, Stamp = stamp[from] };
                foreach (var to in ring)
                {
                    var q = quadrics[from];
                    q.Add(quadrics[to]);
                    var cost = q.At(p[to]) + 1e-7 * (p[to] - p[from]).sqrMagnitude;
                    if (cost < best.Cost && Fits(from, to)) { best.Cost = cost; best.To = to; }
                }
                if (best.Cost < double.MaxValue) Push(best);
            }
            var shared = new HashSet<int>();
            var other = new HashSet<int>();
            bool Fits(int from, int to)
            {
                shared.Clear();
                foreach (var f in around[from]) if (!gone[f]) for (var k = 0; k < 3; k++) shared.Add(tri[3 * f + k]);
                other.Clear();
                foreach (var f in around[to]) if (!gone[f]) for (var k = 0; k < 3; k++) other.Add(tri[3 * f + k]);
                shared.IntersectWith(other);
                if (shared.Count != 4) return false;   // the two ends and the two corners beside the edge
                foreach (var f in around[from])
                {
                    if (gone[f]) continue;
                    int a = tri[3 * f], b = tri[3 * f + 1], c = tri[3 * f + 2];
                    if (a == to || b == to || c == to) continue;
                    var before = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
                    Vector3 pa = p[a == from ? to : a], pb = p[b == from ? to : b], pc = p[c == from ? to : c];
                    var after = Vector3.Cross(pb - pa, pc - pa);
                    if (Vector3.Dot(before.normalized, after.normalized) < 0.35f || before.y * after.y < 0) return false;
                    var longest = Mathf.Max((pb - pa).sqrMagnitude, Mathf.Max((pc - pb).sqrMagnitude, (pa - pc).sqrMagnitude));
                    if (after.magnitude < 0.03f * longest) return false;   // no slivers
                }
                return true;
            }

            for (var v = 0; v < p.Length; v++) Offer(v);
            var near = new HashSet<int>();
            while (alive > target && heap.Count > 0)
            {
                var move = Pop();
                if (stamp[move.From] != move.Stamp || around[move.From] == null) continue;
                if (!Fits(move.From, move.To)) { stamp[move.From]++; Offer(move.From); continue; }
                foreach (var f in around[move.From])
                {
                    if (gone[f]) continue;
                    var dies = false;
                    for (var k = 0; k < 3; k++) dies |= tri[3 * f + k] == move.To;
                    if (dies) { gone[f] = true; alive--; continue; }
                    for (var k = 0; k < 3; k++) if (tri[3 * f + k] == move.From) tri[3 * f + k] = move.To;
                    around[move.To].Add(f);
                }
                around[move.To].RemoveAll(f => gone[f]);
                quadrics[move.To].Add(quadrics[move.From]);
                around[move.From] = null;
                Neighbours(move.To, near);
                near.Add(move.To);
                foreach (var v in new List<int>(near)) { stamp[v]++; Offer(v); }
            }
            var left = new List<int>(alive * 3);
            for (var f = 0; f < faces; f++) if (!gone[f]) { left.Add(tri[3 * f]); left.Add(tri[3 * f + 1]); left.Add(tri[3 * f + 2]); }
            return left.ToArray();
        }
    }
}
