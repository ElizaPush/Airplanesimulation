using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    public enum StrewAxis { X, Y, Z }
    public enum StrewAlignEdge { Min, Center, Max }
    public enum StrewAlignTo { Selection, ActiveObject }
    public enum StrewDistributeMode { Centers, Gaps }

    public static class StrewBounds
    {
        static readonly List<StrewFootprint.Part> s_Parts = new List<StrewFootprint.Part>();

        public static Bounds World(Transform t)
        {
            StrewFootprint.CollectParts(t.gameObject, s_Parts);
            if (s_Parts.Count > 0) return StrewFootprint.BoundsOf(s_Parts);
            bool any = false;
            Bounds b = default;
            foreach (var c in t.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                if (!any) { b = c.bounds; any = true; }
                else b.Encapsulate(c.bounds);
            }
            return any ? b : new Bounds(t.position, Vector3.zero);
        }

        public static float LowestY(Transform t)
        {
            StrewFootprint.CollectParts(t.gameObject, s_Parts);
            if (s_Parts.Count == 0) return World(t).min.y;
            float low = float.PositiveInfinity;
            foreach (var p in s_Parts) low = Mathf.Min(low, StrewFootprint.LowestAlong(p.Mesh, p.Matrix, Vector3.up));
            return low;
        }
    }

    public static class StrewArrange
    {
        static float Get(Vector3 v, StrewAxis a) => a == StrewAxis.X ? v.x : a == StrewAxis.Y ? v.y : v.z;

        static float Edge(Bounds b, StrewAxis a, StrewAlignEdge e) =>
            e == StrewAlignEdge.Min ? Get(b.min, a) : e == StrewAlignEdge.Max ? Get(b.max, a) : Get(b.center, a);

        static void Move(Transform t, StrewAxis a, float d)
        {
            if (Mathf.Abs(d) < 1e-7f) return;
            var p = t.position;
            if (a == StrewAxis.X) p.x += d; else if (a == StrewAxis.Y) p.y += d; else p.z += d;
            t.position = p;
        }

        static void Record(IList<Transform> targets, string name) => Undo.RecordObjects(targets.Where(t => t != null).Cast<Object>().ToArray(), name);

        public static bool Align(IList<Transform> targets, StrewAxis axis, StrewAlignEdge edge, Transform anchor = null)
        {
            var list = targets.Where(t => t != null).ToList();
            if (list.Count < (anchor != null ? 1 : 2)) return false;
            Record(list, $"Strew Align {axis} {edge}");
            var bounds = list.Select(StrewBounds.World).ToList();
            Bounds reference;
            if (anchor != null) reference = StrewBounds.World(anchor);
            else
            {
                reference = bounds[0];
                for (int i = 1; i < bounds.Count; i++) reference.Encapsulate(bounds[i]);
            }
            float goal = Edge(reference, axis, edge);
            for (int i = 0; i < list.Count; i++)
                if (list[i] != anchor) Move(list[i], axis, goal - Edge(bounds[i], axis, edge));
            return true;
        }

        public static bool Distribute(IList<Transform> targets, StrewAxis axis, StrewDistributeMode mode)
        {
            var items = targets.Where(t => t != null).Select(t => (t, b: StrewBounds.World(t))).OrderBy(x => Get(x.b.center, axis)).ToList();
            int n = items.Count;
            if (n < 3) return false;
            Record(items.Select(x => x.t).ToList(), $"Strew Distribute {axis}");
            if (mode == StrewDistributeMode.Centers)
            {
                float first = Get(items[0].b.center, axis), last = Get(items[n - 1].b.center, axis);
                float step = (last - first) / (n - 1);
                for (int i = 1; i < n - 1; i++) Move(items[i].t, axis, first + step * i - Get(items[i].b.center, axis));
            }
            else
            {
                float span = Get(items[n - 1].b.max, axis) - Get(items[0].b.min, axis);
                float sizes = items.Sum(x => Get(x.b.size, axis));
                float gap = (span - sizes) / (n - 1);
                float cursor = Get(items[0].b.max, axis) + gap;
                for (int i = 1; i < n - 1; i++)
                {
                    Move(items[i].t, axis, cursor - Get(items[i].b.min, axis));
                    cursor += Get(items[i].b.size, axis) + gap;
                }
            }
            return true;
        }

        public static List<Vector3> PathFrom(GameObject go) => PathFrom(go, out _);

        public static List<Vector3> PathFrom(GameObject go, out bool closed)
        {
            closed = false;
            if (go == null) return null;
#if STREW_SPLINES
            if (go.TryGetComponent(out UnityEngine.Splines.SplineContainer container) && container.Splines.Count > 0 && container.Splines[0].Count >= 2)
            {
                var spline = container.Splines[0];
                closed = spline.Closed;
                int samples = Mathf.Clamp(Mathf.CeilToInt(UnityEngine.Splines.SplineUtility.CalculateLength(spline, container.transform.localToWorldMatrix) * 4f), 32, 2000);
                var pts = new List<Vector3>();
                for (int i = 0; i <= samples; i++)
                {
                    if (closed && i == samples) break;
                    Vector3 p = container.EvaluatePosition(0, i / (float)samples);
                    pts.Add(p);
                }
                return pts;
            }
#endif
            if (go.TryGetComponent(out LineRenderer lr) && lr.positionCount >= 2)
            {
                closed = lr.loop;
                var pts = new Vector3[lr.positionCount];
                lr.GetPositions(pts);
                if (!lr.useWorldSpace)
                    for (int i = 0; i < pts.Length; i++) pts[i] = lr.transform.TransformPoint(pts[i]);
                return pts.ToList();
            }
            if (go.transform.childCount >= 2)
            {
                var list = new List<Vector3>();
                foreach (Transform c in go.transform) list.Add(c.position);
                return list;
            }
            return null;
        }

        public static bool AlongPath(IList<Transform> targets, IList<Vector3> path, bool face, bool drop, StrewCastFilter filter)
        {
            var list = targets.Where(t => t != null).ToList();
            if (list.Count == 0 || path == null || path.Count < 2) return false;
            var cum = new float[path.Count];
            for (int i = 1; i < path.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            float total = cum[path.Count - 1];
            if (total < 1e-5f) return false;

            int group = Undo.GetCurrentGroup();
            Record(list, "Strew Line Up Along Path");
            var ordered = list.OrderBy(t => Project(t.position, path, cum)).ToList();
            int n = ordered.Count;
            for (int i = 0; i < n; i++)
            {
                float s = n == 1 ? 0f : total * i / (n - 1);
                Eval(path, cum, s, out var p, out var tangent);
                ordered[i].position = p;
                var flat = new Vector3(tangent.x, 0f, tangent.z);
                if (face && flat.sqrMagnitude > 1e-8f) ordered[i].rotation = Quaternion.LookRotation(tangent, Vector3.up);
            }
            if (drop) StrewDrop.Drop(ordered, false, filter, out _);
            Undo.CollapseUndoOperations(group);
            return true;
        }

        public static bool BetweenEnds(IList<Transform> targets, bool face)
        {
            var list = targets.Where(t => t != null).ToList();
            if (list.Count < 3) return false;
            int ia = 0, ib = 1;
            float best = -1f;
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    float d = (list[i].position - list[j].position).sqrMagnitude;
                    if (d > best) { best = d; ia = i; ib = j; }
                }
            return AlongPath(list, new[] { list[ia].position, list[ib].position }, face, false, StrewCastFilter.Default);
        }

        static void Eval(IList<Vector3> path, float[] cum, float s, out Vector3 p, out Vector3 tangent)
        {
            int k = 0;
            while (k < path.Count - 2 && s > cum[k + 1]) k++;
            float len = cum[k + 1] - cum[k];
            float u = len > 1e-6f ? Mathf.Clamp01((s - cum[k]) / len) : 0f;
            p = Vector3.Lerp(path[k], path[k + 1], u);
            tangent = (path[k + 1] - path[k]).normalized;
        }

        static float Project(Vector3 q, IList<Vector3> path, float[] cum)
        {
            float bestD = float.PositiveInfinity, bestS = 0f;
            for (int k = 0; k < path.Count - 1; k++)
            {
                Vector3 a = path[k], ab = path[k + 1] - a;
                float l2 = ab.sqrMagnitude;
                float u = l2 > 1e-12f ? Mathf.Clamp01(Vector3.Dot(q - a, ab) / l2) : 0f;
                float d = (a + ab * u - q).sqrMagnitude;
                if (d < bestD) { bestD = d; bestS = cum[k] + u * Mathf.Sqrt(l2); }
            }
            return bestS;
        }
    }
}
