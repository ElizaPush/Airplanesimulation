using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace JamzeySt.Strew.Editor
{
    public enum StrewArrayShape { Grid, Ring, Chain }

    public sealed class StrewArrayOptions
    {
        public StrewArrayShape Shape = StrewArrayShape.Grid;
        public int CountX = 3, CountY = 1, CountZ = 3;
        public bool BySize = true;
        public Vector3 Gap = new Vector3(0.5f, 0f, 0.5f);
        public Vector3 Spacing = new Vector3(2f, 2f, 2f);
        public bool LocalAxes = true;
        public bool Centered;
        public int RingCount = 8;
        public float RingRadius = 3f;
        public float RingArc = 360f;
        public bool RingFaceCenter = true;
        public int ChainCount = 5;
        public int ChainFrom = -1;
        public float ChainBend;
        public bool Ground;
        public float Skip;
        public float Jitter;
        public float YawJitter;
        public float ScaleMin = 1f, ScaleMax = 1f;
        public bool Group = true;
        public bool AutoSockets = true;
        public StrewCastFilter Filter = StrewCastFilter.Default;
    }

    public static class StrewArray
    {
        public const int MaxCopies = 5000;

        public static List<GameObject> Sources(IEnumerable<GameObject> selection) => StrewStamps.Roots(selection);

        public static Transform Pivot(IList<GameObject> sources)
        {
            if (sources == null || sources.Count == 0) return null;
            var a = Selection.activeTransform;
            foreach (var s in sources) if (a != null && s.transform == a) return a;
            return sources[0].transform;
        }

        public static Bounds LocalBounds(IList<GameObject> sources, Transform pivot)
        {
            var parts = new List<StrewFootprint.Part>();
            var toLocal = Matrix4x4.TRS(pivot.position, pivot.rotation, Vector3.one).inverse;
            Bounds b = default;
            bool any = false;
            foreach (var go in sources)
            {
                StrewFootprint.CollectParts(go, parts);
                foreach (var p in parts)
                {
                    var m = toLocal * p.Matrix;
                    var lb = p.Mesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = m.MultiplyPoint3x4(lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c);
                    }
                }
                var lp = toLocal.MultiplyPoint3x4(go.transform.position);
                if (!any) { b = new Bounds(lp, Vector3.zero); any = true; } else b.Encapsulate(lp);
            }
            return b;
        }

        public static List<StrewSocketInfo> ChainSockets(Transform pivot, IList<GameObject> sources, bool auto)
        {
            var go = pivot.gameObject;
            var src = PrefabUtility.IsOutermostPrefabInstanceRoot(go) ? PrefabUtility.GetCorrespondingObjectFromSource(go) : null;
            var list = new List<StrewSocketInfo>();
            if (sources.Count == 1 && src != null && StrewSockets.HasExplicit(src))
            {
                var toPivot = Matrix4x4.TRS(pivot.position, pivot.rotation, Vector3.one).inverse * StrewSockets.FrameToWorld(pivot, src);
                foreach (var s in StrewSockets.Explicit(src)) list.Add(StrewSockets.ToWorld(s, toPivot));
                return list;
            }
            if (sources.Count == 1 && go.GetComponentInChildren<StrewSocket>() != null)
            {
                var toPivot = Matrix4x4.TRS(pivot.position, pivot.rotation, Vector3.one).inverse;
                foreach (var s in go.GetComponentsInChildren<StrewSocket>())
                    list.Add(new StrewSocketInfo { Name = s.name, Kind = s.Kind ?? "", Position = toPivot.MultiplyPoint3x4(s.transform.position), Forward = toPivot.MultiplyVector(s.transform.forward).normalized, Up = toPivot.MultiplyVector(s.transform.up).normalized });
                return list;
            }
            if (auto) list = StrewSockets.AutoFrom(LocalBounds(sources, pivot));
            return list;
        }

        public static int DefaultFrom(List<StrewSocketInfo> sockets)
        {
            int best = -1;
            float bd = -2f;
            for (int i = 0; i < sockets.Count; i++)
            {
                float d = Vector3.Dot(sockets[i].Forward, Vector3.right);
                if (d > bd + 1e-4f) { bd = d; best = i; }
            }
            return best;
        }

        public static int Opposite(List<StrewSocketInfo> sockets, int from)
        {
            int best = -1;
            float bd = 2f;
            for (int i = 0; i < sockets.Count; i++)
            {
                if (i == from || !StrewSockets.Compatible(sockets[i], sockets[from])) continue;
                float d = Vector3.Dot(sockets[i].Forward, sockets[from].Forward);
                if (d < bd - 1e-4f) { bd = d; best = i; }
            }
            return best;
        }

        public static List<Matrix4x4> Plan(IList<GameObject> sources, StrewArrayOptions o, int seed)
        {
            var result = new List<Matrix4x4>();
            if (sources == null || sources.Count == 0) return result;
            var pivot = Pivot(sources);
            var P = pivot.position;
            var R = pivot.rotation;
            var raw = new List<Matrix4x4>();

            switch (o.Shape)
            {
                case StrewArrayShape.Grid:
                {
                    var lb = LocalBounds(sources, pivot);
                    Vector3 size = o.LocalAxes ? lb.size : WorldSize(sources);
                    var step = o.BySize ? size + o.Gap : o.Spacing;
                    int nx = Mathf.Max(1, o.CountX), ny = Mathf.Max(1, o.CountY), nz = Mathf.Max(1, o.CountZ);
                    var axes = o.LocalAxes ? Quaternion.Euler(0f, R.eulerAngles.y, 0f) : Quaternion.identity;
                    if (o.LocalAxes && Vector3.Angle(pivot.up, Vector3.up) > 1f) axes = R;
                    var origin = o.Centered ? new Vector3((nx - 1) * step.x, 0f, (nz - 1) * step.z) * -0.5f : Vector3.zero;
                    for (int y = 0; y < ny; y++)
                        for (int z = 0; z < nz; z++)
                            for (int x = 0; x < nx; x++)
                            {
                                var off = origin + new Vector3(x * step.x, y * step.y, z * step.z);
                                if (off.sqrMagnitude < 1e-10f) continue;
                                raw.Add(Matrix4x4.Translate(axes * off));
                                if (raw.Count >= MaxCopies) goto done;
                            }
                    break;
                }
                case StrewArrayShape.Ring:
                {
                    int n = Mathf.Max(1, o.RingCount);
                    var fwd = Vector3.ProjectOnPlane(pivot.forward, Vector3.up);
                    if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                    var center = P + fwd.normalized * o.RingRadius;
                    bool full = o.RingArc >= 359.99f;
                    for (int k = 1; k < n; k++)
                    {
                        float ang = full ? k * 360f / n : (n > 1 ? k * o.RingArc / (n - 1) : 0f);
                        var rot = Quaternion.AngleAxis(ang, Vector3.up);
                        if (o.RingFaceCenter) raw.Add(Matrix4x4.Translate(center) * Matrix4x4.Rotate(rot) * Matrix4x4.Translate(-center));
                        else raw.Add(Matrix4x4.Translate(center + rot * (P - center) - P));
                        if (raw.Count >= MaxCopies) break;
                    }
                    break;
                }
                case StrewArrayShape.Chain:
                {
                    var socks = ChainSockets(pivot, sources, o.AutoSockets);
                    if (socks.Count < 2) break;
                    int from = o.ChainFrom >= 0 && o.ChainFrom < socks.Count ? o.ChainFrom : DefaultFrom(socks);
                    int into = Opposite(socks, from);
                    if (from < 0 || into < 0) break;
                    var step = StrewSockets.Join(socks[into], socks[from], o.ChainBend);
                    var L = Matrix4x4.TRS(P, R, Vector3.one);
                    var Li = L.inverse;
                    var acc = Matrix4x4.identity;
                    for (int k = 1; k < Mathf.Max(1, o.ChainCount); k++)
                    {
                        acc = acc * step;
                        raw.Add(L * acc * Li);
                        if (raw.Count >= MaxCopies) break;
                    }
                    break;
                }
            }
            done:

            var rng = new System.Random(seed);
            var ignore = new HashSet<GameObject>(sources);
            var filter = o.Filter;
            filter.Ignore = ignore;
            float pivotGround = 0f;
            bool hasPivotGround = o.Ground && GroundY(P, filter, out pivotGround);
            for (int i = 0; i < raw.Count; i++)
            {
                double skipRoll = rng.NextDouble();
                float jx = (float)(rng.NextDouble() * 2.0 - 1.0), jz = (float)(rng.NextDouble() * 2.0 - 1.0);
                float yawRoll = (float)(rng.NextDouble() * 2.0 - 1.0);
                float scaleRoll = (float)rng.NextDouble();
                if (o.Skip > 0f && skipRoll < o.Skip) continue;

                var m = raw[i];
                var cp = m.MultiplyPoint3x4(P);
                var extra = Matrix4x4.identity;
                if (o.YawJitter > 0f || o.ScaleMin != 1f || o.ScaleMax != 1f)
                {
                    float sc = Mathf.Lerp(Mathf.Min(o.ScaleMin, o.ScaleMax), Mathf.Max(o.ScaleMin, o.ScaleMax), scaleRoll);
                    extra = Matrix4x4.Translate(cp) * Matrix4x4.TRS(Vector3.zero, Quaternion.AngleAxis(yawRoll * o.YawJitter, Vector3.up), Vector3.one * Mathf.Max(0.01f, sc)) * Matrix4x4.Translate(-cp);
                }
                var move = new Vector3(jx * o.Jitter, 0f, jz * o.Jitter);
                if (hasPivotGround && GroundY(cp + move, filter, out float g)) move.y = g + (P.y - pivotGround) - cp.y;
                result.Add(Matrix4x4.Translate(move) * extra * m);
            }
            return result;
        }

        static Vector3 WorldSize(IList<GameObject> sources)
        {
            var parts = new List<StrewFootprint.Part>();
            Bounds b = default;
            bool any = false;
            foreach (var go in sources)
            {
                StrewFootprint.CollectParts(go, parts);
                if (parts.Count == 0) continue;
                var pb = StrewFootprint.BoundsOf(parts);
                if (!any) { b = pb; any = true; } else b.Encapsulate(pb);
            }
            return any ? b.size : Vector3.one;
        }

        static bool GroundY(Vector3 p, StrewCastFilter filter, out float y)
        {
            y = 0f;
            if (!StrewSurface.Raycast(new Ray(p + Vector3.up * 50f, Vector3.down), 200f, filter, out var h)) return false;
            y = h.Point.y;
            return true;
        }

        public static List<GameObject> Build(IList<GameObject> sources, IList<Matrix4x4> deltas, bool group)
        {
            var created = new List<GameObject>();
            if (sources == null || sources.Count == 0 || deltas == null || deltas.Count == 0) return created;
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Strew Array");
            int undo = Undo.GetCurrentGroup();
            Transform groupT = null;
            if (group)
            {
                var g = new GameObject(StrewBrush.GroupPrefix + "Array of " + Pivot(sources).name);
                var parent = sources[0].transform.parent;
                if (parent != null) g.transform.SetParent(parent, false);
                else SceneManager.MoveGameObjectToScene(g, sources[0].scene);
                Undo.RegisterCreatedObjectUndo(g, "Strew Array");
                groupT = g.transform;
            }
            foreach (var d in deltas)
                foreach (var src in sources)
                {
                    var copy = Duplicate(src, groupT != null ? groupT : src.transform.parent);
                    if (copy == null) continue;
                    var t = copy.transform;
                    var w = d * src.transform.localToWorldMatrix;
                    t.SetPositionAndRotation(w.GetColumn(3), d.rotation * src.transform.rotation);
                    float ds = d.lossyScale.x;
                    var ls = src.transform.lossyScale * ds;
                    var ps = t.parent != null ? t.parent.lossyScale : Vector3.one;
                    t.localScale = new Vector3(Div(ls.x, ps.x), Div(ls.y, ps.y), Div(ls.z, ps.z));
                    if (PrefabUtility.IsPartOfPrefabInstance(copy)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    Undo.RegisterCreatedObjectUndo(copy, "Strew Array");
                    created.Add(copy);
                }
            Undo.CollapseUndoOperations(undo);
            StrewSurface.MarkDirty();
            StrewSockets.MarkSceneDirty();
            return created;
        }

        static float Div(float a, float b) => Mathf.Approximately(b, 0f) ? a : a / b;

        public static GameObject Duplicate(GameObject src, Transform parent)
        {
            GameObject copy;
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(src))
            {
                var asset = PrefabUtility.GetCorrespondingObjectFromSource(src);
                copy = parent != null ? (GameObject)PrefabUtility.InstantiatePrefab(asset, parent) : (GameObject)PrefabUtility.InstantiatePrefab(asset, src.scene);
                var mods = PrefabUtility.GetPropertyModifications(src);
                if (mods != null) PrefabUtility.SetPropertyModifications(copy, mods);
                if (copy.transform.parent != parent) copy.transform.SetParent(parent, true);
            }
            else
            {
                copy = Object.Instantiate(src, parent);
                if (parent == null && src.scene.IsValid()) SceneManager.MoveGameObjectToScene(copy, src.scene);
            }
            copy.name = src.name;
            return copy;
        }
    }
}
