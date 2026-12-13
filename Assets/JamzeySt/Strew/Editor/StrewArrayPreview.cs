using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    [InitializeOnLoad]
    public static class StrewArrayPreview
    {
        public const int MaxGhosts = 400;
        static bool s_On;
        static readonly List<StrewFootprint.Part> s_Parts = new List<StrewFootprint.Part>();
        static readonly List<StrewFootprint.Part> s_Tmp = new List<StrewFootprint.Part>();

        public static int Seed = 1;
        public static List<Matrix4x4> Current { get; private set; } = new List<Matrix4x4>();
        public static List<GameObject> CurrentSources { get; private set; } = new List<GameObject>();

        static StrewArrayPreview()
        {
            Selection.selectionChanged += SceneView.RepaintAll;
        }

        public static bool On
        {
            get => s_On;
            set
            {
                if (s_On == value) return;
                s_On = value;
                if (value) SceneView.duringSceneGui += OnScene;
                else SceneView.duringSceneGui -= OnScene;
                SceneView.RepaintAll();
            }
        }

        public static List<Matrix4x4> Refresh()
        {
            CurrentSources = StrewArray.Sources(Selection.gameObjects);
            Current = CurrentSources.Count > 0 ? StrewArray.Plan(CurrentSources, StrewSettings.instance.ToArrayOptions(), Seed) : new List<Matrix4x4>();
            return Current;
        }

        public static List<GameObject> BuildNow()
        {
            var plan = Refresh();
            var src = CurrentSources;
            if (src.Count == 0) { StrewFeedback.Warn("Select something to repeat first"); return new List<GameObject>(); }
            if (plan.Count == 0) { StrewFeedback.Warn("Nothing to build with these settings"); return new List<GameObject>(); }
            var created = StrewArray.Build(src, plan, StrewSettings.instance.ArrayGroup);
            StrewFeedback.Done($"Array: {plan.Count} cop{(plan.Count == 1 ? "y" : "ies")} of {StrewArray.Pivot(src).name} ({created.Count} objects, one Undo)");
            Seed++;
            Refresh();
            return created;
        }

        static void OnScene(SceneView view)
        {
            if (Event.current.type != EventType.Repaint) return;
            var plan = Refresh();
            if (CurrentSources.Count == 0 || plan.Count == 0) return;
            s_Parts.Clear();
            foreach (var go in CurrentSources)
            {
                StrewFootprint.CollectParts(go, s_Tmp);
                s_Parts.AddRange(s_Tmp);
            }
            int n = Mathf.Min(plan.Count, MaxGhosts);
            var pivot = StrewArray.Pivot(CurrentSources).position;
            Handles.color = new Color(StrewUI.Accent.r, StrewUI.Accent.g, StrewUI.Accent.b, 0.9f);
            for (int i = 0; i < n; i++)
            {
                var d = plan[i];
                foreach (var part in s_Parts)
                {
                    var mats = part.Materials;
                    if (mats == null || mats.Length == 0) continue;
                    var m = d * part.Matrix;
                    for (int sub = 0; sub < part.Mesh.subMeshCount; sub++)
                    {
                        var mat = mats[Mathf.Min(sub, mats.Length - 1)];
                        if (mat != null) Graphics.DrawMesh(part.Mesh, m, mat, 0, view.camera, sub);
                    }
                }
                var p = d.MultiplyPoint3x4(pivot);
                Handles.DrawWireDisc(p, Vector3.up, HandleUtility.GetHandleSize(p) * 0.08f);
            }
        }
    }
}
