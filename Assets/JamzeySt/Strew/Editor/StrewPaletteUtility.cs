using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JamzeySt.Strew.Editor
{
    public static class StrewPaletteUtility
    {
        public const string DefaultFolder = StrewAssets.GeneratedFolder + "/Palettes";

        public static List<GameObject> PrefabsIn(IEnumerable<Object> objects)
        {
            var list = new List<GameObject>();
            if (objects == null) return list;
            foreach (var o in objects)
            {
                if (o is GameObject go && EditorUtility.IsPersistent(go) && PrefabUtility.IsPartOfPrefabAsset(go) && !list.Contains(go))
                    list.Add(go);
                else if (StrewPaletteFolders.IsFolder(o))
                    foreach (var (prefab, _) in StrewPaletteFolders.PrefabsUnder(AssetDatabase.GetAssetPath(o), true, false))
                        if (!list.Contains(prefab)) list.Add(prefab);
            }
            return list;
        }

        public static StrewPalette Create(string path)
        {
            StrewAssets.EnsureFolder(Path.GetDirectoryName(path));
            var palette = ScriptableObject.CreateInstance<StrewPalette>();
            AssetDatabase.CreateAsset(palette, path);
            AssetDatabase.SaveAssets();
            return palette;
        }

        public static StrewPalette CreateDefault()
        {
            StrewAssets.EnsureFolder(DefaultFolder);
            return Create(AssetDatabase.GenerateUniqueAssetPath(DefaultFolder + "/Strew Palette.asset"));
        }

        public static int AddPrefabs(StrewPalette palette, IEnumerable<GameObject> prefabs, string group = "")
        {
            if (palette == null) return 0;
            Undo.RecordObject(palette, "Add to Strew Palette");
            int added = 0;
            foreach (var p in prefabs)
                if (palette.Add(p, group)) added++;
            if (added > 0) Save(palette);
            return added;
        }

        public static bool SetWeight(StrewPalette palette, GameObject prefab, float weight) =>
            Edit(palette, "Set Strew Palette Weight", p => p.SetWeight(prefab, weight));

        public static bool SetGroup(StrewPalette palette, GameObject prefab, string group) =>
            Edit(palette, "Move to Strew Palette Group", p => p.SetGroup(prefab, group));

        public static bool AddGroup(StrewPalette palette, string group) =>
            Edit(palette, "Add Strew Palette Group", p => p.AddGroup(group));

        public static bool RenameGroup(StrewPalette palette, string from, string to)
        {
            bool ok = Edit(palette, "Rename Strew Palette Group", p => p.RenameGroup(from, to));
            var s = StrewSettings.instance;
            if (ok && s.ActivePalette == palette && s.ActiveGroup == from) { s.ActiveGroup = to.Trim(); s.Commit(); }
            return ok;
        }

        public static bool RemoveGroup(StrewPalette palette, string group) =>
            Edit(palette, "Remove Strew Palette Group", p => p.RemoveGroup(group));

        public static string UniqueGroupName(StrewPalette palette, string baseName = "Group")
        {
            for (int i = 1; ; i++)
            {
                string name = baseName + " " + i;
                if (palette == null || !palette.HasGroup(name)) return name;
            }
        }

        static bool Edit(StrewPalette palette, string undoName, System.Func<StrewPalette, bool> change)
        {
            if (palette == null) return false;
            Undo.RecordObject(palette, undoName);
            bool ok = change(palette);
            if (ok) Save(palette);
            return ok;
        }

        public static void RemoveAt(StrewPalette palette, int index)
        {
            if (palette == null) return;
            Undo.RecordObject(palette, "Remove from Strew Palette");
            palette.RemoveAt(index);
            Save(palette);
        }

        public static void Save(StrewPalette palette)
        {
            EditorUtility.SetDirty(palette);
            AssetDatabase.SaveAssetIfDirty(palette);
        }
    }
}
