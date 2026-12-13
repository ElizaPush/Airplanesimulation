using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JamzeySt.Strew.Editor
{
    public enum StrewBrushMode { Paint, Erase }

    public struct StrewChoice
    {
        public GameObject Prefab;
        public float Weight;
    }

    public sealed class StrewBrushOptions
    {
        public float Radius = 5f;
        public float Density = 0.5f;
        public float Spacing = 1f;
        public bool AlignToNormal;
        public bool RandomYaw = true;
        public float ScaleMin = 0.8f;
        public float ScaleMax = 1.2f;
        public bool Tint;
        public Color TintA = Color.white;
        public Color TintB = new Color(0.78f, 0.74f, 0.6f, 1f);
        public float SlopeMin;
        public float SlopeMax = 60f;
        public bool UseHeight;
        public float HeightMin = -100f;
        public float HeightMax = 100f;
        public bool LandOnStrewn;
        public bool Group = true;
        public StrewRestOn RestOn = StrewRestOn.BoundsBottom;
        public float HeightOffset;
        public StrewCastFilter Filter = StrewCastFilter.Default;
        public StrewLayerMode LayerMode = StrewLayerMode.Any;
        public List<TerrainLayer> Layers = new List<TerrainLayer>();
        public float LayerThreshold = 0.5f;
        public bool LayersOnMeshes = true;
    }

    public sealed class StrewInstanceSet
    {
        readonly float m_Cell;
        readonly Dictionary<Vector3Int, List<GameObject>> m_Cells = new Dictionary<Vector3Int, List<GameObject>>();
        readonly Dictionary<GameObject, Vector3Int> m_Keys = new Dictionary<GameObject, Vector3Int>();

        public readonly HashSet<GameObject> All = new HashSet<GameObject>();

        public StrewInstanceSet(float cell) => m_Cell = Mathf.Max(0.25f, cell);

        public int Count => All.Count;

        Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / m_Cell), Mathf.FloorToInt(p.y / m_Cell), Mathf.FloorToInt(p.z / m_Cell));

        public void Add(GameObject go)
        {
            if (go == null || !All.Add(go)) return;
            var k = Key(go.transform.position);
            if (!m_Cells.TryGetValue(k, out var list)) m_Cells[k] = list = new List<GameObject>();
            list.Add(go);
            m_Keys[go] = k;
        }

        public void Remove(GameObject go)
        {
            if (!All.Remove(go)) return;
            if (m_Keys.TryGetValue(go, out var k) && m_Cells.TryGetValue(k, out var list)) list.Remove(go);
            m_Keys.Remove(go);
        }

        public void Query(Vector3 center, float radius, Vector3 normal, List<GameObject> results) => Visit(center, radius, normal, results, false);

        public bool AnyWithin(Vector3 center, float radius, Vector3 normal) => Visit(center, radius, normal, null, true);

        bool Visit(Vector3 center, float radius, Vector3 normal, List<GameObject> results, bool stopAtFirst)
        {
            float along = Mathf.Max(radius * 2f, 2f);
            float reach = radius + along;
            var lo = Key(center - Vector3.one * reach);
            var hi = Key(center + Vector3.one * reach);
            float r2 = radius * radius;
            for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                    for (int z = lo.z; z <= hi.z; z++)
                    {
                        if (!m_Cells.TryGetValue(new Vector3Int(x, y, z), out var list)) continue;
                        foreach (var go in list)
                        {
                            if (go == null) continue;
                            var d = go.transform.position - center;
                            float h = Vector3.Dot(d, normal);
                            if (Mathf.Abs(h) > along || d.sqrMagnitude - h * h > r2) continue;
                            if (stopAtFirst) return true;
                            results.Add(go);
                        }
                    }
            return false;
        }

        public static StrewInstanceSet Collect(IEnumerable<GameObject> prefabs, float cell)
        {
            var set = new StrewInstanceSet(cell);
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            var handle = StageUtility.GetCurrentStageHandle();
            foreach (var prefab in prefabs)
            {
                if (prefab == null) continue;
                var found = stage != null ? PrefabUtility.FindAllInstancesOfPrefab(prefab, stage.scene) : PrefabUtility.FindAllInstancesOfPrefab(prefab);
                foreach (var go in found)
                    if (go != null && PrefabUtility.IsOutermostPrefabInstanceRoot(go) && StageUtility.GetStageHandle(go) == handle)
                        set.Add(go);
                StrewStamps.CollectCopies(prefab, set);
            }
            return set;
        }
    }

    public static class StrewBrush
    {
        public const string GroupPrefix = "Strew · ";

        public static List<StrewChoice> ChoicesFrom(StrewPalette palette, GameObject fallback, string group = null)
        {
            var list = new List<StrewChoice>();
            if (palette != null)
            {
                foreach (var e in palette.InGroup(group))
                    if (e.Prefab != null) list.Add(new StrewChoice { Prefab = e.Prefab, Weight = e.Weight });
            }
            if ((palette == null || palette.Count == 0) && fallback != null) list.Add(new StrewChoice { Prefab = fallback, Weight = 1f });
            return list;
        }

        public static float CellFor(StrewBrushOptions o) => Mathf.Max(o.Spacing, o.Radius * 0.5f, 0.25f);

        public static void Basis(Vector3 n, out Vector3 t1, out Vector3 t2)
        {
            t1 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
            t2 = Vector3.Cross(n, t1);
        }
    }

    public sealed class StrewStroke
    {
        readonly List<StrewChoice> m_Choices = new List<StrewChoice>();
        readonly float m_TotalWeight;
        readonly StrewBrushOptions m_O;
        readonly System.Random m_Rng;
        readonly StrewInstanceSet m_Set;
        readonly List<GameObject> m_Query = new List<GameObject>();
        readonly int m_UndoGroup;
        readonly string m_UndoName;
        readonly string m_GroupName;
        Transform m_Parent;
        bool m_Ended;

        public readonly List<GameObject> Created = new List<GameObject>();

        public bool Erasing { get; }
        public int Placed { get; private set; }
        public int Erased { get; private set; }
        public StrewInstanceSet Instances => m_Set;

        public StrewStroke(IList<StrewChoice> choices, StrewBrushOptions options, int seed, string groupName, bool erase)
        {
            m_O = options;
            m_Rng = new System.Random(seed);
            m_GroupName = groupName;
            Erasing = erase;
            var prefabs = new List<GameObject>();
            foreach (var c in choices)
            {
                if (c.Prefab == null) continue;
                prefabs.Add(c.Prefab);
                if (c.Weight > 0f)
                {
                    m_Choices.Add(c);
                    m_TotalWeight += c.Weight;
                }
            }
            m_Set = StrewInstanceSet.Collect(prefabs, StrewBrush.CellFor(options));
            m_UndoName = erase ? "Strew Erase" : "Strew Paint";
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(m_UndoName);
            m_UndoGroup = Undo.GetCurrentGroup();
        }

        public double Milliseconds { get; private set; }

        public int Dab(in StrewHit center)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int n = Erasing ? EraseAt(center) : Paint(center);
            Milliseconds += sw.Elapsed.TotalMilliseconds;
            return n;
        }

        public int Paint(in StrewHit center)
        {
            if (m_Ended || m_Choices.Count == 0) return 0;
            float r = Mathf.Max(0.01f, m_O.Radius);
            Vector3 n = center.Normal.sqrMagnitude > 1e-12f ? center.Normal.normalized : Vector3.up;
            double expected = Math.Max(0.0, m_O.Density) * Math.PI * r * r;
            int target = (int)Math.Floor(expected) + (m_Rng.NextDouble() < expected - Math.Floor(expected) ? 1 : 0);

            m_Query.Clear();
            m_Set.Query(center.Point, r, n, m_Query);
            int need = target - m_Query.Count;
            if (need <= 0) return 0;

            StrewBrush.Basis(n, out var t1, out var t2);
            var filter = m_O.Filter;
            if (!m_O.LandOnStrewn) filter.Ignore = m_Set.All;
            int attempts = Mathf.Min(need * 8, 4000);
            int placed = 0;

            using (StrewSurface.Focus(new Bounds(center.Point, Vector3.one * (r * 4f))))
            {
                for (int a = 0; a < attempts && placed < need; a++)
                {
                    float rr = r * Mathf.Sqrt((float)m_Rng.NextDouble());
                    float ang = (float)(m_Rng.NextDouble() * Math.PI * 2.0);
                    float yawRoll = (float)m_Rng.NextDouble();
                    float scaleRoll = (float)m_Rng.NextDouble();
                    float tintRoll = (float)m_Rng.NextDouble();
                    double pickRoll = m_Rng.NextDouble();

                    Vector3 p = center.Point + t1 * (Mathf.Cos(ang) * rr) + t2 * (Mathf.Sin(ang) * rr);
                    if (!StrewSurface.Raycast(new Ray(p + n * r, -n), r * 2f, filter, out var h)) continue;
                    float slope = Vector3.Angle(h.Normal, Vector3.up);
                    if (slope < m_O.SlopeMin || slope > m_O.SlopeMax) continue;
                    if (m_O.UseHeight && (h.Point.y < m_O.HeightMin || h.Point.y > m_O.HeightMax)) continue;
                    if (!StrewTerrainLayers.Passes(h, m_O.LayerMode, m_O.Layers, m_O.LayerThreshold, m_O.LayersOnMeshes)) continue;
                    if (m_O.Spacing > 0f && m_Set.AnyWithin(h.Point, m_O.Spacing, n)) continue;

                    var prefab = Pick(pickRoll);
                    var po = new StrewPlaceOptions
                    {
                        AlignToNormal = m_O.AlignToNormal,
                        RestOn = m_O.RestOn,
                        HeightOffset = m_O.HeightOffset,
                        Yaw = m_O.RandomYaw ? yawRoll * 360f - 180f : 0f,
                        Scale = Mathf.Lerp(Mathf.Min(m_O.ScaleMin, m_O.ScaleMax), Mathf.Max(m_O.ScaleMin, m_O.ScaleMax), scaleRoll),
                    };
                    var pose = StrewPlacement.ComputePose(StrewFootprint.Of(prefab), h, po);
                    Color tint = Color.Lerp(m_O.TintA, m_O.TintB, tintRoll);
                    bool applyTint = m_O.Tint && tint != Color.white;
                    var go = StrewPlacement.Place(prefab, pose, Parent(), m_UndoName, applyTint ? (Action<GameObject>)(g => g.AddComponent<StrewTint>().Color = tint) : null);
                    m_Set.Add(go);
                    Created.Add(go);
                    placed++;
                }
            }
            Placed += placed;
            return placed;
        }

        public int EraseAt(in StrewHit center)
        {
            if (m_Ended) return 0;
            Vector3 n = center.Normal.sqrMagnitude > 1e-12f ? center.Normal.normalized : Vector3.up;
            m_Query.Clear();
            m_Set.Query(center.Point, Mathf.Max(0.01f, m_O.Radius), n, m_Query);
            int erased = 0;
            foreach (var go in m_Query)
            {
                if (go == null || (!PrefabUtility.IsOutermostPrefabInstanceRoot(go) && !go.TryGetComponent<StrewStamp>(out _))) continue;
                m_Set.Remove(go);
                Undo.DestroyObjectImmediate(go);
                erased++;
            }
            Erased += erased;
            return erased;
        }

        public void End()
        {
            if (m_Ended) return;
            m_Ended = true;
            Undo.CollapseUndoOperations(m_UndoGroup);
            StrewSurface.MarkDirty();
        }

        GameObject Pick(double roll)
        {
            double x = roll * m_TotalWeight;
            foreach (var c in m_Choices)
            {
                x -= c.Weight;
                if (x < 0.0) return c.Prefab;
            }
            return m_Choices[m_Choices.Count - 1].Prefab;
        }

        Transform Parent()
        {
            var root = StrewPlacement.DefaultParent();
            if (!m_O.Group) return root;
            if (m_Parent != null) return m_Parent;
            string name = StrewBrush.GroupPrefix + m_GroupName;
            if (root != null)
            {
                m_Parent = root.Find(name);
            }
            else
            {
                foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                    if (go.name == name && !PrefabUtility.IsPartOfAnyPrefab(go)) { m_Parent = go.transform; break; }
            }
            if (m_Parent == null)
            {
                var group = new GameObject(name);
                if (root != null) group.transform.SetParent(root, false);
                Undo.RegisterCreatedObjectUndo(group, m_UndoName);
                m_Parent = group.transform;
            }
            return m_Parent;
        }
    }
}
