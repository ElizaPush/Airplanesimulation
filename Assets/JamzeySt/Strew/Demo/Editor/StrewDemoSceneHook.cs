using System;
using JamzeySt.Strew.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace JamzeySt.Strew.Demo.Editor
{
    [InitializeOnLoad]
    public static class StrewDemoSceneHook
    {
        const string UrpLit = "Universal Render Pipeline/Lit";
        const string Standard = "Standard";

        static StrewDemoSceneHook()
        {
            EditorSceneManager.sceneOpened += OnOpened;
        }

        static void OnOpened(Scene scene, OpenSceneMode mode)
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            FixMaterials(scene);
            if (mode != OpenSceneMode.Single) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                var info = root.GetComponentInChildren<StrewDemoInfo>(true);
                if (info == null || !info.SetUpOnOpen) continue;
                var i = info;
                EditorApplication.delayCall += () => { if (i != null) Apply(i, true); };
                return;
            }
        }

        public static void Apply(StrewDemoInfo info, bool frame)
        {
            var s = StrewSettings.instance;
            if (info.Palette != null) s.ActivePalette = info.Palette;
            s.ActiveGroup = info.Group ?? "";
            if (info.Prefab != null) s.ActivePrefab = info.Prefab;
            s.Commit();
            if (frame)
            {
                var view = SceneView.lastActiveSceneView;
                if (view != null) view.LookAt(info.ViewPivot, Quaternion.Euler(info.ViewEuler), info.ViewSize, false, false);
            }
            var w = StrewWindow.Open();
            if (Enum.TryParse(info.Mode, out StrewMode m)) w.ShowMode(m);
            StrewFeedback.Post($"{info.Title}: palette and tab set up for this scene", StrewMessageKind.Info, false);
        }

        static bool IsDemoMaterial(string path) => path.Replace('\\', '/').Contains("/Strew/Demo/Materials/");
        static string TargetShader => GraphicsSettings.currentRenderPipeline == null ? Standard : UrpLit;

        [MenuItem(StrewInfo.MenuRoot + "Demo/Fix Demo Materials For Current Pipeline", false, 200)]
        public static int FixAll()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (IsDemoMaterial(path) && Fix(AssetDatabase.LoadAssetAtPath<Material>(path))) n++;
            }
            if (n > 0) { AssetDatabase.SaveAssets(); Debug.Log($"Strew: {n} demo material(s) switched to {TargetShader}."); }
            return n;
        }

        static void FixMaterials(Scene scene)
        {
            if (!scene.path.Replace('\\', '/').Contains("/Strew/Demo/")) return;
            int n = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m != null && IsDemoMaterial(AssetDatabase.GetAssetPath(m)) && Fix(m)) n++;
            if (n > 0) { AssetDatabase.SaveAssets(); Debug.Log($"Strew: switched {n} demo material(s) to {TargetShader} for this render pipeline."); }
            var rp = GraphicsSettings.currentRenderPipeline;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Terrain>(true))
                {
                    var m = t.materialTemplate;
                    bool broken = m == null || m.shader == null || m.shader.name.StartsWith("Hidden/InternalErrorShader");
                    if (rp == null && m != null && (broken || !m.shader.isSupported)) t.materialTemplate = null;
                    else if (rp != null && broken && rp.defaultTerrainMaterial != null) t.materialTemplate = rp.defaultTerrainMaterial;
                }
        }

        public static bool Fix(Material m)
        {
            if (m == null) return false;
            string target = TargetShader;
            string current = m.shader != null ? m.shader.name : "";
            if (current == target) return false;
            if (current != UrpLit && current != Standard && !current.StartsWith("Hidden/InternalErrorShader")) return false;
            var shader = Shader.Find(target);
            if (shader == null) return false;
            Color color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            float smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.3f;
            float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            Color emission = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            bool emissive = m.IsKeywordEnabled("_EMISSION");
            Texture tex = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            Undo.RecordObject(m, "Fix Strew Demo Material");
            m.shader = shader;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            if (emissive) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
            if (tex != null)
                foreach (var name in new[] { "_BaseMap", "_MainTex" })
                    if (m.HasProperty(name)) m.SetTexture(name, tex);
            EditorUtility.SetDirty(m);
            return true;
        }
    }

    [CustomEditor(typeof(StrewDemoInfo))]
    sealed class StrewDemoInfoEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var info = (StrewDemoInfo)target;
            EditorGUILayout.LabelField(info.Title, EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(info.Steps)) EditorGUILayout.HelpBox(info.Steps, MessageType.None);
            if (GUILayout.Button("Set up the Strew window for this scene", GUILayout.Height(26f))) StrewDemoSceneHook.Apply(info, true);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }
    }
}
