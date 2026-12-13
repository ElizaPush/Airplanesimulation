using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    public sealed class StrewReplaceOptions
    {
        public bool KeepRotation = true;
        public bool KeepScale = true;
        public bool RestOnOldBottom;
        public bool KeepName;
    }

    public struct StrewReplaceResult
    {
        public int Replaced;
        public int Skipped;
        public int Locked;
        public List<GameObject> Created;
    }

    public static class StrewReplace
    {
        public static bool IsLocked(GameObject go)
        {
            if (go == null || EditorUtility.IsPersistent(go)) return true;
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot == go) return true;
            return PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go) && !PrefabUtility.IsAddedGameObjectOverride(go);
        }

        public static StrewReplaceResult ReplaceWith(IList<Transform> targets, GameObject prefab, StrewReplaceOptions o) =>
            Replace(targets, (_, __) => prefab, o, "Strew Replace");

        public static StrewReplaceResult Randomize(IList<Transform> targets, IList<StrewChoice> choices, int seed, StrewReplaceOptions o)
        {
            var pool = new List<StrewChoice>();
            float total = 0f;
            foreach (var c in choices)
                if (c.Prefab != null && c.Weight > 0f) { pool.Add(c); total += c.Weight; }
            var rng = new System.Random(seed);
            return Replace(targets, (_, __) =>
            {
                if (pool.Count == 0) return null;
                double x = rng.NextDouble() * total;
                foreach (var c in pool)
                {
                    x -= c.Weight;
                    if (x < 0.0) return c.Prefab;
                }
                return pool[pool.Count - 1].Prefab;
            }, o, "Strew Randomize");
        }

        public static StrewReplaceResult Replace(IList<Transform> targets, Func<int, Transform, GameObject> pick, StrewReplaceOptions o, string undoName)
        {
            var result = new StrewReplaceResult { Created = new List<GameObject>() };
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(undoName);
            int group = Undo.GetCurrentGroup();

            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null) continue;
                var go = t.gameObject;
                if (IsLocked(go)) { result.Locked++; continue; }
                var prefab = pick(i, t);
                bool isInstance = PrefabUtility.IsOutermostPrefabInstanceRoot(go);
                var oldSource = isInstance ? PrefabUtility.GetCorrespondingObjectFromSource(go) : null;
                if (prefab == null || prefab == oldSource || !PrefabUtility.IsPartOfPrefabAsset(prefab)) { result.Skipped++; continue; }

                var parent = t.parent;
                int sibling = t.GetSiblingIndex();
                float oldBottom = o.RestOnOldBottom ? StrewBounds.LowestY(t) : 0f;

                var created = parent != null
                    ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)
                    : (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.scene);
                var nt = created.transform;
                nt.SetSiblingIndex(sibling);
                nt.position = t.position;
                if (o.KeepRotation) nt.rotation = t.rotation;
                if (o.KeepScale)
                {
                    var factor = oldSource != null ? Divide(t.localScale, oldSource.transform.localScale) : t.localScale;
                    nt.localScale = Vector3.Scale(prefab.transform.localScale, factor);
                }
                if (o.RestOnOldBottom) nt.position += Vector3.up * (oldBottom - StrewBounds.LowestY(nt));
                if (o.KeepName) created.name = go.name;
                Undo.RegisterCreatedObjectUndo(created, undoName);

                if (isInstance)
                {
                    var added = new List<Transform>();
                    foreach (Transform child in t)
                        if (PrefabUtility.IsAddedGameObjectOverride(child.gameObject)) added.Add(child);
                    foreach (var child in added) Undo.SetTransformParent(child, nt, undoName);
                }

                Undo.DestroyObjectImmediate(go);
                result.Created.Add(created);
                result.Replaced++;
            }

            Undo.CollapseUndoOperations(group);
            StrewSurface.MarkDirty();
            return result;
        }

        static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(
            Mathf.Approximately(b.x, 0f) ? a.x : a.x / b.x,
            Mathf.Approximately(b.y, 0f) ? a.y : a.y / b.y,
            Mathf.Approximately(b.z, 0f) ? a.z : a.z / b.z);
    }
}
