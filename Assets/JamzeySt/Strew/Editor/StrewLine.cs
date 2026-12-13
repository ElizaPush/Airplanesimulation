using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JamzeySt.Strew.Editor
{
    public enum StrewLinePick { ActivePrefab, Random, InOrder }

    public sealed class StrewLineOptions
    {
        public bool UseCount;
        public float Spacing = 2f;
        public int Count = 10;
        public bool Smooth = true;
        public bool Closed;
        public StrewLinePick Pick = StrewLinePick.Random;
        public bool FaceAlong = true;
        public bool AlignToSurface;
        public bool Ground = true;
        public float Turn;
        public float YawJitter;
        public float ScaleMin = 1f;
        public float ScaleMax = 1f;
        public StrewRestOn RestOn = StrewRestOn.BoundsBottom;
        public float HeightOffset;
        public bool Group = true;
        public StrewCastFilter Filter = StrewCastFilter.Default;
    }

    public struct StrewLineSample
    {
        public Vector3 Point;
        public Vector3 Tangent;
    }

    public struct StrewLineItem
    {
        public GameObject Prefab;
        public StrewPose Pose;
    }

    public static class StrewLine
    {
        public const int SmoothSegments = 16;
        public const int MaxObjects = 2000;

        public static List<Vector3> Smooth(IList<Vector3> p, bool closed, int segments = SmoothSegments)
        {
            var result = new List<Vector3>();
            if (p == null || p.Count == 0) return result;
            int n = p.Count;
            if (n < 3)
            {
                result.AddRange(p);
                if (closed && n > 1) result.Add(p[0]);
                return result;
            }
            int spans = closed ? n : n - 1;
            for (int i = 0; i < spans; i++)
            {
                Vector3 p0 = At(p, i - 1, closed), p1 = At(p, i, closed), p2 = At(p, i + 1, closed), p3 = At(p, i + 2, closed);
                for (int k = 0; k < segments; k++)
                {
                    float t = k / (float)segments;
                    result.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }
            result.Add(closed ? p[0] : p[n - 1]);
            return result;
        }

        static Vector3 At(IList<Vector3> p, int i, bool closed)
        {
            int n = p.Count;
            if (closed) return p[((i % n) + n) % n];
            return p[Mathf.Clamp(i, 0, n - 1)];
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        public static List<Vector3> Polyline(IList<Vector3> points, bool smooth, bool closed)
        {
            if (points == null) return new List<Vector3>();
            if (smooth) return Smooth(points, closed);
            var list = new List<Vector3>(points);
            if (closed && list.Count > 2) list.Add(list[0]);
            return list;
        }

        public static float Length(IList<Vector3> poly)
        {
            float l = 0f;
            for (int i = 1; i < poly.Count; i++) l += Vector3.Distance(poly[i - 1], poly[i]);
            return l;
        }

        public static List<StrewLineSample> Resample(IList<Vector3> poly, bool closed, bool useCount, float spacing, int count)
        {
            var samples = new List<StrewLineSample>();
            if (poly == null || poly.Count < 2) return samples;
            var cum = new float[poly.Count];
            for (int i = 1; i < poly.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(poly[i - 1], poly[i]);
            float total = cum[poly.Count - 1];
            if (total < 1e-4f) return samples;

            var at = new List<float>();
            if (useCount)
            {
                int n = Mathf.Clamp(count, 1, MaxObjects);
                if (closed) for (int i = 0; i < n; i++) at.Add(total * i / n);
                else if (n == 1) at.Add(0f);
                else for (int i = 0; i < n; i++) at.Add(total * i / (n - 1));
            }
            else
            {
                float step = Mathf.Max(0.05f, spacing);
                if (closed)
                {
                    int n = Mathf.Clamp(Mathf.Max(1, Mathf.RoundToInt(total / step)), 1, MaxObjects);
                    for (int i = 0; i < n; i++) at.Add(total * i / n);
                }
                else
                {
                    int n = Mathf.Min(MaxObjects, Mathf.FloorToInt(total / step + 1e-4f) + 1);
                    for (int i = 0; i < n; i++) at.Add(i * step);
                }
            }

            int k = 0;
            foreach (float s in at)
            {
                while (k < poly.Count - 2 && s > cum[k + 1]) k++;
                float len = cum[k + 1] - cum[k];
                float u = len > 1e-6f ? Mathf.Clamp01((s - cum[k]) / len) : 0f;
                samples.Add(new StrewLineSample { Point = Vector3.Lerp(poly[k], poly[k + 1], u), Tangent = (poly[k + 1] - poly[k]).normalized });
            }
            return samples;
        }

        public static List<StrewLineItem> Plan(IList<StrewLineSample> samples, IList<StrewChoice> choices, GameObject active, StrewLineOptions o, int seed)
        {
            var items = new List<StrewLineItem>();
            var pool = new List<StrewChoice>();
            float total = 0f;
            if (choices != null)
                foreach (var c in choices)
                    if (c.Prefab != null && c.Weight > 0f) { pool.Add(c); total += c.Weight; }
            if (o.Pick == StrewLinePick.ActivePrefab || pool.Count == 0)
            {
                pool.Clear();
                total = 0f;
                if (active != null) { pool.Add(new StrewChoice { Prefab = active, Weight = 1f }); total = 1f; }
            }
            if (pool.Count == 0 || samples == null) return items;

            var rng = new System.Random(seed);
            float lift = 50f;
            for (int i = 0; i < samples.Count; i++)
            {
                var sm = samples[i];
                double pickRoll = rng.NextDouble();
                float jitterRoll = (float)rng.NextDouble();
                float scaleRoll = (float)rng.NextDouble();

                GameObject prefab;
                if (o.Pick == StrewLinePick.InOrder) prefab = pool[i % pool.Count].Prefab;
                else
                {
                    double x = pickRoll * total;
                    prefab = pool[pool.Count - 1].Prefab;
                    foreach (var c in pool)
                    {
                        x -= c.Weight;
                        if (x < 0.0) { prefab = c.Prefab; break; }
                    }
                }

                var hit = new StrewHit { Point = sm.Point, Normal = Vector3.up };
                if (o.Ground && StrewSurface.Raycast(new Ray(sm.Point + Vector3.up * lift, Vector3.down), lift * 2f, o.Filter, out var h)) hit = h;

                float yaw = o.Turn + (jitterRoll * 2f - 1f) * o.YawJitter;
                if (o.FaceAlong)
                {
                    var flat = new Vector3(sm.Tangent.x, 0f, sm.Tangent.z);
                    if (flat.sqrMagnitude > 1e-8f) yaw += Vector3.SignedAngle(Vector3.forward, flat, Vector3.up);
                }
                var po = new StrewPlaceOptions
                {
                    AlignToNormal = o.AlignToSurface,
                    RestOn = o.RestOn,
                    HeightOffset = o.HeightOffset,
                    Yaw = yaw,
                    Scale = Mathf.Lerp(Mathf.Min(o.ScaleMin, o.ScaleMax), Mathf.Max(o.ScaleMin, o.ScaleMax), scaleRoll),
                    Mount = StrewMountMode.Floor,
                };
                items.Add(new StrewLineItem { Prefab = prefab, Pose = StrewPlacement.ComputePose(StrewFootprint.Of(prefab), hit, po) });
            }
            return items;
        }

        public static List<GameObject> Build(IList<StrewLineItem> items, bool group, string groupName = "Line")
        {
            var created = new List<GameObject>();
            if (items == null || items.Count == 0) return created;
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Strew Line");
            int undoGroup = Undo.GetCurrentGroup();
            Transform parent = StrewPlacement.DefaultParent();
            if (group)
            {
                var g = new GameObject(StrewBrush.GroupPrefix + groupName);
                if (parent != null) g.transform.SetParent(parent, false);
                else SceneManager.MoveGameObjectToScene(g, SceneManager.GetActiveScene());
                Undo.RegisterCreatedObjectUndo(g, "Strew Line");
                parent = g.transform;
            }
            foreach (var it in items)
            {
                var go = StrewPlacement.Place(it.Prefab, it.Pose, parent, "Strew Line");
                if (go != null) created.Add(go);
            }
            Undo.CollapseUndoOperations(undoGroup);
            StrewSurface.MarkDirty();
            return created;
        }
    }
}
