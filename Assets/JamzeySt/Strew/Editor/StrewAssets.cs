using System.IO;
using UnityEditor;

namespace JamzeySt.Strew.Editor
{
    public static class StrewAssets
    {
        public const string GeneratedFolder = "Assets/Strew Generated";

        static string s_Root;

        static StrewAssets()
        {
            EditorApplication.projectChanged += () => s_Root = null;
        }

        public static string Root
        {
            get
            {
                if (s_Root != null && AssetDatabase.IsValidFolder(s_Root)) return s_Root;
                s_Root = Find();
                return s_Root;
            }
        }

        static string Find()
        {
            {
                foreach (var guid in AssetDatabase.FindAssets("JamzeySt.Strew.Runtime t:AssemblyDefinitionAsset"))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(path) != "JamzeySt.Strew.Runtime") continue;
                    return Path.GetDirectoryName(Path.GetDirectoryName(path)).Replace('\\', '/');
                }
                return "Assets/JamzeySt/Strew";
            }
        }

        public static string PathIn(string relative) => Root + "/" + relative;

        public static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
