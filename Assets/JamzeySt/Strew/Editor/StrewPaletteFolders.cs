using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JamzeySt.Strew.Editor
{
    public struct StrewSyncResult
    {
        public int Added;
        public int Removed;
        public int Regrouped;
        public bool Changed => Added + Removed + Regrouped > 0;
        public override string ToString() => $"+{Added}  −{Removed}  ↔{Regrouped}";
    }

    public static class StrewPaletteFolders
    {
        public static string FolderOf(StrewPalette p)
        {
            if (p == null || !p.HasFolder) return "";
            var path = AssetDatabase.GUIDToAssetPath(p.FolderGuid);
            return AssetDatabase.IsValidFolder(path) ? path : "";
        }

        public static bool IsFolder(Object o) => o != null && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(o));

        public static string ToProjectPath(string absolute)
        {
            if (string.IsNullOrEmpty(absolute)) return "";
            absolute = absolute.Replace('\\', '/').TrimEnd('/');
            var data = Application.dataPath.Replace('\\', '/');
            if (absolute == data) return "Assets";
            if (absolute.StartsWith(data + "/", System.StringComparison.OrdinalIgnoreCase)) return "Assets" + absolute.Substring(data.Length);
            return "";
        }

        public static string GroupFor(string folder, string assetPath)
        {
            var dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            if (dir.Length <= folder.Length) return "";
            var rel = dir.Substring(folder.Length).TrimStart('/');
            int slash = rel.IndexOf('/');
            return slash < 0 ? rel : rel.Substring(0, slash);
        }

        public static List<(GameObject prefab, string group)> PrefabsUnder(string folder, bool subfolders, bool groups)
        {
            var list = new List<(GameObject, string)>();
            if (!AssetDatabase.IsValidFolder(folder)) return list;
            var paths = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)) continue;
                var dir = Path.GetDirectoryName(path).Replace('\\', '/');
                if (!subfolders && dir != folder) continue;
                if (!paths.Contains(path)) paths.Add(path);
            }
            paths.Sort(System.StringComparer.OrdinalIgnoreCase);
            foreach (var path in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go != null) list.Add((go, groups ? GroupFor(folder, path) : ""));
            }
            return list;
        }

        public static StrewSyncResult Sync(StrewPalette palette)
        {
            var r = new StrewSyncResult();
            var folder = FolderOf(palette);
            if (folder.Length == 0) return r;
            var found = PrefabsUnder(folder, palette.IncludeSubfolders, palette.SubfoldersAsGroups);
            var want = new Dictionary<GameObject, string>();
            foreach (var (prefab, group) in found) want[prefab] = group;

            Undo.RecordObject(palette, "Sync Strew Palette");
            r.Removed = palette.RemoveWhere(e => e.Linked && (e.Prefab == null || !want.ContainsKey(e.Prefab)));
            foreach (var e in palette.Entries)
            {
                if (e.Prefab == null || !want.TryGetValue(e.Prefab, out var g)) continue;
                if (!e.Linked) continue;
                if (palette.SubfoldersAsGroups && e.GroupName != g)
                {
                    palette.SetGroup(e.Prefab, g);
                    r.Regrouped++;
                }
            }
            foreach (var (prefab, group) in found)
                if (palette.Add(prefab, group, true)) r.Added++;
            if (r.Changed) StrewPaletteUtility.Save(palette);
            return r;
        }

        public static void Link(StrewPalette palette, string folder)
        {
            if (palette == null) return;
            Undo.RecordObject(palette, "Link Strew Palette to Folder");
            palette.FolderGuid = AssetDatabase.IsValidFolder(folder) ? AssetDatabase.AssetPathToGUID(folder) : "";
            StrewPaletteUtility.Save(palette);
        }

        public static void Unlink(StrewPalette palette)
        {
            if (palette == null) return;
            Undo.RecordObject(palette, "Unlink Strew Palette");
            palette.FolderGuid = "";
            foreach (var e in palette.Entries) e.Linked = false;
            StrewPaletteUtility.Save(palette);
        }

        public static void SetOptions(StrewPalette palette, bool subfolders, bool groups, bool auto)
        {
            if (palette == null) return;
            Undo.RecordObject(palette, "Strew Palette Folder Options");
            palette.IncludeSubfolders = subfolders;
            palette.SubfoldersAsGroups = groups;
            palette.AutoSync = auto;
            StrewPaletteUtility.Save(palette);
            Sync(palette);
        }

        public static StrewPalette CreateFromFolder(string folder, bool subfolders = true, bool groups = true)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            StrewAssets.EnsureFolder(StrewPaletteUtility.DefaultFolder);
            var name = Path.GetFileName(folder.TrimEnd('/'));
            if (folder == "Assets") name = "Project";
            var palette = StrewPaletteUtility.Create(AssetDatabase.GenerateUniqueAssetPath(StrewPaletteUtility.DefaultFolder + "/" + name + " Palette.asset"));
            palette.IncludeSubfolders = subfolders;
            palette.SubfoldersAsGroups = groups;
            palette.FolderGuid = AssetDatabase.AssetPathToGUID(folder);
            StrewPaletteUtility.Save(palette);
            Sync(palette);
            return palette;
        }

        public static StrewPalette CreateFromFolderAndUse(string folder)
        {
            var p = CreateFromFolder(folder);
            if (p == null) { StrewFeedback.Warn("Pick a folder inside Assets"); return null; }
            var s = StrewSettings.instance;
            s.ActivePalette = p;
            s.ActiveGroup = "";
            s.Commit();
            StrewFeedback.Done($"{p.name}: {p.Count} prefab{(p.Count == 1 ? "" : "s")} from {folder}, kept in sync", false);
            return p;
        }

        public static string PickFolder(string title)
        {
            var abs = EditorUtility.OpenFolderPanel(title, Application.dataPath, "");
            var rel = ToProjectPath(abs);
            if (!string.IsNullOrEmpty(abs) && rel.Length == 0) StrewFeedback.Warn("Pick a folder inside this project's Assets folder");
            return rel;
        }

        public static string SelectedFolder()
        {
            foreach (var o in Selection.GetFiltered<Object>(SelectionMode.Assets))
                if (IsFolder(o)) return AssetDatabase.GetAssetPath(o);
            return "";
        }

        [MenuItem("Assets/Create/Strew/Palette From Folder", false, 1)]
        static void CreateMenu()
        {
            var folder = SelectedFolder();
            if (folder.Length > 0) CreateFromFolderAndUse(folder);
        }

        [MenuItem("Assets/Create/Strew/Palette From Folder", true)]
        static bool CreateMenuValid() => SelectedFolder().Length > 0;

        public static List<StrewPalette> LinkedPalettes()
        {
            var list = new List<StrewPalette>();
            foreach (var guid in AssetDatabase.FindAssets("t:StrewPalette"))
            {
                var p = AssetDatabase.LoadAssetAtPath<StrewPalette>(AssetDatabase.GUIDToAssetPath(guid));
                if (p != null && p.HasFolder) list.Add(p);
            }
            return list;
        }

        public static List<StrewPalette> HandleChanged(IEnumerable<string> paths)
        {
            var synced = new List<StrewPalette>();
            var changed = new List<string>();
            foreach (var p in paths)
                if (!string.IsNullOrEmpty(p) && (p.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase) || AssetDatabase.IsValidFolder(p) || !Path.HasExtension(p)))
                    changed.Add(p.Replace('\\', '/'));
            if (changed.Count == 0) return synced;
            foreach (var pal in LinkedPalettes())
            {
                if (!pal.AutoSync) continue;
                var folder = FolderOf(pal);
                if (folder.Length == 0) continue;
                bool hit = false;
                foreach (var c in changed)
                    if (c.StartsWith(folder + "/", System.StringComparison.OrdinalIgnoreCase) || c == folder) { hit = true; break; }
                bool dangling = false;
                if (!hit)
                    foreach (var e in pal.Entries)
                        if (e.Linked && e.Prefab == null) { dangling = true; break; }
                if ((hit || dangling) && Sync(pal).Changed) synced.Add(pal);
            }
            return synced;
        }

        sealed class Watcher : AssetPostprocessor
        {
            static readonly List<string> s_Pending = new List<string>();
            static bool s_Scheduled;

            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                bool any = false;
                foreach (var arr in new[] { imported, deleted, moved, movedFrom })
                    foreach (var p in arr)
                        if (p.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase) || !Path.HasExtension(p)) { s_Pending.Add(p); any = true; }
                if (!any || s_Scheduled) return;
                s_Scheduled = true;
                EditorApplication.delayCall += () =>
                {
                    s_Scheduled = false;
                    var paths = s_Pending.ToArray();
                    s_Pending.Clear();
                    try
                    {
                        var synced = HandleChanged(paths);
                        if (synced.Count > 0) StrewFeedback.Post($"Synced {string.Join(", ", synced.ConvertAll(x => x.name))} with {(synced.Count == 1 ? "its folder" : "their folders")}", StrewMessageKind.Info, false);
                    }
                    catch (System.Exception ex) { Debug.LogException(ex); }
                };
            }
        }
    }
}
