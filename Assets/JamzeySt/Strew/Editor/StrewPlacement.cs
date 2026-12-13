using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JamzeySt.Strew.Editor
{
    public enum StrewRestOn { BoundsBottom, Pivot }
    public enum StrewMountMode { Auto, Floor, Wall, Ceiling }
    public enum StrewMount { Floor, Wall, Ceiling }
    public enum StrewWallFacing { Front, Back, Top }

    public sealed class StrewPlaceOptions
    {
        public bool AlignToNormal;
        public StrewRestOn RestOn = StrewRestOn.BoundsBottom;
        public float HeightOffset;
        public float Yaw;
        public bool SnapRotation;
        public float RotationStep = 15f;
        public float Scale = 1f;
        public StrewMountMode Mount = StrewMountMode.Floor;
        public StrewWallFacing Facing = StrewWallFacing.Front;
    }

    public struct StrewPose
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;
        public Matrix4x4 Frame;
    }

    public sealed class StrewFootprint
    {
        public struct Part
        {
            public Mesh Mesh;
            public Material[] Materials;
            public Matrix4x4 Matrix;
        }

        public GameObject Prefab { get; private set; }
        public Bounds Bounds { get; private set; }
        public float Bottom { get; private set; }
        public Quaternion RootRotation { get; private set; }
        public Vector3 RootScale { get; private set; }
        public readonly List<Part> Parts = new List<Part>();
        readonly List<Vector3[]> m_Verts = new List<Vector3[]>();
        readonly Dictionary<Vector3Int, float> m_MinCache = new Dictionary<Vector3Int, float>();

        public float MinAlong(Vector3 dir)
        {
            if (Parts.Count == 0 || dir.sqrMagnitude < 1e-12f) return 0f;
            dir.Normalize();
            var key = new Vector3Int(Mathf.RoundToInt(dir.x * 4000f), Mathf.RoundToInt(dir.y * 4000f), Mathf.RoundToInt(dir.z * 4000f));
            if (m_MinCache.TryGetValue(key, out float cached)) return cached;
            float min = float.PositiveInfinity;
            for (int i = 0; i < Parts.Count; i++)
            {
                var verts = m_Verts[i];
                if (verts != null)
                {
                    foreach (var v in verts) min = Mathf.Min(min, Vector3.Dot(v, dir));
                }
                else min = Mathf.Min(min, LowestAlong(Parts[i].Mesh, Parts[i].Matrix, dir));
            }
            if (m_MinCache.Count > 512) m_MinCache.Clear();
            m_MinCache[key] = min;
            return min;
        }

        static readonly Dictionary<GameObject, StrewFootprint> s_Cache = new Dictionary<GameObject, StrewFootprint>();

        static StrewFootprint()
        {
            EditorApplication.projectChanged += ClearCache;
            Undo.undoRedoPerformed += ClearCache;
        }

        public static void ClearCache() => s_Cache.Clear();

        public static StrewFootprint Of(GameObject prefab)
        {
            if (prefab == null) return null;
            if (s_Cache.TryGetValue(prefab, out var fp)) return fp;
            fp = Build(prefab);
            if (EditorUtility.IsPersistent(prefab)) s_Cache[prefab] = fp;
            return fp;
        }

        static StrewFootprint Build(GameObject prefab)
        {
            var root = prefab.transform;
            var fp = new StrewFootprint { Prefab = prefab, RootRotation = root.rotation, RootScale = root.lossyScale };
            Matrix4x4 frame = Matrix4x4.TRS(Vector3.zero, fp.RootRotation, fp.RootScale) * root.worldToLocalMatrix;

            var lodHidden = new HashSet<Renderer>();
            foreach (var lod in prefab.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = lod.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers)
                        if (r != null) lodHidden.Add(r);
            }

            bool any = false;
            Bounds b = default;
            float bottom = float.PositiveInfinity;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || lodHidden.Contains(r) || !ActiveUnder(r.transform, root)) continue;
                Mesh mesh = null;
                if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
                else if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                if (mesh == null) continue;

                var m = frame * r.transform.localToWorldMatrix;
                fp.Parts.Add(new Part { Mesh = mesh, Materials = r.sharedMaterials, Matrix = m });
                Vector3[] verts = null;
                if (mesh.isReadable && mesh.vertexCount <= 200000)
                {
                    verts = mesh.vertices;
                    for (int i = 0; i < verts.Length; i++) verts[i] = m.MultiplyPoint3x4(verts[i]);
                }
                fp.m_Verts.Add(verts);
                Encapsulate(ref b, ref any, mesh.bounds, m);
                bottom = Mathf.Min(bottom, LowestY(mesh, m));
            }
            fp.Bounds = any ? b : new Bounds(Vector3.zero, Vector3.zero);
            fp.Bottom = any ? bottom : 0f;
            return fp;
        }

        static bool ActiveUnder(Transform t, Transform root)
        {
            for (; t != null; t = t.parent)
            {
                if (!t.gameObject.activeSelf) return false;
                if (t == root) return true;
            }
            return true;
        }

        static float LowestY(Mesh mesh, Matrix4x4 m) => LowestAlong(mesh, m, Vector3.up);

        public static float LowestAlong(Mesh mesh, Matrix4x4 m, Vector3 dir)
        {
            float min = float.PositiveInfinity;
            if (mesh.isReadable && mesh.vertexCount <= 200000)
            {
                foreach (var v in mesh.vertices) min = Mathf.Min(min, Vector3.Dot(m.MultiplyPoint3x4(v), dir));
                if (!float.IsInfinity(min)) return min;
            }
            Vector3 c = mesh.bounds.center, e = mesh.bounds.extents;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                min = Mathf.Min(min, Vector3.Dot(p, dir));
            }
            return min;
        }

        public static void CollectParts(GameObject go, List<Part> parts)
        {
            parts.Clear();
            var lodHidden = new HashSet<Renderer>();
            foreach (var lod in go.GetComponentsInChildren<LODGroup>())
            {
                var lods = lod.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers)
                        if (r != null) lodHidden.Add(r);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || lodHidden.Contains(r)) continue;
                Mesh mesh = null;
                if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
                else if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                if (mesh != null) parts.Add(new Part { Mesh = mesh, Materials = r.sharedMaterials, Matrix = r.transform.localToWorldMatrix });
            }
        }

        public static Bounds BoundsOf(List<Part> parts)
        {
            Bounds b = default;
            bool any = false;
            foreach (var p in parts) Encapsulate(ref b, ref any, p.Mesh.bounds, p.Matrix);
            return b;
        }

        static void Encapsulate(ref Bounds b, ref bool any, Bounds local, Matrix4x4 m)
        {
            Vector3 c = local.center, e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
    }

    public static class StrewPlacement
    {
        public const float MaxGridSlope = 60f;

        public static float SnapYaw(float yaw, bool snap, float step) => snap && step > 0f ? Mathf.Round(yaw / step) * step : yaw;

        public const float FloorMinUp = 0.5f;

        public static StrewMount Resolve(StrewMountMode mode, Vector3 normal)
        {
            switch (mode)
            {
                case StrewMountMode.Floor: return StrewMount.Floor;
                case StrewMountMode.Wall: return StrewMount.Wall;
                case StrewMountMode.Ceiling: return StrewMount.Ceiling;
                default:
                    if (normal.sqrMagnitude < 1e-12f) return StrewMount.Floor;
                    float y = normal.normalized.y;
                    return y >= FloorMinUp ? StrewMount.Floor : y <= -FloorMinUp ? StrewMount.Ceiling : StrewMount.Wall;
            }
        }

        static Quaternion FacingFix(StrewWallFacing f)
        {
            switch (f)
            {
                case StrewWallFacing.Back: return Quaternion.AngleAxis(180f, Vector3.up);
                case StrewWallFacing.Top: return Quaternion.Euler(90f, 0f, 0f);
                default: return Quaternion.identity;
            }
        }

        public static StrewPose ComputePose(StrewFootprint fp, in StrewHit hit, StrewPlaceOptions o)
        {
            Vector3 n = hit.Normal.sqrMagnitude > 1e-12f ? hit.Normal.normalized : Vector3.up;
            float yaw = SnapYaw(o.Yaw, o.SnapRotation, o.RotationStep);
            float s = Mathf.Max(0.0001f, o.Scale);
            Quaternion baseRot;
            Vector3 contact;
            switch (Resolve(o.Mount, n))
            {
                case StrewMount.Wall:
                {
                    Vector3 outward = n;
                    if (!o.AlignToNormal)
                    {
                        var flat = new Vector3(n.x, 0f, n.z);
                        if (flat.sqrMagnitude > 1e-6f) outward = flat.normalized;
                    }
                    var upHint = Mathf.Abs(outward.y) > 0.99f ? Vector3.forward : Vector3.up;
                    baseRot = Quaternion.AngleAxis(yaw, outward) * Quaternion.LookRotation(outward, upHint) * FacingFix(o.Facing);
                    contact = n;
                    break;
                }
                case StrewMount.Ceiling:
                    baseRot = o.AlignToNormal ? Quaternion.FromToRotation(Vector3.up, n) * Quaternion.AngleAxis(yaw, Vector3.up) : Quaternion.AngleAxis(yaw, Vector3.up);
                    contact = n;
                    break;
                default:
                {
                    Vector3 up = o.AlignToNormal ? n : Vector3.up;
                    baseRot = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.AngleAxis(yaw, Vector3.up);
                    contact = up;
                    break;
                }
            }
            float nearest = o.RestOn == StrewRestOn.BoundsBottom && fp != null ? fp.MinAlong(Quaternion.Inverse(baseRot) * contact) : 0f;
            Vector3 pos = hit.Point + contact * (o.HeightOffset - nearest * s);
            return new StrewPose
            {
                Position = pos,
                Rotation = baseRot * (fp != null ? fp.RootRotation : Quaternion.identity),
                Scale = (fp != null ? fp.RootScale : Vector3.one) * s,
                Frame = Matrix4x4.TRS(pos, baseRot, Vector3.one * s),
            };
        }

        public static StrewHit SnapToGrid(in StrewHit hit, float grid, StrewCastFilter filter)
        {
            if (grid <= 0f || Vector3.Angle(hit.Normal, Vector3.up) > MaxGridSlope) return hit;
            var p = hit.Point;
            var snappedPoint = new Vector3(Mathf.Round(p.x / grid) * grid, p.y, Mathf.Round(p.z / grid) * grid);
            float lift = Mathf.Max(grid, 1f);
            var result = hit;
            result.Point = snappedPoint;
            if (StrewSurface.Raycast(new Ray(snappedPoint + Vector3.up * lift, Vector3.down), lift * 2f, filter, out var h))
            {
                h.Distance = hit.Distance;
                result = h;
            }
            return result;
        }

        public static Transform DefaultParent()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            return stage != null ? stage.prefabContentsRoot.transform : null;
        }

        public static GameObject Place(GameObject prefab, in StrewPose pose, Transform parent = null, string undoName = "Strew Place", System.Action<GameObject> configure = null)
        {
            if (prefab == null) return null;
            if (parent == null) parent = DefaultParent();

            GameObject go;
            if (PrefabUtility.IsPartOfPrefabAsset(prefab))
            {
                go = parent != null
                    ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)
                    : (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
            }
            else
            {
                go = Object.Instantiate(prefab, parent);
                go.name = prefab.name;
            }

            var t = go.transform;
            t.SetPositionAndRotation(pose.Position, pose.Rotation);
            t.localScale = parent != null ? Divide(pose.Scale, parent.lossyScale) : pose.Scale;
            StrewStamps.Land(go, prefab);
            configure?.Invoke(go);
            Undo.RegisterCreatedObjectUndo(go, undoName);
            return go;
        }

        static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(
            Mathf.Approximately(b.x, 0f) ? a.x : a.x / b.x,
            Mathf.Approximately(b.y, 0f) ? a.y : a.y / b.y,
            Mathf.Approximately(b.z, 0f) ? a.z : a.z / b.z);
    }
}
