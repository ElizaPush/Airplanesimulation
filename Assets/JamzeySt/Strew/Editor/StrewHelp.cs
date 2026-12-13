using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JamzeySt.Strew.Editor
{
    public static class StrewHelp
    {
        public static string DocumentationPath => StrewAssets.PathIn("Documentation/Strew Documentation.pdf");

        [MenuItem(StrewInfo.MenuRoot + "Help/Documentation", priority = 100)]
        public static void OpenDocumentation()
        {
            var pdf = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(DocumentationPath);
            if (pdf != null) AssetDatabase.OpenAsset(pdf);
            else EditorUtility.DisplayDialog(StrewInfo.ProductName, "The documentation PDF wasn't found at " + DocumentationPath + ".", "OK");
        }

        [MenuItem(StrewInfo.MenuRoot + "Help/Email Support", priority = 101)]
        public static void EmailSupport()
        {
            string pipeline = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.GetType().Name : "Built-in";
            string body = $"\n\n---\nStrew {StrewInfo.Version}\nUnity {Application.unityVersion}\nPipeline: {pipeline}\nPlatform: {EditorUserBuildSettings.activeBuildTarget}";
            Application.OpenURL($"mailto:{StrewInfo.SupportEmail}?subject={Uri.EscapeDataString("Strew support")}&body={Uri.EscapeDataString(body)}");
        }
    }
}
