using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace JamzeySt.Strew.Editor
{
    public static class StrewStamps
    {
        public const string Folder = StrewAssets.GeneratedFolder + "/Stamps";
        public const string PaletteGroup = "Stamps";

        public static bool IsStamp(GameObject prefab) => prefab != null && prefab.TryGetComponent<StrewStamp>(out _);

        public static List<GameObject> Roots(IEnumerable<GameObject> objects)
        {
            var set = new HashSet<GameObject>();
            foreach (var go in objects)
                if (go != null && !EditorUtility.IsPersistent(go)) set.Add(go);
            var list = new List<GameObject>();
            foreach (var go in set)
            {
                bool nested = false;
                for (var t = go.transform.parent; t != null && !nested; t = t.parent) nested = set.Contains(t.gameObject);
                if (!nested) list.Add(go);
            }
            list.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            return list;
        }

        public static string DefaultName(IList<GameObject> roots)
        {
            if (roots == null || roots.Count == 0) return "Stamp";
            var active = Selection.activeGameObject;
            string n = active != null && roots.Contains(active) ? active.name : roots[0].name;
            int cut = n.IndexOf(" (", System.StringComparison.Ordinal);
            if (cut > 0) n = n.Substring(0, cut);
            return n + " Stamp";
        }

        public static string UniquePath(string name)
        {
            StrewAssets.EnsureFolder(Folder);
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            if (string.IsNullOrWhiteSpace(name)) name = "Stamp";
            return AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + name.Trim() + ".prefab");
        }

        struct Saved
        {
            public Transform T;
            public Transform Parent;
            public int Sibling;
            public Vector3 Pos;
            public Quaternion Rot;
            public Vector3 Scale;
        }

        public static GameObject Capture(IList<GameObject> objects, string path, StrewCastFilter filter, out string error)
        {
            error = null;
            var roots = Roots(objects);
            if (roots.Count == 0) { error = "Select the objects to stamp in the Scene first."; return null; }

            var ignore = new HashSet<GameObject>(roots);
            filter.Ignore = ignore;

            var parts = new List<StrewFootprint.Part>();
            Bounds b = default;
            bool any = false;
            foreach (var go in roots)
            {
                StrewFootprint.CollectParts(go, parts);
                if (parts.Count > 0)
                {
                    var pb = StrewFootprint.BoundsOf(parts);
                    if (!any) { b = pb; any = true; } else b.Encapsulate(pb);
                }
                if (!any) { b = new Bounds(go.transform.position, Vector3.zero); any = true; } else b.Encapsulate(go.transform.position);
            }

            float top = b.max.y + 1f;
            float reach = b.size.y + 50f;
            var pivot = new Vector3(b.center.x, b.min.y, b.center.z);
            if (StrewSurface.Raycast(new Ray(new Vector3(b.center.x, top, b.center.z), Vector3.down), reach, filter, out var ch)) pivot.y = ch.Point.y;

            var scene = roots[0].scene;
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            if (scene.IsValid()) SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = pivot;

            var saved = new List<Saved>();
            var pieceData = new List<StrewStamp.Piece>();
            var siblings = new Dictionary<GameObject, int>();
            foreach (var go in roots) siblings[go] = go.transform.GetSiblingIndex();
            GameObject asset = null;
            try
            {
                foreach (var go in roots)
                {
                    var t = go.transform;
                    var p = t.position;
                    var piece = new StrewStamp.Piece { Lift = p.y - pivot.y, Normal = Vector3.up };
                    if (StrewSurface.Raycast(new Ray(new Vector3(p.x, top, p.z), Vector3.down), reach, filter, out var h))
                    {
                        piece.Lift = p.y - h.Point.y;
                        piece.Normal = h.Normal;
                    }

                    Transform child;
                    bool inside = PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go);
                    if (inside)
                    {
                        GameObject clone;
                        var src = PrefabUtility.IsAnyPrefabInstanceRoot(go) ? PrefabUtility.GetCorrespondingObjectFromSource(go) : null;
                        if (src != null) clone = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
                        else { clone = Object.Instantiate(go, root.transform); clone.name = go.name; }
                        child = clone.transform;
                        child.SetPositionAndRotation(t.position, t.rotation);
                        child.localScale = t.lossyScale;
                    }
                    else
                    {
                        saved.Add(new Saved { T = t, Parent = t.parent, Sibling = siblings[go], Pos = t.localPosition, Rot = t.localRotation, Scale = t.localScale });
                        t.SetParent(root.transform, true);
                        child = t;
                    }
                    piece.Target = child;
                    pieceData.Add(piece);
                }

                var stamp = root.AddComponent<StrewStamp>();
                stamp.Pieces = pieceData;
                float radius = 0f;
                foreach (var go in roots)
                {
                    StrewFootprint.CollectParts(go, parts);
                    var pb = parts.Count > 0 ? StrewFootprint.BoundsOf(parts) : new Bounds(go.transform.position, Vector3.zero);
                    for (int i = 0; i < 4; i++)
                    {
                        var c = new Vector3((i & 1) == 0 ? pb.min.x : pb.max.x, 0f, (i & 2) == 0 ? pb.min.z : pb.max.z);
                        radius = Mathf.Max(radius, Vector2.Distance(new Vector2(c.x, c.z), new Vector2(pivot.x, pivot.z)));
                    }
                }
                stamp.Radius = Mathf.Max(0.1f, radius);
                stamp.Height = Mathf.Max(0.1f, b.max.y - pivot.y);

                root.transform.position = Vector3.zero;
                StrewAssets.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
                asset = PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
                if (!ok || asset == null) { error = "Unity could not save the stamp prefab."; asset = null; }
            }
            finally
            {
                for (int i = saved.Count - 1; i >= 0; i--)
                {
                    var sv = saved[i];
                    if (sv.T == null) continue;
                    sv.T.SetParent(sv.Parent, false);
                    if (sv.Parent == null && scene.IsValid() && sv.T.gameObject.scene != scene) SceneManager.MoveGameObjectToScene(sv.T.gameObject, scene);
                    sv.T.localPosition = sv.Pos;
                    sv.T.localRotation = sv.Rot;
                    sv.T.localScale = sv.Scale;
                }
                saved.Sort((x, y) => x.Sibling.CompareTo(y.Sibling));
                foreach (var sv in saved)
                    if (sv.T != null) sv.T.SetSiblingIndex(sv.Sibling);
                Object.DestroyImmediate(root);
            }
            return asset;
        }

        public static GameObject CaptureSelection(string name = null, bool addToPalette = true)
        {
            var roots = Roots(Selection.gameObjects);
            var s = StrewSettings.instance;
            var path = UniquePath(string.IsNullOrWhiteSpace(name) ? DefaultName(roots) : name);
            var asset = Capture(roots, path, s.ToFilter(), out var error);
            if (asset == null)
            {
                StrewFeedback.Warn(error ?? "Could not make a stamp");
                return null;
            }
            if (addToPalette)
            {
                var pal = s.ActivePalette;
                if (pal == null)
                {
                    pal = StrewPaletteUtility.CreateDefault();
                    s.ActivePalette = pal;
                }
                StrewPaletteUtility.AddPrefabs(pal, new[] { asset }, PaletteGroup);
            }
            s.ActivePrefab = asset;
            s.Commit();
            StrewFeedback.Done($"Stamp saved: {asset.name}, {roots.Count} piece{(roots.Count == 1 ? "" : "s")}", false);
            return asset;
        }

        [MenuItem(StrewInfo.MenuRoot + "Stamp From Selection", priority = 40)]
        static void CaptureMenu() => CaptureSelection();

        [MenuItem(StrewInfo.MenuRoot + "Stamp From Selection", true)]
        static bool CaptureMenuValid() => Roots(Selection.gameObjects).Count > 0;

        [MenuItem("GameObject/Strew/Save Selection as Stamp", false, 30)]
        static void CaptureContext(MenuCommand cmd)
        {
            if (cmd.context != null && Selection.gameObjects.Length > 1 && cmd.context != Selection.gameObjects[0]) return;
            CaptureSelection();
        }

        public static List<GameObject> InProject()
        {
            var list = new List<GameObject>();
            var seen = new HashSet<GameObject>();
            if (AssetDatabase.IsValidFolder(Folder))
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (IsStamp(go) && seen.Add(go)) list.Add(go);
                }
            var pal = StrewSettings.instance.ActivePalette;
            if (pal != null)
                foreach (var e in pal.Entries)
                    if (IsStamp(e.Prefab) && seen.Add(e.Prefab)) list.Add(e.Prefab);
            return list;
        }

        public static void Edit(GameObject prefab, string undo, System.Action<StrewStamp> change)
        {
            if (prefab == null || !prefab.TryGetComponent(out StrewStamp st)) return;
            if (s_SavePending != null && s_SavePending != prefab) FlushEdits();
            Undo.RecordObject(st, undo);
            change(st);
            EditorUtility.SetDirty(st);
            if (s_SavePending == null) EditorApplication.update += SaveLater;
            s_SavePending = prefab;
            s_SaveAt = EditorApplication.timeSinceStartup + 0.6;
        }

        static GameObject s_SavePending;
        static double s_SaveAt;

        public static void FlushEdits()
        {
            if (s_SavePending == null) return;
            EditorApplication.update -= SaveLater;
            var p = s_SavePending;
            s_SavePending = null;
            if (p != null) AssetDatabase.SaveAssetIfDirty(p);
        }

        static void SaveLater()
        {
            if (EditorApplication.timeSinceStartup >= s_SaveAt || GUIUtility.hotControl == 0 && EditorApplication.timeSinceStartup >= s_SaveAt - 0.4) FlushEdits();
        }

        public static void Land(GameObject go, GameObject prefab)
        {
            if (go == null || !IsStamp(prefab) || !go.TryGetComponent(out StrewStamp stamp)) return;
            var src = prefab.GetComponent<StrewStamp>();
            var root = go.transform;
            var p = root.position;
            uint hash = (uint)(Mathf.RoundToInt(p.x * 100f) * 73856093) ^ (uint)(Mathf.RoundToInt(p.y * 100f) * 19349663) ^ (uint)(Mathf.RoundToInt(p.z * 100f) * 83492791);
            var rng = new System.Random((int)(hash & 0x7fffffff));

            bool linked = src.KeepLinked;
            if (!linked && PrefabUtility.IsOutermostPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            if (!linked) stamp.Source = prefab;

            var pieces = stamp.Pieces;
            if (!linked && src.DropOut > 0f && pieces.Count > 1)
            {
                var drop = new List<StrewStamp.Piece>();
                foreach (var pc in pieces)
                    if (pc != null && pc.Target != null && rng.NextDouble() < src.DropOut) drop.Add(pc);
                if (drop.Count >= stamp.LivePieces) drop.RemoveAt(rng.Next(drop.Count));
                foreach (var pc in drop)
                {
                    Object.DestroyImmediate(pc.Target.gameObject);
                    pc.Target = null;
                }
            }

            Vector3 up = root.up;
            float scale = Mathf.Abs(root.lossyScale.y);
            bool floorish = up.y >= StrewPlacement.FloorMinUp;
            var filter = StrewSettings.instance.ToFilter(new[] { go });
            float reach = (src.Height + src.Radius + 2f) * Mathf.Max(1f, scale);

            foreach (var pc in pieces)
            {
                if (pc == null || pc.Target == null) continue;
                var t = pc.Target;
                float turn = (float)(rng.NextDouble() * 2.0 - 1.0) * src.PieceTurn;
                float size = 1f + (float)(rng.NextDouble() * 2.0 - 1.0) * src.PieceScale;
                if (src.PieceTurn > 0f) t.rotation = Quaternion.AngleAxis(turn, up) * t.rotation;
                if (src.PieceScale > 0f) t.localScale *= Mathf.Max(0.05f, size);

                if (src.Conform && floorish)
                {
                    var origin = t.position + up * reach;
                    if (StrewSurface.Raycast(new Ray(origin, -up), reach * 2f, filter, out var h))
                    {
                        Vector3 lift = up * (pc.Lift * scale);
                        if (src.Tilt)
                        {
                            var was = root.rotation * (pc.Normal.sqrMagnitude > 1e-6f ? pc.Normal.normalized : Vector3.up);
                            var tilt = Quaternion.FromToRotation(was, h.Normal);
                            t.rotation = tilt * t.rotation;
                            lift = tilt * lift;
                        }
                        t.position = h.Point + lift;
                    }
                }
                if (linked && PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
        }

        public static void CollectCopies(GameObject prefab, StrewInstanceSet set)
        {
            if (!IsStamp(prefab)) return;
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            var found = stage != null ? stage.FindComponentsOfType<StrewStamp>() : Object.FindObjectsByType<StrewStamp>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var st in found)
                if (st != null && st.Source == prefab && !EditorUtility.IsPersistent(st)) set.Add(st.gameObject);
        }
    }
}
