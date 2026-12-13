using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    public enum StrewSurfaceSource { MeshesAndColliders, MeshesOnly, CollidersOnly }

    public struct StrewHit
    {
        public Vector3 Point;
        public Vector3 Normal;
        public float Distance;
        public GameObject Object;
    }

    public struct StrewCastFilter
    {
        public int Layers;
        public StrewSurfaceSource Source;
        public ICollection<GameObject> Ignore;
        public bool SkipHidden;

        public static StrewCastFilter Default => new StrewCastFilter { Layers = ~0, Source = StrewSurfaceSource.MeshesAndColliders, SkipHidden = true };
    }

    public static class StrewSurface
    {
        sealed class MeshData
        {
            public int VertexCount;
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public int[] Triangles;
            public bool Native;
        }

        static readonly List<MeshFilter> s_Meshes = new List<MeshFilter>();
        static readonly List<Terrain> s_Terrains = new List<Terrain>();
        static readonly Dictionary<Mesh, MeshData> s_MeshData = new Dictionary<Mesh, MeshData>();
        static readonly RaycastHit[] s_Hits = new RaycastHit[64];
        static bool s_Dirty = true;
        static MethodInfo s_NativeIntersect;
        static bool s_NativeLooked;

        static readonly List<MeshFilter> s_RegionMeshes = new List<MeshFilter>();
        static bool s_RegionActive;

        public static int NativeCasts { get; private set; }

        public readonly struct RegionScope : IDisposable
        {
            public void Dispose()
            {
                s_RegionActive = false;
                s_RegionMeshes.Clear();
            }
        }

        public static RegionScope Focus(Bounds region)
        {
            Refresh();
            s_RegionMeshes.Clear();
            foreach (var mf in s_Meshes)
            {
                if (mf == null || !mf.TryGetComponent(out MeshRenderer r)) continue;
                if (r.bounds.Intersects(region)) s_RegionMeshes.Add(mf);
            }
            s_RegionActive = true;
            return new RegionScope();
        }

        static StrewSurface()
        {
            EditorApplication.hierarchyChanged += MarkDirty;
            Undo.undoRedoPerformed += ClearMeshCache;
            PrefabStage.prefabStageOpened += _ => MarkDirty();
            PrefabStage.prefabStageClosing += _ => MarkDirty();
        }

        public static void MarkDirty() => s_Dirty = true;

        public static void ClearMeshCache()
        {
            s_MeshData.Clear();
            s_Dirty = true;
        }

        static void Refresh()
        {
            if (!s_Dirty) return;
            s_Dirty = false;
            s_Meshes.Clear();
            s_Terrains.Clear();
            var stage = StageUtility.GetCurrentStageHandle();
            s_Meshes.AddRange(stage.FindComponentsOfType<MeshFilter>());
            s_Terrains.AddRange(stage.FindComponentsOfType<Terrain>());
        }

        static PhysicsScene CurrentPhysics()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            return stage != null ? stage.scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
        }

        public static bool Raycast(Ray ray, float maxDistance, StrewCastFilter filter, out StrewHit hit)
        {
            if (!s_RegionActive) Refresh();
            hit = default;
            hit.Distance = maxDistance;
            bool found = false;

            if (filter.Source != StrewSurfaceSource.MeshesOnly)
            {
                Physics.SyncTransforms();
                int n = CurrentPhysics().Raycast(ray.origin, ray.direction, s_Hits, maxDistance, filter.Layers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var h = s_Hits[i];
                    if (h.distance >= hit.Distance) continue;
                    var go = h.collider.gameObject;
                    if (Skip(go, filter)) continue;
                    hit = new StrewHit { Point = h.point, Normal = h.normal, Distance = h.distance, Object = go };
                    found = true;
                }
            }

            if (filter.Source != StrewSurfaceSource.CollidersOnly)
            {
                foreach (var mf in s_RegionActive ? s_RegionMeshes : s_Meshes)
                {
                    if (mf == null) continue;
                    var go = mf.gameObject;
                    if (!go.activeInHierarchy || (filter.Layers & (1 << go.layer)) == 0) continue;
                    var mesh = mf.sharedMesh;
                    if (mesh == null || !mf.TryGetComponent(out MeshRenderer r) || !r.enabled) continue;
                    if (!r.bounds.IntersectRay(ray, out float enter) || enter >= hit.Distance) continue;
                    if (Skip(go, filter)) continue;
                    if (IntersectMesh(ray, mesh, mf.transform, hit.Distance, out var h))
                    {
                        h.Object = go;
                        hit = h;
                        found = true;
                    }
                }

                foreach (var t in s_Terrains)
                {
                    if (t == null || !t.isActiveAndEnabled || t.terrainData == null) continue;
                    if ((filter.Layers & (1 << t.gameObject.layer)) == 0) continue;
                    if (filter.Source != StrewSurfaceSource.MeshesOnly && t.TryGetComponent(out TerrainCollider tc) && tc.enabled) continue;
                    if (Skip(t.gameObject, filter)) continue;
                    if (IntersectTerrain(ray, t, hit.Distance, out var h))
                    {
                        h.Object = t.gameObject;
                        hit = h;
                        found = true;
                    }
                }
            }
            return found;
        }

        static bool Skip(GameObject go, in StrewCastFilter f)
        {
            if (f.SkipHidden && SceneVisibilityManager.instance.IsHidden(go)) return true;
            if (f.Ignore == null || f.Ignore.Count == 0) return false;
            for (var t = go.transform; t != null; t = t.parent)
                if (f.Ignore.Contains(t.gameObject)) return true;
            return false;
        }

        static MeshData GetData(Mesh mesh)
        {
            if (s_MeshData.TryGetValue(mesh, out var d) && d.VertexCount == mesh.vertexCount) return d;
            d = new MeshData { VertexCount = mesh.vertexCount };
            if (mesh.isReadable)
            {
                d.Vertices = mesh.vertices;
                d.Normals = mesh.normals;
                d.Triangles = mesh.triangles;
                if (d.Normals != null && d.Normals.Length != d.Vertices.Length) d.Normals = null;
            }
            else
            {
                d.Native = true;
            }
            s_MeshData[mesh] = d;
            return d;
        }

        static bool IntersectMesh(Ray worldRay, Mesh mesh, Transform tr, float maxDistance, out StrewHit hit)
        {
            hit = default;
            var data = GetData(mesh);
            if (data.Native) return IntersectNative(worldRay, mesh, tr.localToWorldMatrix, maxDistance, out hit);

            var v = data.Vertices;
            var tri = data.Triangles;
            if (tri == null || tri.Length < 3) return false;

            Matrix4x4 w2l = tr.worldToLocalMatrix;
            Vector3 o = w2l.MultiplyPoint3x4(worldRay.origin);
            Vector3 dir = w2l.MultiplyVector(worldRay.direction);
            float best = maxDistance;
            int bestTri = -1;
            float bu = 0f, bv = 0f;

            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                Vector3 a = v[tri[i]];
                Vector3 e1 = v[tri[i + 1]] - a;
                Vector3 e2 = v[tri[i + 2]] - a;
                Vector3 p = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, p);
                if (det > -1e-12f && det < 1e-12f) continue;
                float inv = 1f / det;
                Vector3 s = o - a;
                float u = Vector3.Dot(s, p) * inv;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float w = Vector3.Dot(dir, q) * inv;
                if (w < 0f || u + w > 1f) continue;
                float t = Vector3.Dot(e2, q) * inv;
                if (t <= 1e-5f || t >= best) continue;
                best = t;
                bestTri = i;
                bu = u;
                bv = w;
            }
            if (bestTri < 0) return false;

            int i0 = tri[bestTri], i1 = tri[bestTri + 1], i2 = tri[bestTri + 2];
            Matrix4x4 normalMatrix = w2l.transpose;
            Vector3 face = normalMatrix.MultiplyVector(Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0])).normalized;
            if (Vector3.Dot(face, worldRay.direction) > 0f) face = -face;
            Vector3 n = face;
            if (data.Normals != null)
            {
                var nn = data.Normals;
                Vector3 smooth = normalMatrix.MultiplyVector(nn[i0] * (1f - bu - bv) + nn[i1] * bu + nn[i2] * bv);
                if (smooth.sqrMagnitude > 1e-12f)
                {
                    smooth.Normalize();
                    n = Vector3.Dot(smooth, face) < 0f ? -smooth : smooth;
                }
            }
            hit = new StrewHit { Point = worldRay.GetPoint(best), Normal = n, Distance = best };
            return true;
        }

        static bool IntersectNative(Ray ray, Mesh mesh, Matrix4x4 l2w, float maxDistance, out StrewHit hit)
        {
            hit = default;
            if (!s_NativeLooked)
            {
                s_NativeLooked = true;
                s_NativeIntersect = typeof(HandleUtility).GetMethod("IntersectRayMesh", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                    null, new[] { typeof(Ray), typeof(Mesh), typeof(Matrix4x4), typeof(RaycastHit).MakeByRefType() }, null);
            }
            if (s_NativeIntersect == null) return false;
            var args = new object[] { ray, mesh, l2w, null };
            bool ok;
            try { ok = (bool)s_NativeIntersect.Invoke(null, args); }
            catch (Exception) { return false; }
            if (!ok) return false;
            var h = (RaycastHit)args[3];
            if (h.distance <= 1e-5f || h.distance >= maxDistance) return false;
            NativeCasts++;
            Vector3 n = h.normal.sqrMagnitude > 1e-12f ? h.normal.normalized : -ray.direction;
            if (Vector3.Dot(n, ray.direction) > 0f) n = -n;
            hit = new StrewHit { Point = ray.GetPoint(h.distance), Normal = n, Distance = h.distance };
            return true;
        }

        static bool IntersectTerrain(Ray ray, Terrain terrain, float maxDistance, out StrewHit hit)
        {
            hit = default;
            var td = terrain.terrainData;
            Vector3 pos = terrain.transform.position;
            Vector3 size = td.size;
            var box = new Bounds(pos + td.bounds.center, td.bounds.size);
            box.Expand(0.02f);
            if (!box.IntersectRay(ray, out float enter) || enter >= maxDistance) return false;

            float exit = Mathf.Min(maxDistance, enter + box.size.magnitude);
            float step = Mathf.Max(Mathf.Min(td.heightmapScale.x, td.heightmapScale.z) * 0.5f, (exit - enter) / 4096f);
            float prevT = enter;
            if (Above(terrain, ray.GetPoint(enter), pos, size) < 0f) return false;

            for (float t = enter + step; ; t += step)
            {
                float tt = Mathf.Min(t, exit);
                if (Above(terrain, ray.GetPoint(tt), pos, size) < 0f)
                {
                    float lo = prevT, hi = tt;
                    for (int k = 0; k < 24; k++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (Above(terrain, ray.GetPoint(mid), pos, size) >= 0f) lo = mid; else hi = mid;
                    }
                    Vector3 hp = ray.GetPoint(hi);
                    Vector3 n = td.GetInterpolatedNormal((hp.x - pos.x) / size.x, (hp.z - pos.z) / size.z);
                    hit = new StrewHit { Point = hp, Normal = n, Distance = hi };
                    return true;
                }
                prevT = tt;
                if (tt >= exit) return false;
            }
        }

        static float Above(Terrain t, Vector3 p, Vector3 pos, Vector3 size)
        {
            if (p.x < pos.x || p.z < pos.z || p.x > pos.x + size.x || p.z > pos.z + size.z) return 1f;
            return p.y - (pos.y + t.SampleHeight(p));
        }
    }
}
